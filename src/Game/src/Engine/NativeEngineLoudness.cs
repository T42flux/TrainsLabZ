namespace TrainzLab.Engine;

/// <summary>Engine-set loudness normalisation from the measured shipped PCM.
///
/// The audio oracle measured the stationary idle-loop RMS spread at ~12 dB at the uniform
/// decoded playback gain: alco -10.1, emd -13.2, redhen -18.9, qr2100 -22.1 dBFS (each
/// <c>eng_&lt;set&gt;_idle_1</c>). The original normalisation is not decoded, so this is an
/// explicit port mix decision, not a recovered native parameter: every clip of a set is
/// multiplied by ONE trim derived from that measured idle level. Per-clip/per-notch
/// loudness relationships inside a set are untouched (no per-clip normalisation, no
/// compressor, no limiter), and an unknown set gets no trim. <see cref="MaxTrimDb"/> only
/// bounds a nonsensical/interrupted measurement; the shipped sets land well inside it
/// (about -3.9 dB for alco and +8.1 dB for QR 2100).</summary>
public static class NativeEngineLoudness
{
    /// <summary>Common idle-bed level the measured set RMS values are normalised to.</summary>
    public const float TargetIdleRmsDb = -14f;
    /// <summary>Measurement sanity bound (not program-dependent limiting).</summary>
    public const float MaxTrimDb = 12f;

    /// <summary>Trim in dB for a measured median idle RMS.</summary>
    public static float TrimDb(float medianIdleRmsDb) =>
        float.IsFinite(medianIdleRmsDb)
            ? Math.Clamp(TargetIdleRmsDb-medianIdleRmsDb,-MaxTrimDb,MaxTrimDb)
            : 0f;

    /// <summary>Linear trim for a measured median idle RMS.</summary>
    public static float TrimLinear(float medianIdleRmsDb) =>
        MathF.Pow(10f,TrimDb(medianIdleRmsDb)/20f);
}
