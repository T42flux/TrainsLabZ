namespace TrainzLab.Engine;

/// <summary>Manager 0x57ff64..0x5800ec. Query, clock, message construction,
/// enqueue and temporary release retain separate service owners. This does
/// not invent loaded script delivery or production clock/save identities.</summary>
public sealed class NativeManagerTimedNotifications(NativeManagerState? sharedState=null)
{
    private readonly NativeManagerState state=sharedState??new();
    public byte BrakeLight { get=>state.BrakeLight; set=>state.BrakeLight=value; } // +0x200, raw byte rather than bool
    public float BrakeDeadline { get=>state.BrakeDeadline; set=>state.BrakeDeadline=value; } // +0x204
    public float LastDemand { get=>state.LastDemand; set=>state.LastDemand=value; } // +0x1f8
    public float DemandDeadline { get=>state.DemandDeadline; set=>state.DemandDeadline=value; } // +0x1fc
    public float Demand { get=>state.Demand; set=>state.Demand=value; } // +0xc4, shared live control field

    public void Update(Func<bool> reportsBraking, Func<float> clock,
        Func<string,string,bool> create, Action<string> enqueue, Action<string> release)
    {
        byte previous=BrakeLight;
        if(previous!=(reportsBraking()?1:0) && BrakeDeadline<clock())
        {
            // Native XORs the cached raw byte; it does not assign the query.
            BrakeLight=(byte)(previous^1);
            Send("BrakeLightChanged");
            BrakeDeadline=clock()+.3f;
        }
        // Demand is reloaded after the first message; callbacks can change it.
        float demand=Demand;
        float difference=LastDemand-demand;
        if(MathF.Abs(difference)>.001f && DemandDeadline<clock())
        {
            LastDemand=demand;
            Send("ThrottleChanged");
            DemandDeadline=clock()+.3f;
        }

        void Send(string name)
        {
            bool temporary=create("Train",name);
            enqueue(name);
            if(temporary)release(name);
        }
    }
}
