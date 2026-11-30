using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Fit shallow terrain intersections to the authored rail bed.
/// Never alter rail heights, physical decks, tunnels or distant terrain.</summary>
public static partial class RailGroundFit
{
    public sealed record ClearanceAudit(bool Enabled,int Samples,int Missing,float MinimumM);
    /// <summary>Headless check of the actual fitted triangles for any route.
    /// This must follow the rendering policy rather than the original grid.</summary>
    public static ClearanceAudit Audit(SceneAssets assets)
    {
        string path=Path.Combine(assets.AssetsDir,"maps",assets.MapId,"curve_geometry.json");
        if(!File.Exists(path))return new(false,0,0,float.PositiveInfinity);
        using var doc=JsonDocument.Parse(File.ReadAllText(path));var root=doc.RootElement;
        if(!root.TryGetProperty("terrainFit",out var policy)||policy.GetString()!="shallow-rail-bed/1")
            return new(false,0,0,float.PositiveInfinity);
        var mesh=Fit(assets,assets.Terrain.Vertices,assets.Terrain.Indices,TerrainData.VertexStrideFloats);
        const int stride=TerrainData.VertexStrideFloats;
        Vector3 P(uint index){int k=(int)index*stride;return new(mesh.Vertices[k],mesh.Vertices[k+1],mesh.Vertices[k+2]);}
        var grid=new Dictionary<(int,int),List<int>>();
        for(int i=0;i<mesh.Indices.Length;i+=3)
        {
            var a=P(mesh.Indices[i]);var b=P(mesh.Indices[i+1]);var c=P(mesh.Indices[i+2]);
            for(int x=(int)MathF.Floor(MathF.Min(a.X,MathF.Min(b.X,c.X))/5);x<=(int)MathF.Floor(MathF.Max(a.X,MathF.Max(b.X,c.X))/5);x++)
                for(int z=(int)MathF.Floor(MathF.Min(a.Z,MathF.Min(b.Z,c.Z))/5);z<=(int)MathF.Floor(MathF.Max(a.Z,MathF.Max(b.Z,c.Z))/5);z++)
                {if(!grid.TryGetValue((x,z),out var list))grid[(x,z)]=list=new();list.Add(i);}
        }
        float? Height(Vector3 p)
        {
            if(!grid.TryGetValue(((int)MathF.Floor(p.X/5),(int)MathF.Floor(p.Z/5)),out var list))return null;
            foreach(int i in list)
            {
                var v=P(mesh.Indices[i]);var b=P(mesh.Indices[i+1])-v;var c=P(mesh.Indices[i+2])-v;var d=p-v;
                float den=b.X*c.Z-b.Z*c.X;if(MathF.Abs(den)<1e-8f)continue;
                float wb=(d.X*c.Z-d.Z*c.X)/den,wc=(b.X*d.Z-b.Z*d.X)/den;
                if(wb>=-1e-5f&&wc>=-1e-5f&&wb+wc<=1.00001f)return v.Y+b.Y*wb+c.Y*wc;
            }return null;
        }
        var network=TrackNetwork.CreateSimNetwork(assets);int samples=0,missing=0;float min=float.PositiveInfinity;
        uint worstHandle=0;int worstEdge=0;float worstT=0,worstTerrain=0;Vector3 worstP=default;
        foreach(var row in root.GetProperty("groundAdjustments").EnumerateArray())
            foreach(int edge in TrackNetwork.ResolveHandleSourceEdges(assets,row.GetProperty("handle").GetUInt32(),out _))
                for(int k=0;k<=4;k++)
                {
                    var p=network.PositionAt(edge,network.Edge(edge).Length*k/4);
                    if(Height(p) is float y){
                        samples++;
                        if(p.Y-y<min){min=p.Y-y;worstHandle=row.GetProperty("handle").GetUInt32();worstEdge=edge;worstT=k/4f;worstP=p;worstTerrain=y;}
                    }else missing++;
                }
        Console.WriteLine($"clearance worst: handle {worstHandle} edge {worstEdge} t {worstT:F2} world ({worstP.X:F2},{worstP.Y:F3},{worstP.Z:F2}) terrain {worstTerrain:F3}");
        return new(true,samples,missing,min);
    }
    private const float Cell=10f, Inner=1.6f, Outer=3.6f;
    public static (float[] Vertices,uint[] Indices) Fit(SceneAssets assets,float[] vertices,uint[] indices,int stride)
    {
        string path=Path.Combine(assets.AssetsDir,"maps",assets.MapId,"curve_geometry.json");
        if(!File.Exists(path)) return (vertices,indices);
        using var doc=JsonDocument.Parse(File.ReadAllText(path)); var root=doc.RootElement;
        if(!root.TryGetProperty("terrainFit",out var policy)||policy.GetString()!="shallow-rail-bed/1") return (vertices,indices);
        var segments=new List<(Vector3 A,Vector3 B)>();
        foreach(var adjustment in root.GetProperty("groundAdjustments").EnumerateArray())
        {
            string id=adjustment.GetProperty("handle").GetUInt32().ToString();
            int[] ids=root.GetProperty("paths").GetProperty(id).EnumerateArray().Select(x=>x.GetInt32()).ToArray();
            for(int i=1;i<ids.Length;i++)segments.Add((assets.Track.Vertex(ids[i-1]),assets.Track.Vertex(ids[i])));
        }
        return FitSegments21(segments,vertices,indices,stride);
    }
}
