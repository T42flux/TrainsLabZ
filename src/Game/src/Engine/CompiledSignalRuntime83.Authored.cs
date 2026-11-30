namespace TrainzLab.Engine;

public sealed partial class CompiledSignalRuntime83
{
    /// <summary>Original SetSignalStateEx's retained pending-state store. -1
    /// restores automatic scheduling; a nonnegative command keeps its aspect
    /// until the next explicit authored change.</summary>
    internal void ApplyAuthoredState83(GslHost host,int index,int state,string reason)
    {
        if(!byIndex.TryGetValue(index,out var slot)||slot.Config is null)
            throw new InvalidDataException("Authored signal is not one current compiled signal owner.");
        if(state< -1)throw new InvalidDataException("Invalid authored extended signal state.");
        slot.Schedule.Pending=state;
        if(state==-1){slot.DirtyWord|=1;return;}
        LoadCommitted(slot,CompiledSignalDecision83.Of(state,reason),new());
        slot.Schedule.Pending=state;
        host.ApplyCompiledSignalFrame83(slots.Select(s=>new GslSignalState{Index=s.Index,State=s.CurrentState,
            Decided=s.Decided,Lit=s.Lit,Reason=s.Reason,Color=s.Colour,NativeLampEnabled83=s.NativeLampEnabled}).ToArray(),
            host.NativeSignalSchedules,0);
    }
}
