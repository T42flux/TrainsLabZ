using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private object ApplyDirectMiscNativeEffect83(JsonElement request)
    {
        var world=_sim??throw new InvalidOperationException("The source tool has no current world.");
        string key=request.GetProperty("vehicle").GetString()??throw new InvalidDataException("The source tool has no vehicle receiver.");
        var car=world.NativeWorld?.Managers.SelectMany(manager=>manager.Members).Distinct()
            .SingleOrDefault(member=>member.SourceKey==key)??throw new InvalidDataException("The source tool vehicle is no longer live.");
        string action=request.GetProperty("operation").GetString()??"";
        uint identity=world.NativeManagerIdentityOf(car);
        // Original MiscToolsHUDlib.OnClickMenuItem checks GetAllowsUserControl
        // before invoking the locomotive's sanding setter. The setter itself
        // remains a general source API; only this user tool applies that gate.
        if(action is "SanderOn" or "SanderOff")
        {
            var owner=world.ResolveNativePriorityManager(identity);
            var state=owner.ManagerGraph.State;
            if(!NativeTrainControl.AllowsUserControl((int)state.ControlType,
                world.DriverOwnerFor(owner.Key).IsLive(),state.ForceEnabled==1))
                return new{applied=false,vehicle=key,operation=action};
        }
        void Engine(string setting,float value)
        {
            if(world.SetNativeEngineSetting(car,setting,value)!=NativeEngineQueryStatus.Success)
                throw new InvalidOperationException("The actual source engine setter refused "+setting+".");
        }
        switch(action)
        {
            case "HeadlightOff":case "HeadlightDim":case "HeadlightBright":
                int lightMode89=action=="HeadlightOff"?0:action=="HeadlightDim"?1:2;
                if(world.SetNativeHeadlightFromToolbar89(car,lightMode89)!=NativeHeadlightHud89.Result.Success)
                    throw new InvalidOperationException("The actual native GSL headlight receiver refused control.");
                break;
            case "SanderOn":Engine("sanding",1);break;
            case "SanderOff":Engine("sanding",0);break;
            case "DitchlightOn":case "DitchlightOff":
                if(!world.SetNativeDitchLights83(car,action=="DitchlightOn"))
                    throw new InvalidOperationException("The actual native ditch-light receiver refused control.");
                break;
            case "Horn":(_gslHost??throw new InvalidOperationException("No native horn owner.")).SoundHornInProcess83(identity);break;
            case "ShovelCoal":
                if(_driverCameraMode is not("Internal View" or "Cab interior view")||_activeSelectedVehicleKey!=car.SourceKey)
                    throw new InvalidOperationException("The original shovel action requires this actual interior vehicle.");
                bool added=world.TryGarrattCabKey98(car,"shovel-coal",out bool changed)?changed:world.FireAddCoal83(car);
                if(added)_sessionDirty=true;
                return new{applied=added,vehicle=key,operation=action};
            case "PantographFrontLower":case "PantographFrontRaise":case "PantographRearLower":case "PantographRearRaise":
                uint current=world.ResolveNativePriorityManager(identity).ManagerGraph.State.Parameter;
                uint requested=action switch{"PantographFrontLower"=>current&2,"PantographFrontRaise"=>current|1,
                    "PantographRearLower"=>current&1,_=>current|2};
                Engine("pantograph",Math.Clamp(unchecked((int)requested),0,3));
                break;
            case "BellOn":(_gslHost??throw new InvalidOperationException("No native bell owner.")).SetInProcessBellState83(identity,true);break;
            case "BellOff":(_gslHost??throw new InvalidOperationException("No native bell owner.")).SetInProcessBellState83(identity,false);break;
            case "ReverseTrainFacing":
                var target=world.QuickDriveRouteTargets().Single(t=>world.TryQuickDriveRouteMembers(t,out var members)&&members.Contains(car));
                if(target.Manager is Train train)
                {
                    if(!train.TryManualCommand(train.VmDccThrottle??0,true,out string normalRefusal))throw new InvalidOperationException(normalRefusal);
                    NotifyTrainDirectionMarkers(train);
                }
                else if(!world.TryControlQuickDriveRoute(target,world.QuickDriveRouteDcc(target),true,out string refusal))throw new InvalidOperationException(refusal);
                break;
            default:throw new NotSupportedException("The source tool action requires its concrete native owner: "+action);
        }
        _sessionDirty=true;
        return new{applied=true,vehicle=key,operation=action};
    }
}
