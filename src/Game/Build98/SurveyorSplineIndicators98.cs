#if TRAINZLAB_SURVEYOR_90S1
using System;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    internal static Vector4 SplineIndicatorTint98(uint stretchFlags, byte knotFlags) =>
        (stretchFlags & 4) != 0 ? new(127f / 255f, 127f / 255f, 127f / 255f, 1f) :
        (stretchFlags & 0x10) != 0 || (knotFlags & 2) != 0 ? new(1f, .8f, .2f, 1f) : Vector4.One;

    private void DrawSplineHeightIndicators98(Matrix4 matrix, Vector3 ground, float delta, Vector3 cameraForward,
        Vector4 tint, float width, float height)
    {
        // ANG1 0x1e77ac reads the camera's backward basis and tapers the width
        // as the view approaches vertical. It omits the billboard above .99.
        float backUp = -cameraForward.Y;
        if (_ui is null || backUp > .99f) return;
        Vector2 across = new(cameraForward.Z, -cameraForward.X);
        if (across.LengthSquared == 0) return;
        across.Normalize();
        float scale = backUp <= .7f ? 1f : 1f + (backUp - .7f) / (-.2900000214576721f);
        Vector3 side = new(across.X * scale, 0, across.Y * scale);
        Vector3 knot = ground + Vector3.UnitY * delta;
        if (_ui.Res97f10("sv98_radius.png") is { } shaft)
        {
            // Original strip repeats U once per complete eight metres plus one.
            int rows = (int)(MathF.Abs(delta) / 8f) + 1;
            for (int i = 0; i < rows; i++)
            {
                float from = 1f + delta * (i / (float)rows);
                float to = 1f + delta * ((i + 1) / (float)rows);
                Quad(shaft, ground, from, to, .5f, shaftUv: true);
            }
        }
        if (_ui.Res97f10("sv98_spline_arrow.png") is not { } arrow) return;
        if (delta < 0)
        {
            Quad(arrow, ground, .1f, .1f + 2.5f, 1.5f, shaftUv: false);
            Quad(arrow, knot, .1f, .1f + 2.5f, 1.5f, shaftUv: false);
        }
        else Quad(arrow, knot, .1f, .1f - 1.5f, 1.5f, shaftUv: false);

        void Quad(UiImage art, Vector3 origin, float from, float to, float halfWidth, bool shaftUv)
        {
            Vector3 edge = side * (to < from ? -halfWidth : halfWidth);
            Vector3 a = origin + Vector3.UnitY * from, b = origin + Vector3.UnitY * to;
            if (!Project(a - edge, out var startLeft) || !Project(a + edge, out var startRight) ||
                !Project(b - edge, out var endLeft) || !Project(b + edge, out var endRight)) return;
            if (shaftUv)
                _ui!.ImageQuadUv97f10(art, endRight, startRight, startLeft, endLeft, 0, 0, 1, .24f, tint);
            else
                _ui!.ImageQuadUv97f10(art, startLeft, startRight, endRight, endLeft, 0, 0, 1, 1, tint);
        }

        bool Project(Vector3 position, out Vector2 screen)
        {
            var clip = Vector4.TransformRow(new Vector4(position, 1), matrix);
            screen = default;
            if (clip.W <= .05f || clip.Z > clip.W) return false;
            screen = new((clip.X / clip.W + 1f) * .5f * width, (1f - clip.Y / clip.W) * .5f * height);
            return true;
        }
    }
}
#endif
