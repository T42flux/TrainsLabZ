namespace TrainzLab.Engine;

/// <summary>An attached original node observer: +0x18 classification and the
/// owner's +0x5b0 reset/placement notification. The notification remains an
/// explicit service rather than an invented actor/bogie implementation.</summary>
public readonly record struct NativeCurveObserver(ulong Flags, Action InvalidatePlacement);

/// <summary>Separate coefficient and sampling generations. Original 0x605040
/// rebuilds controls without discarding +0x88. Original 0x605d64 creates a
/// sampling copy only when +0x88 is absent. Original 0x603220 invalidates both
/// when control flag 4 is set and notifies classified attached observers.</summary>
public sealed class NativeCurveCache(
    NativeRailCurve? current = null, byte flags = 0, NativeRailCurve? sampling = null)
{
    public byte Flags { get; private set; } = flags;
    public bool ControlsValid => (Flags & 4) != 0;
    public NativeRailCurve? Current { get; private set; } = current;
    private NativeRailCurve? _sampling = sampling;
    public bool SamplingPresent => _sampling is not null;

    internal void BeginControlRebuild() => Flags |= 4;

    public void ReplaceControls(NativeRailCurve curve)
    {
        Current = curve;
        Flags |= 4;
        // A direct control rebuild is not the owning invalidation event.
    }

    public NativeRailCurve SamplingCurve()
    {
        if (!ControlsValid || Current is null)
            throw new InvalidOperationException("Rebuild the owning controls before sampling.");
        if (_sampling is { } existing) return existing;
        // Original 0x605d64 publishes this cache lazily. Worker preparation
        // must leave a cold sample for the ordered world-owner query.
        if (ParallelTrack97f8.Active) throw ParallelTrack97f8.NotReady;
        return _sampling = Current;
    }

    public bool Invalidate(IEnumerable<NativeCurveObserver>? observers = null)
    {
        if (!ControlsValid) return false;
        Flags = (byte)(Flags & ~4);
        _sampling = null;
        if (observers is not null)
            foreach (var observer in observers)
                if ((observer.Flags & 0x40000) != 0) observer.InvalidatePlacement();
        return true;
    }
}
