namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    private static bool DirectSimultaneousComplete89(int mode,CompiledSessionRuleInstance83?[] children)=>mode switch
    {
        0=>children.All(child=>child is not null&&OwnComplete83(child)),
        1=>children.All(child=>child is not null&&DirectLocal83(child,4)!=0),
        2=>children.Any(child=>child is not null&&OwnComplete83(child)),
        _=>throw new InvalidDataException("Unknown original simultaneous completion mode."),
    };

    private void ResetDirectSimultaneousChild89(CompiledSessionInstance83 session,CompiledSessionRuleDescriptor83 descriptor)
    {
        if(!session.Rules.TryGetValue(DirectRuleId83(session.Id,descriptor.RuleIndex),out var rule))return;
        if (AdditionalListKind98(rule.ClassName) is { } additional)
        {
            AuthoredListRule98.Reset(additional, AdditionalListStateFor98(session, rule));
            return;
        }
        // Compiled OrderedListRule.Reset resets its children only while its
        // CURRENT completion bit is still set, before inherited Reset clears it.
        if(rule.ClassName=="OrderedListRule"&&OwnComplete83(rule))
            foreach(int child in descriptor.Children)ResetDirectSimultaneousChild89(session,session.Entry.Rule(child)!);
        // ScenarioBehavior.Reset clears COMPLETE/WAS_COMPLETE, not PAUSED and
        // not the source coroutine, effect checkpoint or native timer owner.
        DirectLocal83(rule,3,0);DirectLocal83(rule,4,0);
        if(rule.ClassName=="OrderedListRule")DirectLocal83(rule,1,0);
        if(rule.ClassName=="Wait"&&rule.Pc==DirectChildren83)
            DirectLocal83(rule,7,1); // original Wait.Reset clears finished-wait
        if(rule.ClassName=="SimultaneousListRule")
            foreach(int child in descriptor.Children)ResetDirectSimultaneousChild89(session,session.Entry.Rule(child)!);
        // These two original overrides explicitly invoke Pause(true) AFTER the
        // inherited Reset. Other original children must not be cancelled here.
        if((rule.ClassName is "ConsistDataHandler" or "QuickDrive")&&rule.State!=CompiledSessionRuleState83.Dormant)
        {
            RetireDirectChildren83(session,descriptor);
            if(_host is CompiledSessionHostServices83 services)services.AuthoredRuleRetired?.Invoke(session.Id,rule.RuleIndex,rule.ClassName);
            rule.Wait=null;rule.State=CompiledSessionRuleState83.Ended;
        }
    }
}
