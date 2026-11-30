namespace TrainzLab.Engine;

public enum NativeSourceScenarioQuitResult83
{ NoMessage, BaseHandled, DifferentTopic, AuthorizationRefused, NoDriverView, CloseRequested }

// Exact visible 412950 receiver control law. Every input/delegate must be
// supplied by its actual native WorldState/DriverView owner. In particular a
// missing producer is not interpreted as an offline or authorized owner.
public static class NativeSourceScenarioQuit83
{
    // The source router has already executed this canonical world's base
    // dispatch once. Consume its typed result, never replay that dispatch.
    public static NativeSourceScenarioQuitResult83 ReceiveCommittedSource(SourceScenarioEffect83 effect,
        uint actualWorldIdentity,uint multiplayerOwnerWord4,byte multiplayerOwnerByteC,
        Action? closeActualDriverViewWindow6c)
    {
        if(effect.Kind!="quit"||actualWorldIdentity is 0 or uint.MaxValue||
           effect.NativeWorldIdentity!=actualWorldIdentity||effect.NativeBaseHandled is not false)
            throw new InvalidDataException("Due source Quit lacks this actual canonical world receiver result.");
        return Receive(true,()=>effect.NativeBaseHandled.Value,"Scenario","Quit",
            multiplayerOwnerWord4,multiplayerOwnerByteC,closeActualDriverViewWindow6c);
    }

    public static NativeSourceScenarioQuitResult83 Receive(bool originalMessagePresent,
        Func<bool> originalBaseReceiver901fcc,string major,string minor,
        uint multiplayerOwnerWord4,byte multiplayerOwnerByteC,
        Action? closeActualDriverViewWindow6c)
    {
        if(!originalMessagePresent)return NativeSourceScenarioQuitResult83.NoMessage;
        ArgumentNullException.ThrowIfNull(originalBaseReceiver901fcc);
        if(originalBaseReceiver901fcc())return NativeSourceScenarioQuitResult83.BaseHandled;
        if(major!="Scenario"||minor!="Quit")return NativeSourceScenarioQuitResult83.DifferentTopic;
        // Actual call1419c0(WorldState+bc0, source0, override1). The two early
        // native guards decide these exact source0 cases; the deny path logs
        // and returns0. This function does not fabricate that native owner.
        if(multiplayerOwnerWord4!=0&&multiplayerOwnerByteC==0)
            return NativeSourceScenarioQuitResult83.AuthorizationRefused;
        if(closeActualDriverViewWindow6c is null)return NativeSourceScenarioQuitResult83.NoDriverView;
        closeActualDriverViewWindow6c();
        return NativeSourceScenarioQuitResult83.CloseRequested;
    }
}
