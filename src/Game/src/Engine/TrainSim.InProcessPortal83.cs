namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private readonly HashSet<TrainVehicle> _deletingSourceVehicles83=[];
    private readonly HashSet<string> _deletedSourceVehicles83=new(StringComparer.Ordinal);
    internal IReadOnlyCollection<string> DeletedSourceVehicles83=>_deletedSourceVehicles83;

    /// <summary>Original54655c pair receiver from5467f0(car,1,1), front then
    /// rear with the actual world permission token (therefore Split's true path).
    /// No synthetic whole-manager Cleanup is posted for DeleteVehicle.</summary>
    private void ClearDeletedVehiclePeers83(TrainVehicle car)
    {
        var motion=car.SourceGeometry!.Motion;var physics=car.Dynamics!;
        for(int end=1;end<=2;end++)
        {
            var peerMotion=end==1?motion.Front:motion.Rear;if(peerMotion is null)continue;
            if(!TryCarOfMotion(peerMotion,out var peer)||peer.Dynamics is not{}peerPhysics||_splitServices is null)
                throw new InvalidDataException("World.DeleteVehicle lost its current native peer/split owner.");
            NativePairClear.Apply(motion,peerMotion,
                ()=>physics.FrontPipeConnected,()=>physics.RearPipeConnected,
                v=>{physics.FrontPipeConnected=v;motion.FrontConnected=v!=0;},v=>{physics.RearPipeConnected=v;motion.RearConnected=v!=0;},
                ()=>peerPhysics.FrontPipeConnected,()=>peerPhysics.RearPipeConnected,
                v=>{peerPhysics.FrontPipeConnected=v;peerMotion.FrontConnected=v!=0;},v=>{peerPhysics.RearPipeConnected=v;peerMotion.RearConnected=v!=0;},
                ()=>peerMotion.Front is null?(byte)0:peerPhysics.FrontPipeConnected,
                ()=>peerMotion.Rear is null?(byte)0:peerPhysics.RearPipeConnected,
                _=>false,()=>NativeManagerSplit.Split(peer,car,true,_splitServices),
                ()=>{if((car.ObjectFlags.Value&0x40000000)==0||(peer.ObjectFlags.Value&0x40000000)==0)
                    _messageEndpoints[car].Send("Vehicle","Decoupled",0,0);},static()=>{});
        }
        PhysicalMembership!.PublishPhysicalPeers();
    }

    internal void DeleteOriginalPortalVehicle83(TrainVehicle car)
    {
        if(NativeWorld is null||ManagerMembership is null||PhysicalMembership is null||LiveVehicleContacts is null)
            throw new InvalidOperationException("World.DeleteVehicle requires the actual composed world.");
        if(_worldPermission.Active!=0&&_worldPermission.Unrestricted==0)
            throw new InvalidOperationException("Original world permission denied DeleteVehicle.");
        ValidateDeferredMember(car);
        if(IsDeferredVehicle(car))return;
        // Same owning scene publication used for source DeleteTrain, restricted
        // to this genuine car. Preflight and reject precede native mutation.
        var publication=_prepareQuickDriveRetirement?.Invoke(new[]{car});
        publication?.Commit();
        _deletingSourceVehicles83.Add(car);
        try{AddDeferredVehicle(car);}
        finally{_deletingSourceVehicles83.Remove(car);}
        FlushDeferredSplits();
        LiveVehicleContacts.RetireQuickDriveVehicles(new[]{car});
        foreach(var registry in _managerRegistries.Values.Distinct())NativeSourceRegistryFactory.RetireVehicle(registry,car.SourceKey);
        RetireSignalQueryCoordinates83(new[]{car});MembershipGeneration++;
    }

    internal void DeleteOriginalPortalTrain83(uint identity)
    {
        var manager=ResolveNativePriorityManager(identity);
        object actual=manager.Clone is{}clone?clone:manager.Train;
        if(!TryReleaseQuickDriveManagers(new[]{actual},out string reason))throw new InvalidOperationException(reason);
    }

    /// <summary>Train.SetVelocity56abe4/member51f2c0/physics89a4a0.
    /// Source float32 signed speed is promoted then multiplied by the current
    /// native double mass; current momentum is overwritten, previous retained.
    /// MotionSample aliases the existing force AND constraint owners.</summary>
    internal void SetOriginalPortalVelocity83(uint identity,float velocity)
    {
        if(!float.IsFinite(velocity))throw new InvalidDataException("Invalid source Portal velocity.");
        var manager=ResolveNativePriorityManager(identity);
        foreach(var car in manager.Members)
        {
            float local=DirectDriverDirectionRelative83(car)?velocity:-velocity;
            var sample=MotionSample(car);sample.Publish((double)local*sample.MassKg,sample.MassKg);
            car.SourceGeometry!.Speed=local;
            car.SourceGeometry.SourceVelocityDisplacement=_lastFrameDt*local;
        }
    }

    internal int PortalRelationToTrack83(TrainVehicle car,NativeIndustrySource83.Industry portal)
        =>IndustryRelationToTrack922(car,portal,portal.TrackSpec);

    internal int IndustryRelationToTrack922(TrainVehicle car,NativeIndustrySource83.Industry portal,string trackName)
    {
        var track=portal.Track(trackName);
        var coordinate=car.SourceGeometry?.Coordinate??throw new InvalidDataException("Portal car has no source track coordinate.");
        int index=Array.IndexOf(track.Handles,checked((uint)coordinate.Edge));
        if(index<0)return 0; // Native relation has no membership in that owned track.
        var link=(AuthoredGeometry??throw new InvalidOperationException("Portal needs authored geometry.")).Route.Source.Links[track.Handles[index]];
        bool along=link.Start==track.Knots[index];
        // Native GetRelationToTrack returns+1 when the vehicle-oriented
        // coordinate axis agrees with the ordered attached-track vertices.
        return coordinate.Flipped==along?1:-1;
    }

    internal IReadOnlyDictionary<int,uint> AdmitPortalMapActors83()
    {
        var source=PortalSource83??throw new InvalidOperationException("Original Portal source is absent.");
        if(source.Industries.Count==0)return new Dictionary<int,uint>();
        var identities=industryIdentities83??throw new InvalidOperationException("Portal needs the shared normal-session scene identity owner.");
        var map=MapObjectIdentities??throw new InvalidOperationException("Portal needs the actual native map actor ledger.");
        identities.Bind(source.Industries.Select(p=>p.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        var result=new Dictionary<int,uint>();
        foreach(var portal in source.Industries)
        {
            string key=portal.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture);uint id=identities.For(key);
            if(map.Live.TryGetValue(key,out var existing))
            {if(existing.NativeId!=id||existing.Pose!=portal.Position)throw new InvalidDataException("Original Portal aliases another map actor.");}
            else map.BindNew(key,id,portal.Position,"MOBuildable");
            result.Add(portal.RecordOffset,id);
        }
        return result;
    }
}
