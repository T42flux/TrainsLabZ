namespace TrainzLab.Engine;

/// <summary>The member's speed-sound voice (native 0x5299e8, a SoundManagerSoundOpenAL).
///
/// Decoded: with actor audio not admitted (member+0x8d0 == 0) or the car derailed
/// (member+0x9b0 != 0) the voice is released; otherwise, when no voice exists and the
/// published speed exceeds 20 m/s, a voice is created; each update sets the pitch
/// p = clamp((speed - 20) / scale, 0, 0.5). The captured cars are parked with a null voice,
/// so only the release/no-op path is exercised there. The pitch scale comes from the
/// helper's own pool constant and is required by the owner rather than defaulted.</summary>
public sealed class NativeMemberSpeedSound
{
    public bool VoiceActive { get; private set; }
    public float Pitch { get; private set; }
    public int Updates { get; private set; }

    /// <summary>The helper's own pool constant: native 0x5299e8 loads 300.0f at pool word
    /// native 0x529ccc (verified read against the captured runtime) and 0.0f at the next
    /// word; the low pitch clamp is 0.0 and the high clamp 0.5.</summary>
    public const float ExtractedPitchScale = 300f;
    public float PitchScale { get; init; } = ExtractedPitchScale;

    public void Update(float speedMetresPerSecond, bool audioAdmitted, bool derailed)
    {
        if (!float.IsFinite(speedMetresPerSecond))
            throw new ArgumentOutOfRangeException(nameof(speedMetresPerSecond));
        Updates++;
        if (!audioAdmitted || derailed)
        {
            VoiceActive = false;
            return;
        }
        if (!VoiceActive && speedMetresPerSecond > 20f) VoiceActive = true;
        if (!VoiceActive) return;
        Pitch = Math.Clamp((speedMetresPerSecond - 20f) / PitchScale, 0f, 0.5f);
    }
}
