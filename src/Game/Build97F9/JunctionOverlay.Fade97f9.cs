namespace TrainzLab.Engine;

/// <summary>build97-fix9 (user, 17 Nov 2026): junction overlays fade like the original.
/// Original per-object overlay alpha (MapObject +0x334, update 0x4d9260): every frame the alpha moves towards 1 at
/// 3 per second while the overlay should show, otherwise towards 0 at 3 per second (a third of a second either way).
/// It should show while Interface.ShowOnScreenHelp is on (the "Show/Hide junction overlays" tool, misctoolshudlib.gs)
/// or for 0.25 s after the object was last touched/hovered (+0x338 = time, set by the hover handler 0x4dc864).
/// The arrows (0x3660dc) and the name label use colour alpha * this alpha, so hiding/showing fades them and a hidden
/// junction fades in under a finger (or the desktop mouse) and back out when it is released.</summary>
public sealed partial class JunctionOverlay
{
    /// <summary>Original fade rate: alpha +-3 per second.</summary>
    public const float FadeRate97f9 = 3f;
    /// <summary>Original touch window: the overlay keeps fading in while now - 0.25 &lt; last touch time.</summary>
    public const double RevealHoldSeconds97f9 = 0.25;

    private readonly Dictionary<int, float> _alpha97f9 = new();
    private readonly Dictionary<int, double> _touched97f9 = new();
    private readonly List<int> _fadeKeys97f9 = new();
    private bool _fadeShownLast97f9 = true;

    /// <summary>Current overlay alpha of one junction (0 = invisible). Unknown junctions follow the global switch.</summary>
    public float VertexAlpha97f9(int vertex) =>
        _alpha97f9.TryGetValue(vertex, out float alpha) ? alpha : (_fadeShownLast97f9 ? 1f : 0f);

    /// <summary>Original hover/touch: the junction's overlay shows (fades in) for 0.25 s after this call.</summary>
    public void Touch97f9(int vertex, double now)
    {
        _touched97f9[vertex] = now;
        if (!_alpha97f9.ContainsKey(vertex)) _alpha97f9[vertex] = _fadeShownLast97f9 ? 1f : 0f;
    }

    /// <summary>True while any junction is visible or fading (the arrows must be built and drawn).</summary>
    public bool AnyVisible97f9 { get; private set; } = true;

    /// <summary>Advance every junction's alpha by the elapsed real time (works while paused, like the original UI).</summary>
    public void AdvanceFade97f9(bool shown, double now, float elapsed)
    {
        if (!float.IsFinite(elapsed) || elapsed < 0f) elapsed = 0f;
        elapsed = MathF.Min(elapsed, .2f); // original engine frame time cap
        // junctions built this frame join the set at the previous switch state: no pop when one comes into view, and after
        // "Show" every junction fades in from 0 (fully faded ones were dropped from the set)
        foreach (Arrow arrow in Arrows)
            if (!_alpha97f9.ContainsKey(arrow.Vertex)) _alpha97f9[arrow.Vertex] = _fadeShownLast97f9 ? 1f : 0f;
        _fadeKeys97f9.Clear(); _fadeKeys97f9.AddRange(_alpha97f9.Keys);
        bool any = false;
        foreach (int vertex in _fadeKeys97f9)
        {
            bool touched = _touched97f9.TryGetValue(vertex, out double at) && now - RevealHoldSeconds97f9 < at;
            float alpha = _alpha97f9[vertex];
            alpha = shown || touched ? MathF.Min(1f, alpha + elapsed * FadeRate97f9) : MathF.Max(0f, alpha - elapsed * FadeRate97f9);
            if (!touched) _touched97f9.Remove(vertex);
            if (alpha <= 0f && !shown && !touched) { _alpha97f9.Remove(vertex); continue; }
            _alpha97f9[vertex] = alpha;
            any |= alpha > 0f;
        }
        _fadeShownLast97f9 = shown;
        AnyVisible97f9 = shown || any;
    }

    /// <summary>Forget every fade (new world / route change).</summary>
    public void ResetFade97f9(bool shown)
    {
        _alpha97f9.Clear(); _touched97f9.Clear(); _fadeShownLast97f9 = shown; AnyVisible97f9 = shown;
    }
}
