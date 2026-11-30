namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Source HUD button order and NotifyHeadlights, through the same
    /// canonical native manager/member receivers used by the cab. No save fields.</summary>
    public NativeHeadlightHud89.Result CycleNativeHeadlightFromHud89(TrainVehicle car)
    {
        if(!TryScriptHeadlightOwner89(car,out var manager,out _,out _))return NativeHeadlightHud89.Result.MissingOwner;
        return ApplyScriptHeadlight89(car,NativeHeadlightHud89.Next(manager.MemberFlag!=0,manager.Highbeam!=0));
    }

    public NativeHeadlightHud89.Result SetNativeHeadlightFromToolbar89(TrainVehicle car,int mode)
        =>ApplyScriptHeadlight89(car,NativeHeadlightHud89.ToolbarRequest(mode));

    private bool TryScriptHeadlightOwner89(TrainVehicle car,out NativeManagerState manager,out object owner,out IReadOnlyList<TrainVehicle> members)
    {
        manager=null!;owner=null!;members=Array.Empty<TrainVehicle>();
        if(!TryCurrentQuickDriveVehicle(car.SourceKey,out var current,out _)||!ReferenceEquals(car,current))return false;
        owner=ManagerOfCar(car);
        if(owner is NativeManagerClone clone){manager=clone.State;members=clone.Members;return true;}
        if(owner is Train train&&ManagerMembership is{} membership&&membership.Owners.TryGetValue(train,out var roster))
        {manager=train.Physics.EngineControls.Graph.State;members=roster.Members.Ordered;return true;}
        return false;
    }

    private NativeHeadlightHud89.Result ApplyScriptHeadlight89(TrainVehicle car,NativeHeadlightHud89.Request request)
    {
        // GSL Train light flags do not require the selected car to have a cab
        // or powered engine; actual native manager membership is the owner.
        if(!TryScriptHeadlightOwner89(car,out var manager,out var owner,out var members))return NativeHeadlightHud89.Result.MissingOwner;
        NativePostedMessages? router;uint identity;
        if(owner is NativeManagerClone clone)
        {identity=clone.ManagerIdentity;_cloneMessageRoutersPosted.TryGetValue(clone,out router);}
        else if(owner is Train train)
        {identity=train.NativeIdentity;_messageRoutersPosted.TryGetValue(train,out router);}
        else return NativeHeadlightHud89.Result.MissingOwner;
        if(router is null)return NativeHeadlightHud89.Result.MissingOwner;
        // Unlike the numeric cab wrapper, original GSL light setters56a324/
        //56a410 check native client authorisation. Absence remains permitted.
        bool denied=members.Any(member=>{var p=VehiclePermission(member);return !NativeHeadlightHud89.AllowsScriptReceiver(p.Active,p.Authorised);});
        if(!denied)switch(request)
        {
            case NativeHeadlightHud89.Request.PowerOnThenDim:
            case NativeHeadlightHud89.Request.PowerOnThenHigh:
                SetCabLight(owner,manager,highbeam:false,requested:true);
                if(!TryScriptHeadlightOwner89(car,out manager,out owner,out _))return NativeHeadlightHud89.Result.MissingOwner;
                SetCabLight(owner,manager,highbeam:true,requested:request==NativeHeadlightHud89.Request.PowerOnThenHigh);
                break;
            case NativeHeadlightHud89.Request.High:
                SetCabLight(owner,manager,highbeam:true,requested:true);
                break;
            case NativeHeadlightHud89.Request.PowerOff:
                SetCabLight(owner,manager,highbeam:false,requested:false);
                break;
        }
        var sender=new NativePostedMessages.Sender{Identity=identity,Router=router};
        using var token=NativePostedMessages.Create(sender,"Train","NotifyHeadlights",0,0);
        NativePostedMessages.Post(sender,token);
        // Original HUD still posts its notification after a denied setter.
        return denied?NativeHeadlightHud89.Result.PermissionDenied:NativeHeadlightHud89.Result.Success;
    }
}
