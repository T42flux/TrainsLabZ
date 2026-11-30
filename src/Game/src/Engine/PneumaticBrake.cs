namespace TrainzLab.Engine;

/// <summary>Original reservoir arithmetic (ARM 0x8871ec/0x88736c).
/// Pressure uses the shipped absolute-pressure units; amount = volume * pressure.
/// The original midpoint overflow clamp is retained, including its behaviour
/// for different volumes. Do not substitute a normalized brake animation.</summary>
public sealed class AirReservoir
{
    public double Volume { get; }
    public double Amount { get; set; }
    public double? FixedPressure { get; }
    public bool Valid => FixedPressure is double p ? p > 0 : Volume > 0;
    public double Pressure => FixedPressure ?? (Volume > 0 ? Amount / Volume : PneumaticBrake.Atmosphere);
    public AirReservoir(double volume, double pressure, bool fixedPressure = false)
    { Volume = volume; Amount = volume * pressure; FixedPressure = fixedPressure ? pressure : null; }
    public void SetPressure(double pressure) { if (Volume >= 0) Amount = Volume * pressure; }

    public static void Flow(AirReservoir a, AirReservoir b, double flow, float dt, double ratio = 1)
    {
        // 0x8871ec admits on the two virtual validity queries only. The raw
        // coefficient, elapsed time and pressure ratio reach its arithmetic;
        // adding positivity guards changes the original control receiver.
        if (!a.Valid || !b.Valid) return;
        Transfer(a, b, (b.Pressure * ratio - a.Pressure), flow, dt, ratio);
    }
    public static void Regulate(AirReservoir a, AirReservoir b, double flow, float dt, double target)
    {
        // 0x88736c, like the plain transfer, gates only on the two native
        // validity receivers. Raw finite zero/negative flow and time are
        // arithmetic inputs, not an application admission rule.
        if (!a.Valid || !b.Valid) return;
        double delta = b.Pressure - a.Pressure, bound = 2 * (target - a.Pressure);
        delta = bound > 0 ? Math.Min(delta, bound) : Math.Max(delta, bound);
        Transfer(a, b, delta, flow, dt, 1);
    }
    private static void Transfer(AirReservoir a, AirReservoir b, double delta, double flow, float dt, double ratio)
    {
        double old = a.Pressure;
        double amount = Math.Abs(delta) * delta * flow * 100 * dt;
        if (a.FixedPressure is null && -amount > a.Amount) amount = -a.Amount;
        if (b.FixedPressure is null && amount > b.Amount * ratio) amount = b.Amount * ratio;
        a.Amount += amount; b.Amount -= amount / ratio;
        if (Math.Abs(a.Pressure - old) > Math.Abs(delta * .5))
        { a.SetPressure(old + delta * .5); b.SetPressure((old + delta * .5) / ratio); }
    }
}

/// <summary>CarControls and EngineControls air valves, ported from 0x896c90
/// and 0x8970f0. Pipe connections use each car's authored flow and volume.
/// No3/No4/EP pipes retain their original identities and optional zero volumes.</summary>
public sealed class PneumaticBrake
{
    public const double Atmosphere = .00103341;
    public const double PressurePerPsi = .0000703;
    public static double Psi(double pressure) => (pressure - Atmosphere) / PressurePerPsi;
    public readonly AirReservoir Pipe, Ep, No3, No4, Auxiliary, Cylinder, Independent, Main, Equaliser;
    private readonly AirReservoir _atmosphere = new(-1, Atmosphere, true);
    private readonly AirReservoir _compressor;
    private readonly EngineData? _engine;
    private double _ventedAmount;
    private GameplayEngineControls? carManager;
    private readonly Func<NativeEngineControlTick.Controls?> carControls;
    private readonly Func<int,float> controlSpecification;
    private bool compressorOn;
    private float dccHandle;
    public NativeEngineControlTick? NativeTick { get; private set; }
    public bool CompressorOn { get=>NativeTick is {} t?t.Compressor!=0:compressorOn; set{compressorOn=value;if(NativeTick is {} t)t.Compressor=(byte)(value?1:0);} }
    public float DccHandle { get=>NativeTick?.Handle??dccHandle; set{dccHandle=value;if(NativeTick is {} t)t.Handle=value;} }
    public IReadOnlyDictionary<int,AirReservoir> NativeQuantities { get; }
    public AirReservoir NativeAtmosphere => _atmosphere;
    /// <summary>The car's authored specification as the control tick reads it. The same
    /// reader feeds the car valves; exposing it lets a control owner share the exact
    /// owner rather than reconstruct a second one.</summary>
    public float Specification(int offset) => controlSpecification(offset);
    // These are the normal reservoir objects, not reconstructed replay copies.
    public NativeEngineControlTick BindNativeControl(GameplayNativeForce force)
    {
        if(NativeTick is {} bound)
        {
            if(!ReferenceEquals(bound.Impulses,force.Pipeline.Motion)||!ReferenceEquals(bound.Effort,force.Effort))
                throw new InvalidOperationException("Air and force ownership changed without rebinding.");
            return bound;
        }
        // Application initialization policy: enabled compressor power, existing
        // saved handle/compressor. Constructor/loader producer parity is separate.
        return NativeTick=new(NativeQuantities,_atmosphere,force.Pipeline.Motion,force.Effort)
            {Handle=dccHandle,Compressor=(byte)(compressorOn?1:0),CompressorPower=1};
    }
    public void UpdateComplete(NativeEngineControlTick tick,float dt,NativeEngineControlTick.Services services)
    {
        if(!ReferenceEquals(tick,NativeTick))throw new ArgumentException("Foreign air control owner.");
        _ventedAmount=0;
        double oldVent=_atmosphere.Amount,oldMain=Main.Amount;
        tick.Update(dt,services);
        VentActivity=(float)Math.Max(0,_atmosphere.Amount-oldVent)/Math.Max(dt,1e-6f);
        CompressorActivity=(float)Math.Max(0,Main.Amount-oldMain)/Math.Max(dt,1e-6f);
    }
    public void UpdateCarControls(GameplayNativeForce force,GameplayEngineControls manager,float dt)
    {
        carManager=manager;var tick=BindNativeControl(force);_ventedAmount=0;
        double before=_atmosphere.Amount;
        tick.UpdateCarValves(dt,carControls,controlSpecification);
        VentActivity=(float)Math.Max(0,_atmosphere.Amount-before)/Math.Max(dt,1e-6f);
    }
    // Native CarControls +0x160 is per-car state; script, break and repair
    // producers operate on the same field used by adjacent pipe connections.
    public float PipeIntegrity { get; private set; } = 1;
    public bool TrySetPipeIntegrity(float value, bool permissionActive = false, bool authorisedClient = false)
    {
        if (permissionActive && !authorisedClient) return false;
        PipeIntegrity = value;
        return true;
    }
    public void OnCouplerBreakage() => PipeIntegrity = 0;
    public void OnCouplerRepair() => PipeIntegrity = 1;
    public float VentActivity { get; private set; }
    public float CompressorActivity { get; private set; }
    public double CylinderPsi => Math.Max(0, Psi(Math.Max(Cylinder.Pressure, Independent.Pressure)));
    public PneumaticBrake(EngineData? engine)
    {
        _engine = engine;
        carControls=()=>carManager?.Controls;
        controlSpecification=offset=>_engine is {} e?GameplayControlSpecification.Read(e,offset):0;
        AirReservoir Make(string volume, string start) => new(V(volume), P(start, Atmosphere));
        Pipe = Make("trainbrakepipe", "trainbrakepipe_start");
        Ep = Make("epreservoir", "epreservoirpipe_start");
        No3 = Make("no3pipe", "no3pipe_start"); No4 = Make("no4pipe", "no4pipe_start");
        Auxiliary = Make("auxreservoir", "auxreservoir_start");
        Cylinder = Make("autobrakecylinder", "autobrakecylinder_start");
        Independent = Make("independantbrakecylinder", "independantbrakecylinder_start");
        Main = Make("mainreservoir", "mainreservoir_start"); Equaliser = Make("equaliser", "equaliser_start");
        _compressor = new(0, P("compressor"), true);
        NativeQuantities=new Dictionary<int,AirReservoir>{[0x18]=Pipe,[0x38]=Ep,[0x58]=No3,[0x78]=No4,
            [0x98]=Auxiliary,[0xb8]=Cylinder,[0xd8]=Independent,[0x168]=_compressor,[0x1b8]=Main,[0x1d8]=Equaliser};
    }
    private double V(string key) => _engine?.Volumes.GetValueOrDefault(key) ?? 0;
    private double P(string key, double fallback = 0) => _engine?.Pressures.GetValueOrDefault(key, (float)fallback) ?? fallback;
    private double F(string key) => _engine?.Flowsizes.GetValueOrDefault(key) ?? 0;
    private void Flow(AirReservoir a, AirReservoir b, string key, float dt, double ratio = 1)
    {
        double before = a.Amount;
        AirReservoir.Flow(a, b, F(key), dt, ratio);
        if (ReferenceEquals(b, _atmosphere)) _ventedAmount += Math.Max(0, before-a.Amount);
    }
    private void Reg(AirReservoir a, AirReservoir b, string key, float dt, double target)
    {
        double before = a.Amount;
        AirReservoir.Regulate(a, b, F(key), dt, target);
        if (ReferenceEquals(b, _atmosphere)) _ventedAmount += Math.Max(0, before-a.Amount);
    }
    public void Connect(PneumaticBrake next, float dt) => Connect(next, dt, PipeIntegrity);
    public void Connect(PneumaticBrake next, float dt, float pipeIntegrity)
    {
        // Native CarControls 0x8965a4 gates every connection on both rated
        // brake-pipe pressures, then divides those binary32 values before
        // passing the ratio to each pipe's reservoir transfer. This matters
        // when connected vehicles have different authored pressure classes.
        float rated = (float)P("brakepipe"), nextRated = (float)next.P("brakepipe");
        if (!(rated > 0) || !(nextRated > 0)) return;
        // Native CarControls +0x160 defaults to 1. Below 1 it vents this
        // car's pipe before the adjacent transfers, rather than scaling
        // their flow. Subtraction and authored-flow multiplication are float.
        if (Pipe.Valid && pipeIntegrity < 1)
        {
            float ventFlow = (1 - pipeIntegrity) * (float)F("equaliserventemergency");
            double before = Pipe.Amount;
            AirReservoir.Flow(Pipe, _atmosphere, ventFlow, dt);
            double vented=Math.Max(0,before-Pipe.Amount);
            _ventedAmount+=vented;
            VentActivity+=(float)vented/Math.Max(dt,1e-6f);
        }
        double ratio = rated / nextRated;
        Flow(Pipe, next.Pipe, "trainbrakepipe", dt, ratio);
        Flow(No3, next.No3, "no3pipe", dt, ratio);
        Flow(No4, next.No4, "no4pipe", dt, ratio);
        Flow(Ep, next.Ep, "epreservoir", dt, ratio);
    }
    public void Update(TrainPhysicsState controls, bool powered, float dt)
        => UpdateNative(controls, Math.Clamp(controls.IndependentBrake, 0, 1) * 32,
            powered, dt);

    // HUD traincontrolshudlib.gs sends 32*(1-slider4); our normalized input
    // increases with application, so its raw native domain is 32*input.
    internal void UpdateNative(TrainPhysicsState controls, float independentRaw,
        bool powered, float dt, int epSelector = 0, int epPosition = 1)
    {
        _ventedAmount = 0;
        if (powered) EngineValves(controls, independentRaw, dt);
        CarValves(dt, epSelector, epPosition);
        if (powered) CompressorValves(dt);
        VentActivity = (float)_ventedAmount / Math.Max(dt, 1e-6f);
    }
    internal void CarValves(float dt, int epSelector = 0, int epPosition = 1)
    {
        const double threshold = 1.01;
        // ca06e8: positions 0/1 suppress ordinary release; only 0 transfers EP.
        bool suppressVent = epSelector == 1 && epPosition is 0 or 1;
        bool transferEp = epSelector == 1 && epPosition == 0;
        if (No4.Pressure > 2 * Atmosphere)
        {
            if (Cylinder.Pressure > No3.Pressure * threshold)
                Flow(Cylinder, _atmosphere, "auxreservoirvent", dt);
            else Flow(Cylinder, No3, "auxreservoir_no3", dt);
        }
        else if (Pipe.Pressure > Auxiliary.Pressure * threshold)
        {
            Flow(Auxiliary, Pipe, "auxreservoir_trainbrakepipe", dt);
            if (No3.Pressure < Cylinder.Pressure && !suppressVent)
                Flow(Cylinder, _atmosphere, "autobrakecylindervent", dt);
        }
        else if (Auxiliary.Pressure > Pipe.Pressure * threshold)
        {
            Reg(Auxiliary, Cylinder, "auxreservoir_autobrakecylinder", dt, Pipe.Pressure);
            if (epSelector == 1)
                Flow(Cylinder, _atmosphere, "autobrakecylindervent", dt);
        }
        if (No3.Pressure > Independent.Pressure * threshold)
            Reg(Independent, No3, "no3pipe_autobrakecylinder", dt, No3.Pressure);
        else if (Independent.Pressure > No3.Pressure * threshold)
            Reg(Independent, _atmosphere, "autobrakecylindervent", dt, No3.Pressure);
        if (transferEp) Flow(Ep, Cylinder, "epreservoirpipe_autobrakecylinder", dt);
        if (epSelector == 1 && epPosition == 2)
            Flow(Cylinder, _atmosphere, "autobrakecylindervent", dt * 5);
    }
    private void EngineValves(TrainPhysicsState c, float independentRaw, float dt)
    {
        var trainBrake=c.DccAutomaticBrake ?? c.TrainBrake;
        // Automatic brake positions: release, initial..full, handle off, emergency.
        // The public discrete full handle maps to native position 2, not handle off (3).
        if (Equaliser.Valid)
        {
            if (trainBrake == TrainBrakeLevel.Release)
            {
                if (Equaliser.Pressure < P("brakepipe")) Flow(Equaliser, Main, "equaliser_mainreservoir", dt);
            }
            else if (trainBrake == TrainBrakeLevel.Emergency)
                Flow(Equaliser, _atmosphere, "equaliserventemergency", dt);
            else
            {
                float fraction = trainBrake == TrainBrakeLevel.Initial ? 0 : trainBrake == TrainBrakeLevel.Partial ? .5f : 1;
                // 0x89786c..74 performs float subtraction/multiply/add before
                // converting the target to double for reservoir comparison.
                float initial = (float)P("brakeinitial");
                float difference = (float)P("brakefull") - initial;
                double target = initial + difference * fraction;
                if (Equaliser.Pressure > target) Flow(Equaliser, _atmosphere, "equaliservent", dt);
            }
        }
        if (No3.Valid)
        {
            double target = (int)independentRaw == 0 ? Atmosphere :
                (float)(independentRaw * (float)P("indbrakefull")) * .03125f;
            if (No3.Pressure * 1.01 < target) Flow(No3, Main, "no3pipe_mainreservoir", dt);
            else if (No3.Pressure > target * 1.01) Flow(No3, _atmosphere, "no3pipevent", dt);
        }
        if (Equaliser.Valid)
        {
            if (Equaliser.Pressure > Pipe.Pressure * 1.01) Flow(Pipe, Main, "trainbrakepipe_reservoir", dt);
            else if (Pipe.Pressure > Equaliser.Pressure * 1.01) Flow(Pipe, _atmosphere, "trainbrakepipevent", dt);
        }
        if (Ep.Valid) Flow(Main, Ep, "mainreservoir_ep", dt);
    }
    private void CompressorValves(float dt)
    {
        double previousMain = Main.Amount;
        bool wasOn = CompressorOn;
        if (Main.Valid)
        {
            // Original 130/140 psi compressor hysteresis (0x8976f8/0x897440).
            if (Main.Pressure < Atmosphere + 130 * PressurePerPsi) CompressorOn = true;
            if (Main.Pressure > Atmosphere + 140 * PressurePerPsi) CompressorOn = false;
            // Starting the compressor changes its state this step; the native
            // body first transfers air on the following update.
            if (wasOn) Flow(_compressor, Main, "compressor", dt);
        }
        CompressorActivity = (float)Math.Max(0, Main.Amount - previousMain) / Math.Max(dt, 1e-6f);
        AirReservoir.Flow(No4, _atmosphere, 1, dt);
    }
    public double BrakeForceN(float brakeRatio) => Math.Max(0, CylinderPsi) * brakeRatio / 50 * .3 * 907.2 / 91.2 * .474;
    public double[] Capture() => new[] { Pipe.Amount, Ep.Amount, No3.Amount, No4.Amount, Auxiliary.Amount,
        Cylinder.Amount, Independent.Amount, Main.Amount, Equaliser.Amount, CompressorOn ? 1d : 0d, DccHandle, PipeIntegrity };
    public void Restore(double[] state)
    {
        AirReservoir[] reservoirs = { Pipe, Ep, No3, No4, Auxiliary, Cylinder, Independent, Main, Equaliser };
        for (int i = 0; i < reservoirs.Length; i++) reservoirs[i].Amount = state[i];
        CompressorOn = state[9] != 0; DccHandle = (float)state[10];
        // Earlier port snapshots contain eleven values and predate this field.
        PipeIntegrity = state.Length >= 12 ? (float)state[11] : 1;
    }
}
