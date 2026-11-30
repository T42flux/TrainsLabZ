#if TRAINZLAB_SURVEYOR_90S1
using System;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97-fix10 (user: "splines are wrong" in the Surveyor). The original marks every spline point with its
/// dashed ring art (Surveyor/GUI/clicker.tga: 7 white dashes on a 64 px ring) lying flat on the ground around the point,
/// turning with the "Spline point rotation" setting. ANG1 0x1e72f0 submits four
/// corners at a radius of four metres and one metre above the supplied knot
/// position. 0x1e7cd0 supplies a constant colour for each marker state.</summary>
public sealed partial class TrainzLabWindow
{
    internal const float SplineRingHalfMetres97f10 = 2.82842712474619f; // 4 m corner radius at 45 degrees

    internal static Vector2 SplineRingCorner98(float phase, int corner)
    {
        // Original texture corners (00, 10, 01, 11). Render Z is north-negated.
        float yaw = phase + (corner switch
        {
            0 => 3.9269909858703613f,
            1 => 5.4977874755859375f,
            2 => 2.356194496154785f,
            _ => .7853981852531433f
        });
        return new(4f * MathF.Cos(yaw), -4f * MathF.Sin(yaw));
    }

    /// <summary>Draws one ground ring (false = the art is unavailable; the caller keeps its old marker).</summary>
    private bool DrawSplineRing97f10(Matrix4 viewProjection, Vector3 centre, float angle, Vector4 tint,
        float width, float height, float panelLeft, out bool submitted)
    {
        submitted = false;
        if (_ui is null || _ui.Res97f10("sv97f10_clicker.png") is not { } art) return false;
        const int N = 4;
        Span<Vector2> screen = stackalloc Vector2[(N + 1) * (N + 1)];
        Span<bool> ok = stackalloc bool[(N + 1) * (N + 1)];
        var topLeft = SplineRingCorner98(angle, 0);
        var topRight = SplineRingCorner98(angle, 1);
        var bottomLeft = SplineRingCorner98(angle, 2);
        var bottomRight = SplineRingCorner98(angle, 3);
        bool any = false;
        for (int j = 0; j <= N; j++)
            for (int i = 0; i <= N; i++)
            {
                float u = i / (float)N, v = j / (float)N;
                var offset = Vector2.Lerp(Vector2.Lerp(topLeft, topRight, u), Vector2.Lerp(bottomLeft, bottomRight, u), v);
                var clip = Vector4.TransformRow(new Vector4(centre.X + offset.X, centre.Y + 1f,
                    centre.Z + offset.Y, 1f), viewProjection);
                int k = j * (N + 1) + i;
                if (clip.W <= 0.05f) { ok[k] = false; continue; }
                var ndc = clip.Xyz / clip.W;
                screen[k] = new Vector2((ndc.X + 1f) * 0.5f * width, (1f - ndc.Y) * 0.5f * height);
                ok[k] = ndc.Z <= 1f;
                any |= ok[k] && screen[k].X < panelLeft;
            }
        if (!any) return true;
        for (int j = 0; j < N; j++)
            for (int i = 0; i < N; i++)
            {
                int a = j * (N + 1) + i, b = a + 1, d = a + N + 1, e = d + 1;
                if (!ok[a] || !ok[b] || !ok[d] || !ok[e]) continue;
                submitted = true;
                _ui.ImageQuadUv97f10(art, screen[a], screen[b], screen[e], screen[d],
                    i / (float)N, j / (float)N, (i + 1) / (float)N, (j + 1) / (float)N, tint);
            }
        return true;
    }
}
#endif
