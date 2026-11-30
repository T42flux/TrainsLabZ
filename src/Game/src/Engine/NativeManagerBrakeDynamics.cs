namespace TrainzLab.Engine;

/// <summary>0x563788 braking-state query, 0x569428 grade-weighted member mass
/// and 0x563828 stopping-distance estimate. Raw owner domains and original
/// arithmetic are retained. These queries do not replace pneumatic physics,
/// train-control authority, or production coordinate/grade ownership.</summary>
public sealed class NativeManagerBrakeDynamics(NativeManagerState? sharedState=null)
{
    private readonly NativeManagerState state=sharedState??new();
    public uint PhysicsMode { get=>state.Mode; set=>state.Mode=value; } // +0xd8
    public float TrainBrakeHandle { get=>state.TrainHandle; set=>state.TrainHandle=value; } // +0xa4
    public uint DynamicBrakeMode { get=>state.DynamicMode; set=>state.DynamicMode=value; } // +0xac
    public float AuxiliaryBrakeInput { get=>state.AuxiliaryInput; set=>state.AuxiliaryInput=value; } // +0xb0
    public float DccDemand { get=>state.Demand; set=>state.Demand=value; } // +0xc4
    public byte Stop { get=>state.Stop; set=>state.Stop=value; } // +0x1ec
    public byte Hold { get=>state.Hold; set=>state.Hold=value; } // +0xdc
    public byte Extra { get=>state.ExtraBrake; set=>state.ExtraBrake=value; } // +0x238: caller's raw auxiliary flag
    public double WeightedMass { get=>state.WeightedMass; private set=>state.WeightedMass=value; } // +0x230
    public readonly record struct Vehicle(uint Identity,float Grade,byte Reversed,double Mass);
    public Action<string,uint>? ObserveGetter { get; set; }

    public bool ReportsBraking()
    {
        if(PhysicsMode!=1)
            return TrainBrakeHandle>=1f||AuxiliaryBrakeInput>.001f||DynamicBrakeMode==2;
        return Stop!=0||Hold!=0||Extra!=0||MathF.Abs(DccDemand)<.01f;
    }

    public void UpdateWeightedMass(IReadOnlyList<Vehicle> members,uint declaredCount)
    {
        WeightedMass=0;
        foreach(var vehicle in members)
        {
            ObserveGetter?.Invoke("grade",vehicle.Identity);
            double grade=vehicle.Grade;
            ObserveGetter?.Invoke("orientation",vehicle.Identity);
            // 0x51dfd4 returns reversed XOR 1 as a uint; only raw byte 1
            // yields zero at the consumer's equality gate.
            if(vehicle.Reversed==1)grade=-grade;
            double contribution=grade*-.5;
            double weight=1+contribution;
            if(weight<.5)weight=.5;
            if(weight>2)weight=2;
            double weighted=weight*vehicle.Mass;
            WeightedMass+=weighted;
        }
        if(declaredCount!=0)WeightedMass/=(double)declaredCount;
    }

    // Same numerical schedule as the public provider API; the manager's private
    // synchronous snapshot cannot escape or be overwritten by a reentrant pass.
    internal void UpdateWeightedMassSpan(ReadOnlySpan<Vehicle> members,uint declaredCount)
    {
        WeightedMass=0;
        foreach(var vehicle in members)
        {
            ObserveGetter?.Invoke("grade",vehicle.Identity);
            double grade=vehicle.Grade;
            ObserveGetter?.Invoke("orientation",vehicle.Identity);
            if(vehicle.Reversed==1)grade=-grade;
            double contribution=grade*-.5;
            double weight=1+contribution;
            if(weight<.5)weight=.5;
            if(weight>2)weight=2;
            double weighted=weight*vehicle.Mass;
            WeightedMass+=weighted;
        }
        if(declaredCount!=0)WeightedMass/=(double)declaredCount;
    }

    public float StoppingDistance(float signedSpeed)
    {
        float speed=MathF.Abs(signedSpeed);
        // ARM LS does not take the low-speed branch for an unordered input.
        if(speed<=.001f)return 0;
        if(speed<=1f)speed=1;
        double denominator=.5;
        if(WeightedMass>500000d)
        {
            double ratio=WeightedMass/500000d;
            denominator=.5/ratio;
        }
        float linear=speed*1.5f;
        float square=speed*speed;
        double numerator=(double)square*.5;
        float braking=(float)(numerator/denominator);
        return braking+linear;
    }
}
