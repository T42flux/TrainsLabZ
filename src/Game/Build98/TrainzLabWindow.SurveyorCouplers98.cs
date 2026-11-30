#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly record struct SurveyorCouplerQuad98(SurveyorEditorSession.SurveyorCoupler98 Marker,
        float X, float Y, float Width, float Height, float Depth);

    private IEnumerable<SurveyorCouplerQuad98> SurveyorCouplerQuads98(float width, float height)
    {
        if (_camera is null || _surveyorEditor90 is null || _surveyorDesktop90?.SurveyorCouplerTool98 != true ||
            width <= 1 || height <= 1) yield break;
        var matrix = _camera.ViewMatrix * _camera.ProjectionMatrix(width / height);
        var right = Vector3.Normalize(Vector3.Cross(_camera.Forward, _camera.Up)) * (NativeCouplerUi119.QuadSide * .5f);
        var up = Vector3.Normalize(Vector3.Cross(right, _camera.Forward)) * (NativeCouplerUi119.QuadSide * .5f);
        foreach (var marker in _surveyorEditor90.CaptureSurveyorCouplers98())
        {
            if (!TryNativeCouplerMarkerCentre119(marker.Model, marker.SourceConsist, marker.SourceVehicle,
                    marker.PhysicalEnd, out var point) ||
                !JunctionOverlay.TryProject(matrix, point, (int)width, (int)height, out var screen, out float depth) ||
                depth <= 0 ||
                !JunctionOverlay.TryProject(matrix, point - right - up, (int)width, (int)height, out var first, out _) ||
                !JunctionOverlay.TryProject(matrix, point + right + up, (int)width, (int)height, out var second, out _)) continue;
            float w = MathF.Abs(second.X - first.X), h = MathF.Abs(second.Y - first.Y);
            if (!(w > 0 && h > 0)) continue;
            yield return new(marker, screen.X - w * .5f, screen.Y - h * .5f, w, h, depth);
        }
    }

    private SurveyorEditorSession.SurveyorCoupler98? PickSurveyorCoupler98(float x, float y)
    {
        SurveyorCouplerQuad98? best = null;
        foreach (var quad in SurveyorCouplerQuads98(ShellUiW, ShellUiH))
            if (x >= quad.X && x < quad.X + quad.Width && y >= quad.Y && y < quad.Y + quad.Height &&
                (best is null || quad.Depth < best.Value.Depth)) best = quad;
        return best?.Marker;
    }

    private void DrawSurveyorCouplers98(float width, float height)
    {
        foreach (var quad in SurveyorCouplerQuads98(width, height).OrderByDescending(marker => marker.Depth))
            if (Art(quad.Marker.Connected ? NativeCoupledArt119 : NativeDecoupledArt119) is UiImage art)
                _ui!.Image(art, quad.X, quad.Y, quad.Width, quad.Height, new Vector4(1, 0, 0, .6f));
    }
}
#endif
