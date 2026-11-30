namespace TrainzLab.Engine;

/// <summary>Original 0x51d8e4 dispatcher. Reloads the current controls after
/// each callback and the rear peer after the front callback. The virtual tick,
/// pneumatic peer update and gated physics receiver keep their owning services.</summary>
public static class NativeVehicleControlDispatch
{
    public static void Update<TControl,TPhysics>(float dt,Func<TControl> controls,
        Action<TControl,float> tick,Func<Func<TControl>?> front,Func<byte> frontConnected,
        Func<Func<TControl>?> rear,Func<byte> rearConnected,
        Action<TControl,float,TControl> peer,Func<byte> flags,
        Func<TPhysics> physics,Action<TControl,TPhysics,float> secondary)
    {
        tick(controls(),dt);
        var neighbor=front();
        if(neighbor is not null && frontConnected()!=0)peer(controls(),dt,neighbor());
        neighbor=rear();
        if(neighbor is not null && rearConnected()!=0)peer(controls(),dt,neighbor());
        if((flags()&4)!=0)secondary(controls(),physics(),dt);
    }
}
