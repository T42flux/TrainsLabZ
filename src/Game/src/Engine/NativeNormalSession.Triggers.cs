using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class NativeNormalSession
{
    public NativeSessionTriggers? TrackTriggers {get;private set;}
    private void InitTrackTriggers(SceneAssets assets,NativeManagerSourceServices<TrainVehicle>.ObjectServices services,
        SnapshotNativeContinuation? saved,bool includeProfileObjects,IEnumerable<TracksideObject> placed)
    {
        TrackTriggers=new(assets,ObjectIdentities,identity=>
        {
            // Query the actual currently registered native manager graph,
            // including split clones. No application nearest-train lookup.
            bool exists=NativeWorld.Managers.Any(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==identity);
            return new(exists);
        },includeProfileObjects,World.SourceMapTargetRegistryVersion83>=2,World.SourceMapTargetRegistryVersion83>=5);
        if(World.SourceMapTargetRegistryVersion83>=3)
            TrackTriggers.AddJunctions83(assets,World.SourceTrackGraph??throw new InvalidDataException("Junction windows have no actual source graph."));
        TrackTriggers.AddSignalWindows98(placed,ObjectIdentities);
        if(saved?.World.TrackTriggers is {} triggerState)TrackTriggers.Restore(triggerState);
        else if(saved is not null&&TrackTriggers.Count>0)
            ContinuationWarnings.Add("Legacy save has no source trigger-window continuation; original registered windows start empty.");
        services.TriggerObservation=(actor,route,distance,stopped)=>
            TrackTriggers.Observe(actor,route,distance,stopped,(float)World.FrameTime.Seconds);
        TrackTriggers.Register(World.PublicationBatch,()=>unchecked((int)FrameCount.Value),e=>
        {
            if(World.SourcePostedRouter is not {} router)return false;
            if(!router.Post(e.Source,e.Destination,TrackTriggers.MessageMajor83(e),e.Minor))
                throw new InvalidOperationException("Original trigger packet was not admitted by its source router.");
            return true;
        });
    }
}
