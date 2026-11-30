using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Retained handle/path correspondence between authored and drawn rails.
/// Nearest-body projection is not a coordinate conversion: its longitudinal drift
/// changes with curvature and can choose a parallel track. Map current arc progress
/// through the same authored link's ordered drawn segments instead.</summary>
public sealed class NativeRailPoseMap
{
    private sealed record Path((int Edge,bool Forward,float Length)[] Segments,float Length,bool Reverse);
    private readonly Dictionary<int,Path> _paths=[];
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets,System.Runtime.CompilerServices.ConditionalWeakTable<TrackNetwork,SourceRefIndex>> SourceIndexes925=new();
    private readonly SceneAssets _assets;
    private readonly TrackNetwork _network;
    private readonly INativeTrackRoute _route;

    internal bool IsFor97f11(SceneAssets assets, TrackNetwork network, NativeAuthoredTrackRoute route)
        => ReferenceEquals(_assets, assets) && ReferenceEquals(_network, network) && ReferenceEquals(_route, route);

    internal static bool ReuseStartup97f11 => Environment.GetEnvironmentVariable("TRAINZLAB_REUSE_STARTUP_RAIL_POSES97F11") != "0";
    internal static bool PrepareReferences97f11(SceneAssets assets, TrackNetwork network)
    {
        if (!PreparedGeometry97f11.IsImmutableDriver(assets) ||
            Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_RAIL_REFERENCES97F11") == "0") return false;
        using var timing = new LoadTiming("prepared rail source references");
        _ = SourceIndexes925.GetValue(assets, static _ => new())
            .GetValue(network, n => new SourceRefIndex(assets, n, railOnly922: true));
        return true;
    }

    public NativeRailPoseMap(SceneAssets assets,TrackNetwork network,NativeAuthoredTrackRoute route)
    {
        using var timing = new LoadTiming("rail pose map");
        _assets=assets;_network=network;_route=route;
        // Reuse only the immutable source/topology index. Every caller still
        // resolves and validates its own live native route length/orientation.
#if TRAINZLAB_SURVEYOR_90S1
        var refs = !PreparedGeometry97f11.IsImmutableDriver(assets) ? new SourceRefIndex(assets, network, railOnly922:true) :
#else
        var refs =
#endif
            SourceIndexes925.GetValue(assets,static _=>new()).GetValue(network,n=>new SourceRefIndex(assets,n,railOnly922:true));
        foreach(var pair in assets.SourceLinkPaths)
        {
            var segments=new List<(int Edge,bool Forward,float Length)>();
            for(int i=0;i<pair.Value.Length-1;i++)
            {
                if(pair.Value[i]==pair.Value[i+1])continue;
                if(!refs.TrySourceSegment(pair.Key,i,out int mappedEdge,out bool pathForward))
                { segments.Clear();break; }
                var edge=network.Edge(mappedEdge);
                if(!network.IsDrivable(mappedEdge)){segments.Clear();break;}
                segments.Add((mappedEdge,pathForward,edge.Length));
            }
            if(segments.Count==0 || !route.TryLength((int)pair.Key,out float length) || length<=0)continue;
            var first=segments[0];var last=segments[^1];
            var a=network.PositionAt(new(){Edge=first.Edge,S=first.Forward?0:first.Length,Dir=1});
            var b=network.PositionAt(new(){Edge=last.Edge,S=last.Forward?last.Length:0,Dir=1});
            var origin=NativeNormalReadback.RenderPosition(route.SamplePoint(new((int)pair.Key,0,false)).Coordinates);
            _paths[(int)pair.Key]=new(segments.ToArray(),segments.Sum(s=>s.Length),(origin-b).LengthSquared<(origin-a).LengthSquared);
        }
    }
    public bool TryResolve(NativeTrackCoordinate coordinate,out TrackPose pose)
        =>TryResolve(coordinate,null,out pose);

    /// <summary>Inverse of this same authored-link/drawn-path correspondence.
    /// Only a picked rail segment is accepted; a nearby parallel path is not searched.</summary>
    public bool TryFromPose(TrackPose pose,out NativeTrackCoordinate coordinate)
    {
        coordinate=default;
        if(pose.Edge<0||pose.Edge>=_network.EdgeCount||_network.Edge(pose.Edge).Class!=0||
            !float.IsFinite(pose.S)||pose.S<0)return false;
        var matches=_paths.Where(pair=>pair.Value.Segments.Any(segment=>segment.Edge==pose.Edge)).ToArray();
        if(matches.Length!=1)return false;
        var(handle,path)=matches[0];float along=0;
        foreach(var part in path.Segments)
        {
            if(part.Edge==pose.Edge)
            {
                if(pose.S>part.Length+.001f||!_route.TryLength(handle,out float length))return false;
                along+=part.Forward?pose.S:part.Length-pose.S;
                float raw=along/path.Length*length;
                coordinate=new(handle,path.Reverse?length-raw:raw,false);return true;
            }
            along+=part.Length;
        }
        return false;
    }

    /// <summary>Convert an oriented native endpoint without a world-space
    /// finite difference. Raw-distance, path reversal and drawn-edge ordering
    /// together determine the outward TrackPose.Dir.</summary>
    public bool TryResolveDirected(NativeTrackCoordinate coordinate,bool increasingRawDistance,out TrackPose pose)
        =>TryResolve(coordinate,increasingRawDistance,out pose);

    // A call-local validated input, not a memoized query result. The private
    // path owns immutable segment data; the route length is freshly acquired
    // before constructing this value, at the original provider boundary.
    internal readonly struct PreparedResolution
    {
        private readonly Path path;
        private readonly NativeTrackCoordinate coordinate;
        private readonly float length;
        private readonly bool? increasing;
        internal PreparedResolution(object path,NativeTrackCoordinate coordinate,float length,bool? increasing)
        {this.path=(Path)path;this.coordinate=coordinate;this.length=length;this.increasing=increasing;}
        internal TrackPose Resolve()=>ResolvePrepared(path,coordinate,length,increasing);
    }

    internal bool TryPrepareResolution(NativeTrackCoordinate coordinate,out PreparedResolution prepared)
        =>TryPrepareResolution(coordinate,null,out prepared);

    private bool TryPrepareResolution(NativeTrackCoordinate coordinate,bool? increasing,out PreparedResolution prepared)
    {
        prepared=default;
        if(!_paths.TryGetValue(coordinate.Edge,out var path)||!_route.TryLength(coordinate.Edge,out float length)||length<=0)return false;
        prepared=new(path,coordinate,length,increasing);return true;
    }

    private bool TryResolve(NativeTrackCoordinate coordinate,bool? increasingRawDistance,out TrackPose pose)
    {
        pose=default;
        if(!TryPrepareResolution(coordinate,increasingRawDistance,out var prepared))return false;
        pose=prepared.Resolve();return true;
    }

    private static TrackPose ResolvePrepared(Path path,NativeTrackCoordinate coordinate,float length,bool? increasingRawDistance)
    {
        float distance=coordinate.Flipped?length-coordinate.Distance:coordinate.Distance;
        if(path.Reverse)distance=length-distance;
        distance=Math.Clamp(distance/length,0,1)*path.Length;
        foreach(var part in path.Segments)
        {
            if(distance<=part.Length)
            { return new(){Edge=part.Edge,S=part.Forward?distance:part.Length-distance,Dir=Direction(part.Forward)}; }
            distance-=part.Length;
        }
        var last=path.Segments[^1];return new(){Edge=last.Edge,S=last.Forward?last.Length:0,Dir=Direction(last.Forward)};
        sbyte Direction(bool partForward)=>(sbyte)(increasingRawDistance is not bool raw?1:
            raw^coordinate.Flipped^path.Reverse^!partForward?1:-1);
    }
}
