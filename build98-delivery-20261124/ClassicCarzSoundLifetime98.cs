using OpenTK.Mathematics;
using CarzSound = TrainzLab.Assets.ClassicSourceGroundTextures98.ClassicCarzAssetBinding98.Sound;
using CarzSoundKind = TrainzLab.Assets.ClassicSourceGroundTextures98.ClassicCarzAssetBinding98.SoundKind;

namespace TrainzLab.Engine;

internal sealed class ClassicCarzSoundLifetime98(AudioEngine audio, Func<int, int, int> integer,
    Func<float, float, float> range) : IDisposable
{
    private const string VoicePrefix = "carz-owner:";
    private readonly AudioEngine _audio = audio;
    private readonly Dictionary<long, Occurrence> _occurrences = new();
    private readonly Dictionary<long, ClassicRoadTrafficDriver98.Draw> _live = new();
    private readonly List<long> _departed = new();
    private readonly Dictionary<string, NativeSoundScriptOwner.Group> _groups = new(StringComparer.Ordinal);
    private float _clock;

    internal void Tick(IEnumerable<ClassicRoadTrafficDriver98.Draw> draws, Vector3 listener, float clock)
    {
        _clock = clock;
        _live.Clear();
        foreach (var draw in draws) _live.Add(draw.Pose.Id, draw);

        _departed.Clear();
        foreach (long id in _occurrences.Keys)
            if (!_live.ContainsKey(id)) _departed.Add(id);
        foreach (long id in _departed)
        {
            _occurrences[id].Owner.StopAll();
            _occurrences.Remove(id);
        }

        foreach (var (id, draw) in _live)
        {
            var sound = draw.Model.Owner.Audio;
            Vector3 position = draw.Pose.LogicalPosition;
            // Share the port's authored range policy for starting positional scenery voices.
            bool inRange = (position - listener).LengthSquared <= sound.MaximumDistance * sound.MaximumDistance;
            if (!_occurrences.TryGetValue(id, out var owner))
            {
                if (!inRange) continue;
                if (!_groups.TryGetValue(sound.Id, out var group))
                {
                    _audio.RegisterPreparedPositionalSample98(sound.Id, sound.Original, sound.Sha256);
                    group = SoundGroup(sound);
                    _groups.Add(sound.Id, group);
                }
                owner = new Occurrence(this, id, group, integer, range);
                _occurrences.Add(id, owner);
            }
            owner.Position = position;
            var state = owner.Owner.States[0];
            if (state.Voice is { } tag && !_audio.HasSceneryVoiceOwner11(tag)) state.Voice = null;
            if (state.Voice is not null || inRange) owner.Owner.Tick(clock, value: 0f);
        }
    }

    private static NativeSoundScriptOwner.Group SoundGroup(CarzSound sound) => new(
        sound.Kind == CarzSoundKind.DayLoop ? "dayloop" : "daysingle",
        sound.Kind == CarzSoundKind.TriggeredDaySingle ? "carz" : "", [sound.Id],
        sound.MinimumRepeatDelay, sound.MaximumRepeatDelay, 0f, 0f, 1f, sound.ReferenceDistance,
        sound.MaximumDistance, true, false, 1, "", 0f);

    private sealed class Occurrence : NativeSoundScriptOwner.IVoices
    {
        private readonly ClassicCarzSoundLifetime98 _lifetime;
        private readonly long _id;
        private int _generation;

        internal Vector3 Position { get; set; }
        internal NativeSoundScriptOwner Owner { get; }

        internal Occurrence(ClassicCarzSoundLifetime98 lifetime, long id,
            NativeSoundScriptOwner.Group group, Func<int, int, int> integer, Func<float, float, float> range)
        {
            _lifetime = lifetime;
            _id = id;
            Owner = new([group], this, integer, range);
        }

        public string? Start(NativeSoundScriptOwner.Group group, string sample, float gain)
        {
            var audio = _lifetime._audio;
            string tag = $"{VoicePrefix}{_id}:{++_generation}";
            bool loop = group.RepeatMaximum <= 0f;
            if (!audio.Play(sample, Position, gain, loop, tag, AudioEngine.VoiceClass.Driving,
                    Math.Max(1f, group.ReferenceDistance), group.SourceMaximumDistance, absoluteGain: true, rolloff: 1f)) return null;
            audio.DelayOriginalPositionalSound98(tag, _lifetime._clock);
            if (!loop) audio.ObserveOneShotCompletion(tag, _ => Owner.Completed(tag, _lifetime._clock));
            return tag;
        }

        public void Gain(string voice, float gain) => _lifetime._audio.UpdateVoice(voice, gain, position: Position);
        public void Release(string voice, int milliseconds) => _lifetime._audio.ReleaseVoice(voice, milliseconds);
        public void Stop(string voice) => _lifetime._audio.Stop(voice);
    }

    public void Dispose()
    {
        foreach (var owner in _occurrences.Values) owner.Owner.StopAll();
        _audio.StopVoiceFamily(VoicePrefix);
        _occurrences.Clear();
        _live.Clear();
        _departed.Clear();
        _groups.Clear();
    }
}
