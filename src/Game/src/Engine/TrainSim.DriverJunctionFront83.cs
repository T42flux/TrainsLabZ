namespace TrainzLab.Engine;

/// <summary>Train.TrackSearch(true,distance), original56bd3c's opening inputs.
/// The first source member's control orientation chooses asset1120 versus1124.
/// Original4110d8 reverses the coordinate before the rear-span advance. This
/// is a topology query from the actual coupler, never a fitted-world radius.</summary>
public static class NativeTrainForwardSearch83
{
    public static NativeTrackObjectIterator.State Begin(INativeTrackRoute route,
        NativeTrackCoordinate centre,byte controlOrientation,NativeVehicleTrackOffsets offsets,float distance)
    {
        if(!float.IsFinite(distance)||distance<0||distance>25000)
            throw new InvalidDataException("Forward Train.TrackSearch requires its bounded source distance.");
        if(controlOrientation!=0)
        {
            if(!route.TryLength(centre.Edge,out float length))
                throw new InvalidDataException("Forward Train.TrackSearch has no source origin edge.");
            // Native4110d8's ordered source geometry branch. The active
            // authored registry admits finite coordinates before this call.
            centre=centre with{Distance=length>centre.Distance?length-centre.Distance:0,
                Flipped=!centre.Flipped};
        }
        var origin=NativeTrackTraversal.Advance(route,centre,
            controlOrientation==0?offsets.FrontCoupler:offsets.RearCoupler).Coordinate;
        return new(){Coordinate=origin,Direction=origin.Flipped,Maximum=distance,
            HasRegistry=true,Initial=true};
    }
}

public sealed partial class TrainSim
{
    /// <summary>Original GSL MapObjectIsInFront calls TrackSearch(true,200).
    /// Use the source query environment so JunctionBase boundary/primary peers
    /// participate in its real four-entry queue. Own cars and objects without
    /// a script peer do not consume the original33 returned-MapObject limit.</summary>
    internal bool DirectDriverJunctionIsInFront83(uint manager,uint junction,float distance)
    {
        var owner=ResolveNativePriorityManager(manager);
        var graph=SourceTrackGraph??throw new InvalidOperationException("Front query has no source graph.");
        if(!graph.TryJunction(junction,out _))throw new InvalidDataException("Front query has a foreign JunctionBase.");
        if(owner.Members.Count==0)return false;
        var first=owner.Members[0];
        if(first.SourceGeometry is not{} geometry||PhysicalMembership is null||
            !_carRegistries.TryGetValue(first,out var registry)||
            !registry.Entries.TryGetValue(first.SourceKey,out var registered)||
            !registered.HasRegistry||registered.Registered is null||registered.Coordinate!=geometry.Coordinate)
            throw new InvalidDataException("Forward Train.TrackSearch has no current first-member registry owner.");
        var environment=QueryEnvironment(false);
        var iterator=SessionIteratorForFrame83(environment);
        var state=NativeTrainForwardSearch83.Begin(environment.Route.Route,geometry.Coordinate,
            PhysicalMembership.ControlOrientation(first),geometry.Offsets,distance);
        var own=owner.Members.Select(c=>c.SourceKey).ToHashSet(StringComparer.Ordinal);
        int returned=0;
        while(iterator.Next(state)is{}key)
        {
            if(own.Contains(key))continue;
            var peer=PeekSignalQueryPeer83(key)
                ??throw new InvalidDataException("Forward Train.TrackSearch returned a foreign source MapObject.");
            if(peer.kind=="auxiliary"&&peer.gsClass is null)continue;
            returned++;
            if(graph.TryJunction("route:"+key,out var point)&&point.Identity==junction)return true;
            if(returned>32)break;
        }
        return false;
    }
}
