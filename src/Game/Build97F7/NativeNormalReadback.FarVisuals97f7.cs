using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97-fix7 (many moving cars): the per-car readback recomputed every car's visual-only state every frame -
/// the rail-span orientation that tilts the drawn body (two track walks and two curve samples) and the scene actor
/// publication - even for cars kilometres outside the draw distance. Cars farther than the draw distance + 600 m from
/// the main camera now refresh that visual state every 8th frame (staggered per car); everything the simulation or other
/// systems read keeps updating every frame (application pose, rail position, bogie history used by derailment, ground
/// transitions). The map view reads the published position, so far trains' map icons move in 8-frame steps. With an
/// unlimited draw distance (desktop default) nothing is skipped. TRAINZLAB_FAR_VISUALS97F7=0 disables.</summary>
public sealed partial class NativeNormalReadback
{
    private static readonly bool FarVisualGate97f7 =
        !string.Equals(Environment.GetEnvironmentVariable("TRAINZLAB_FAR_VISUALS97F7"), "0", StringComparison.Ordinal);
    private static Vector3 _viewEye97f7;
    private static float _viewFar97f7;
    private static long _viewFrame97f7;
    internal static long FarVisualSkips97f7;

    /// <summary>Called with the main scene camera once per drawn frame (the readback of that frame follows).</summary>
    internal static void SetView97f7(Vector3 eye, float drawDistanceMetres)
    {
        _viewEye97f7 = eye;
        _viewFar97f7 = drawDistanceMetres > 0 && float.IsFinite(drawDistanceMetres) ? drawDistanceMetres + 600f : 0f;
        _viewFrame97f7++;
    }

    private static bool VisualDue97f7(Car car)
    {
        if (!FarVisualGate97f7 || !car.Published) return true;
        if (_viewFar97f7 > 0 && (car.NativePosition - _viewEye97f7).LengthSquared > _viewFar97f7 * _viewFar97f7)
        {
            if (((_viewFrame97f7 + car.VisualSlot97f7) & 7) == 0) return true;
            FarVisualSkips97f7++;
            return false;
        }
        // build97-fix10: off the main camera's view -> every 4th frame
        if (OffView97f10(car.NativePosition) && ((_viewFrame97f7 + car.VisualSlot97f7) & 3) != 0) { OffViewSkips97f10++; return false; }
        return true;
    }
    private static readonly bool OffViewGate97f10 =
        !string.Equals(Environment.GetEnvironmentVariable("TRAINZLAB_OFFVIEW_VISUALS97F10"), "0", StringComparison.Ordinal);
    private static Matrix4 _viewProjection97f10;
    private static bool _viewProjectionSet97f10;
    internal static long OffViewSkips97f10;
    /// <summary>build97-fix10: the main camera's view-projection of the frame (set with SetView97f7).</summary>
    internal static void SetViewProjection97f10(Matrix4 viewProjection) { _viewProjection97f10 = viewProjection; _viewProjectionSet97f10 = true; }
    private static bool OffView97f10(Vector3 position)
    {
        if (!OffViewGate97f10 || !_viewProjectionSet97f10) return false;
        if ((position - _viewEye97f7).LengthSquared < 80f * 80f) return false;
        var clip = Vector4.TransformRow(new Vector4(position, 1f), _viewProjection97f10);
        if (clip.W <= 0.1f) return true;
        float limit = 1.4f * clip.W;
        return MathF.Abs(clip.X) > limit || MathF.Abs(clip.Y) > limit;
    }
}
