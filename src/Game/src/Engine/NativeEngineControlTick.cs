namespace TrainzLab.Engine;

/// <summary>Original 0x8970f0 control tick, including 0x896c90 car valves.
/// Quantity objects are shared with the caller; physics and library power remain
/// required owning services. This component does not invent per-car authority.</summary>
public sealed class NativeEngineControlTick
{
    public sealed class Controls
    {
        private readonly NativeManagerState? state;
        private float independent,auxiliaryTimestamp;
        private uint epSelector,epPosition,mode;
        public Controls(NativeManagerState? state=null){this.state=state;Brake=new(state);}
        public NativeBrakeControls Brake { get; }
        public float TrainHandle { get=>Brake.TrainHandle; set=>Brake.TrainHandle=value; }
        public float Input { get=>Brake.TransitionInput; set=>Brake.TransitionInput=value; }
        public float Independent { get=>state?.AuxiliaryInput??independent;set{if(state is {} s)s.AuxiliaryInput=value;else independent=value;} }
        public float AuxiliaryTimestamp { get=>state?.AuxiliaryTimestamp??auxiliaryTimestamp;set{if(state is {} s)s.AuxiliaryTimestamp=value;else auxiliaryTimestamp=value;} }
        public uint EpSelector { get=>state?.EpSelector??epSelector;set{if(state is {} s)s.EpSelector=value;else epSelector=value;} }
        public uint EpPosition { get=>state?.EpPosition??epPosition;set{if(state is {} s)s.EpPosition=value;else epPosition=value;} }
        public uint Mode { get=>state?.Mode??mode;set{if(state is {} s)s.Mode=value;else mode=value;} }
    }
    public sealed class Services
    {
        public required Func<double> Grade { get; init; }
        public required Func<bool> PhysicsPresent { get; init; }
        public required Action<float,double> PhysicsGrade { get; init; }
        public required Action PhysicsResistance { get; init; }
        public required Action<float> PhysicsControl { get; init; }
        public required Action<double> PhysicsApplyResistance { get; init; }
        public required Func<Controls?> SharedControls { get; init; }
        public required Func<int,float> Specification { get; init; }
        public required Func<float,float,float> Power { get; init; }
        public required Func<float> Clock { get; init; }
    }
    private readonly IReadOnlyDictionary<int,AirReservoir> quantities;
    private readonly AirReservoir atmosphere;
    public NativeDccMomentum Impulses { get; }
    public NativeControlEffort Effort { get; }
    public float Activity { get; set; }
    public float Handle { get; set; }
    public double PressureFeedback { get; set; }
    public byte Compressor { get; set; }
    public float CompressorPower { get; set; }
    /// <summary>Original control+158 double, independent from compressor
    /// byte+238/power+23c. The script setting and physical pressure query alias it.</summary>
    public double ScriptBrakePressure {get;set;}
    private NativeSteamControlOwner? steam;
    private NativeSteamControlOwner.Snapshot? pendingSteam;
    public NativeSteamControlOwner? Steam
    {
        get=>steam;
        set
        {
            if(value is not null&&pendingSteam is {} state){value.Restore(state);pendingSteam=null;}
            steam=value;
        }
    }
    private NativeRealisticMotorControl? motor;
    private NativeRealisticMotorControl.Snapshot? pendingMotor;
    public NativeRealisticMotorControl? Motor
    {
        get=>motor;
        set
        {
            if(value is not null&&pendingMotor is {} saved){value.Restore(saved);pendingMotor=null;}
            motor=value;
        }
    }
    private AirReservoir Q(int offset)=>quantities[offset];
    private NativeVehicleTractionState? traction;
    private NativeVehicleTractionState.Snapshot? pendingTraction;
    public NativeVehicleTractionState? Traction
    {
        get=>traction;
        set
        {
            if(value is not null&&pendingTraction is {} saved){value.Restore(saved);pendingTraction=null;}
            traction=value;
        }
    }
    public NativeEngineControlTick(IReadOnlyDictionary<int,AirReservoir> quantities,
        AirReservoir atmosphere,NativeDccMomentum impulses,NativeControlEffort effort)
    {this.quantities=quantities;this.atmosphere=atmosphere;Impulses=impulses;Effort=effort;}
    public Snapshot Capture()=>new(){Activity=Activity,Handle=Handle,PressureFeedback=PressureFeedback,Compressor=Compressor,CompressorPower=CompressorPower,ScriptBrakePressure=ScriptBrakePressure,SupplyAmount=Q(0x168).Amount,AtmosphereAmount=atmosphere.Amount,Steam=Steam?.Capture()??pendingSteam,Motor=Motor?.Capture()??pendingMotor,Traction=Traction?.Capture()??pendingTraction};
    public void Restore(Snapshot s)
    {
        if(!s.Valid())throw new InvalidDataException("Invalid saved engine control tick.");
        if(s.Steam is {} steamState)Steam?.ValidateContinuation98(steamState);
        if(s.Traction is {} tractionState)Traction?.ValidateContinuation98(tractionState);
        Activity=s.Activity;Handle=s.Handle;PressureFeedback=s.PressureFeedback;Compressor=s.Compressor;CompressorPower=s.CompressorPower;Q(0x168).Amount=s.SupplyAmount;atmosphere.Amount=s.AtmosphereAmount;
        ScriptBrakePressure=s.ScriptBrakePressure??s.Steam?.MinimumBrakePressure??0;
        pendingSteam=Steam is null?s.Steam:null;
        pendingMotor=Motor is null?s.Motor:null;
        pendingTraction=Traction is null?s.Traction:null;
        if(s.Steam is {} state)Steam?.Restore(state);
        if(s.Motor is {} saved)Motor?.Restore(saved);
        if(s.Traction is {} contact)Traction?.Restore(contact);
    }
    public sealed class Snapshot
    {
        public int Version {get;set;}=1;
        public float Activity {get;set;}
        public float Handle {get;set;}
        public double PressureFeedback {get;set;}
        public byte Compressor {get;set;}
        public float CompressorPower {get;set;}=1;
        public double? ScriptBrakePressure {get;set;}
        public double SupplyAmount {get;set;}
        public double AtmosphereAmount {get;set;}
        public NativeSteamControlOwner.Snapshot? Steam {get;set;}
        public NativeRealisticMotorControl.Snapshot? Motor {get;set;}
        public NativeVehicleTractionState.Snapshot? Traction {get;set;}
        private bool TractionAliasesMatch()
        {
            if(Traction is not {} t)return true;
            static bool Same(float a,float b)=>BitConverter.SingleToUInt32Bits(a)==BitConverter.SingleToUInt32Bits(b);
            return (Steam is null||Steam.Contact.Length==4&&Same(Steam.Contact[0],t.Normal)&&Same(Steam.Contact[1],t.Sanded)&&Same(Steam.Contact[2],t.Slip)&&Same(Steam.Contact[3],t.Momentum))&&
                (Motor is null||Same(Motor.ContactSanded,t.Sanded)&&Same(Motor.SlipFactor,t.Slip));
        }
        public bool Valid()=>Version==1&&float.IsFinite(Activity)&&float.IsFinite(Handle)&&double.IsFinite(PressureFeedback)&&float.IsFinite(CompressorPower)&&(ScriptBrakePressure is null||double.IsFinite(ScriptBrakePressure.Value))&&(ScriptBrakePressure is null||Steam is null||BitConverter.DoubleToUInt64Bits(ScriptBrakePressure.Value)==BitConverter.DoubleToUInt64Bits(Steam.MinimumBrakePressure))&&double.IsFinite(SupplyAmount)&&double.IsFinite(AtmosphereAmount)&&(Steam?.Valid()??true)&&(Motor?.Valid()??true)&&(Traction?.Valid()??true)&&TractionAliasesMatch();
    }
    private static int Truncate(float value)=>float.IsNaN(value)?0:value>=2147483648f?int.MaxValue:value<=-2147483648f?int.MinValue:(int)value;
    private static readonly double LowerThreshold=BitConverter.UInt64BitsToDouble(0x3ff028f5c0000000);
    private void Flow(int a,int b,double coefficient,float dt)
        =>AirReservoir.Flow(Q(a),b==0?atmosphere:Q(b),coefficient,dt);
    private void Regulate(int a,int b,double coefficient,float dt,double target)
        =>AirReservoir.Regulate(Q(a),b==0?atmosphere:Q(b),coefficient,dt,target);

    public void Update(float dt,Services s)
    {
        double previousMain=Q(0x1b8).Pressure;
        double grade=s.Grade();
        if(s.PhysicsPresent())s.PhysicsGrade(dt,grade);
        if(s.PhysicsPresent())s.PhysicsResistance();
        if(s.PhysicsPresent())
        {
            s.PhysicsControl(dt);
            if(s.PhysicsPresent())s.PhysicsApplyResistance(dt);
        }
        Activity*=.9f;
        if(s.SharedControls() is { } controls)
        {
            if(Q(0x1d8).Valid)
            {
                switch(Truncate(controls.TrainHandle))
                {
                    case 0:
                        if(Q(0x1d8).Pressure<s.Specification(0x128))
                        {Flow(0x1d8,0x1b8,s.Specification(0xa4),dt);Activity+=.1f;}
                        break;
                    case 1:
                        float initial=s.Specification(0x12c);
                        float difference=s.Specification(0x130)-initial;
                        double target=initial+difference*(controls.TrainHandle-1f);
                        if(Q(0x1d8).Pressure>target)
                        {Flow(0x1d8,0,s.Specification(0xa8),dt);Activity+=.1f;}
                        break;
                    case 2:
                        if(Q(0x1d8).Pressure>s.Specification(0x130))
                        {Flow(0x1d8,0,s.Specification(0xa8),dt);Activity+=.1f;}
                        break;
                    case 3:Flow(0x1d8,0,s.Specification(0xac),dt);break;
                    case 4:Flow(0x1d8,0,s.Specification(0xb0),dt);break;
                }
            }
            if(Q(0x58).Valid)
            {
                float raw=s.SharedControls()!.Independent;
                double target=Truncate(raw)==0?14.7*PneumaticBrake.PressurePerPsi:
                    (double)((raw*s.Specification(0x134))*.03125f);
                if(Q(0x58).Pressure*LowerThreshold<target)Flow(0x58,0x1b8,s.Specification(0xb8),dt);
                else if(target*LowerThreshold<Q(0x58).Pressure)Flow(0x58,0,s.Specification(0xb4),dt);
            }
        }
        if(Q(0x1d8).Valid)
        {
            if(Q(0x1d8).Pressure>Q(0x18).Pressure*LowerThreshold)Flow(0x18,0x1b8,s.Specification(0xc0),dt);
            else if(Q(0x18).Pressure>Q(0x1d8).Pressure*1.01)Flow(0x18,0,s.Specification(0xc4),dt);
        }
        if(Q(0x38).Valid)Flow(0x1b8,0x38,s.Specification(0xd0),dt);
        controls=s.SharedControls()??throw new InvalidOperationException("Original control-manager owner required by handle and base-car consumers.");
        float rate=s.Specification(0x1f4);
        if(controls.Mode==1&&rate<=.1f)rate=.1f;
        float previous=Handle;
        float delta=controls.Input-previous;
        float blend=1f-s.Power(1f-rate,dt/.03f);
        if(!(blend<1f))blend=1f;
        Handle=previous+delta*blend;
        Effort.Publish(Impulses,dt);
        UpdateCarValves(dt,s.SharedControls,s.Specification);
        if(dt>BitConverter.UInt32BitsToSingle(0x38d1b717))
            PressureFeedback=((previousMain-Q(0x1b8).Pressure)/(double)dt)*.2+PressureFeedback*.8;
        if(Q(0x1b8).Valid)
        {
            if(Compressor!=0)
            {
                if(Q(0x1b8).Pressure>PneumaticBrake.Atmosphere+140*PneumaticBrake.PressurePerPsi)Compressor=0;
                float coefficient=s.Specification(0xbc)*CompressorPower;
                Flow(0x168,0x1b8,coefficient,dt);
            }
            else if(Q(0x1b8).Pressure<PneumaticBrake.Atmosphere+130*PneumaticBrake.PressurePerPsi)Compressor=1;
        }
        if(s.Clock()-s.SharedControls()!.AuxiliaryTimestamp<1f)Flow(0x168,0x78,1d,dt);
        AirReservoir.Flow(atmosphere,Q(0x78),1d,dt);
    }

    /// <summary>Original 896c90 base-car receiver; the unpowered caller uses
    /// the same actual shared manager and quantity/specification owners.</summary>
    public void UpdateCarValves(float dt,Func<Controls?> sharedControls,Func<int,float> specification)
    {
        var controls=sharedControls();
        bool suppressVent=controls is {EpSelector:1,EpPosition:0 or 1};
        bool epTransfer=controls is {EpSelector:1,EpPosition:0};
        double ambient=14.7*PneumaticBrake.PressurePerPsi;
        if(Q(0x78).Pressure>ambient+ambient)
        {
            if(Q(0xb8).Pressure>Q(0x58).Pressure*1.01)Flow(0xb8,0,specification(0x90),dt);
            else Flow(0xb8,0x58,specification(0x94),dt);
        }
        else if(Q(0x18).Pressure>Q(0x98).Pressure*1.01)
        {
            Flow(0x98,0x18,specification(0x98),dt);
            if(Q(0x58).Pressure<Q(0xb8).Pressure&&!suppressVent)Flow(0xb8,0,specification(0x9c),dt);
        }
        else if(Q(0x98).Pressure>Q(0x18).Pressure*1.01)
        {
            Regulate(0x98,0xb8,specification(0xa0),dt,Q(0x18).Pressure);
            if(sharedControls()!.EpSelector==1)Flow(0xb8,0,specification(0x9c),dt);
        }
        if(Q(0x58).Pressure>Q(0xd8).Pressure*1.01)
            Regulate(0xd8,0x58,specification(0xc8),dt,Q(0x58).Pressure);
        else if(Q(0xd8).Pressure>Q(0x58).Pressure*1.01)
            Regulate(0xd8,0,specification(0x9c),dt,Q(0x58).Pressure);
        if(epTransfer)Flow(0x38,0xb8,specification(0xcc),dt);
        if(sharedControls() is {EpSelector:1,EpPosition:2})Flow(0xb8,0,specification(0x9c),dt*5f);
    }
}
