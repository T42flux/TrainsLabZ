using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original256ff4 descriptor and unchanged287078 mode32 quad.
/// The streak follows motion; this is neither a smoke billboard nor the
/// neighboring FXSparksEmitter class. Source284710 supplies UV00,10,11,01.</summary>
public static class NativeSparkGeometry
{
    public static Vector3[] Quad(Vector3 point,Vector3 direction)
    {
        float square=direction.Y*direction.Y;square+=direction.X*direction.X;square+=direction.Z*direction.Z;
        float length=square==0?0:square*(1f/MathF.Sqrt(square));
        float height=.3f+length/100f;
        var origin=point-direction*.015f;
        var along=new Vector3((-direction.X/30f)*.3f,(-direction.Y/30f)*.3f,(-direction.Z/30f)*.3f);
        var up=new Vector3(0,0,.5f*height);
        return [origin+along+up,origin-along+up,origin-along-up,origin+along-up];
    }
    public static byte AlphaByte(float alpha)=>(byte)Math.Clamp((int)(alpha*255f),0,255);
}
