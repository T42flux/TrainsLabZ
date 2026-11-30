namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Canonical current manager/member order, signed speed and real
    /// source registry/stretch ownership for original GetDirectionToTrain.</summary>
    public int GetNativeJunctionDirectionToTrain(uint junctionIdentity,uint managerIdentity)
    {
        var graph=SourceTrackGraph??throw new InvalidOperationException("No source track graph.");
        if(!graph.TryJunction(junctionIdentity,out var junction))throw new InvalidDataException("No canonical source Junction.");
        return graph.JunctionDirectionToStretch(junction,JunctionTrainHandle(managerIdentity));
    }
    private uint JunctionTrainHandle(uint managerIdentity)
    {
        var manager=ResolveNativePriorityManager(managerIdentity);
        return NativeJunctionTrainDirection.Handle(manager.Members,manager.ManagerGraph.State.SignedSpeed,car=>
        {
            var geometry=car.SourceGeometry??throw new InvalidDataException("Direction member has no source geometry owner.");
            if(!_carRegistries.TryGetValue(car,out var registry)||!registry.Entries.TryGetValue(car.SourceKey,out var entry))
                throw new InvalidDataException("Direction member has no actual source registry owner.");
            if(geometry.Coordinate.Edge==-1&&!entry.HasRegistry)return null;
            if(geometry.Coordinate.Edge<0||!entry.HasRegistry||entry.Coordinate!=geometry.Coordinate)
                throw new NotSupportedException("Direction member's current source stretch is not committed in its registry.");
            return checked((uint)geometry.Coordinate.Edge);
        });
    }
    /// <summary>Read-only current branch direction for a source Junction key,
    /// used by the compiled JunctionBase search branch. It reads the same
    /// canonical source knot byte the reference JunctionBase direction owner
    /// reads and never cycles, writes, defers or refreshes the branch.</summary>
    internal int PeekSignalJunctionDirection83(string key)
    {
        var graph=SourceTrackGraph??throw new InvalidOperationException("No source track graph.");
        if(!graph.TryJunction("route:"+key,out var junction))return -1;
        return junction.Control.Direction;
    }
    public bool SwitchNativeJunctionForTrain(uint junctionIdentity,uint managerIdentity,int direction)
    {
        var graph=SourceTrackGraph??throw new InvalidOperationException("No source track graph.");
        if(!graph.TryJunction(junctionIdentity,out var junction))throw new InvalidDataException("No canonical source Junction.");
        return graph.SwitchJunctionForStretch(junction,JunctionTrainHandle(managerIdentity),direction);
    }
}
