namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private NativeJunctionOccupancy83? nativeJunctionOccupancy83;
    internal void InitializeNativeJunctionOccupancy83(NativeManagerSourceServices<TrainVehicle>.ObjectServices services,
        NativeJunctionOccupancy83.Snapshot? saved)
    {
        if(SourceMapTargetRegistryVersion83<3)
        {
            if(saved is not null)throw new InvalidDataException("Old source registry acquired a foreign Junction occupancy owner.");
            return;
        }
        var graph=SourceTrackGraph??throw new InvalidOperationException("Junction occupancy requires its actual source graph.");
        nativeJunctionOccupancy83=new(graph,GetNativeJunctionDirectionToTrain,
            id=>NativeWorld!.Managers.Any(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==id));
        if(saved is not null)nativeJunctionOccupancy83.Restore(saved);
        services.JunctionStoppingDistance=id=>ResolveNativePriorityManager(id).ManagerGraph.Brakes.StoppingDistance(
            ResolveNativePriorityManager(id).ManagerGraph.State.SignedSpeed);
        services.JunctionObservation=(manager,key)=>nativeJunctionOccupancy83.Observe(manager,key,(float)FrameTime.Seconds);
        foreach(uint identity in nativeJunctionOccupancy83.Junctions)
            _publishBatch.EventPublishers.Add(new(){Identity=identity,Tick=dt=>nativeJunctionOccupancy83.Tick(identity,dt,unchecked((int)FrameCountOwner!.Value))});
    }
    internal NativeJunctionOccupancy83.Snapshot? CaptureNativeJunctionEvents83()=>nativeJunctionOccupancy83?.Capture();
}
