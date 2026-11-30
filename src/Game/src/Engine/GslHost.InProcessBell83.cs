using System.Globalization;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public string[] ActiveInProcessBells83()=>compiledTriggers83?.ActiveNativeBells83()??[];
    public void RetireInProcessBell83(string source)
    {
        if(!IsInProcess83||!source.StartsWith("native-train:",StringComparison.Ordinal)||
            !uint.TryParse(source[13..],out uint identity)||NativeServiceWorld is not{}world)
            throw new InvalidDataException("Invalid retired native bell identity.");
        if(world.NativeWorld is{}native&&native.Managers.SelectMany(m=>m.Members).Any(c=>world.NativeManagerIdentityOf(c)==identity))
            throw new InvalidOperationException("A current manager is not a retired bell owner.");
        if(compiledTriggers83?.ApplyNativeBellDemand83(source,false)!=true)
            throw new InvalidOperationException("Retired native bell was not stopped.");
    }
    public bool InProcessBellState83(uint manager)=>compiledTriggers83?.NativeBellState83(
        "native-train:"+manager.ToString(CultureInfo.InvariantCulture))??false;

    public void SetInProcessBellState83(uint manager,bool on)
    {
        if(!IsInProcess83||!Available||NativeServiceWorld is not{NativeWorld:not null}world)
            throw new InvalidOperationException("Native bell requires the actual in-process world.");
        _=world.ResolveNativePriorityManager(manager);
        var owner=compiledTriggers83??throw new InvalidOperationException("The actual native trigger/audio owner is not attached.");
        if(!owner.ApplyNativeBellDemand83("native-train:"+manager.ToString(CultureInfo.InvariantCulture),on))
            throw new InvalidOperationException("The actual native bell request was not applied.");
    }
}
