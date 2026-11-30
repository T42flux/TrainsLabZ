namespace TrainzLab.Engine;

/// <summary>Body-centre arithmetic inside original 0x540e30. Its two bogie
/// points are supplied by the native point getters. Orientation, suspension,
/// actor notifications and renderer transforms remain owning services.</summary>
public static class NativeBodyPlacement
{
    public const float BaseHeight = .3f;

    public static NativeVehicleTrackPoint Centre(NativeVehicleTrackPoint bogie0,
        NativeVehicleTrackPoint bogie1, float offset0, float offset1, float height)
    {
        var span = NativePortDirection.Difference(bogie0.Coordinates, bogie1.Coordinates);
        float fraction = -offset1 / (offset0 - offset1);
        var p = bogie1.Coordinates.Position;
        p.X += span.X * fraction;
        p.Y += span.Y * fraction;
        p.Z += span.Z * fraction;
        p.Z += height;
        // Original point-add 0x864388 clears +0x10. Keep the rear point's
        // coordinate sector; do not globally normalize the interpolated pose.
        return new(new(bogie1.Coordinates.Sector, p), 0);
    }
}
