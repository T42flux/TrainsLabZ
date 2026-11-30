using TrainzLab.Assets;

namespace TrainzLab.Engine;

// Original iterator output schema, retained separately from a UI click plane.
// This is immutable owning INPUT, not an injected placement callback. Root can
// provide an explicitly declared original-schema fixture while verifying the
// original Buildable's runtime attachment loader separately.
public sealed record NativeBuildableTrackBinding132(uint Buildable,string Name,
    uint ResourceStartKnot,uint ResourceEndKnot,bool NativeLookupFacing,string SourceKind,string SourceSha256);

public sealed partial class TrainSim
{
    //Read-only alias of the existing world permission owner, never a second
    //permit/permission store. These APIs accept canonical current managers.
    public bool CanCreateOrReposition132=>_worldPermission.Active==0||_worldPermission.Unrestricted!=0;
    public Train? CreateAtBuildable132(SceneAssets assets,IReadOnlyDictionary<string,QuickDriveVehicleTemplate> models,
        NativeBuildableTrackBinding132 attached,string name,float argument,bool direction,
        NativeRecipePlacementOrigin132 provenance,out string reason)
    {
        reason="";
        //430a24 permission is checked BEFORE extracting the source arguments.
        if(_worldPermission.Active!=0&&_worldPermission.Unrestricted==0){reason="Original world permission denied CreateTrain.";return null;}
        if(NativeWorld is null||NativeWorldRefusal is not null||AuthoredGeometry is null||MapObjectIdentities is null)
            throw new InvalidOperationException("CreateTrain requires the composed canonical normal-session world.");
        if(attached.SourceKind is not("original-runtime-attachment" or "original-schema-fixture")||attached.SourceSha256.Length!=64||
            attached.Name!=name||!MapObjectIdentities.Live.Values.Any(row=>row.NativeId==attached.Buildable))
        {reason="Missing current named Buildable attachment.";return null;}
        var mapActor=MapObjectIdentities.Live.Single(p=>p.Value.NativeId==attached.Buildable);
        var portal=PortalSource83?.Industries.SingleOrDefault(row=>row.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture)==mapActor.Key);
        if(portal is null||portal.TrackSpec!=name||attached.SourceSha256!=PortalSource83!.SourceSha256||
            !((attached.ResourceStartKnot==portal.Knots[0]&&attached.ResourceEndKnot==portal.Knots[^1])||
              (attached.ResourceStartKnot==portal.Knots[^1]&&attached.ResourceEndKnot==portal.Knots[0])))
        {reason="Attached resource is not the actual named original Buildable source.";return null;}
        uint knot=attached.NativeLookupFacing?attached.ResourceStartKnot:attached.ResourceEndKnot;
        var source=AuthoredGeometry.Route.Source;
        var portOrder=source.Knots[knot].Handles.Where(handle=>portal.Handles.Contains(handle)).Select(handle=>
        {
            var link=source.Links[handle];return new NativeBuildablePlacementGeometry132.SourceSpan(checked((int)handle),link.Start,link.End);
        }).ToArray();
        var initialized=NativeBuildablePlacementGeometry132.InitializeAttachedResource(AuthoredGeometry.Route.Route,
            attached.ResourceStartKnot,attached.ResourceEndKnot,attached.NativeLookupFacing,portOrder);
        if(initialized is null){reason="Original resource endpoint has no matching attached native port.";return null;}
        var reference=NativeBuildablePlacementGeometry132.AdvanceAttached(AuthoredGeometry.Route.Route,initialized.Value,argument,direction);
        if(!reference.Completed){reason="Original attached-track iterator could not advance.";return null;}
        //One actual native factory car. Prepare allocates unpublished owners;
        //admission uses existing real geometry/control/physical/manager/movement/
        //contact/registry/identity/scene composition, not an alternative world.
        var plan=NativeQuickDrivePlacement.PrepareRecipe132(this,assets,provenance,models,reference.Coordinate);
        if(!TryAdmitQuickDrivePlacement(plan,out reason))return null;
        return plan.Train;
    }

    public bool RepositionVehicle132(TrainVehicle vehicle,TrainVehicle prior,int ownEnd,int priorEnd)
    {
        if(!CanCreateOrReposition132)return false;
        if(ownEnd is not(1 or 2)||priorEnd is not(1 or 2))throw new InvalidDataException("Portal placement accepts only extracted original endpoint1/2 requests.");
        ValidateDeferredMember(vehicle);ValidateDeferredMember(prior);
        if(ReferenceEquals(vehicle,prior)||vehicle.SourceGeometry is not{}own||prior.SourceGeometry is not{}peer||
            NativeWorld is null||AuthoredGeometry is null||PhysicalMembership is null||ManagerMembership is null)
            throw new InvalidDataException("Vehicle.Reposition requires distinct canonical current geometry/membership owners.");
        //547200 increments the actual reentrant span-restore depth, not a
        //derail-realism override; it decrements BEFORE calling53bc88.
        using(SuppressNativeSpanDerailment())
        {
            ClearRepositionPeers132(vehicle);
            var relocated=NativeBuildablePlacementGeometry132.Reposition(AuthoredGeometry.Route.Route,peer.Coordinate,
                peer.Offsets,own.Offsets,vehicle.Spec.MaxCouplerGap,ownEnd,priorEnd);
            AuthoredGeometry.Geometry.RepositionOriginal132(own,relocated.Coordinate);
            //545054(prior,new,priorEnd,ownEnd,1) happens UNCONDITIONALLY.
            ConnectReposition132(prior,vehicle,priorEnd,ownEnd);
            DerailState(vehicle).Receiver(0);
        }
        var geometry=AuthoredGeometry.Geometry;
        var b0=geometry.Point(own,NativeVehiclePoint.Bogie0).Coordinates;
        var centre=geometry.Point(own,NativeVehiclePoint.Centre).Coordinates;
        var b1=geometry.Point(own,NativeVehiclePoint.Bogie1).Coordinates;
        return !NativeBogieSpanFailure.Evaluate(centre,b0,b1,own.Offsets.Bogie0,own.Offsets.Bogie1,NativeCoordinateSector);
    }

    private void ClearRepositionPeers132(TrainVehicle car)
    {
        //54655c(car,rear,0), then54655c(car,front,0). The0 token is
        //significant: NativeManagerSplit must not use deletion's true path.
        foreach(bool front in new[]{false,true})
        {
            var motion=car.SourceGeometry!.Motion;var peerMotion=front?motion.Front:motion.Rear;
            if(peerMotion is null)continue;
            if(!TryCarOfMotion(peerMotion,out var peer)||car.Dynamics is not{}physics||peer.Dynamics is not{}other||_splitServices is null)
                throw new InvalidDataException("Reposition peer has no canonical split/pipe receiver.");
            NativePairClear.Apply(motion,peerMotion,()=>physics.FrontPipeConnected,()=>physics.RearPipeConnected,
                v=>{physics.FrontPipeConnected=v;motion.FrontConnected=v!=0;},v=>{physics.RearPipeConnected=v;motion.RearConnected=v!=0;},
                ()=>other.FrontPipeConnected,()=>other.RearPipeConnected,
                v=>{other.FrontPipeConnected=v;peerMotion.FrontConnected=v!=0;},v=>{other.RearPipeConnected=v;peerMotion.RearConnected=v!=0;},
                ()=>peerMotion.Front is null?(byte)0:other.FrontPipeConnected,()=>peerMotion.Rear is null?(byte)0:other.RearPipeConnected,
                connected=>connected!=0&&_worldPermission.Active!=0&&_worldPermission.Unrestricted==0,
                ()=>NativeManagerSplit.Split(peer,car,false,_splitServices),
                ()=>{if((car.ObjectFlags.Value&0x40000000)==0||(peer.ObjectFlags.Value&0x40000000)==0)
                    _messageEndpoints[car].Send("Vehicle","Decoupled",0,0);},static()=>{});
        }
        PhysicalMembership!.PublishPhysicalPeers();
    }

    private void ConnectReposition132(TrainVehicle prior,TrainVehicle vehicle,int priorEnd,int ownEnd)
    {
        var a=prior.SourceGeometry!.Motion;var b=vehicle.SourceGeometry!.Motion;
        bool af=priorEnd==1,bf=ownEnd==1;
        //545054 rejects equal current manager before publishing any new peers.
        if(ReferenceEquals(ManagerOfCar(prior),ManagerOfCar(vehicle)))return;
        bool request=!(_worldPermission.Active!=0&&_worldPermission.Unrestricted==0)&&
            !(ManagerOfCar(prior) is Train at&&ManagerOfCar(vehicle) is Train bt&&at.Driver is not null&&bt.Driver is not null&&!ReferenceEquals(at.Driver,bt.Driver));
        var ap=af?a.Front:a.Rear;var bp=bf?b.Front:b.Rear;
        if(ap is not null||bp is not null)
        {
            //547200's new caller peers were cleared. Occupied PRIOR end is not
            //overwritten;545054 returns whether it already points at this peer.
            return;
        }
        if(!PhysicalMembership!.AttachCollisionContact(prior,vehicle,af,bf))return;
        float va=prior.SourceGeometry.Speed,vb=vehicle.SourceGeometry.Speed;
        bool joined=request&&MergePhysicalContact(prior,vehicle,out _);
        PhysicalMembership.PublishPhysicalPeers();RecordPhysicalContactPeers(prior,vehicle);
        foreach(var car in new[]{prior,vehicle})
        {
            IReadOnlyList<TrainVehicle> members=ManagerOfCar(car) switch
            {Train t=>ManagerMembership!.Owners[t].Members.Ordered,NativeManagerClone clone=>clone.Members,_=>[]};
            foreach(var member in members)_vehicleRecords[member].StopRequestReceiver(0);
        }
        ApplyAutomaticContactFeedback(prior,vehicle,af,bf,va,vb,joined,out _);
    }
}
