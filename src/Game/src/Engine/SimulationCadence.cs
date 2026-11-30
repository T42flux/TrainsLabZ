namespace TrainzLab.Engine;

/// <summary>The renderer may run up to320Hz; the existing native world frame,
/// its publication owners and shared RNG keep a60Hz step while frames are fast.
/// Paused/menu time is never accumulated into a later catch-up burst.</summary>
public sealed class SimulationCadence
{
    public const double MaximumFramesPerSecond = 320;
    public const double SecondsPerStep = 1.0 / 60;
    public const float Step = 1f / 60f;
    /// <summary>fix5: the longest single world step, the original's own step on single-core devices:
    /// libtrainz 0x359fa4 sets the world step global 0xe1821c to 0.05 s when N3VGetPerformanceIndex
    /// (0x72efac, from the CPU count) is 0 or 1, and leaves it at 1/45 s otherwise. The original frame
    /// loop 0x43c014 then runs whole steps of that length.</summary>
    public const double LongestStepSeconds = 0.05;
    private double _pending;
    public double PendingSeconds => _pending;
    public long Steps { get; private set; }
    /// <summary>World seconds advanced by all steps (the world's real speed is this over wall time).</summary>
    public double SimulatedSeconds { get; private set; }
    /// <summary>Length of the step returned by the last Accumulate.</summary>
    public double LastStepSeconds { get; private set; } = SecondsPerStep;
    public long LongSteps { get; private set; }
    public long Dropped { get; private set; }
    public int Accumulate(double elapsed)
    {
        if (!double.IsFinite(elapsed) || elapsed < 0)
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        // Preserve the old update's100ms wall-delta bound. A slow rendering
        // frame does not advance the simulator faster to repay an unbounded stall.
        _pending += Math.Min(elapsed, .1);
        if (_pending + 1e-10 < SecondsPerStep)
            return 0;
        // fix5 (user request: full speed with one step): at most ONE world step per frame. While frames
        // are fast it is the exact 1/60 s step, as before. A slow frame (the phone) runs one longer step
        // covering the real time that passed, up to the original's longest step, instead of several
        // catch-up steps (6 per frame at 7 fps before fix1, 2 with fix1's cap at half world speed).
        // fix6: the step is the real time this frame covers (1/60 s .. the original's 0.05 s). Between 30 and 60 fps
        // fix5 alternated one 1/60 s step with one long catch-up step, so trains moved unevenly frame to frame; now
        // every frame advances by its own elapsed time. Still at most one step per frame and never more than 60 a
        // second, so no extra world work. (The original's 1/45 s base step only matters above 45 fps, where it would
        // skip whole frames' movement on a 60 Hz screen; it is not used.)
        LastStepSeconds = Math.Min(_pending, LongestStepSeconds);
        if (LastStepSeconds >= 2 * SecondsPerStep) LongSteps++;
        _pending -= LastStepSeconds;
        if (_pending < 0) _pending = 0;
        // Frames longer than the longest step: the world falls behind instead of building a backlog.
        if (_pending > LongestStepSeconds) { _pending = LongestStepSeconds; Dropped++; }
        Steps++;
        SimulatedSeconds += LastStepSeconds;
        return 1;
    }
    public void Reset() => _pending = 0;
}
