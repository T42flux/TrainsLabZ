namespace TrainzLab.Engine;

public sealed record CompiledSessionTouchEndpoint89(string SessionId,int RuleIndex,string ClassName);

public interface ICompiledSessionTouchHost89
{
    bool HasAuthoredTouchRoute89 {get;}
    uint AuthoredRuleActor89(string sessionId,int ruleIndex,string className);
    CompiledSessionTouchEndpoint89? AuthoredTouchReceiver89(uint identity);
}

public sealed partial class CompiledSessionHostServices83 : ICompiledSessionTouchHost89
{
    public Func<string,int,string,uint>? AuthoredRuleActorProvider89 {get;set;}
    public Func<uint,CompiledSessionTouchEndpoint89?>? AuthoredTouchReceiverProvider89 {get;set;}
    public bool HasAuthoredTouchRoute89=>AuthoredRuleActorProvider89 is not null&&AuthoredTouchReceiverProvider89 is not null;
    public uint AuthoredRuleActor89(string sessionId,int ruleIndex,string className)
        =>(AuthoredRuleActorProvider89??throw new InvalidOperationException("No authored native rule endpoint provider."))(sessionId,ruleIndex,className);
    public CompiledSessionTouchEndpoint89? AuthoredTouchReceiver89(uint identity)
        =>(AuthoredTouchReceiverProvider89??throw new InvalidOperationException("No authored native Touch receiver provider."))(identity);
}
