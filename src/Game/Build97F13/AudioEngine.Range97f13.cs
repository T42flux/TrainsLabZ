using OpenTK.Audio.OpenAL;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97-fix13 (user 24 Nov 2026: "audio for everything seems to be static and always present, like train audio
/// ect, the further away the player, the futher away the audio, until its gone, then it can deload it").
/// Positional voices passed their authored maximum distance to OpenAL as AL_MAX_DISTANCE under InverseDistanceClamped, where
/// it only stops the attenuation, so every far loop kept playing at reference/maximum anywhere on the route (measured on
/// Rosworth: all 13 live voices were industry loops 2-8 km away at -28..-32 dB). The decoded original voice setup
/// (0x18b5ec / 0x18bb58, artifacts/research/record91/research/distance-oracle.json) writes 10000 m there and ignores the
/// authored second distance, so the clamp also made those far loops ~20 dB louder than the original.
/// Now the inverse law inside the authored range is unchanged; from 60 % of the voice's maximum distance the gain fades
/// smoothly to silence at the maximum. A looping positional voice that has been silent for half a second is released: its
/// OpenAL source is stopped and freed for other sounds while its owner keeps the tag (UpdateVoice/IsPlaying keep working on
/// the stored state), and it restarts at its stored offset when the listener comes back inside 98 % of the range.
/// Listener-relative voices (route ambience, cab), Critical voices (horns, bells, crossings) and voices that are fading in
/// or out are never released. TRAINZLAB_AUDIO_RANGE97F13=0 restores the previous behaviour.</summary>
public sealed partial class AudioEngine
{
    internal static readonly bool Range97f13 = Environment.GetEnvironmentVariable("TRAINZLAB_AUDIO_RANGE97F13") != "0";
    private const float RangeFadeStart97f13 = .6f, ParkSeconds97f13 = .5f, RestoreFraction97f13 = .98f;
    private readonly AudioClip?[] _sourceClip97f13 = new AudioClip?[MaxChannels];
    private readonly float[] _silentFor97f13 = new float[MaxChannels];

    private sealed class Parked97f13
    {
        public required string Tag;
        public required VoiceClass Class;
        public required AudioClip Clip;
        public float Gain, Pitch, Reference, Maximum, Rolloff, Offset;
        public Vector3 Position;
    }
    private readonly Dictionary<string, Parked97f13> _parked97f13 = new(StringComparer.Ordinal);
    private readonly List<Parked97f13> _restore97f13 = new();

    /// <summary>Looping voices currently released for distance (owners still hold their tags).</summary>
    public int ParkedVoices97f13 => _parked97f13.Count;
    public int VoicesReleased97f13 { get; private set; }
    public int VoicesRestored97f13 { get; private set; }
    public IReadOnlyCollection<string> ParkedTags97f13 => _parked97f13.Keys;

    /// <summary>1 inside 60 % of <paramref name="maximum"/>, smoothly 0 at <paramref name="maximum"/> and beyond.</summary>
    internal static float RangeFade97f13(float distance, float maximum)
    {
        if (!Range97f13 || !(maximum > 0) || !float.IsFinite(maximum) || !float.IsFinite(distance)) return 1f;
        float start = maximum * RangeFadeStart97f13;
        if (distance <= start) return 1f;
        if (distance >= maximum) return 0f;
        float t = (distance - start) / (maximum - start);
        return 1f - t * t * (3f - 2f * t);
    }

    private float RangeFade97f13(int channel)
        => _sourceRelative[channel] ? 1f : RangeFade97f13((_sourcePosition[channel] - _listenerPosition).Length, _sourceMaximum[channel]);

    private bool Fading97f13(int channel)
    {
        foreach (var fade in _attacks) if (fade.Channel == channel) return true;
        foreach (var fade in _releases) if (fade.Channel == channel) return true;
        foreach (var start in _delayedStarts) if (start.Channel == channel) return true;
        return false;
    }

    /// <summary>Once per audio tick: refresh every positional voice's range gain, release silent loops, restore loops
    /// the listener has come back to.</summary>
    private void UpdateRange97f13(float dt)
    {
        for (int i = 0; Range97f13 && i < _sources.Length; i++)
        {
            if (_sourceTag[i] is not { } tag || _sourceRelative[i]) { _silentFor97f13[i] = 0; continue; }
            ApplySourceGain93(i);
            if (!_voiceLoop[i] || _sourceClass[i] == VoiceClass.Critical || _sourceClip97f13[i] is null || Fading97f13(i) ||
                RangeFade97f13(i) > 0f) { _silentFor97f13[i] = 0; continue; }
            _silentFor97f13[i] += Math.Max(0f, dt);
            if (_silentFor97f13[i] < ParkSeconds97f13) continue;
            int source = _sources[i];
            if (AL.GetSource(source, ALGetSourcei.SourceState) != (int)ALSourceState.Playing) { _silentFor97f13[i] = 0; continue; }
            AL.GetSource(source, ALSourcef.Pitch, out float pitch);
            AL.GetSource(source, ALSourcef.SecOffset, out float offset);
            _parked97f13[tag] = new Parked97f13
            {
                Tag = tag, Class = _sourceClass[i], Clip = _sourceClip97f13[i]!, Gain = _authoredSourceGain93[i], Pitch = pitch,
                Reference = _sourceReference[i], Maximum = _sourceMaximum[i], Rolloff = _sourceRolloff[i],
                Offset = float.IsFinite(offset) && offset > 0 ? offset : 0, Position = _sourcePosition[i],
            };
            RetireChannel(i);
            _sourceClip97f13[i] = null; _silentFor97f13[i] = 0;
            VoicesReleased97f13++;
        }
        if (_parked97f13.Count == 0) return;
        _restore97f13.Clear();
        foreach (var parked in _parked97f13.Values)
            if (!Range97f13 || (parked.Position - _listenerPosition).Length < parked.Maximum * RestoreFraction97f13) _restore97f13.Add(parked);
        foreach (var parked in _restore97f13)
        {
            int channel = Allocate(parked.Tag, parked.Class);
            if (channel < 0) continue; // no voice free now: stays released, tried again next tick
            _parked97f13.Remove(parked.Tag);
            int source = _sources[channel];
            AL.Source(source, ALSourcei.Buffer, parked.Clip.Buffer);
            SetSourceGain93(channel, parked.Gain);
            AL.Source(source, ALSourcef.Pitch, Math.Clamp(parked.Pitch, .01f, 10f));
            AL.Source(source, ALSourcef.ReferenceDistance, parked.Reference);
            AL.Source(source, ALSourcef.MaxDistance, parked.Maximum);
            AL.Source(source, ALSourcef.RolloffFactor, parked.Rolloff);
            AL.Source(source, ALSourceb.Looping, true);
            AL.Source(source, ALSourceb.SourceRelative, false);
            AL.Source(source, ALSource3f.Position, parked.Position.X, parked.Position.Y, parked.Position.Z);
            CaptureSource(channel, parked.Clip, parked.Reference, parked.Maximum, parked.Rolloff, parked.Position);
            if (parked.Offset > 0 && parked.Offset < parked.Clip.Seconds) AL.Source(source, ALSourcef.SecOffset, parked.Offset);
            AL.SourcePlay(source);
            TrackVoice(channel, parked.Clip, true, parked.Pitch);
            if (_hornPaused) { _pausedSources.Add(source); AL.SourcePause(source); }
            VoicesRestored97f13++;
        }
    }

    /// <summary>UpdateVoice for a released loop: keep the owner's latest gain, pitch and position.</summary>
    private bool UpdateParked97f13(string tag, float? gain, float? pitch, Vector3? position)
    {
        if (!_parked97f13.TryGetValue(tag, out var parked)) return false;
        if (gain is float g) parked.Gain = Math.Max(0f, g);
        if (pitch is float p) parked.Pitch = Math.Clamp(p, .01f, 10f);
        if (position is Vector3 pos) parked.Position = pos;
        return true;
    }

    private void StopParkedFamily97f13(string prefix)
    {
        if (_parked97f13.Count == 0) return;
        foreach (string tag in _parked97f13.Keys.Where(t => t.StartsWith(prefix, StringComparison.Ordinal)).ToArray())
            _parked97f13.Remove(tag);
    }

    private SoundScriptPlayback? CaptureParkedPlayback97f13(string tag)
        => _parked97f13.TryGetValue(tag, out var parked)
            ? new SoundScriptPlayback(parked.Gain, Math.Clamp(parked.Pitch, .01f, 10f), true, parked.Offset, 0, null, null, Parked: true)
            : null;

    internal bool RestoreParkedPlayback08(string id, string tag, Vector3 position,
        float reference, float maximum, SoundScriptPlayback playback)
    {
        ValidateSoundScriptPlayback(playback);
        if (!Enabled || !playback.Parked || !_files.TryGetValue(id, out string? file) ||
            GetClip(id, file) is not { } clip || playback.SecOffset >= clip.Seconds ||
            !float.IsFinite(reference) || reference <= 0 || !float.IsFinite(maximum) || maximum <= 0)
            return false;
        return _parked97f13.TryAdd(tag, new Parked97f13
        {
            Tag = tag, Class = VoiceClass.Driving, Clip = clip, Position = position,
            Gain = playback.Gain, Pitch = playback.Pitch, Offset = playback.SecOffset,
            Reference = reference, Maximum = maximum, Rolloff = 1,
        });
    }
}
