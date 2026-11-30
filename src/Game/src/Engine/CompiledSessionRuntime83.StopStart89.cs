namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    private bool OwnsDirectStopStart89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)=>rule.ClassName=="WaitTrainStopStart"&&_host is ICompiledSessionStopStartHost89 owner&&owner.OwnsStopStart89(session.Id,rule.RuleIndex);
    private static int KnownDirectStopStartPause89(CompiledSessionRuleInstance83 rule)=>rule.ClassName=="WaitTrainStopStart"&&rule.TryGetLocal(11)is{Kind:SnapshotLocal83.KindString} v?v.StringValue switch
    {"authored-stopstart89/1:unpaused"=>1,"authored-stopstart89/1:paused"=>2,_=>0}:0;
    private static void MarkDirectStopStartPause89(CompiledSessionRuleInstance83 rule,bool paused)=>rule.SetLocal(11,new(){Kind=SnapshotLocal83.KindString,StringValue=paused?"authored-stopstart89/1:paused":"authored-stopstart89/1:unpaused"});
    private bool TryUnpauseDirectStopStart89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)
    {
        if(!OwnsDirectStopStart89(session,rule))return false;
        int paused=KnownDirectStopStartPause89(rule);if(paused==0)return false;if(paused==1)return true;
        MarkDirectStopStartPause89(rule,false);rule.Pc=DirectChildren83;rule.State=CompiledSessionRuleState83.Waiting;rule.Wait=null;
        ((ICompiledSessionStopStartHost89)_host).ExecuteStopStart89(session.Id,rule.RuleIndex);session.ActivationOrder.Add(rule.Id);RulesActivated++;return true;
    }
    private bool TryPauseDirectStopStart89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)
    {
        if(!OwnsDirectStopStart89(session,rule)||KnownDirectStopStartPause89(rule)==0)return false;
        if(KnownDirectStopStartPause89(rule)==2)return true;
        MarkDirectStopStartPause89(rule,true);RetireDirectChildren83(session,session.Entry.Rule(rule.RuleIndex)!);
        if(_host is CompiledSessionHostServices83 services)services.AuthoredRuleRetired?.Invoke(session.Id,rule.RuleIndex,rule.ClassName);
        // Original Pause does not synchronously kill the waiting source thread.
        rule.Pc=DirectChildren83;rule.State=CompiledSessionRuleState83.Waiting;rule.Wait=null;return true;
    }
    private CompiledSessionRuleInstance83 StopStartRule89(string sessionId,int index)
    {
        if(!_sessions.TryGetValue(sessionId,out var session)||!session.Rules.TryGetValue(DirectRuleId83(sessionId,index),out var rule)||rule.ClassName!="WaitTrainStopStart")
            throw new InvalidDataException("No current original StopStart rule receiver.");return rule;
    }
    internal void BindStopStartSource89(string sessionId,int index)
    {var r=StopStartRule89(sessionId,index);MarkDirectStopStartPause89(r,false);r.Pc=DirectChildren83;r.State=CompiledSessionRuleState83.Waiting;r.Wait=null;}
    internal bool StopStartPaused89(string sessionId,int index)=>KnownDirectStopStartPause89(StopStartRule89(sessionId,index))switch{1=>false,2=>true,_=>throw new InvalidDataException("Original StopStart pause provenance is absent.")};
    internal bool StopStartComplete89(string sessionId,int index)=>OwnComplete83(StopStartRule89(sessionId,index));
    internal bool StopStartWasComplete89(string sessionId,int index)=>WasComplete83(StopStartRule89(sessionId,index));
    internal void SetStopStartComplete89(string sessionId,int index,bool value)=>SetDirectComplete83(StopStartRule89(sessionId,index),value);
    internal void ResetStopStartSelf89(string sessionId,int index)=>ResetDirectSimultaneousChild89(_sessions[sessionId],_sessions[sessionId].Entry.Rule(index)!);
    internal void ResetStopStartChildren89(string sessionId,int index)
    {var s=_sessions[sessionId];foreach(int child in s.Entry.Rule(index)!.Children)ResetDirectSimultaneousChild89(s,s.Entry.Rule(child)!);}
    internal void UnpauseStopStartChildren89(string sessionId,int index)
    {var s=_sessions[sessionId];var r=StopStartRule89(sessionId,index);r.Pc=DirectChildren83;r.State=CompiledSessionRuleState83.Waiting;r.Wait=null;foreach(int child in s.Entry.Rule(index)!.Children)StartRule(s,s.Entry.Rule(child)!);}
    internal void UpdateStopStartChildren89(string sessionId,int index)=>DispatchDirectTouch89(_sessions[sessionId],StopStartRule89(sessionId,index));
    internal bool StopStartAcceptsDelivery89(string sessionId,int index)
    {
        if(!_sessions.TryGetValue(sessionId,out var session)||session.State!=CompiledSessionState83.Active)return false;
        var r=StopStartRule89(sessionId,index);
        return r.State is not(CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused or CompiledSessionRuleState83.Dormant);
    }
    internal void SynchronizeStopStartThread89(string sessionId,int index,bool done)
    {
        var r=StopStartRule89(sessionId,index);
        if(r.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused or CompiledSessionRuleState83.Dormant)return;
        // A registered self DelayedRestart may revive an EXITED source thread
        // without a class Pause(false) edge or a fabricated second activation.
        r.Pc=DirectChildren83;r.State=done?CompiledSessionRuleState83.Ended:CompiledSessionRuleState83.Waiting;r.Wait=null;
    }
    internal void FaultStopStartSource89(string sessionId,int index,Exception error)
    {
        var r=StopStartRule89(sessionId,index);r.Wait=null;
        FaultRule(_sessions[sessionId],r,"M5-STOPSTART-SOURCE",error.ToString());
    }
    internal IReadOnlyList<CompiledRuleEvent83> StopStartDeliveredPrefix89=>typedDeliveries83;
}
