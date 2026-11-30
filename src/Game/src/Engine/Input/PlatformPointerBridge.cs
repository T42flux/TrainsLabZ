using OpenTK.Mathematics;
using TrainzLab.Platform;

namespace TrainzLab.Engine;

/// <summary>The game-side bridge to the existing router. Host samples can arrive
/// from another thread, but only Poll mutates router-facing ownership. Drain the
/// ordered physical phases together: the UI replays each phase, including taps
/// received wholly between frames, without inventing a later held frame.</summary>
internal sealed class PlatformPointerBridge : IPointerSource
{
    private readonly List<PlatformPointerSample> _touchFrame136=new();
    public IReadOnlyList<PlatformPointerSample> TouchFrame136=>_touchFrame136;
    private int _primaryPointerId = -1;
    private int _mouseButtons;
    public string Name => "platform";
    public QueuedPointerInput Input { get; } = new();
    public int PrimaryPointerId => _primaryPointerId;
    public bool HasInput => Input.Count != 0 || _primaryPointerId >= 0 || _mouseButtons != 0;
    public void Clear() { _touchFrame136.Clear(); Input.Clear(); _primaryPointerId = -1; _mouseButtons = 0; }

    public void Poll(ICollection<PointerEvent> events, double nowSeconds)
    {
        _touchFrame136.Clear();
        int count=Input.Count;
        for(int i=0;i<count&&Input.TryDequeue(out var sample);i++)
        {
            if(sample.Kind==PlatformPointerKind.Touch)_touchFrame136.Add(sample);
            if (sample.Phase == PlatformPointerPhase.Cancel)
            {
                _primaryPointerId = -1;
                _mouseButtons = 0;
                events.Add(Convert(sample, nowSeconds));
                break;
            }
            if (sample.Kind != PlatformPointerKind.Mouse)
            {
                if (_primaryPointerId < 0)
                {
                    if (sample.Phase != PlatformPointerPhase.Down) continue;
                    _primaryPointerId = sample.PointerId;
                }
                if (_primaryPointerId != sample.PointerId)
                {
                    continue;
                }
            }
            if (sample.Kind == PlatformPointerKind.Mouse)
            {
                int bit = sample.Button == PlatformPointerButton.Secondary ? 2 : 1;
                if (sample.Phase == PlatformPointerPhase.Down) _mouseButtons |= bit;
                else if (sample.Phase == PlatformPointerPhase.Up) _mouseButtons &= ~bit;
            }
            // Existing router timing is the consumer's simulation-independent
            // poll clock. Host timestamps may have a different monotonic epoch.
            events.Add(Convert(sample, nowSeconds));
            if (sample.Phase == PlatformPointerPhase.Up) _primaryPointerId = -1;
        }
    }
    private static PointerEvent Convert(in PlatformPointerSample sample, double nowSeconds) => new(
        sample.Phase switch {
            PlatformPointerPhase.Down => PointerPhase.Down,
            PlatformPointerPhase.Move => PointerPhase.Move,
            PlatformPointerPhase.Up => PointerPhase.Up,
            PlatformPointerPhase.Cancel => PointerPhase.Cancel,
            _ => throw new ArgumentOutOfRangeException(nameof(sample)) },
        new Vector2(sample.X, sample.Y), sample.PointerId,
        sample.Kind switch {
            PlatformPointerKind.Mouse => PointerSource.Mouse,
            PlatformPointerKind.Touch => PointerSource.Touch,
            PlatformPointerKind.Pen => PointerSource.Pen,
            _ => throw new ArgumentOutOfRangeException(nameof(sample)) },
        sample.Button == PlatformPointerButton.Secondary ? PointerButton.Secondary : PointerButton.Primary,
        sample.Pressure, nowSeconds);
}
