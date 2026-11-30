namespace TrainzLab.Engine;

/// <summary>Controls object's request stores (0x88164c, 0x881700,
/// 0x881760 and 0x8817ac). Mode numbers are the native raw domain, not
/// TrainBrakeLevel. Pneumatic updates and control ownership are separate.</summary>
public sealed class NativeBrakeControls
{
    // Defaults for these exposed fields from complete constructor 0x8814a8.
    // Other native constructor stores are outside this component's schema.
    private readonly NativeManagerState? state;
    private float trainHandle=5,transitionInput;
    private int trainMode=1,dynamicMode,reverser=1;
    public NativeBrakeControls(NativeManagerState? state=null)=>this.state=state;
    public float TrainHandle { get=>state?.TrainHandle??trainHandle; set{if(state is {} s)s.TrainHandle=value;else trainHandle=value;} }
    public int TrainMode { get=>state is {} s?unchecked((int)s.TrainMode):trainMode; set{if(state is {} s)s.TrainMode=unchecked((uint)value);else trainMode=value;} }
    public int DynamicMode { get=>state is {} s?unchecked((int)s.DynamicMode):dynamicMode; set{if(state is {} s)s.DynamicMode=unchecked((uint)value);else dynamicMode=value;} }
    public int Reverser { get=>state is {} s?unchecked((int)s.Reverser):reverser; set{if(state is {} s)s.Reverser=unchecked((uint)value);else reverser=value;} }
    public float TransitionInput { get=>state?.Demand??transitionInput; set{if(state is {} s)s.Demand=value;else transitionInput=value;} }

    public void RequestTrainHandle(float value)
    {
        // An equal request must retain the current mode, including signed zero.
        if (TrainHandle == value) return;
        if (!(value > 0)) { TrainHandle = 0; TrainMode = 0; return; }
        if (value > 5) { TrainHandle = 5; TrainMode = 3; return; }
        TrainHandle = value;
        TrainMode = value < 1 ? 0 : value <= 2 ? 2 : value <= 3 ? 4 : 3;
    }

    public void RequestTrainMode(int value)
    {
        if (value <= 0) { TrainMode = 0; TrainHandle = 0; return; }
        TrainMode = Math.Min(value, 4);
        TrainHandle = TrainMode switch { 3 => 4, 4 => 3, 2 => 2, _ => 5 };
    }

    public void RequestReverser(int value)
    {
        value = Math.Clamp(value, 0, 2);
        // Actual threshold bits are verified by the original-call probe.
        if (value != 1 && TransitionInput >= ReverserTransitionThreshold) return;
        Reverser = value;
    }

    public void RequestDynamicMode(int value)
    {
        if (TransitionInput > 0) return;
        DynamicMode = Math.Clamp(value, 0, 2);
    }

    public static float ReverserTransitionThreshold => BitConverter.UInt32BitsToSingle(0x3cf5c28f);
}
