namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    internal NativeIndustrySource83? IndustrySource83 {get;private set;}
    internal NativeIndustrySource83? PortalSource83 {get;private set;}
    /// <summary>Bind before original track-line graph construction so a fixed
    /// attached industry track retains its actual DNIm owner and spec name.</summary>
    public void BindIndustrySource83(string mapDirectory)
    {
        var source=NativeIndustrySource83.Load(mapDirectory);
        if(IndustrySource83 is{}current)
        {
            if(current.SourceSha256!=source.SourceSha256)throw new InvalidDataException("Industry owner cannot be rebound to different source.");
            return;
        }
        if(SourceTrackGraph is not null)throw new InvalidOperationException("Bind source industry specifications before the original track graph is constructed.");
        IndustrySource83=source;PortalSource83=NativeIndustrySource83.LoadPortals(mapDirectory);
    }
    private (int OwnerId,int SpecIndex,string SpecName)? IndustryTrackLineOwnerSpec83(uint handle)
    {
        if(IndustrySource83 is not{}source)return null;
        foreach(var owner in source.Industries.Concat(PortalSource83?.Industries??[]))
            foreach(var track in owner.AllTracks922)
                if(track.Handles.Contains(handle))return(owner.RecordOffset,track.Index,track.Name);
        return null;
    }
    private NativeTrackObjectIdentities? industryIdentities83;
    public void BindIndustryIdentityOwner83(NativeTrackObjectIdentities identities)
    {
        ArgumentNullException.ThrowIfNull(identities);
        if(industryIdentities83 is not null&&!ReferenceEquals(industryIdentities83,identities))
            throw new InvalidOperationException("Original Industry cannot change its shared scene identity owner.");
        industryIdentities83=identities;
    }
    private readonly HashSet<uint> industryPublishers83=[];
    internal void BindIndustryEventPublisher83(uint identity,Action<float> tick)
    {
        if(industryPublishers83.Add(identity))
            _publishBatch.EventPublishers.Add(new(){Identity=identity,Tick=tick});
    }
    internal IReadOnlyList<NativeIndustryTriggers83.Vehicle> IndustryVehicleObservations83()
        =>(NativeWorld??throw new InvalidOperationException("Industry triggers require the physical native world.")).MovementWorldOrder
            .Where(c=>c.NativeIdentity!=0&&c.SourceGeometry is not null&&!IsDeferredVehicle(c))
            .Select(c=>new NativeIndustryTriggers83.Vehicle(c.NativeIdentity,NativeManagerIdentityOf(c),PositionOf(c),c.SourceGeometry!.Speed==0)).ToArray();
    internal void SetIndustryRunning83(uint identity,float advisory)
    {
        var manager=ResolveNativePriorityManager(identity);
        var target=new NativeQuickDriveRouteTarget(this,manager.Key,identity);
        if(QuickDriveRouteDcc(target)<.01f)DirectDriverControl83(identity,NativeTrainControl.Autopilot,.3f);
        else DirectDriverControl83(identity,NativeTrainControl.Autopilot);
        manager.ManagerGraph.State.Advisory=advisory;
    }
    internal void RestoreIndustryControls83(uint identity,uint reverser,float advisory)
    {
        var state=ResolveNativePriorityManager(identity).ManagerGraph.State;
        if(reverser>2||!float.IsFinite(advisory))throw new InvalidDataException("Invalid original industry controller continuation.");
        // IndustryTrainController.RemoveVehicle97..105 relinquishes its
        // last controlled vehicle through the original mode1 setter before
        // restoring the saved advisory limit and reverser.
        DirectDriverControl83(identity,NativeTrainControl.Manual);
        state.Reverser=reverser;state.Advisory=advisory;
    }
    internal IReadOnlyDictionary<int,uint> AdmitIndustryMapActors83()
    {
        var source=IndustrySource83??throw new InvalidOperationException("Industry source is not bound to the native world.");
        var map=MapObjectIdentities??throw new InvalidOperationException("Industry admission needs the actual scene map-object ledger.");
        var pool=IdentityPool??throw new InvalidOperationException("Industry admission needs the actual persistent identity pool.");
        var result=new Dictionary<int,uint>();
        if(source.Industries.Count==0)return result;
        var identities=industryIdentities83??throw new InvalidOperationException("Industry admission needs the normal session's persistent ObjectIdentities owner.");
        identities.Bind(source.Industries.Select(owner=>owner.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        foreach(var owner in source.Industries)
        {
            string key=owner.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture);
            uint identity=identities.For(key);
            if(identity==0||identity>=pool.Ceiling)throw new InvalidDataException("Industry source identity is outside the shared persistent allocator continuation.");
            if(map.Live.TryGetValue(key,out var existing))
            {
                if(existing.NativeId!=identity||existing.NativeClass is not("MOIndustry" or "MOBuildable")||existing.Pose!=owner.Position)
                    throw new InvalidDataException("Industry source record aliases a different actual map-object owner.");
                result.Add(owner.RecordOffset,existing.NativeId);
            }
            else
            {
                map.BindNew(key,identity,owner.Position,"MOIndustry");result.Add(owner.RecordOffset,identity);
            }
        }
        return result;
    }
}
