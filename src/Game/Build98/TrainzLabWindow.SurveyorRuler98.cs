#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void DrawSurveyorRulerRibbon98(Vector3 start, Vector3 end)
    {
        if (_ui is not { } ui || _camera is not { } camera || ClientSize.X <= 0 || ClientSize.Y <= 0)
            return;

        // ANG1 0x158520 divides the endpoint distance into floor(length/5)+1
        // quads, uses 2.5 m at the handles and .5 m on the body, and lifts
        // each edge 1 m above the higher of the centre and edge terrain.
        var direction = SurveyorExtras96.RulerRun96(start, end);
        float length = direction.Length;
        if (length < .01f)
        {
            end = start + .005f * Vector3.UnitX;
            direction = SurveyorExtras96.RulerRun96(start, end);
            length = .005f;
        }
        var side = new Vector3(direction.Z, 0, -direction.X) / length;
        int segments = (int)(length / 5) + 1;
        var viewProjection = camera.ViewMatrix * camera.ProjectionMatrix(ClientSize.X / (float)ClientSize.Y);
        float scale = MathF.Max(.1f, ui.Scale);
        float seconds = (float)_shellWall.Elapsed.TotalSeconds;
        bool prior = false;
        Vector2 a = default, b = default;
        for (int index = 0; index < segments; index++)
        {
            bool handle = index == 0 || index == segments - 1;
            float halfWidth = segments == 1 ? 1 : handle ? 2.5f : .5f;
            if (index == 0 || handle || index == 1)
                prior = ProjectCut(index, halfWidth, out a, out b);
            bool visible = ProjectCut(index + 1, halfWidth, out var c, out var d);
            if (prior && visible)
            {
                Vector4 near = Paint(index), far = Paint(index + 1);
                ui.Triangle(a, b, c, near, near, far);
                ui.Triangle(c, b, d, far, near, far);
            }
            (a, b, prior) = (c, d, visible);
        }

        bool ProjectCut(int index, float halfWidth, out Vector2 left, out Vector2 right)
        {
            Vector3 centre = Vector3.Lerp(start, end, (float)index / segments);
            float floor = TerrainHeightAt(centre.X, centre.Z) ?? centre.Y;
            bool aVisible = Project(centre - halfWidth * side, floor, out left);
            bool bVisible = Project(centre + halfWidth * side, floor, out right);
            return aVisible && bVisible;
        }

        bool Project(Vector3 point, float floor, out Vector2 screen)
        {
            point.Y = MathF.Max(floor, TerrainHeightAt(point.X, point.Z) ?? floor) + 1;
            bool visible = JunctionOverlay.TryProject(viewProjection, point, ClientSize.X, ClientSize.Y,
                out screen, out _);
            screen /= scale;
            return visible;
        }

        Vector4 Paint(int index) => new(
            .5f * MathF.Cos(.5f * (index + seconds)) + .5f,
            .5f * MathF.Cos(index + seconds) + .5f,
            .5f * MathF.Cos(1.5f * (index - seconds)) + .5f,
            1);
    }
}
#endif
