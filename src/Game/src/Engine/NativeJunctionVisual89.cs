using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>MOJunction::Render3660dc ground spot, before its1.5 arrow scale.
/// Uses recovered hud_junction_spot, not a generated ring or replacement lever.</summary>
public static class NativeJunctionVisual89
{
    public const float SpotHalfExtent=2f;
    public const float SpotHeight=.5f;
    public const float SpotAlpha=.1f;
    /// <summary>Original363014 selects first/last mode after the same facing
    /// flip already applied by NativeJunctionDisplay.TryCode. No throw tween.</summary>
    public static int MeshMode(int visibleCode,int modes)
    {
        if(modes<2||visibleCode is <0 or >2)throw new ArgumentOutOfRangeException();
        return visibleCode==2?modes-1:visibleCode==0?0:1;
    }
    public static Vector3[] SpotQuad(Vector3 origin,Vector3 transverse) => SpotQuad(origin,transverse,1f);
    public static Vector3[] SpotQuad(Vector3 origin,Vector3 transverse,float helperScale)
    {
        Vector3 x=new(transverse.X,0,transverse.Z);
        if(x.LengthSquared<1e-8f)x=Vector3.UnitX;else x=Vector3.Normalize(x);
        Vector3 z=Vector3.Cross(x,Vector3.UnitY);
        Vector3 c=origin+Vector3.UnitY*(SpotHeight*helperScale);
        x*=SpotHalfExtent*helperScale;z*=SpotHalfExtent*helperScale;
        return [c-x-z,c-x+z,c+x+z,c+x-z];
    }
}
