namespace TrainzLab.Engine;

public sealed partial class CompiledTriggerRuntime83
{
    public bool NativeBellState83(string nativeTrainKey)=>bellState.GetValueOrDefault(nativeTrainKey);
    public string[] ActiveNativeBells83()=>bellState.Where(row=>row.Value&&row.Key.StartsWith("native-train:",StringComparison.Ordinal))
        .Select(row=>row.Key).ToArray();

    /// <summary>The native Train.SetBellState producer enters the same durable
    /// per-emitter owner as scheduled script bell events. Zero elapsed delivers
    /// the actual native request without advancing physics or the sound clock.</summary>
    public bool ApplyNativeBellDemand83(string nativeTrainKey,bool on)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(!nativeTrainKey.StartsWith("native-train:",StringComparison.Ordinal)||
            !uint.TryParse(nativeTrainKey[13..],out uint identity)||identity is 0 or uint.MaxValue)
            throw new InvalidDataException("Native bell requires an exact native manager identity.");
        if(bellState.TryGetValue(nativeTrainKey,out bool state)&&state==on)return true;
        if(!Enqueue(new(0,CompiledTriggerKind83.Bell,nativeTrainKey,Name:"native-hornspec-bell",
            Gain:1,Loop:true,Stop:!on,DueClock:audioClock,Owner:"Train.SetBellState")))return false;
        Advance(0);
        return bellState.TryGetValue(nativeTrainKey,out bool applied)&&applied==on;
    }
}
