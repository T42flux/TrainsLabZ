namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    private static int KnownDirectWaitPause89(CompiledSessionRuleInstance83 rule)=>rule.ClassName=="Wait"&&rule.TryGetLocal(8)is{Kind:SnapshotLocal83.KindString} value?value.StringValue switch
    {"authored-wait-pause89/1:unpaused"=>1,"authored-wait-pause89/1:paused"=>2,_=>0}:0;
    private static void MarkDirectWaitPause89(CompiledSessionRuleInstance83 rule,bool paused)
    {if(rule.ClassName=="Wait")rule.SetLocal(8,new(){Kind=SnapshotLocal83.KindString,StringValue=paused?"authored-wait-pause89/1:paused":"authored-wait-pause89/1:unpaused"});}
    private static bool DirectWaitAwaitsTouch89(CompiledSessionRuleInstance83 rule)=>rule.TryGetLocal(9)is{Kind:SnapshotLocal83.KindString,StringValue:"authored-wait-gate89/1:await-touch"};
    private static void DirectWaitAwaitsTouch89(CompiledSessionRuleInstance83 rule,bool value)
        =>rule.SetLocal(9,new(){Kind=SnapshotLocal83.KindString,StringValue=value?"authored-wait-gate89/1:await-touch":"authored-wait-gate89/1:running"});

    private bool TryUnpauseKnownWait89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)
    {
        int state=KnownDirectWaitPause89(rule);
        if(state==0)return false; // unmarked/numeric legacy retains old behavior
        if(state==1)return true; // original same-state Pause(false) is no-op
        MarkDirectWaitPause89(rule,false);
        if(rule.Pc==DirectTime83&&rule.Wait?.DueClockSeconds is not null)
            rule.State=CompiledSessionRuleState83.Waiting; // existing sleeping thread
        else if(DirectLocal83(rule,7)!=0)
        {
            // Reset cleared finished-wait. Only a REAL paused->unpaused edge
            // starts another WaitTime; Reset itself never cancels native Sleep.
            DirectWaitAwaitsTouch89(rule,false);rule.Pc=0;rule.Wait=null;
            rule.State=CompiledSessionRuleState83.Ready;
        }
        else
        {
            // Original Pause(false) does not call UpdateChildren when finished.
            // A subsequent real Touch is required. Its native delivery mapping
            // is NOT fabricated here; retain an explicit durable gate meanwhile.
            DirectWaitAwaitsTouch89(rule,true);
            if(rule.State!=CompiledSessionRuleState83.Ended)rule.State=CompiledSessionRuleState83.Waiting;
        }
        session.ActivationOrder.Add(rule.Id);RulesActivated++;return true;
    }

    private bool TryPauseKnownWait89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)
    {
        int state=KnownDirectWaitPause89(rule);if(state==0)return false;
        if(state==2)return true;
        MarkDirectWaitPause89(rule,true);
        RetireDirectChildren83(session,session.Entry.Rule(rule.RuleIndex)!);
        if(_host is CompiledSessionHostServices83 services)services.AuthoredRuleRetired?.Invoke(session.Id,rule.RuleIndex,rule.ClassName);
        // Do NOT clear the clock deadline/native-thread projection. Paused Wait
        // still wakes its existing WaitTime, but UpdateChildren is gated.
        if(rule.State!=CompiledSessionRuleState83.Ended)rule.State=CompiledSessionRuleState83.Waiting;
        return true;
    }

    private bool StepKnownWaitBoundary89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule,double clock)
    {
        int state=KnownDirectWaitPause89(rule);if(state==0)return false;
        if(NativeWaitSleepingSequence89(rule)is not null)return true; // native frame owner, never deadline-poll resume
        if(rule.Pc==DirectTime83)
        {
            if(rule.Wait?.DueClockSeconds is not{}due||clock<due)return true;
            rule.ClockSeconds=clock;rule.Wait=null;Wakes++;WaitRetirements++;
            DirectLocal83(rule,7,0); // original sleeping=false, finished-wait=true
            rule.Pc=DirectChildren83;rule.State=CompiledSessionRuleState83.Waiting;
            if(state==2){DirectWaitAwaitsTouch89(rule,true);return true;}
            DirectWaitAwaitsTouch89(rule,false);
            if(HasDirectTouchRoute89)DispatchDirectTouch89(session,rule);
            else BeginDirectChildren83(session,rule,DirectProperties83(rule));
            return true;
        }
        return state==2||DirectWaitAwaitsTouch89(rule);
    }
}
