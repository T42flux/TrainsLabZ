using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original53bc88. Sector-local point conversion precedes the3D
/// norm; original binary32 sqrt reciprocal/product and the strict1m tests
/// are retained. No speed/derail-realism setting belongs to this predicate.</summary>
public static class NativeBogieSpanFailure
{
    private static Vector3 Local(NativeSectorPoint p,uint sector)
    {
        int east=(short)p.Sector-(short)sector,north=(short)(p.Sector>>16)-(short)(sector>>16);
        return new(p.Position.X+east*720f,p.Position.Y+north*720f,p.Position.Z+0f);
    }
    private static float Distance(Vector3 centre,Vector3 bogie)
    {
        var v=centre-bogie;float square=v.Y*v.Y;square+=v.X*v.X;square+=v.Z*v.Z;
        float reciprocal=square==0?0f:1f/MathF.Sqrt(square);
        return square*reciprocal;
    }
    public static bool Evaluate(NativeSectorPoint centre,NativeSectorPoint bogie0,NativeSectorPoint bogie1,
        float offset0,float offset1,uint ownerSector)
    {
        Vector3 c=Local(centre,ownerSector),a=Local(bogie0,ownerSector),b=Local(bogie1,ownerSector);
        float d0=Distance(c,a),d1=Distance(c,b);
        return MathF.Abs(offset1+d1)>1f||MathF.Abs(d0-offset0)>1f;
    }
}
