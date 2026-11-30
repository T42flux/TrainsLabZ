namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private CompiledSessionTouchEndpoint89? ResolveDirectTouchReceiver89(uint identity)
    {
        if(identity is 0 or uint.MaxValue)return null;
        var matches=directRuleActors83.Values.Where(a=>a.Identity==identity).ToArray();
        if(matches.Length==0)return null;
        if(matches.Length!=1)throw new InvalidDataException("Native Touch destination has ambiguous authored ownership.");
        var actor=matches[0];
        if(compiledSessions83 is not{}runtime||!runtime.Catalog.SessionMap.TryGetValue(actor.SessionId,out var session)||
            session.Rule(actor.RuleIndex)is not{}rule||rule.ScriptClass!=actor.ClassName||rule.LibrarySha256!=actor.LibrarySha256)
            throw new InvalidDataException("Native Touch destination differs from its registered original rule.");
        if(!CompiledSessionRuntime83.HasOriginalTouchHandler89(actor.ClassName))return null;
        return new(actor.SessionId,actor.RuleIndex,actor.ClassName);
    }
}
