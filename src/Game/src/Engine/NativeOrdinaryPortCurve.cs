namespace TrainzLab.Engine;

/// <summary>Compose initialized port selection, direction and the ordinary
/// coefficient branch. The caller owns the curve sector and special adjustment
/// decisions. Straight-port overrides, dirty registry repairs, terrain and
/// application-domain routing are not supplied by this builder.</summary>
public static class NativeOrdinaryPortCurve
{
    public static NativeRailCurve Create(NativePortLink link,
        IReadOnlyDictionary<uint, NativePortLink> links,
        IReadOnlyDictionary<uint, NativePortKnot> knots, uint curveSector,
        bool adjustStart = false, bool adjustEnd = false)
    {
        var start = knots[link.Start];
        var end = knots[link.End];
        var a = NativePortSelector.Select(start, link.Id, link.Owner, links, knots);
        var b = NativePortSelector.Select(end, link.Id, link.Owner, links, knots);
        var m = NativePortDirection.FromPoints(a.Point, start.Point, end.Point);
        var n = NativePortDirection.FromPoints(b.Point, end.Point, start.Point);
        if (adjustStart) m = NativePortAdjustment.Snap(m);
        if (adjustEnd) n = NativePortAdjustment.Snap(n);
        OpenTK.Mathematics.Vector3 InSector(NativeSectorPoint point) => new(
            point.Position.X + ((short)point.Sector - (short)curveSector) * 720f,
            point.Position.Y + ((short)(point.Sector >> 16) - (short)(curveSector >> 16)) * 720f,
            point.Position.Z + 0f);
        var startLocal = InSector(start.Point);
        var endLocal = InSector(end.Point);
        return NativeRailCurve.FromPortDirections(startLocal, m, endLocal, -n);
    }
}
