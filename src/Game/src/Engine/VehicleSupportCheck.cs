using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static class VehicleSupportCheck
{
    public static int Run(string assetsDir,string? map,string output)
    {
        Directory.CreateDirectory(output);
        var assets=AssetLoader.Load(assetsDir,map);
        var network=TrackNetwork.CreateSimNetwork(assets);
        var tables=new TurntableNetwork(TurntableRecord.LoadFromMap(assets));tables.Attach(network);
        var support=new VehicleRailSupport(assets,network);
        var splines=SplineBuilder.Build(assets,new List<SplinePlacement>(),network.Smooth,network:network);
        var railMaterials=assets.SplineAssets.Values.Where(a=>a.ChunkyTrack is not null)
            .Select(a=>a.ChunkyTrack!.RailMaterialId).ToHashSet();
        var surfaces=new RailTriangles(splines.BentMeshes.Where(m=>railMaterials.Contains(m.MaterialId)));
        var expectedSurfaces=SourceTreads(assets,network);
        var sim=TrainSim.Build(network,ConsistLayout.Resolve(assets.Consists,assets.Meshes));
        var rows=new List<object>();int fail=0,unsupported=0;
        foreach(var train in sim.Trains)
            foreach(var vehicle in train.Vehicles)
            {
                var graph=network.PositionAt(vehicle.Pose);
                var render=support.Position(graph,vehicle.Pose);
                float head=support.HeadAt(vehicle.Pose.Edge);
                var beforePose=vehicle.Pose;
                bool graphUnchanged=network.PositionAt(vehicle.Pose)==graph&&vehicle.Pose.Equals(beforePose);
                var tangent=network.DirectionAt(vehicle.Pose);
                var up=Vector3.Cross(tangent,Vector3.Cross(Vector3.UnitY,tangent).Normalized()).Normalized();
                bool chunky=support.IsChunkyAt(vehicle.Pose.Edge);
                float lateralError=chunky?new Vector2(render.X-graph.X,render.Z-graph.Z).Length:0;
                float error=!chunky&&head>0?MathF.Abs(Vector3.Dot(render-graph-Vector3.UnitY*SplineBuilder.TrackLift,up)-head):0;
                bool trianglesFound=true;float? triangleError=null,expectedTreadY=null,sourceError=null;uint? sourceHandle=null;
                if(chunky)
                {
                    int vertex=(int)assets.Track.Edges[vehicle.Pose.Edge*2];
                    var style=assets.TrackStyles.Single(r=>vertex>=r.VertexStart&&vertex<r.VertexStart+r.VertexCount);
                    var profile=assets.SplineAssets[style.Kuid].ChunkyTrack!;
                    float gauge=(profile.Profile[4]+profile.Profile[6])*.5f;
                    var side=Vector3.Cross(Vector3.UnitY,tangent);side.Y=0;side.Normalize();
                    var left=render+side*gauge;var right=render-side*gauge;
                    trianglesFound=surfaces.Height(left,out float leftY)&surfaces.Height(right,out float rightY);
                    if(trianglesFound)triangleError=MathF.Max(MathF.Abs(leftY-render.Y),MathF.Abs(rightY-render.Y));
                    if(expectedSurfaces.TryGetValue(vehicle.Pose.Edge,out var expected))
                    {
                        sourceHandle=expected.Handle;
                        expectedTreadY=expected.Height(graph,assets.AuthoredTerrain!);
                        sourceError=MathF.Abs(render.Y-expectedTreadY.Value);
                    }
                }
                var source=assets.Consists[vehicle.SourceConsistIndex].Vehicles[vehicle.SourceVehicleIndex];
                var bogies=source.Parts.Where(p=>p.IsBogey).ToArray();
                float? flange=bogies.Length>0?bogies.Min(p=>p.Offset.Y+assets.Meshes[p.MeshId].AabbMin.Y):null;
                bool ok=graphUnchanged&&float.IsFinite(render.Y)&&error<.001f&&
                    (!chunky||(lateralError<.000001f&&trianglesFound&&sourceError<=.00001f));
                if(!ok)fail++;
                if(head==0)unsupported++;
                rows.Add(new{train=train.Name,vehicle=vehicle.Name,edge=vehicle.Pose.Edge,headM=head,
                    renderLiftM=render.Y-graph.Y,flangeBelowTreadM=flange,normalErrorM=error,
                    chunkySource=chunky,sourceHandle,expectedSourceTreadY=expectedTreadY,sourceTreadErrorM=sourceError,
                    lateralErrorM=lateralError,railTrianglesFound=trianglesFound,railTriangleErrorM=triangleError,graphUnchanged,ok});
            }
        string file=Path.Combine(output,"vehicle-support.json");
        File.WriteAllText(file,JsonSerializer.Serialize(new{map=assets.MapId,passed=rows.Count-fail,failed=fail,unsupported,rows},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"vehicle-support: {rows.Count-fail} passed, {fail} failed, {unsupported} unsupported surfaces; {file}");
        return fail==0?0:1;
    }

    // The expected point is sampled directly from the source height records,
    // independently of VehicleRailSupport and NativeTerrainBoard. Binary64
    // bilinear weights provide a separate arithmetic check of the ARM-ordered
    // binary32 sampler; the 10 micrometre tolerance covers its rounding.
    // Rendered triangles approximate this continuous surface. Native h474
    // execution reproduces a 10.194778 mm chord deviation, so that distance is
    // reported above rather than treated as a body-placement error.
    private readonly record struct SourceTread(uint Handle,uint Sector,bool Preserve,float Head)
    {
        public float Height(Vector3 graph,AuthoredTerrainData terrain)
        {
            if(Preserve)return graph.Y+Head;
            float x=graph.X-(short)Sector*720f,y=-graph.Z-(short)(Sector>>16)*720f;
            int dx=(int)Math.Floor(x/720d),dy=(int)Math.Floor(y/720d);
            uint sector=(uint)(ushort)((ushort)Sector+dx)|(uint)(ushort)((ushort)(Sector>>16)+dy)<<16;
            x-=dx*720f;y-=dy*720f;
            if(!terrain.Grids.TryGetValue(sector,out var grid))return graph.Y+Head;
            double u=x/10d,v=y/10d;int ix=(int)u,iy=(int)v;
            int column=ix+2,row=iy+2;
            if((uint)column>74||row<0||row>74)return Head;
            double a=u-ix,b=v-iy;int i=row*76+column;var h=grid.Heights;
            double height=(1-b)*((1-a)*h[i]+a*h[i+1])+b*((1-a)*h[i+76]+a*h[i+77]);
            return (float)height+Head;
        }
    }
    private static Dictionary<int,SourceTread> SourceTreads(SceneAssets assets,TrackNetwork network)
    {
        var result=new Dictionary<int,SourceTread>();
        if(!assets.NativeSplineIdentities||assets.AuthoredRoute is not {} source||
            assets.AuthoredTerrain is not {} terrain||assets.SourceBridgeSpecifications is not {} specs)return result;
        // Projection ownership is source metadata. This check does not call the
        // production projection or support-height implementations.
        var owners=new NativeSourceProjection(source,terrain,specs.Bind(assets.MapId,source),terrain.Grids.Keys.ToHashSet()).Owners;
        foreach(var link in assets.LinkHandles.Where(l=>l.Class=="rail"))
        {
            if(assets.SplineAssets[link.Kuid].ChunkyTrack is not {} profile)continue;
            var expected=new SourceTread(link.Handle,source.Knots[source.Links[link.Handle].Start].Point.Sector,
                owners[link.Handle].PreservesCurve,profile.Profile[5]);
            foreach(int edge in TrackNetwork.ResolveHandleSourceEdges(assets,link.Handle,out _))
                if(network.Turntables?.IsDeckEdge(edge)!=true)result.Add(edge,expected);
        }
        return result;
    }

    /// <summary>Height comes from the actual rendered rail triangles. Vertical
    /// rail sides are excluded. Nearest height selects the same level where
    /// independent tracks cross above each other.</summary>
    private sealed class RailTriangles
    {
        private readonly record struct Triangle(Vector3 A,Vector3 B,Vector3 C);
        private readonly Dictionary<(int,int),List<Triangle>> _cells=new();
        public RailTriangles(IEnumerable<BentSplineMesh> meshes)
        {
            foreach(var mesh in meshes)
            {
                Vector3 Vertex(uint i)=>new(mesh.Vertices[i*8],mesh.Vertices[i*8+1],mesh.Vertices[i*8+2]);
                for(int i=0;i<mesh.Indices.Length;i+=3)
                {
                    var a=Vertex(mesh.Indices[i]);var b=Vertex(mesh.Indices[i+1]);var c=Vertex(mesh.Indices[i+2]);
                    var normal=Vector3.Cross(b-a,c-a);
                    if(normal.Y<=1e-6f)continue;
                    int x0=(int)MathF.Floor(MathF.Min(a.X,MathF.Min(b.X,c.X))/10f),x1=(int)MathF.Floor(MathF.Max(a.X,MathF.Max(b.X,c.X))/10f);
                    int z0=(int)MathF.Floor(MathF.Min(a.Z,MathF.Min(b.Z,c.Z))/10f),z1=(int)MathF.Floor(MathF.Max(a.Z,MathF.Max(b.Z,c.Z))/10f);
                    for(int x=x0;x<=x1;x++)for(int z=z0;z<=z1;z++)
                    {
                        if(!_cells.TryGetValue((x,z),out var rows))_cells[(x,z)]=rows=new();
                        rows.Add(new(a,b,c));
                    }
                }
            }
        }
        public bool Height(Vector3 point,out float height)
        {
            height=0;float best=float.PositiveInfinity;
            if(!_cells.TryGetValue(((int)MathF.Floor(point.X/10f),(int)MathF.Floor(point.Z/10f)),out var rows))return false;
            foreach(var row in rows)
            {
                var ab=row.B-row.A;var ac=row.C-row.A;var ap=point-row.A;
                float den=ab.X*ac.Z-ab.Z*ac.X;if(MathF.Abs(den)<1e-8f)continue;
                float u=(ap.X*ac.Z-ap.Z*ac.X)/den,v=(ab.X*ap.Z-ab.Z*ap.X)/den;
                if(u<-.0001f||v<-.0001f||u+v>1.0001f)continue;
                float y=row.A.Y+u*ab.Y+v*ac.Y;float distance=MathF.Abs(y-point.Y);
                if(distance<best){best=distance;height=y;}
            }
            return float.IsFinite(best);
        }
    }
}
