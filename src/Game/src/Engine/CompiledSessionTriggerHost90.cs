namespace TrainzLab.Engine;

public interface ICompiledSessionTriggerHost90
{
    bool OwnsTrigger90(string sessionId,int index);
    void ExecuteTrigger90(string sessionId,int index);
}
public sealed partial class CompiledSessionHostServices83 : ICompiledSessionTriggerHost90
{
    public Func<string,int,bool>? TriggerOwnerProvider90 {get;set;}
    public Action<string,int>? TriggerExecuteProvider90 {get;set;}
    public bool OwnsTrigger90(string sessionId,int index)=>TriggerOwnerProvider90?.Invoke(sessionId,index)??false;
    public void ExecuteTrigger90(string sessionId,int index)=>(TriggerExecuteProvider90??throw new InvalidOperationException("No actual source Trigger owner."))(sessionId,index);
}
