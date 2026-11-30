using System.Globalization;

namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    private bool HasDirectTouchRoute89=>UsesDirectAuthoredPrograms&&_host is ICompiledSessionTouchHost89{HasAuthoredTouchRoute89:true};
    // Only source Init registrations established by the pinned compiled parents.
    // Unrelated scenario leaves do not acquire an invented UpdateChildren handler.
    internal static bool HasOriginalTouchHandler89(string className)=>
        className is "Wait" or "OrderedListRule" or "SimultaneousListRule" or CouplerBreakageCheck98.Class||
        AdditionalListKind98(className) is not null||
        CompiledAuthoredClassContracts83.TryGet(className,out var contract)&&contract.Parent=="ConditionalScenarioBehavior";

    private void PostDirectParentTouch89(CompiledSessionRuleInstance83 rule)
    {
        if(!HasDirectTouchRoute89||rule.ParentId is null)return;
        if(!_rulesById.TryGetValue(rule.ParentId,out var parent))
            throw new InvalidDataException("Changed authored state has no actual parent rule owner.");
        int separator=rule.Id.LastIndexOf(":rule:",StringComparison.Ordinal);
        if(!rule.Id.StartsWith("session:",StringComparison.Ordinal)||separator<=8)
            throw new InvalidDataException("Authored Touch sender has no canonical session identity.");
        string sessionId=rule.Id.Substring(8,separator-8);
        if(!_sessions.TryGetValue(sessionId,out var session)||!session.Rules.TryGetValue(rule.Id,out var sender)||!ReferenceEquals(sender,rule)||
            !session.Rules.TryGetValue(parent.Id,out var receiver)||!ReferenceEquals(receiver,parent))
            throw new InvalidDataException("Authored Touch source/parent do not share a current session owner.");
        PostDirectTouch89(session,rule,parent);
    }

    private void PostDirectTouch89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule,CompiledSessionRuleInstance83 parent)
    {
        var endpoints=(ICompiledSessionTouchHost89)_host;
        uint source=endpoints.AuthoredRuleActor89(session.Id,rule.RuleIndex,rule.ClassName);
        uint destination=endpoints.AuthoredRuleActor89(session.Id,parent.RuleIndex,parent.ClassName);
        if(source is 0 or uint.MaxValue||destination is 0 or uint.MaxValue||source==destination&&!ReferenceEquals(rule,parent))
            throw new InvalidDataException("Authored Touch endpoint identity is reserved or aliased.");
        if(!_host.TryPostEvent(source,destination,"ScenarioBehavior","Touch",0))
            throw new InvalidOperationException("Original changed-state parent Touch post was refused.");
    }

    private void DispatchDeliveredTouches89()
    {
        if(!HasDirectTouchRoute89)return;
        // Deliver only stages the existing checkpointed envelope. Callback work
        // runs at receiver update AFTER the host drained this router prefix.
        // Posts generated here remain in NativeScriptRouter.Ready for its NEXT
        // real outer pump; no recursively drained private packet queue exists.
        foreach(var delivery in typedDeliveries83.ToArray())
        {
            ObserveCouplerBreakage98(delivery);
            DeliverDirectTouch89(delivery);
        }
    }

    private bool DeliverDirectTouch89(CompiledRuleEvent83 delivery)
    {
        if(!HasDirectTouchRoute89||delivery.Major!="ScenarioBehavior"||delivery.Minor!="Touch")return false;
        if(delivery.Sequence==0)return true; // only the actual emitted queue has a sequence
        var endpoint=((ICompiledSessionTouchHost89)_host).AuthoredTouchReceiver89(delivery.Destination);
        if(endpoint is null)return true; // no original handler at this destination
        if(!_sessions.TryGetValue(endpoint.SessionId,out var session)||session.State!=CompiledSessionState83.Active||
            !session.Rules.TryGetValue(DirectRuleId83(session.Id,endpoint.RuleIndex),out var rule)||rule.ClassName!=endpoint.ClassName||
            !HasOriginalTouchHandler89(rule.ClassName))return true;
        // The native router owns durable packets. This typed per-receiver cursor
        // prevents a replayed pending delivery from executing twice after restore.
        const string prefix="authored-touch89/1:";
        if(rule.TryGetLocal(10)is{Kind:SnapshotLocal83.KindString} saved&&saved.StringValue is{}text&&text.StartsWith(prefix,StringComparison.Ordinal)&&
            ulong.TryParse(text.AsSpan(prefix.Length),NumberStyles.None,CultureInfo.InvariantCulture,out ulong seen)&&delivery.Sequence<=seen)return true;
        rule.SetLocal(10,new(){Kind=SnapshotLocal83.KindString,StringValue=prefix+delivery.Sequence.ToString(CultureInfo.InvariantCulture)});
        try { DispatchDirectTouch89(session,rule); }
        catch(Exception error)when(error is InvalidDataException or InvalidOperationException or ArgumentException or OverflowException)
        {FaultRule(session,rule,"authored-touch",error.Message);}
        return true;
    }

    private void ValidateDirectTouchCheckpoint89(Checkpoint83 saved)
    {
        if(!HasDirectTouchRoute89)return;
        if(saved.TypedDeliveries is null||saved.TypedDeliveries.Count>65536)
            throw new InvalidDataException("Authored queued Touch inventory exceeds its saved carrier.");
        var sequences=new Dictionary<ulong,CompiledRuleEvent83>();
        foreach(var delivery in saved.TypedDeliveries)
        {
            if(delivery is null)throw new InvalidDataException("Null authored queued delivery.");
            if(delivery.Major!="ScenarioBehavior"||delivery.Minor!="Touch")continue;
            if(delivery.Sequence==0||delivery.Sequence>saved.LastDeliveredSequence||delivery.Destination is 0 or uint.MaxValue||
                sequences.TryGetValue(delivery.Sequence,out var prior)&&prior!=delivery)
                throw new InvalidDataException("Saved authored Touch envelope/sequence differs from its delivered prefix.");
            sequences[delivery.Sequence]=delivery;
        }
        const string prefix="authored-touch89/1:";
        foreach(var session in saved.Sessions)foreach(var rule in session.Rules)
            if(rule.Locals.Count>10&&rule.Locals[10]is{Kind:SnapshotLocal83.KindString} local&&local.StringValue is{}text&&text.StartsWith(prefix,StringComparison.Ordinal)&&
                (!ulong.TryParse(text.AsSpan(prefix.Length),NumberStyles.None,CultureInfo.InvariantCulture,out ulong cursor)||cursor>saved.LastDeliveredSequence))
                throw new InvalidDataException("Saved authored Touch callback cursor exceeds its actual delivery prefix.");
    }

    private bool AwaitDirectTouchCallback89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule,System.Text.Json.JsonElement properties)
    {
        if(!HasDirectTouchRoute89||!HasOriginalTouchHandler89(rule.ClassName))return false;
        // Original level observers remain live while children run; retain the
        // existing source predicate/one-second sampler, never poll completion
        // as a substitute for a queued UpdateChildren callback.
        bool level=rule.ClassName=="ConsistCheckRule"||rule.ClassName=="VariableCheckRule"&&CompiledSessionProperties83.Flag(properties,"variablecheckrule.m_pollingbehavior")||
            rule.ClassName=="TriggerCheckRule"&&CompiledSessionProperties83.Find(properties,"triggerslist/")is{}triggers&&!CompiledSessionProperties83.Flag(triggers,"childrulestop");
        if(level&&!EvaluateDirectCondition83(session,rule,properties))
        {
            RetireDirectChildren83(session,session.Entry.Rule(rule.RuleIndex)!);SetDirectComplete83(rule,false);
            if(rule.ClassName=="TriggerCheckRule"&&!DirectRecurringCondition83(rule.ClassName,properties))
            {SetDirectComplete83(rule,true);FinishDirectRule83(session,rule);return true;}
            rule.Pc=DirectCondition83;rule.State=CompiledSessionRuleState83.Waiting;
            rule.Wait=new(CompiledSessionWaitKind83.Checkpoint,rule.Id+":condition",rule.ClockSeconds,null,++Waits,CheckpointId:rule.ClassName);
        }
        return true;
    }

    private void DispatchDirectTouch89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)
    {
        if (rule.ClassName == CouplerBreakageCheck98.Class)
        {
            UpdateCouplerBreakageChildren98(session, rule);
            return;
        }
        if (AdditionalListKind98(rule.ClassName) is { } additional)
        {
            // A queued child update can arrive after the parent was paused.
            if (rule.State is not (CompiledSessionRuleState83.Refused or CompiledSessionRuleState83.Faulted))
                AuthoredListRule98.UpdateChildren(additional, AdditionalListStateFor98(session, rule));
            return;
        }
        if(IsDriverPacketWait98(rule.ClassName) && rule.Pc!=DirectChildren83)return;
        if(OwnComplete83(rule)||rule.State is CompiledSessionRuleState83.Dormant or CompiledSessionRuleState83.Refused or CompiledSessionRuleState83.Faulted)return;
        if(OwnsDirectTrigger90(session,rule)&&KnownDirectTriggerPause90(rule)!=1)return;
        if(OwnsDirectStopStart89(session,rule)&&KnownDirectStopStartPause89(rule)!=1)return;
        if(rule.ClassName=="Wait")
        {
            if(KnownDirectWaitPause89(rule)!=1||rule.Pc==DirectTime83||DirectLocal83(rule,7)!=0)return;
            DirectWaitAwaitsTouch89(rule,false);
        }
        else if(rule.ClassName is "OrderedListRule" or "SimultaneousListRule")
        {if(KnownDirectListPause89(rule)!=1)return;}
        else if(rule.State==CompiledSessionRuleState83.Ended&&!(OwnsDirectTrigger90(session,rule)&&KnownDirectTriggerPause90(rule)==1)&&!(OwnsDirectStopStart89(session,rule)&&KnownDirectStopStartPause89(rule)==1))return; // unknown legacy leaf paused state is not guessed
        rule.ClockSeconds=_host.ClockSeconds;
        rule.Pc=DirectChildren83;rule.State=CompiledSessionRuleState83.Waiting;
        var descriptor=session.Entry.Rule(rule.RuleIndex)??throw new InvalidDataException("Touch callback lost its original descriptor.");
        if(rule.ClassName=="SimultaneousListRule")
        {AdvanceDirectChildren83(session,rule,DirectProperties83(rule));return;}
        // Original Wait/Ordered/Conditional UpdateChildren rescans from zero:
        // pause completed-prefix children, unpause ONLY first unfinished child.
        foreach(int index in descriptor.Children)
        {
            if(!session.Rules.TryGetValue(DirectRuleId83(session.Id,index),out var child)||!WasComplete83(child))
            {StartRule(session,session.Entry.Rule(index)!);return;}
            PauseDirectOrderedChild89(session,child);
        }
        if(rule.ClassName=="OrderedListRule")
        {
            var properties=DirectProperties83(rule);
            int repeats=checked((int)CompiledSessionProperties83.Number(properties,"ordered-list-rule.repeats",1));
            if(RestartDirectOrderedCycle89(session,rule,properties,descriptor,repeats))return;
        }
        SetDirectComplete83(rule,true);
        if(IsDriverPacketWait98(rule.ClassName))return; // Their timer owns reset and exit.
        if(OwnsDirectTrigger90(session,rule))return; // original Object receiver owns thread/exit, not a polled completion
        if(OwnsDirectStopStart89(session,rule))return; // real Timer receiver owns reset/exit, not this callback
        if(DirectRecurringCondition83(rule.ClassName,DirectProperties83(rule))&&rule.ClassName is "WaitTrainStopStart" or "WaitDerailmentRule" or "WaitHTMLPagesRule" or "MultiJunctionAlignCheck" or "ConsistCheckRule" or "ResourceCheckRule")
        {
            // Existing condition owner cycle seam is retained. Class-specific
            // Timer0/1/self-Reset ordering is a separate original-backed stage.
            EndDirectConditionCycle83(session,rule,DirectProperties83(rule));RetireDirectChildren83(session,descriptor);
            rule.Pc=DirectCondition83;rule.State=CompiledSessionRuleState83.Waiting;
            rule.Wait=new(CompiledSessionWaitKind83.Checkpoint,rule.Id+":condition",rule.ClockSeconds,null,++Waits,CheckpointId:rule.ClassName);return;
        }
        if(!DirectRecurringCondition83(rule.ClassName,DirectProperties83(rule)))FinishDirectRule83(session,rule);
    }
}
