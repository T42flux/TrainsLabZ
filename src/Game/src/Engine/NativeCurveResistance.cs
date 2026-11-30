using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>0x542ee8 supplies curve degrees, not brake pressure. The native
/// code intersects normals at graph offsets -5/+5 m, averages the two radii,
/// then measures a 30.5 m chord. Float geometry and the native pi are retained.</summary>
internal static class NativeCurveResistance
{
    internal static double Degrees(Vector3 p, Vector3 tangentP, Vector3 q, Vector3 tangentQ)
    {
        // Native horizontal axes are X/Y; renderer axes are X/-Z, with Y up.
        Vector3 a = new(p.X, -p.Z, p.Y), b = new(q.X, -q.Z, q.Y);
        Vector3 da = new(tangentP.X, -tangentP.Z, tangentP.Y);
        Vector3 db = new(tangentQ.X, -tangentQ.Z, tangentQ.Y);
        return DegreesNative(a,da,b,db);
    }

    internal static double DegreesNative(Vector3 a,Vector3 da,Vector3 b,Vector3 db)
    {
        Vector3 la = Line(a, da), lb = Line(b, db);
        float x, y;
        if (la.X == 0)
        {
            if (lb.X == 0) return 0;
            y = la.Z / la.Y;
            x = (lb.Z - y * lb.Y) / lb.X;
        }
        else
        {
            float denominator = la.X * lb.Y - lb.X * la.Y;
            if (denominator == 0) return 0;
            y = (la.X * lb.Z - lb.X * la.Z) / denominator;
            x = (la.Z - y * la.Y) / la.X;
        }
        float r0 = Radius(a, x, y), r1 = Radius(b, x, y);
        float radius = (r0 + r1) * .5f;
        if (!(radius > 15.25)) return 180;
        return 2 * Math.Asin(15.25 / radius) * 180 / (double)3.1415927410125732f;
    }

    /// <summary>0x542ee8's source-domain samples, expressed in the owning
    /// World owner's coordinate sector (4feab0 returns that World). The sector
    /// is an incoming owner, not inferred from an actor or a tile floor.</summary>
    internal static double SampleSource(NativeAuthoredTrackRoute route,NativeTrackCoordinate coordinate,uint ownerSector)
    {
        var a=NativeTrackTraversal.Advance(route,coordinate,-5).Coordinate;
        var b=NativeTrackTraversal.Advance(route,a,10).Coordinate;
        Vector3 Local(NativeSectorPoint point)=>new(point.Position.X+((short)point.Sector-(short)ownerSector)*720f,point.Position.Y+((short)(point.Sector>>16)-(short)(ownerSector>>16))*720f,point.Position.Z+0f);
        return DegreesNative(Local(route.Sample(a)),route.Tangent(a),Local(route.Sample(b)),route.Tangent(b));
    }

    private static Vector3 Line(Vector3 p, Vector3 t)
    {
        float nx = p.X + t.Y, ny = p.Y - t.X;
        float delta = p.X - nx;
        if (delta == 0) return new(1, 0, p.X);
        float m = (ny - p.Y) / delta;
        // 542ee8 forms the constant from the unshifted point. Replacing it
        // with the algebraically equivalent shifted point changes binary32
        // rounding when the World coordinate sector is nonzero.
        return new(m, 1, p.Y * 1f + p.X * m);
    }

    private static float Radius(Vector3 p, float x, float y)
    {
        float dx = x-p.X, dy = y-p.Y, dz = -p.Z;
        float square = dy * dy;
        square += dx * dx;
        square += dz * dz;
        return square == 0 ? 0 : square * (1f / MathF.Sqrt(square));
    }

    internal static double Sample(TrackNetwork network, TrackPose pose)
    {
        TrackPose a = network.Advance(pose, -5), b = network.Advance(pose, 5);
        Vector3 p = network.PositionAt(a), q = network.PositionAt(b);
        // Match the native owner tile frame instead of large world coordinates.
        Vector3 owner = network.PositionAt(pose);
        Vector3 tile = new(MathF.Floor(owner.X / 720) * 720, 0, MathF.Floor(owner.Z / 720) * 720);
        return Degrees(p-tile,network.DirectionAt(a),q-tile,network.DirectionAt(b));
    }
}
