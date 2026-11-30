using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Read the selected profile's own rail coordinates through the same
/// authored route/path owners as the cars. No world-position snap is allowed.</summary>
public static class NativeProfileObjects
{
    public static IReadOnlyList<TracksideObject> Tracksides(SceneAssets assets,NativeAuthoredRouteBinding route)
        =>assets.AuthoredObjects.Select(source=>
        {
            Vector3 p=NativeNormalReadback.RenderPosition(route.Route.SamplePoint(source.Coordinate).Coordinates);
            return new TracksideObject{Id=source.RouteObjectId,Kind=source.Kind,Class=source.ClassName,
                AssetKuid=source.Kuid,AssetUsername=source.Name,Coordinate=source.Coordinate,
                Facing=source.Coordinate.Flipped?-1:1,SourceDistance=source.Coordinate.Distance,
                WorldPosition=[p.X,p.Y,p.Z],Yaw=source.Rotation,NativeSlots=[],EntryPoints=new Dictionary<string,string>()};
        }).ToArray();
    public static IEnumerable<NativeAuthoredPlacement> Placements(SceneAssets assets)
        =>assets.AuthoredObjects.Select(source=>new NativeAuthoredPlacement(source.RouteObjectId,source.Coordinate,
            Classification(source),(byte)(source.Coordinate.Flipped?1:0),source.SpeedMps));
    public static ulong Classification(AuthoredProfileObject source)=>source.Kind switch
    {
        "trackmark" when source.Kuid=="-1:6131"=>NativeAuthoredClassification.ProfileTrackMarkWord,
        "trigger" when source.Kuid=="-1:6132"=>NativeAuthoredClassification.ProfileTriggerWord,
        "speedboard"=>NativeAuthoredClassification.SpeedboardWord,
        _=>throw new InvalidDataException("Unknown original profile object classification: "+source.RouteObjectId)
    };
    public sealed record Binding(AuthoredProfileObject Source,TrackPose Pose,Vector3 Position);
    public static IReadOnlyList<GslProfileObjectFeed> Feed(SceneAssets assets,TrackNetwork network,NativeAuthoredRouteBinding route)
        =>Bind(assets,network,route).Select(binding=>new GslProfileObjectFeed(binding.Source.RecordId,
            binding.Source.RouteObjectId,binding.Source.Kuid,binding.Source.ClassName,binding.Source.Kind,
            binding.Pose.Edge,binding.Pose.S/network.Edge(binding.Pose.Edge).Length,binding.Pose.Dir,binding.Position,
            (uint)binding.Source.Coordinate.Edge,binding.Source.Coordinate.Distance,binding.Source.Coordinate.Flipped)
            {Name=binding.Source.Name}).ToArray();
    public static IReadOnlyList<Binding> Bind(SceneAssets assets,TrackNetwork network,NativeAuthoredRouteBinding route)
    {
        if(assets.AuthoredObjects.Count==0)return [];
        var poses=new NativeRailPoseMap(assets,network,route.Route);
        var result=new List<Binding>(assets.AuthoredObjects.Count);
        foreach(var source in assets.AuthoredObjects)
        {
            var coordinate=source.Coordinate;
            if(!route.Route.TryLength(coordinate.Edge,out float length)||coordinate.Distance>length+.001f||
                !poses.TryResolveDirected(coordinate,true,out var pose))
                throw new InvalidDataException("Original profile object cannot bind its saved rail coordinate: "+source.RouteObjectId);
            Vector3 position=NativeNormalReadback.RenderPosition(route.Route.SamplePoint(coordinate).Coordinates);
            if(!float.IsFinite(position.X)||!float.IsFinite(position.Y)||!float.IsFinite(position.Z)||pose.Dir is not (1 or -1))
                throw new InvalidDataException("Invalid original profile object readback: "+source.RouteObjectId);
            result.Add(new(source,pose,position));
        }
        return result;
    }
}
