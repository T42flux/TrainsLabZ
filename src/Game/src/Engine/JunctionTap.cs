using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Click requires release on the same control, with no camera drag.</summary>
public sealed class JunctionTap
{
    private JunctionOverlay.Arrow? _arrow;
    private Vector2 _start;
    private long _begin98;
    internal bool HasPending98 => _arrow is not null;
    public void Begin(JunctionOverlay.Arrow arrow,Vector2 point)
    {
        _arrow=arrow;_start=point;_begin98=System.Diagnostics.Stopwatch.GetTimestamp();
    }
    public void Cancel() => _arrow=null;
    public void Move(Vector2 point) { if((point-_start).Length>5)Cancel(); }
    public JunctionOverlay.Arrow? Release(JunctionOverlay.Arrow? hit,Vector2 point)
    {
        Move(point);var a=_arrow;Cancel();
        if (a is null || hit is null || a.Vertex != hit.Vertex || a.CycleLever98 != hit.CycleLever98)
            return null;
        // The original same-lever release (0x3ea110) requires a press younger than one second.
        if (a.CycleLever98)
            return System.Diagnostics.Stopwatch.GetElapsedTime(_begin98).TotalSeconds < 1 ? hit : null;
        return a.Incoming == hit.Incoming && a.Edge == hit.Edge ? hit : null;
    }
}
