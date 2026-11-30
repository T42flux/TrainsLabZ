namespace TrainzLab.Engine;

public interface ICompiledSessionStopStartHost89
{
    bool OwnsStopStart89(string sessionId,int ruleIndex);
    void ExecuteStopStart89(string sessionId,int ruleIndex);
}
public sealed partial class CompiledSessionHostServices83 : ICompiledSessionStopStartHost89
{
    public Func<string,int,bool>? StopStartOwnerProvider89 {get;set;}
    public Action<string,int>? StopStartExecuteProvider89 {get;set;}
    public bool OwnsStopStart89(string sessionId,int ruleIndex)=>StopStartOwnerProvider89?.Invoke(sessionId,ruleIndex)??false;
    public void ExecuteStopStart89(string sessionId,int ruleIndex)=>(StopStartExecuteProvider89??throw new InvalidOperationException("No actual original StopStart owner."))(sessionId,ruleIndex);
}
