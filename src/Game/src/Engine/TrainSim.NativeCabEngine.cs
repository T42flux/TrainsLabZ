namespace TrainzLab.Engine;

public enum NativeEngineQueryStatus { Success, MissingOwner, UnknownKey, UnsupportedController }
public readonly record struct NativeEngineQueryResult(NativeEngineQueryStatus Status,float Value)
{
    public bool HasValue=>Status==NativeEngineQueryStatus.Success;
    public static NativeEngineQueryResult Success(float value)=>new(NativeEngineQueryStatus.Success,value);
}

public sealed partial class TrainSim
{
    // The live horn's b24 owner/voice receiver is bound by the normal window.
    // An absent binding is not an invented zero reading or silent success.
    public Func<TrainVehicle,float>? NativeCabHornQuery {get;set;}
    public Action<TrainVehicle,float>? NativeCabHornSetter {get;set;}

    private bool CabEngineOwners(TrainVehicle car,out NativeVehicleControlOwner control,
        out NativeManagerState manager,out object owner)
    {
        owner=ManagerOfCar(car)!;
        manager=owner switch{Train t=>t.Physics.EngineControls.Graph.State,NativeManagerClone c=>c.State,_=>null!};
        return _controlOwners.TryGetValue(car,out control!)&&control.SharedControls is not null&&manager is not null;
    }
    private static int CabTruncate(float value)=>float.IsNaN(value)?0:
        value>=2147483648f?int.MaxValue:value<=-2147483648f?int.MinValue:(int)value;
    private NativeEngineQueryResult CabUnknown(NativeVehicleControlOwner control)
        =>new(NativeEngineQueryStatus.UnknownKey,0);

    /// <summary>Original Vehicle.GetEngineType522228: unpowered0, generic1,
    /// SteamEngineSpec2. Identity comes from the actual source specification.</summary>
    public NativeEngineQueryResult GetNativeEngineType(TrainVehicle car)
    {
        // Unlike the setting/parameter wrappers,522228 does not consume a
        // shared manager. Missing spec and unpowered spec both return zero.
        if(car.Spec is not {} spec||spec.DccDisabledByte!=0)return NativeEngineQueryResult.Success(0);
        if(!_controlOwners.ContainsKey(car))return new(NativeEngineQueryStatus.MissingOwner,0);
        return NativeEngineQueryResult.Success(spec.Engine?.Kind=="steam-engine"?2:1);
    }

    /// <summary>Original534570 common parameter dispatch. Values remain in
    /// source units; generic89617c rejects unknown keys. The source Steam
    /// controller delegates to its distinct8824a0 override.</summary>
    public NativeEngineQueryResult GetNativeEngineParam(TrainVehicle car,string key)
    {
        if(!CabEngineOwners(car,out var control,out var manager,out _))return new(NativeEngineQueryStatus.MissingOwner,0);
        float value;
        switch(key)
        {
            case "main-reservoir-pressure":value=(float)control.Quantities[0x1b8].Pressure;break;
            case "brake-cylinder-pressure":value=(float)NativeEnginePressure.Maximum(control.Tick.ScriptBrakePressure,control.Quantities[0xb8].Pressure,control.Quantities[0xd8].Pressure);break;
            case "no3-pipe-pressure":value=(float)control.Quantities[0x58].Pressure;break;
            case "brake-pipe-pressure":value=(float)control.Quantities[0x18].Pressure;break;
            case "equaliser-pressure":value=(float)control.Quantities[0x1d8].Pressure;break;
            case "flow":value=(float)control.Tick.PressureFeedback;break;
            case "current-drawn":value=(float)control.Tick.Effort.SmoothedSecondary;break;
            case "wheelslip":value=manager.Damping;break;
            case "thrashing":value=manager.Thrashing;break;
            case "horn":
                if(NativeCabHornQuery is not {} horn)return new(NativeEngineQueryStatus.MissingOwner,0);
                value=horn(car);break;
            case "throttle-notches":value=control.Specification(0x188);break;
            case "max-te":
                if(control.Traction is not {} traction)return new(NativeEngineQueryStatus.MissingOwner,0);
                value=traction.Maximum;break;
            case "current-force":case "applied-force":
                bool applied=key=="applied-force";
                if(control.SharedControls!.Mode==1)
                {var dcc=car.Dynamics?.NativeForce.Pipeline;value=(float)(dcc is null?0:applied?dcc.SourceAppliedForce:dcc.SourceRequestedForce);}
                else if(control.Steam is {} steam)value=(float)(applied?steam.Realistic.PublishedForce:steam.Realistic.RequestedForce);
                else if(control.Motor is {} motor)value=(float)(applied?motor.Physics.PublishedForce:motor.Physics.RequestedForce);
                else return new(NativeEngineQueryStatus.MissingOwner,0);
                break;
            default:
                if(control.Steam is {} steamQuery&&NativeSteamCabEngine.GetParameter(steamQuery,key,out value))break;
                return CabUnknown(control);
        }
        return NativeEngineQueryResult.Success(value);
    }

    /// <summary>Original5349b8 common settings plus generic896428 delegate.</summary>
    public NativeEngineQueryResult GetNativeEngineSetting(TrainVehicle car,string key)
    {
        if(!CabEngineOwners(car,out var control,out var manager,out _))return new(NativeEngineQueryStatus.MissingOwner,0);
        var shared=control.SharedControls!;
        float value;
        switch(key)
        {
            case "throttle":value=control.Specification(0x188)*shared.Input;break;
            case "train-auto-brake":value=shared.Brake.TrainHandle;break;
            case "train-lap-brake":value=shared.Brake.TrainMode;break;
            case "loco-auto-brake":value=shared.Independent;break;
            case "dynamic-brake":value=shared.Brake.DynamicMode;break;
            case "pantograph":value=unchecked((int)manager.Parameter);break;
            case "headlight":value=manager.MemberFlag==0?0:manager.Highbeam==0?.5f:1f;break;
            case "sanding":value=manager.Sanding==0?0:1;break;
            default:
                if(control.Steam is {} steam)
                {if(NativeSteamCabEngine.GetSetting(steam,key,out value))break;return CabUnknown(control);}
                if(key=="reverser"){value=shared.Brake.Reverser;break;}
                if(key=="script-brake-pressure"){value=NativeEnginePressure.ToSetting(control.Tick.ScriptBrakePressure);break;}
                return CabUnknown(control);
        }
        return NativeEngineQueryResult.Success(value);
    }

    /// <summary>Original53fc2c setter dispatch, preserving raw fractions,
    /// source conversion order and each request receiver's own guard. No
    /// permission gate exists in this wrapper. PC-input baselines are separate
    /// application state and prevent unchanged UI mirrors clobbering the stores.</summary>
    public NativeEngineQueryStatus SetNativeEngineSetting(TrainVehicle car,string key,float value)
    {
        if(!CabEngineOwners(car,out var control,out var manager,out var owner))return NativeEngineQueryStatus.MissingOwner;
        var shared=control.SharedControls!;
        switch(key)
        {
            case "throttle":
                shared.Input=value/control.Specification(0x188);
                if(owner is Train powered)
                {
                    if(shared.Input>0)powered.Physics.StartupParkingBrake=false;
                    NativeDesktopControlInputs.AcknowledgeDemand(manager,powered);
                }
                break;
            case "train-auto-brake":shared.Brake.RequestTrainHandle(value);break;
            case "train-lap-brake":shared.Brake.RequestTrainMode(CabTruncate(value));break;
            case "loco-auto-brake":shared.Independent=!(value>0)?0:value>32?32:value;break;
            case "dynamic-brake":shared.Brake.RequestDynamicMode(CabTruncate(value));break;
            case "pantograph":manager.Parameter=unchecked((uint)CabTruncate(value+.5f));break;
            case "headlight":
                SetCabLight(owner,manager,highbeam:true,value>.5f);
                // The source wrapper reloads the manager after the highbeam receiver.
                if(!CabEngineOwners(car,out _,out var current,out var currentOwner))return NativeEngineQueryStatus.MissingOwner;
                SetCabLight(currentOwner,current,highbeam:false,value!=0);
                break;
            case "sanding":
                if(!SetNativeManagerSanding(owner,manager,(byte)(value>.5f?1:0)))return NativeEngineQueryStatus.MissingOwner;
                break;
            case "horn":
                if(NativeCabHornSetter is not {} horn)return NativeEngineQueryStatus.MissingOwner;
                horn(car,value);break;
            default:
                if(control.Steam is {} steam)
                {if(NativeSteamCabEngine.SetSetting(steam,key,value))break;return CabUnknown(control).Status;}
                if(key=="reverser")
                {
                    shared.Brake.RequestReverser(CabTruncate(value));
                    if(owner is Train reversed)NativeDesktopControlInputs.AcknowledgeReverser(manager,reversed);
                    break;
                }
                if(key=="script-brake-pressure"){control.Tick.ScriptBrakePressure=NativeEnginePressure.FromSetting(value);break;}
                return CabUnknown(control).Status;
        }
        return NativeEngineQueryStatus.Success;
    }

    private void SetCabLight(object owner,NativeManagerState state,bool highbeam,bool requested)
    {
        byte value=(byte)(requested?1:0);
        if((highbeam?state.Highbeam:state.MemberFlag)==value)return;
        if(highbeam)state.Highbeam=value;else state.MemberFlag=value;
        IReadOnlyList<TrainVehicle> members=owner is NativeManagerClone clone?clone.Members:
            owner is Train train&&ManagerMembership is {} membership&&membership.Owners.TryGetValue(train,out var roster)?roster.Members.Ordered:
            throw new InvalidDataException("No current source member container for light publication.");
        foreach(var member in members){if(highbeam)member.Highbeam=requested;else member.HeadlightPower=requested;}
    }

    /// <summary>Original5651c8 always writesd0 and posts Train/NotifySanding,
    /// including equal requests. This is the real manager router, not UI mail.</summary>
    private bool SetNativeManagerSanding(object owner,NativeManagerState state,byte value)
    {
        NativePostedMessages? router;uint identity;
        if(owner is NativeManagerClone clone)
        {identity=clone.ManagerIdentity;_cloneMessageRoutersPosted.TryGetValue(clone,out router);}
        else if(owner is Train train)
        {identity=train.NativeIdentity;_messageRoutersPosted.TryGetValue(train,out router);}
        else return false;
        if(router is null)return false;
        state.Sanding=value;
        var sender=new NativePostedMessages.Sender{Identity=identity,Router=router};
        using var token=NativePostedMessages.Create(sender,"Train","NotifySanding",0,0);
        NativePostedMessages.Post(sender,token);
        return true;
    }

    internal void BindNativeCabManagerInputs(Train train)
    {
        train.Physics.SandingRequest=requested=>
        {
            if(!SetNativeManagerSanding(train,train.Physics.EngineControls.Graph.State,(byte)(requested?1:0)))
                throw new InvalidOperationException("Sanding input has no current source manager router.");
        };
    }
}
