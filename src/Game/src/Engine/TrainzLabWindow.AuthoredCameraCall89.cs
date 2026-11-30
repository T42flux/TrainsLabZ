using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record SourceCameraLease89(TrainSim World,object Scene,object Owner,uint Identity,string SourceKey);
    private readonly Dictionary<string,SourceCameraLease89> _authoredCameraLeases89=new(StringComparer.Ordinal);
    private TrainSim? _sourceVehicleCameraWorld89;
    private TrainVehicle? _sourceVehicleCameraObject89;
    private uint _sourceVehicleCameraIdentity89;

    private CompiledSessionEffectResult83 ApplySourceAuthoredCameraCall89(CompiledSessionEffectRequest83 request)
    {
        var call=request.CameraCall??throw new InvalidDataException("Camera receiver requires its typed source operation.");
        if(_sim is null||_scene is null||_camera is null||_gslHost is null)
            return new(false,Error:"Original camera operation has no current world/window owner.");
        SourceCameraReply89 reply;
        switch(call.Operation)
        {
            case SourceCameraOperation89.ResolveTarget:
            {
                var target=call.Target??throw new InvalidDataException("Camera ResolveTarget omitted its typed handler.");
                object? owner;uint identity;string sourceKey,key;
                if(target.Kind=="vehicle")
                {
                    var vehicle=_gslHost.ResolveAuthoredCameraVehicle89(target);
                    if(vehicle is null)return new(true,CameraReply:new());
                    if(vehicle.NativeIdentity==0)return new(false,Error:"Original camera Vehicle has no canonical native identity.");
                    owner=vehicle;identity=vehicle.NativeIdentity;sourceKey=vehicle.SourceKey;
                    key="vehicle:"+identity.ToString(System.Globalization.CultureInfo.InvariantCulture)+":"+sourceKey;
                }
                else if(target.Kind=="junction")
                {
                    var junction=_gslHost.ResolveAuthoredCameraJunction89(target);
                    if(junction is null)return new(true,CameraReply:new());
                    string dir=Path.Combine(_options.AssetsDir,"maps",_scene.Assets.MapId);
                    var record=NativeSourceMapCameraRecord89.Scenery(dir,junction.VmKey,junction.Kuid);
                    if(record is null)return new(false,Error:"Current Junction lacks its original OBS camera record.");
                    owner=junction;identity=record.Value;sourceKey=junction.VmKey;
                    key="junction:"+_scene.Assets.MapId+":"+identity.ToString(System.Globalization.CultureInfo.InvariantCulture);
                }
                else return new(false,Error:"No original camera target handler for "+target.Kind);
                // The lease retains the actual reference. A delayed call cannot
                // bind a replacement which happens to have the old display name.
                foreach(string old in _authoredCameraLeases89.Where(p=>!ReferenceEquals(p.Value.World,_sim)||!ReferenceEquals(p.Value.Scene,_scene)).Select(p=>p.Key).ToArray())
                    _authoredCameraLeases89.Remove(old);
                _authoredCameraLeases89[key]=new(_sim,_scene,owner,identity,sourceKey);
                reply=new(TargetKey:key);break;
            }
            case SourceCameraOperation89.UserSetCamera:
            {
                if(call.TargetKey is null||!TryRetainSourceCameraKey89(call.TargetKey,out var lease))
                    return new(false,Error:"Camera UserSetCamera has no retained original target identity.");
                if(!SourceCameraLeaseAlive89(lease)){reply=new(Focused:false);break;}
                if(lease.Owner is TrainVehicle vehicle)reply=new(Focused:UserSetSourcePhysicalVehicle89(vehicle));
                else reply=new(Focused:_gslHost.WorldUserSetCamera89(lease.SourceKey));
                break;
            }
            case SourceCameraOperation89.GetTargetName:
            {
                if(call.TargetKey is null||!TryRetainSourceCameraKey89(call.TargetKey,out var lease))
                    return new(false,Error:"Camera GetLocalisedName lost its retained object.");
                if(!ReferenceEquals(lease.World,_sim)||!ReferenceEquals(lease.Scene,_scene))
                    return new(false,Error:"Camera GetLocalisedName receiver belongs to a retired world.");
                reply=new(LocalisedName:lease.Owner is TrainVehicle vehicle?_gslHost.AuthoredCameraVehicleName89(vehicle):
                    _gslHost.AuthoredCameraJunctionName89((GslRouteObject)lease.Owner));break;
            }
            case SourceCameraOperation89.GetModeLabel:
                if(call.Value is<0 or>3||call.Text is null)return new(false,Error:"Camera GetItemFull has no original selected item.");
                reply=new(Text:call.Text);break;
            case SourceCameraOperation89.SetMode:
                if(!NativeCameraService.IsCameraMode(call.Value))return new(false,Error:"Unknown original script camera mode "+call.Value);
                _cameraService.SetCameraMode(call.Value);
                SelectDriverCamera(call.Value switch{1=>"Cab interior view",2=>"Chase view",4=>"Lineside view",128=>"Free roaming view",_=>throw new InvalidDataException()});
                reply=new();break;
            case SourceCameraOperation89.SetFlags:
                _cameraService.SetCameraFlags89(call.Value);reply=new();break;
            default:return new(false,Error:"Camera receiver must not consume logic-owned "+call.Operation);
        }
        return new(true,CameraReply:reply);
    }

    private bool SourceCameraLeaseAlive89(SourceCameraLease89 lease)
    {
        if(!ReferenceEquals(lease.World,_sim)||!ReferenceEquals(lease.Scene,_scene))return false;
        if(lease.Owner is TrainVehicle vehicle)
            return vehicle.NativeIdentity==lease.Identity&&vehicle.SourceKey==lease.SourceKey&&
                _sim!.NativeWorld is{}native&&native.MovementWorldOrder.Any(c=>ReferenceEquals(c,vehicle))&&
                _sim.QuickDriveRouteTargets().Any(t=>_sim.TryQuickDriveRouteMembers(t,out var members)&&members.Any(c=>ReferenceEquals(c,vehicle)));
        return lease.Owner is GslRouteObject junction&&junction.VmKey==lease.SourceKey&&
            _gslHost!.RouteObjects.Any(o=>ReferenceEquals(o,junction));
    }

    private bool TryRetainSourceCameraKey89(string key,out SourceCameraLease89 lease)
    {
        if(_authoredCameraLeases89.TryGetValue(key,out lease!))return true;
        // A restored source coroutine carries the saved logical identity, not
        // an old managed pointer. Rehydrate ONLY by that exact native identity
        // and source key, never by its former display name. Existing leases are
        // never rehydrated over a dead/replaced reference in this world.
        if(_sim is null||_scene is null||_gslHost is null)return false;
        object? owner=null;uint identity=0;string sourceKey="";
        if(key.StartsWith("vehicle:",StringComparison.Ordinal))
        {
            int slash=key.IndexOf(':',8);
            if(slash<0||!uint.TryParse(key.AsSpan(8,slash-8),out identity)||identity==0)return false;
            sourceKey=key[(slash+1)..];
            var matches=_sim.NativeWorld?.MovementWorldOrder.Where(c=>c.NativeIdentity==identity&&c.SourceKey==sourceKey).ToArray();
            if(matches is null||matches.Length!=1)return false;
            owner=matches[0];
        }
        else if(key.StartsWith("junction:"+_scene.Assets.MapId+":",StringComparison.Ordinal))
        {
            if(!uint.TryParse(key.AsSpan(key.LastIndexOf(':')+1),out identity))return false;
            string dir=Path.Combine(_options.AssetsDir,"maps",_scene.Assets.MapId);
            var matches=_gslHost.RouteObjects.Where(o=>o.Kind=="junction_lever"&&
                NativeSourceMapCameraRecord89.Scenery(dir,o.VmKey,o.Kuid)==identity).ToArray();
            if(matches.Length!=1)return false;
            owner=matches[0];sourceKey=matches[0].VmKey;
        }
        if(owner is null)return false;
        var restored=new SourceCameraLease89(_sim,_scene,owner,identity,sourceKey);
        if(!SourceCameraLeaseAlive89(restored))return false;
        _authoredCameraLeases89.Add(key,restored);lease=restored;return true;
    }

    private bool UserSetSourcePhysicalVehicle89(TrainVehicle vehicle)
    {
        var world=_sim??throw new InvalidOperationException("Vehicle camera has no current world.");
        var targets=world.QuickDriveRouteTargets().Where(t=>world.TryQuickDriveRouteMembers(t,out var members)&&members.Any(c=>ReferenceEquals(c,vehicle))).ToArray();
        if(targets.Length!=1)throw new InvalidDataException("Camera Vehicle is not in exactly one live physical manager.");
        var target=targets[0];uint manager=world.NativeManagerIdentityOf(vehicle);
        var current=ActiveUiMembers().FirstOrDefault(c=>c.SourceKey==_activeSelectedVehicleKey);
        bool roaming=_cameraService.Mode==NativeCameraService.CAMERA_ROAMING;
        bool same=_cameraService.MapObjectTarget89 is null&&current is not null&&world.NativeManagerIdentityOf(current)==manager;
        // Original3e9f70 gates different TrainControls owners on bit20hex.
        // Original4151dc still returns true for a valid Vehicle cast when gated.
        if(!NativeSourceMapCameraRecord89.UserSelectionAllowed(_cameraService.Flags,same))return true;
        if((_cameraService.Flags&NativeCameraService.CAMERA_VEHICLES)==0)
            vehicle=SourceManagerSelectedVehicle89(manager);
        else SelectSourceManagerVehicle89(manager,vehicle,same&&!roaming);
        var offset=_driverCameraOffset;var travel=_driverChaseTravel;
        if(target.Manager is Train train)SelectActiveTrain(world.Trains.IndexOf(train),vehicle.SourceKey);
        else{_quickDriveNativeSelection=target;_activeSelectionSim=world;_activeSelectedVehicleKey=vehicle.SourceKey;}
        ClearSourceMapObjectCamera89();
        _sourceVehicleCameraWorld89=world;_sourceVehicleCameraObject89=vehicle;_sourceVehicleCameraIdentity89=vehicle.NativeIdentity;
        if(same){_driverCameraOffset=offset;_driverChaseTravel=travel;}
        // Native3e9f70 switches roaming6/7 to external2, otherwise retains mode.
        if(roaming)SelectDriverCamera("Chase view");
        else{UpdateDriverCamera();UpdateInteriorCamera();PublishCameraOwner();}
        return true;
    }

    private void ValidateSourceVehicleCamera89()
    {
        if(_sourceVehicleCameraObject89 is not{}vehicle)return;
        if(_cameraService.MapObjectTarget89 is not null||!ReferenceEquals(_sourceVehicleCameraWorld89,_sim)||
            vehicle.NativeIdentity!=_sourceVehicleCameraIdentity89||_sim?.NativeWorld is not{}native||
            !native.MovementWorldOrder.Any(c=>ReferenceEquals(c,vehicle))||_activeSelectedVehicleKey!=vehicle.SourceKey)
        {_sourceVehicleCameraWorld89=null;_sourceVehicleCameraObject89=null;_sourceVehicleCameraIdentity89=0;}
    }

    private void ResetSourceAuthoredCamera89()
    {
        ResetSourceManagerCameras89();
        _authoredCameraLeases89.Clear();_sourceVehicleCameraWorld89=null;
        _sourceVehicleCameraObject89=null;_sourceVehicleCameraIdentity89=0;
    }
}
