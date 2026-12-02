using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class AudioEngine
{
    private const float ClassicHornReference98 = 200;
    private const float ClassicHornMaximum98 = 3200;

    private sealed class ClassicHornRamp98
    {
        internal bool Held = true;
        internal NativeEngineSchedule.Action State;
        internal double Started;
        internal double Deadline;
        internal double SteadyReleaseAt = double.PositiveInfinity;
        internal string? Clip;
        internal string? Suffix;
    }

    private void UpdateClassicHorn98(string key, ActiveHorn owner, ClassicHornRamp98 ramp)
    {
        if (owner.Blast && _hornClock >= owner.BlastEnd) ramp.Held = false;
        var change = NativeEngineSchedule.Next(ramp.State.State, ramp.State.Notch, ramp.Held ? 1 : 0,
            _hornClock, ramp.Deadline);
        if (change is { } next)
        {
            if (ramp.Clip is { } former)
                ReleaseVoice(key + ramp.Suffix, next.State == 0 ? checked((int)(ClipSeconds(former) * 1000)) : 500);
            ramp.State = next;
            ramp.Clip = null;
            ramp.Suffix = null;
            if (next.State == 0)
            {
                ReleaseVoice(key + ":loop", 250);
                ramp.SteadyReleaseAt = double.PositiveInfinity;
            }
            else
            {
                bool rising = NativeEngineSchedule.Clip(next.State, next.Notch).To == 1;
                ramp.Clip = rising ? owner.Spec.Start! : owner.Spec.End!;
                ramp.Suffix = rising ? ":start" : ":end";
                ramp.Started = _hornClock;
                ramp.Deadline = _hornClock + ClipSeconds(ramp.Clip) - .5;
                ramp.SteadyReleaseAt = _hornClock + NativeEngineSchedule.SteadyHoldSeconds(next.State);
                PlayClassicHornVoice98(ramp.Clip, key + ramp.Suffix, owner.Position, 0, false);
                LogHorn(rising ? "three-part-start" : "three-part-stop", owner.HornId, owner.Spec, owner.Gain, key);
            }
        }

        if (_hornClock >= ramp.SteadyReleaseAt)
        {
            ReleaseVoice(key + ":loop", 500);
            ramp.SteadyReleaseAt = double.PositiveInfinity;
        }
        if (ramp.Clip is not null)
        {
            float envelope = Math.Clamp((float)((_hornClock - ramp.Started) * 1000 /
                NativeEngineSchedule.FadeInMs(ramp.State.State)), 0, 1);
            UpdateVoice(key + ramp.Suffix, gain: owner.Gain * envelope, position: owner.Position);
            return;
        }
        if (ramp.State.Notch == 1)
        {
            if (!IsPlaying(key + ":loop") && PlayClassicHornVoice98(owner.Spec.Loop!, key + ":loop",
                owner.Position, owner.Gain, true))
                LogHorn("three-part-sustain", owner.HornId, owner.Spec, owner.Gain, key);
            return;
        }
        if (!ramp.Held && !_sourceTag.OfType<string>().Any(tag =>
            tag.StartsWith(key + ":", StringComparison.Ordinal) && HasAdmittedTag98(tag)))
        {
            StopVoiceFamily(key + ":");
            _activeHorns.Remove(key);
            LogHorn("tail-complete", owner.HornId, owner.Spec, owner.Gain, key);
        }
    }

    private bool PlayClassicHornVoice98(string clip, string tag, Vector3? position, float gain, bool loop) =>
        PlayDrivingLoop(clip, tag, position, gain, referenceDistance: ClassicHornReference98,
            maxDistance: ClassicHornMaximum98, voiceClass: VoiceClass.Critical, absoluteGain: true, loop: loop);
}
