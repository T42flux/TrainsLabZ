namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    private bool OwnsDirectTrigger90(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)=>rule.ClassName=="TriggerCheckRule"&&
        _host is ICompiledSessionTriggerHost90 owner&&owner.OwnsTrigger90(session.Id,rule.RuleIndex);
    private static int KnownDirectTriggerPause90(CompiledSessionRuleInstance83 rule)=>rule.ClassName=="TriggerCheckRule"&&rule.TryGetLocal(11)is{Kind:SnapshotLocal83.KindString} v?v.StringValue switch
    {"authored-trigger90/1:unpaused"=>1,"authored-trigger90/1:paused"=>2,_=>0}:0;
    private static void MarkDirectTriggerPause90(CompiledSessionRuleInstance83 rule,bool paused)=>rule.SetLocal(11,new()
    {Kind=SnapshotLocal83.KindString,StringValue=paused?"authored-trigger90/1:paused":"authored-trigger90/1:unpaused"});
    private bool TryUnpauseDirectTrigger90(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)
    {
        if(!OwnsDirectTrigger90(session,rule))return false;int paused=KnownDirectTriggerPause90(rule);if(paused==0)return false;if(paused==1)return true;
        MarkDirectTriggerPause90(rule,false);rule.Pc=DirectChildren83;rule.State=CompiledSessionRuleState83.Waiting;rule.Wait=null;
        ((ICompiledSessionTriggerHost90)_host).ExecuteTrigger90(session.Id,rule.RuleIndex);session.ActivationOrder.Add(rule.Id);RulesActivated++;return true;
    }
    private bool TryPauseDirectTrigger90(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)
    {
        if(!OwnsDirectTrigger90(session,rule)||KnownDirectTriggerPause90(rule)==0)return false;if(KnownDirectTriggerPause90(rule)==2)return true;
        MarkDirectTriggerPause90(rule,true);RetireDirectChildren83(session,session.Entry.Rule(rule.RuleIndex)!);
        rule.Pc=DirectChildren83;rule.State=CompiledSessionRuleState83.Waiting;rule.Wait=null;return true;
    }
    private CompiledSessionRuleInstance83 TriggerRule90(string id,int index)
    {
        if(!_sessions.TryGetValue(id,out var s)||!s.Rules.TryGetValue(DirectRuleId83(id,index),out var r)||r.ClassName!="TriggerCheckRule")
            throw new InvalidDataException("Original Trigger has no current rule receiver.");return r;
    }
    internal void BindTriggerSource90(string id,int index)
    {var r=TriggerRule90(id,index);MarkDirectTriggerPause90(r,false);r.Pc=DirectChildren83;r.State=CompiledSessionRuleState83.Waiting;r.Wait=null;}
    internal bool TriggerPaused90(string id,int index)=>KnownDirectTriggerPause90(TriggerRule90(id,index))switch{1=>false,2=>true,_=>throw new InvalidDataException("Original Trigger pause provenance is absent.")};
    internal bool TriggerWasComplete90(string id,int index)=>WasComplete83(TriggerRule90(id,index));
    internal void SetTriggerComplete90(string id,int index,bool value)=>SetDirectComplete83(TriggerRule90(id,index),value);
    internal void ResetTriggerChildren90(string id,int index)
    {var s=_sessions[id];foreach(int child in s.Entry.Rule(index)!.Children)ResetDirectSimultaneousChild89(s,s.Entry.Rule(child)!);}
    internal void UnpauseTriggerChildren90(string id,int index)
    {var s=_sessions[id];foreach(int child in s.Entry.Rule(index)!.Children)StartRule(s,s.Entry.Rule(child)!);}
    internal void PauseTriggerChildren90(string id,int index)=>RetireDirectChildren83(_sessions[id],_sessions[id].Entry.Rule(index)!);
    internal void UpdateTriggerChildren90(string id,int index)=>DispatchDirectTouch89(_sessions[id],TriggerRule90(id,index));
    internal bool TriggerAcceptsDelivery90(string id,int index)=>_sessions.TryGetValue(id,out var s)&&s.State==CompiledSessionState83.Active&&
        TriggerRule90(id,index).State is not(CompiledSessionRuleState83.Dormant or CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused);
    internal void SynchronizeTriggerThread90(string id,int index,bool running)
    {
        var r=TriggerRule90(id,index);if(r.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)return;
        r.Pc=DirectChildren83;r.Wait=null;r.State=running?CompiledSessionRuleState83.Waiting:CompiledSessionRuleState83.Ended;
    }
    internal void FaultTriggerSource90(string id,int index,Exception error)=>FaultRule(_sessions[id],TriggerRule90(id,index),"M5-TRIGGER-SOURCE",error.ToString());
}
