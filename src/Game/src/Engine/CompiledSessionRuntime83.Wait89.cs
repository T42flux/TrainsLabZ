namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    private void BeginDirectWait89(CompiledSessionRuleInstance83 rule,System.Text.Json.JsonElement properties,double clock)
    {
        int time=checked((int)CompiledSessionProperties83.Number(properties,"time"));
        int variation=checked((int)CompiledSessionProperties83.Number(properties,"variation"));
        if(variation<0)throw new InvalidDataException("Negative original Wait variation.");
        // Original WaitTime calls Math.Rand even for [0,0], then i2f/fadd.
        // Keep the shared producer and its call order, not a per-rule generator.
        if(!TypedHost83.TryAuthoredRandomRange((float)-variation,(float)variation,out float offset))
            throw new InvalidDataException("No original RNG producer for authored Wait variation.");
        float duration=offset+(float)time;
        if(!float.IsFinite(duration))throw new InvalidDataException("Invalid original Wait duration.");
        SetDirectTime83(rule,clock,Math.Max(0f,duration),DirectTime83);
    }
}
