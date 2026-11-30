namespace TrainzLab.Engine;

/// <summary>Original Train565038 / Track60ff20 signed priority clamps;
/// constructor569c30/610bf8 both initialize2. Permission is checked by the
/// native client owner before the Train wrapper reaches its clamp/store.</summary>
public static class NativeTrainPriorityNumber
{
    public const uint Default=2;
    public static uint Clamp(int value)=>(uint)(value<1?1:value>3?3:value);
}
