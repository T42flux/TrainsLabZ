namespace TrainzLab.Engine;

/// <summary>build97-fix3 lag cuts on the window side.</summary>
public sealed partial class TrainzLabWindow
{
    /// <summary>Outside decouple mode the coupler markers only show while fading out after an action. With every marker at
    /// zero opacity and no action in the last 0.25 s (NativeCouplerUi119.Opacity) nothing is drawn, so the whole coupler
    /// scene (every car end, its owners and permissions, several dictionaries) need not be rebuilt each frame.</summary>
    private bool CouplerMarkersIdle97f3()
    {
        float now = (float)_shellWall.Elapsed.TotalSeconds;
        foreach (var fade in _couplerFade119.Values)
            if (fade.Alpha > 0f || fade.LastAction > now - .25f) return false;
        return true;
    }
}
