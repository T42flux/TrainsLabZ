using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original0x1d4d24 terrain normal-byte producer, sourced from the
/// same fingerprinted padded heights as0x1c7344. Each vertex sums four
/// separately normalized triangle faces; unsigned conversion clips negative
/// components. A height-gradient normal is a different native result.</summary>
public sealed class NativeOffTrackTerrain
{
    private readonly IReadOnlyDictionary<uint,AuthoredTerrainGrid> _grids;
    private readonly Dictionary<uint,byte[]> _normals=[];
    public NativeOffTrackTerrain(AuthoredTerrainData terrain)
    {
        ArgumentNullException.ThrowIfNull(terrain);_grids=terrain.Grids;
        foreach(var pair in _grids)_normals.Add(pair.Key,BuildNormalBytes(pair.Value.Heights));
    }
    public float Height(uint sector,Vector3 local)
    {
        var p=NativeTerrainProjection.Normalize(sector,local);
        return _grids.TryGetValue(p.Sector,out var grid)?grid.Board.Height(p.Local.X,p.Local.Y):local.Z;
    }
    public Vector3 Normal(uint sector,Vector3 local)
    {
        var p=NativeTerrainProjection.Normalize(sector,local);
        if(!_normals.TryGetValue(p.Sector,out var bytes))return new(0,0,1);
        int x=(int)(p.Local.X/10f)+2,y=(int)(p.Local.Y/10f)+2;
        if((uint)x>75||(uint)y>75)return new(0,0,1);
        int offset=(y*76+x)*3;float scale=BitConverter.UInt32BitsToSingle(0x3c010204);
        return new(bytes[offset]*scale,bytes[offset+1]*scale,bytes[offset+2]*scale);
    }
    public static byte[] BuildNormalBytes(IReadOnlyList<float> heights)
    {
        if(heights.Count!=5776||heights.Any(h=>!float.IsFinite(h)))
            throw new InvalidDataException("Off-track terrain requires76x76 finite source heights.");
        var faces=new Vector3[5776];var result=new byte[5776*3];
        for(int i=0;i<5776;i++)result[i*3+2]=127; // original point constructor
        for(int y=1;y<=74;y++)for(int x=1;x<=74;x++)
        {
            int i=y*76+x;
            // Original face uses TL/TR/BL. Coordinates are the source 10m
            // local grid, whose integer positions are exactly representable.
            float dx=-10,dy=10,heightTop=heights[i]-heights[i+1],heightBottom=heights[i+76]-heights[i+1];
            float ny=heightBottom*dx-dx*heightTop;
            float nx=dy*heightTop-heightBottom*0;
            float nz=dx*0-dy*dx;
            float square=ny*ny;square+=nx*nx;square+=nz*nz;
            float reciprocal=square==0?0:1f/MathF.Sqrt(square);
            faces[i]=new(reciprocal*nx,ny*reciprocal,nz*reciprocal);
        }
        for(int y=2;y<=74;y++)for(int x=2;x<=74;x++)
        {
            int i=y*76+x;Vector3 a=faces[i],b=faces[i-1],c=faces[i-76],d=faces[i-77];
            float nx=a.X+b.X;nx+=c.X;nx+=d.X;
            float ny=a.Y+b.Y;ny+=c.Y;ny+=d.Y;
            float nz=a.Z+b.Z;nz+=c.Z;nz+=d.Z;
            float square=ny*ny;square+=nx*nx;square+=nz*nz;
            float reciprocal=square==0?0:1f/MathF.Sqrt(square);
            // ARM vcvt.u32.f32 truncates and saturates negative values to0.
            static byte Quantize(float value)=>value<=0? (byte)0:unchecked((byte)(uint)value);
            result[i*3]=Quantize(nx*reciprocal*127f);
            result[i*3+1]=Quantize(ny*reciprocal*127f);
            result[i*3+2]=Quantize(nz*reciprocal*127f);
        }
        return result;
    }
}

/// <summary>Loaded normal-session services for the recovered rigid solver.
/// RandomRange must be the session's single original RNG owner.</summary>
public sealed class NativeOffTrackServices(NativeOffTrackTerrain terrain,
    Func<float,float,float> randomRange):NativeOffTrackSolver.IServices
{
    public float Height(uint sector,Vector3 local)=>terrain.Height(sector,local);
    public Vector3 Normal(uint sector,Vector3 local)=>terrain.Normal(sector,local);
    public float RandomRange(float minimum,float maximum)=>randomRange(minimum,maximum);
    public float Asin(float value)=>NativeOffTrackMath.Asin(value);
    public Quaternion AxisAngle(Vector3 axis,float value)=>NativeOffTrackMath.AxisAngle(axis,value);
    public Quaternion Slerp(Quaternion previous,Quaternion current,float amount)=>NativeOffTrackMath.Slerp(previous,current,amount);
}
