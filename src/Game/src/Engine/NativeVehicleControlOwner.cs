namespace TrainzLab.Engine;

/// <summary>Persistent physical control owner. The quantity objects used by the
/// engine tick are the same objects used by both physical peer transfers.
/// Physical links, hose bytes and manager controls have separate identities;
/// callers retain member order and bind the actual body/query services.</summary>
public sealed partial class NativeVehicleControlOwner
{
    public string Id { get; }
    public IReadOnlyDictionary<int,AirReservoir> Quantities { get; }
    public AirReservoir Atmosphere { get; }
    public NativeEngineControlTick Tick { get; }
    public Func<int,float> Specification { get; }
    public NativeEngineControlTick.Controls? SharedControls { get; set; }
    public NativeVehicleControlOwner? Front { get; set; }
    public NativeVehicleControlOwner? Rear { get; set; }
    public byte FrontConnected { get; set; }
    public byte RearConnected { get; set; }
    public byte Flags { get; set; }
    public NativeVehicleAnimationModel? AnimationModel {get;set;}
    public Func<double>? SecondaryPhysicalMass {get;set;}
    public float PipeIntegrity { get; set; }
    public NativeSteamControlOwner? Steam {get=>Tick.Steam;set=>Tick.Steam=value;}
    public NativeRealisticMotorControl? Motor {get=>Tick.Motor;set=>Tick.Motor=value;}
    public NativeVehicleTractionState? Traction {get=>Tick.Traction;set=>Tick.Traction=value;}

    public NativeVehicleControlOwner(string id,IReadOnlyDictionary<int,AirReservoir> quantities,
        AirReservoir atmosphere,NativeDccMomentum impulses,NativeControlEffort effort,
        Func<int,float> specification)
        :this(id,quantities,atmosphere,new NativeEngineControlTick(quantities,atmosphere,impulses,effort),specification) { }
    public NativeVehicleControlOwner(string id,IReadOnlyDictionary<int,AirReservoir> quantities,
        AirReservoir atmosphere,NativeEngineControlTick tick,Func<int,float> specification)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        Id=id;Quantities=quantities;Atmosphere=atmosphere;Specification=specification;
        Tick=tick;
    }

    /// <summary>Original 0x8965a4. This is an oriented receiver: the calling
    /// owner's flow coefficients, integrity and binary32 pressure ratio apply.
    /// Calling each member's front and rear receivers must not be deduplicated.</summary>
    public void Exchange(NativeVehicleControlOwner other,float dt)
    {
        float rated=Specification(0x128),peerRated=other.Specification(0x128);
        if(!(rated>0)||!(peerRated>0))return;
        var pipe=Quantities[0x18];
        if(pipe.Valid&&PipeIntegrity<1f)
            AirReservoir.Flow(pipe,Atmosphere,(1f-PipeIntegrity)*Specification(0xb0),dt);
        double ratio=rated/peerRated;
        // Original order is train pipe, No.3, No.4, then EP (not field order).
        foreach(var (offset,flow) in PipeFlows)
            AirReservoir.Flow(Quantities[offset],other.Quantities[offset],Specification(flow),dt,ratio);
    }
    private static readonly (int Offset,int Flow)[] PipeFlows=
        [(0x18,0x80),(0x58,0x88),(0x78,0x8c),(0x38,0x84)];

    public void Update(float dt,NativeEngineControlTick.Services services,
        Func<NativeVehicleSecondaryControl.Body?> body,Func<double> divisor,
        Action<uint,float> publication,
        Action<string,NativeVehicleControlOwner,NativeVehicleControlOwner?>? dispatch=null)
    {
        var call=_updateCalls.Count==0?new UpdateCall(this):_updateCalls.Pop();
        call.Bind(services,body,divisor,publication,dispatch);
        try { call.Run(dt); }
        finally
        {
            call.Clear();
            // A nested update borrows another bundle, never overwrites this call.
            // Bound retained scratch to normal/shallow reentry; deeper calls still run.
            if(_updateCalls.Count<4)_updateCalls.Push(call);
        }
    }
}
