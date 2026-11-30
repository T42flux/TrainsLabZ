using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class NativeJunctionContactSources83
{
    internal static IReadOnlyList<PrimaryWindow> EditedPrimaryWindows93(NativeRemainingScenePlan93 plan,NativeTrackGraphContext graph)
    {
        var result=new List<PrimaryWindow>();foreach(var junction in graph.Junctions.Where(j=>j.Source.Knot!=uint.MaxValue&&!j.Source.TopologyOnly922))
        {
            var actor=NativeEditedJunctionSources93.Actor(plan,junction.Source);if(!actor.HasPrimaryWindow)continue;
            float inner=BitConverter.UInt32BitsToSingle(actor.InnerBits),outer=BitConverter.UInt32BitsToSingle(actor.OuterBits);
            if(!float.IsFinite(inner)||!float.IsFinite(outer)||inner<0||outer<inner)throw new InvalidDataException("Current native primary range is invalid.");
            result.Add(new(junction.Source.CanonicalKey[6..],junction.Identity,outer,inner));
        }
        return result;
    }
    public static IReadOnlyList<TracksideObject> EditedJunctionContacts93(NativeRemainingScenePlan93 plan)
    {
        var result=new List<TracksideObject>();foreach(var actor in plan.Source.Obs.Actors.Values.Where(a=>a.Tag==0x6a6e4f62))
        {
            var projection = plan.Scenery.Actors[actor.Key];
            if (projection.DormantTrackside98) continue;
            var c=projection.ResolvedCoordinate??actor.Coordinate??throw new InvalidDataException("Current native contact has no own saved source coordinate.");
            string key=plan.Scenery.ActorAliases.Where(p=>p.Value==actor.Key).Select(p=>p.Key).Order(StringComparer.Ordinal).FirstOrDefault()??("route:native:"+(actor.Key.Member.StartsWith("session/",StringComparison.Ordinal)?"session:":"route:")+actor.Key.Id);
            var p=actor.Position;result.Add(new(){Id=key[6..],Kind="junction",Class="Junction",AssetKuid=NativeDomainBytes93.Kuid(actor.Resource),AssetUsername="",Coordinate=c,DetachedJunction=c.Edge<0||(plan.Scenery.StockJunctionMoves98?.Contains(actor.Key)==true&&!actor.HasPrimaryWindow),Facing=c.Flipped?1:-1,SourceDistance=c.Distance,WorldPosition=new[]{(float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y)},Yaw=BitConverter.UInt32BitsToSingle(actor.YawBits),NativeSlots=System.Array.Empty<string>(),EntryPoints=new Dictionary<string,string>()});
        }
        return result;
    }
}
