using OpenTK.Mathematics;
namespace TrainzLab.Engine;

/// <summary>ANG1 0x5b6648's two-material ChunkyTrack geometry. Inputs are
/// native east/north/height coordinates; output stays local to the first
/// curve sample. Source topology and physical car placement are separate.</summary>
public static class NativeChunkyTrack
{
    public sealed record Surface(float[] Vertices, uint[] Indices)
    {
        internal float[]? NativeTangents98 { get; init; }

        internal float[]? WorldTangents98()
        {
            if (NativeTangents98 is not { } source) return null;
            var tangents = (float[])source.Clone();
            for (int i = 0; i < tangents.Length; i += 3)
                (tangents[i + 1], tangents[i + 2]) = (tangents[i + 2], -tangents[i + 1]);
            return tangents;
        }
    }
    public sealed record Geometry(Vector3 Origin, float[] Parameters, float[] Distances,
        Surface Ballast, Surface Rails);

    public static Geometry Generate(NativeRailCurve curve, float length, float period,
        IReadOnlyList<float> profile, Func<Vector3,float>? terrain = null)
        => Generate(curve, length, period, profile, terrain, bumpBallast: false);

    internal static Geometry Generate(NativeRailCurve curve, float length, float period,
        IReadOnlyList<float> profile, Func<Vector3,float>? terrain, bool bumpBallast)
    {
        if (profile.Count != 7 || profile.Any(x=>!float.IsFinite(x)) ||
            !(length>0) || !float.IsFinite(length) || !(period>0) || !float.IsFinite(period))
            throw new InvalidDataException("Invalid original ChunkyTrack inputs.");
        Vector3 Point(float t)
        {
            var p=curve.Evaluate(t);
            if(terrain is not null)p.Z=terrain(p);
            return p;
        }
        static float Square(Vector3 p) { float s=p.Y*p.Y;s+=p.X*p.X;s+=p.Z*p.Z;return s; }
        static Vector3 Divide(Vector3 p,float v)=>new(p.X/v,p.Y/v,p.Z/v);
        var origin=curve.Evaluate(0);var first=Point(0);var anchor=origin;
        float step=1f/(length/1.5f),t=step*.1f,total=0;
        var ahead=Point(t);var initial=ahead-first;float initialSquare=Square(initial);
        var direction=initialSquare==0?Vector3.Zero:initial*(1f/MathF.Sqrt(initialSquare));
        var parameters=new List<float>{0};var distances=new List<float>{0};
        do
        {
            var p=Point(t);t+=step*.02f;var next=Point(t);var d=next-p;
            float sq=Square(d),magnitude=sq==0?0:sq*(1f/MathF.Sqrt(sq));
            if(!(magnitude>0))break;
            d=Divide(d,magnitude);var delta=p-anchor;float distanceSquare=Square(delta);
            float dot=direction.Y*d.Y;dot+=direction.X*d.X;dot+=direction.Z*d.Z;
            if((dot<.99995f || distanceSquare>400f) && distanceSquare>1f)
            {
                total+=MathF.Sqrt(distanceSquare);parameters.Add(t);distances.Add(total);
                direction=d;anchor=p;
            }
            t+=step;
        }while(parameters.Count<0xffe && t<1f);
        parameters.Add(1);distances.Add(length);
        float repeats=Math.Max(1,(int)(length/period))/length;
        var c=curve.Coefficients;
        Vector3 Planar(float u)
        {
            float twice=u+u,three=u*u*3f;
            float D(int o){float v=twice*c[o+1];v+=three*c[o];return v+c[o+2];}
            var d=new Vector3(D(0),D(4),0);float sq=Square(d);
            if(sq!=0){float magnitude=sq*(1f/MathF.Sqrt(sq));if(magnitude>0)d=Divide(d,magnitude);}
            return d;
        }
        static Vector2 Unit(float x,float y)
        {
            if(x==0&&y==0)return new(x,y);
            float inv=1f/MathF.Sqrt(x*x+y*y);return new(x*inv,y*inv);
        }
        var outer=Unit(profile[3]-profile[0],profile[1]-profile[2]);
        float centerHeight=profile[3]+.05f;
        var inner=Unit(centerHeight-profile[3],profile[2]);
        var middle=Unit(outer.X+inner.X,outer.Y+inner.Y);
        float[] ballastX={profile[1],profile[2],0,-profile[2],-profile[1]};
        float[] ballastZ={profile[0],profile[3],centerHeight,profile[3],profile[0]};
        Vector2[] ballastN={outer,middle,new(0,1),new(-middle.X,middle.Y),new(-outer.X,outer.Y)};
        float[] ballastU={.01f,(profile[2]/(profile[1]+profile[1]))*.75f,.35f,(profile[2]/(profile[1]+profile[1]))*-.75f+.75f,.74f};
        float[] railX={profile[4],profile[4],profile[6],profile[6],-profile[6],-profile[6],-profile[4],-profile[4]};
        float[] railZ={profile[3],profile[5],profile[5],profile[3],profile[3],profile[5],profile[5],profile[3]};
        Vector2[] railN={new(1,0),new(.44721362f,.89442724f),new(-.44721362f,.89442724f),new(-1,0),new(1,0),new(.44721362f,.89442724f),new(-.44721362f,.89442724f),new(-1,0)};
        float[] railU={.751f,.83f,.91f,.99f,.751f,.83f,.91f,.99f};
        Surface Make(float[] lateral,float[] height,Vector2[] normals,float[] uv,int[] strips, bool bump = false)
        {
            int width=lateral.Length;var vertices=new float[parameters.Count*width*8];
            float[]? tangents = bump ? new float[parameters.Count * width * 3] : null;
            for(int row=0;row<parameters.Count;row++)
            {
                var p=Point(parameters[row])-origin;var d=Planar(parameters[row]);
                float minusY=-d.Y,minusX=-d.X,v=distances[row]*repeats;
                for(int j=0;j<width;j++)
                {
                    int i=(row*width+j)*8;
                    vertices[i]=p.X-minusY*lateral[j];vertices[i+1]=p.Y-d.X*lateral[j];vertices[i+2]=p.Z+height[j];
                    vertices[i+3]=d.Y*normals[j].X;vertices[i+4]=minusX*normals[j].X;vertices[i+5]=normals[j].Y;
                    vertices[i+6]=uv[j];vertices[i+7]=v;
                    if (tangents is not null)
                    {
                        // ANG1 0x5b6648 samples the horizontal derivative at 0x34964c,
                        // then writes normal cross derivative to ballast attribute 0x1b.
                        int tangent = (row * width + j) * 3;
                        tangents[tangent] = vertices[i + 4] * d.Z - vertices[i + 5] * d.Y;
                        tangents[tangent + 1] = vertices[i + 5] * d.X - vertices[i + 3] * d.Z;
                        tangents[tangent + 2] = vertices[i + 3] * d.Y - vertices[i + 4] * d.X;
                    }
                }
            }
            var indices=new List<uint>((parameters.Count-1)*strips.Length*6);
            for(int row=0;row+1<parameters.Count;row++)foreach(int strip in strips)
            {
                uint a=(uint)(row*width+strip),b=a+1,c1=a+(uint)width,d1=c1+1;
                indices.Add(b);indices.Add(a);indices.Add(d1);indices.Add(d1);indices.Add(a);indices.Add(c1);
            }
            return new(vertices,indices.ToArray()) { NativeTangents98 = tangents };
        }
        return new(origin,parameters.ToArray(),distances.ToArray(),
            Make(ballastX,ballastZ,ballastN,ballastU,new[]{0,1,2,3}, bumpBallast),
            Make(railX,railZ,railN,railU,new[]{0,1,2,4,5,6}));
    }
}
