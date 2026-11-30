using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class NativeJunctionContactSources83
{
    internal static IReadOnlyList<PrimaryWindow> PrimaryWindowsNative93(NativeEditedSnapshot93 snapshot,NativeJunctionProjection93 projection,NativeTrackGraphContext graph)
    {
        var result=new List<PrimaryWindow>();var added=projection.Current.ToDictionary(p=>p.ActorKey,StringComparer.Ordinal);
        foreach(var junction in graph.Junctions.Where(j=>j.Source.Knot!=uint.MaxValue&&!j.Source.TopologyOnly922))
        {
            var lever=junction.Source.Lever??throw new InvalidDataException("Native primary window lacks an allocated junction lever.");
            var actor=added.TryGetValue(junction.Source.CanonicalKey,out var p)?p.Actor:snapshot.RouteJunctions.Actors.Single(a=>a.Original&&a.Id==lever.RecordId);
            if(actor.TagOffset!=lever.RecordOffset||actor.Handle!=lever.Handle||actor.DistanceBits!=lever.DistanceWord||actor.Forward!=lever.Forward)throw new InvalidDataException("Native primary trigger coordinate differs from its actual graph receiver.");
            if(!actor.HasPrimaryWindow)continue;
            float inner=BitConverter.UInt32BitsToSingle(actor.InnerRangeBits),outer=BitConverter.UInt32BitsToSingle(actor.OuterRangeBits);
            if(!float.IsFinite(inner)||!float.IsFinite(outer)||inner<0||outer<inner)throw new InvalidDataException("Native primary trigger range is invalid.");
            result.Add(new(junction.Source.CanonicalKey[6..],junction.Identity,outer,inner));
        }
        return result;
    }
    public static IReadOnlyList<TracksideObject> LoadNative93(SceneAssets original,NativeJunctionProjection93 projection)
    {
        var result=Load(original).ToList();
        foreach(var row in projection.Current)
        {
            var actor=row.Actor;var p=actor.Position;float distance=BitConverter.UInt32BitsToSingle(actor.DistanceBits);
            result.Add(new(){Id=row.ActorKey[6..],Kind="junction",Class="Junction",AssetKuid=$"{unchecked((int)actor.Asset.PackedUser)}:{actor.Asset.Content}",AssetUsername="",Coordinate=new(checked((int)actor.Handle),distance,actor.Forward),Facing=actor.Forward?1:-1,SourceDistance=distance,WorldPosition=new[]{(float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y)},Yaw=BitConverter.UInt32BitsToSingle(actor.YawBits),NativeSlots=Array.Empty<string>(),EntryPoints=new Dictionary<string,string>()});
        }
        if(result.Select(r=>r.Id).Distinct(StringComparer.Ordinal).Count()!=result.Count)throw new InvalidDataException("Effective junction contact source duplicated a receiver.");
        return result;
    }
}
