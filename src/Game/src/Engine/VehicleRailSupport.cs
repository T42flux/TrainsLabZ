using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Vehicle origins represent the wheel tread plane. Spline origins
/// represent the bed, so rendering must include the selected rail mesh's head.
/// The graph/physics coordinates and authored bogie attachment offsets stay intact.</summary>
public sealed partial class VehicleRailSupport
{
    private readonly TrackNetwork _network;
    private readonly float[] _heads;
    private readonly Dictionary<int,(uint Handle,uint Sector)> _chunky = new();
    private readonly Dictionary<int,float> _ballastAboveHead98 = new();
    private readonly NativeSourceProjection? _projection;
    internal VehicleRailSupport(TrackNetwork network,float railHeadM)
    {
        _network=network;_heads=Enumerable.Repeat(railHeadM,network.EdgeCount).ToArray();
    }
    private readonly Lazy<VehicleRailSupport>? _prepared136;
    public VehicleRailSupport(SceneAssets assets, TrackNetwork network)
    {
        _network=network;
        _heads=Array.Empty<float>();
        // Keep the complete immutable source recipe; do no graph/projection work
        // until a real wheel/placement consumer first requests rail support.
        _prepared136=new Lazy<VehicleRailSupport>(()=>new VehicleRailSupport(assets,network,true));
    }
    internal VehicleRailSupport Prepare97f11() => _prepared136?.Value ?? this;

    private VehicleRailSupport(SceneAssets assets, TrackNetwork network, bool prepare136)
    {
        using var timing136=new LoadTiming("vehicle rail support first use");
        _network=network;
        _heads=new float[network.EdgeCount];
        var styles=new SplineStyleRun?[assets.Track.VertexCount];
        foreach(var run in assets.TrackStyles)
            for(int v=run.VertexStart;v<run.VertexStart+run.VertexCount;v++) styles[v]=run;
        // Each edge still uses its selected rail material; one immutable
        // mesh bound suffices for each repeated style in this route.
        var headsByKuid = new Dictionary<string, float>(StringComparer.Ordinal);
        float RailHead(string kuid)
        {
            if (!headsByKuid.TryGetValue(kuid, out float head))
                headsByKuid.Add(kuid, head = Head(assets, kuid));
            return head;
        }
        float connectorHead=0;
        var connectorStyle=assets.TrackStyles.FirstOrDefault(r=>r.Kuid=="9:50003")
            ?? assets.TrackStyles.FirstOrDefault(r=>assets.SplineAssets.TryGetValue(r.Kuid,out var a)&&a.Class=="rail");
        if(connectorStyle is not null) connectorHead=RailHead(connectorStyle.Kuid);
        for(int edge=0;edge<_heads.Length;edge++)
        {
            if(edge<assets.Track.EdgeCount)
            {
                var style=styles[(int)assets.Track.Edges[edge*2]];
                if(style is not null) _heads[edge]=RailHead(style.Kuid);
            }
            else if(network.IsDrivable(edge)) _heads[edge]=connectorHead;
        }
        if(assets.NativeSplineIdentities && assets.AuthoredRoute is {} source &&
            assets.AuthoredTerrain is {} terrain && assets.SourceBridgeSpecifications is {} specs)
        {
            _projection=new(source,terrain,NativeCompletionBindings93.BridgeInputs(assets,specs),terrain.Grids.Keys.ToHashSet());
            var edgeIndex88=new SourceLinkEdgeIndex88(assets);
            foreach(var link in assets.LinkHandles.Where(l=>l.Class=="rail"))
            {
                if(assets.SplineAssets[link.Kuid].ChunkyTrack is not {} profile)continue;
                uint sector=source.Knots[source.Links[link.Handle].Start].Point.Sector;
                foreach(int edge in TrackNetwork.ResolveHandleSourceEdges(assets,link.Handle,out _,edgeIndex88))
                {
                    if(network.Turntables?.IsDeckEdge(edge)==true)continue;
                    // The central ballast row in NativeChunkyTrack is raised
                    // above the shoulder by its authored 0.05 m crown.
                    _chunky.Add(edge,(link.Handle,sector));
                    _heads[edge]=profile.Profile[5];
                    float crest = MathF.Max(profile.Profile[0], profile.Profile[3] + .05f);
                    if (crest > _heads[edge]) _ballastAboveHead98.Add(edge, crest - _heads[edge]);
                }
            }
        }
    }

    private static float Head(SceneAssets assets,string kuid)
    {
        if(!assets.SplineAssets.TryGetValue(kuid,out var asset)||asset.Class!="rail")return 0;
        // Restrict to assets classified as rail surfaces. Bridge supports,
        // overhead decorations and roads cannot become vehicle height inputs.
        return asset.Meshes.Select(m=>assets.Meshes[m.MeshId].AabbMax.Y).DefaultIfEmpty(0).Max();
    }

    public float HeadAt(int edge)=>_prepared136 is {} lazy ? lazy.Value.HeadAt(edge) : edge>=0&&edge<_heads.Length?_heads[edge]:0;
    public bool IsChunkyAt(int edge)=>_prepared136 is {} lazy ? lazy.Value.IsChunkyAt(edge) : _chunky.ContainsKey(edge);
    internal Vector3 ShadowReceiver98(Vector3 graphPosition, TrackPose pose)
    {
        if (_prepared136 is { } lazy) return lazy.Value.ShadowReceiver98(graphPosition, pose);
        var tread = Position(graphPosition, pose);
        if (_ballastAboveHead98.TryGetValue(pose.Edge, out float extra))
            tread.Y += extra;
        return tread;
    }

    public Vector3 Position(Vector3 graphPosition,TrackPose? suppliedPose=null)
    {
        if(_prepared136 is {} lazy)return lazy.Value.Position(graphPosition,suppliedPose);
        var pose=suppliedPose??_network.Project(graphPosition,railOnly:true).Pose;
        float head=HeadAt(pose.Edge);
        if(head<=0)return graphPosition;
        if(_chunky.TryGetValue(pose.Edge,out var source))
        {
            uint sector=source.Sector;
            var local=new Vector3(graphPosition.X-(short)sector*720f,
                -graphPosition.Z-(short)(sector>>16)*720f,graphPosition.Y);
            float height=_projection!.Projection.Project(source.Handle,ref sector,local).Z;
            return new(graphPosition.X,height+head,graphPosition.Z);
        }
        var tangent=_network.DirectionAt(pose);
        var side=Vector3.Cross(Vector3.UnitY,tangent);
        if(side.LengthSquared<1e-10f)return graphPosition;
        side.Normalize();var up=Vector3.Cross(tangent,side).Normalized();
        // Matches BendTrackPiece: TrackLift is global up; mesh Y follows
        // the spline normal. Flanges legitimately extend below this tread plane.
        return graphPosition+Vector3.UnitY*SplineBuilder.TrackLift+up*head;
    }
}
