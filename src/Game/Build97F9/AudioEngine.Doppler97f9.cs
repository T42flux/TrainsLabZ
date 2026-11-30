namespace TrainzLab.Engine;

/// <summary>build97-fix9 (user, 17 Nov 2026: "the doppler effect is a little weird"). The Doppler law itself is the
/// original one (OpenAL default speed of sound, source/listener velocity = position change filtered 0.7/0.3 and capped at
/// 27.77 m/s, original 0x18c698). What differed: the port divided each frame's movement by the real frame time, while
/// the world (trains) only advances by one capped step (at most 0.05 s) per frame, and a frame without a world step
/// sampled a zero velocity. On a phone below 20 fps the measured train speed therefore swung with every frame-time spike
/// and the pitch warbled. Velocities are now measured over the time the world actually advanced (sources, and the
/// listener when it rides with the train); a free-roaming camera moves in real time and keeps the frame time.</summary>
public sealed partial class AudioEngine
{
    /// <summary>Seconds the world advanced this frame (0 = no step: velocities are held, not reset). NaN = frame time.</summary>
    public float MotionSeconds97f9 { get; set; } = float.NaN;
    /// <summary>Seconds over which the listener moved this frame. NaN = same as <see cref="MotionSeconds97f9"/>.</summary>
    public float ListenerMotionSeconds97f9 { get; set; } = float.NaN;

    private float SourceMotionSeconds97f9(float frameSeconds) =>
        float.IsFinite(MotionSeconds97f9) ? MotionSeconds97f9 : frameSeconds;

    private float ListenerSeconds97f9(float frameSeconds) =>
        float.IsFinite(ListenerMotionSeconds97f9) ? ListenerMotionSeconds97f9 : SourceMotionSeconds97f9(frameSeconds);
}
