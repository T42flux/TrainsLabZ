using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{

    private object ApplyInProcessWindow83(string command,JsonElement request)
    {
        switch(command)
        {
            case "driver-industry-menu83":
                return (_gslHost??throw new InvalidOperationException("Industry menu has no current gameplay host.")).BuildIndustryMenu99(request);
            case "world-sound-play":return ApplyNativeWorldService(command,request);
            case "industry-effect922":return ApplyIndustryEffect922(request);
            case "misc-tools83-effect":return ApplyDirectMiscNativeEffect83(request);
            case "world-camera89":return ApplySourceCameraApi89(request);
            case "paused-context78":
                PrepareSourceDriverTicker83();PrepareSourceMiscTools83();
                return new{clock=_clock,paused=true};
            case "navigation-point-complete98":
                return new { played = PlayNavigationPointSound98() };
            case "driver-notify83":
                PublishPlayerMessage(request.GetProperty("text").GetString()??"",
                    recordHistory:true,sourceNotification:true);
                return new{printed=true};
            case "driver-consist-changed83":
                _sessionDirty=true;
                RefreshTrainHorns();SyncDriverReadback();
                return new{refreshed=true};
            case "driver-base83":
                string key=request.GetProperty("driver").GetString()??"";
                var driver=_sim?.NativeDrivers.Drivers.SingleOrDefault(d=>d.IdentityKey==key)
                    ??throw new InvalidDataException("Driver base action lost its actual actor.");
                string operation=request.GetProperty("operation").GetString()??"";
                var world=_sim!;
                Train? train=null;
                if (world.NativeWorld is null)
                    train=world.Trains.SingleOrDefault(t=>!t.Consumed&&t.Vehicles.Any(c=>c.SourceKey==driver.VehicleKey));
                else if (driver.VehicleKey is { } vehicle && world.TryCurrentQuickDriveVehicle(vehicle,out var car,out var owner))
                {
                    if (owner is NativeManagerClone clone)
                    {
                        world.ApplySplitDriverBaseAction14(car,clone,operation);
                        _sessionDirty=true;
                        return new{applied=true};
                    }
                    train=owner as Train;
                }
                if (train is null)throw new InvalidDataException("Driver base action has no current train.");
                if(operation=="reverse")
                {
                    if(!train.TryManualCommand(0,true,out string refusal))throw new InvalidOperationException(refusal);
                }
                else if(operation=="drive")
                {
                    // build97-fix2: original Drive = AI autopilot (limits, signals, trains ahead), not full manual throttle.
                    if(!DriveWithAutopilot97f2(train,out string refusal))throw new InvalidOperationException(refusal);
                }
                else if(operation=="stop")
                {
                    if(!train.TryManualCommand(0,false,out string refusal))throw new InvalidOperationException(refusal);
                }
                else throw new InvalidDataException("Unknown direct driver base operation.");
                _sessionDirty=true;return new{applied=true};
            default:throw new InvalidOperationException("No concrete window request owner for "+command+".");
        }
    }

    private void BindDirectMiscCameraWindow83(GslHost host)
    {
        string? vehicle=_cameraService.MapObjectTarget89 is null?_activeSelectedVehicleKey:null;
        if(_sim?.NativeWorld is not{} world||!world.Managers.SelectMany(m=>m.Members).Any(c=>c.SourceKey==vehicle))vehicle=null;
        host.SetInProcessMiscCamera83(vehicle,CameraModeOf(_driverCameraMode),
            _driverCameraMode is "Internal View" or "Cab interior view",OperatingSystem.IsAndroid()?3:1,TouchPresentation89);
        var selected=vehicle is null?null:_sim!.NativeWorld!.Managers.SelectMany(m=>m.Members).First(c=>c.SourceKey==vehicle);
        uint manager=selected is null?0:_sim!.NativeManagerIdentityOf(selected);
        bool hasBell=selected is not null&&_sim!.NativeWorld!.Managers.SelectMany(m=>m.Members)
            .Where(c=>_sim.NativeManagerIdentityOf(c)==manager)
            .Any(c=>_audio?.HornSpecFor(_audio.ResolveHornForTraincar(c.Spec.Traincar)) is not null);
        bool bell=selected is not null&&host.InProcessBellState83(manager);
        if(selected is not null)_bellOn=bell;
        // Resource capability and mutable engine state are distinct original owners.
        // Read the actual selected physical manager, never a hardcoded initial0.
        int pantographs=selected is null?0:NativePantographCapability89.StateForUi(
            _sim!.ResolveNativePriorityManager(manager).ManagerGraph.State.Parameter);
        host.SetInProcessMiscTrainUi83(host.WaybillWindow98 is not null,hasBell,bell,pantographs);
    }
}
