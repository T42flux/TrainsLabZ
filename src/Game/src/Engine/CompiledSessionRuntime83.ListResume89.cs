using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    // Version-tagged typed-local evidence, not a numeric value that could alias
    // an old VM/imported local. Absent/other values remain legacy ambiguity.
    internal static bool HasStandardListHandler89(string className) =>
        className is "OrderedListRule" or "SimultaneousListRule";
    private static bool IsDirectList89(CompiledSessionRuleInstance83 rule) =>
        HasStandardListHandler89(rule.ClassName) || AdditionalListKind98(rule.ClassName) is not null;
    private static int KnownDirectListPause89(CompiledSessionRuleInstance83 rule)=>rule.TryGetLocal(8)is{Kind:SnapshotLocal83.KindString} value?value.StringValue switch
    {"authored-list-pause89/1:unpaused"=>1,"authored-list-pause89/1:paused"=>2,_=>0}:0;
    private static void MarkDirectListPause89(CompiledSessionRuleInstance83 rule,bool paused)
    {if(IsDirectList89(rule))rule.SetLocal(8,new(){Kind=SnapshotLocal83.KindString,StringValue=paused?"authored-list-pause89/1:paused":"authored-list-pause89/1:unpaused"});}

    private bool TryResumeKnownList89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)
    {
        if(!IsDirectList89(rule))return false;
        int paused=KnownDirectListPause89(rule);
        if(paused==1)return true; // original Pause(false) on unpaused is a no-op
        if(paused!=2)return false; // preserve legacy fallback; do not guess
        MarkDirectListPause89(rule,false);
        rule.Pc=0;rule.Wait=null;rule.State=CompiledSessionRuleState83.Ready;
        session.ActivationOrder.Add(rule.Id);RulesActivated++;return true;
    }

    private bool AlreadyPausedDirectList89(CompiledSessionInstance83 session,int index)
    {
        if(!session.Rules.TryGetValue(DirectRuleId83(session.Id,index),out var rule)||!IsDirectList89(rule))return false;
        if(KnownDirectListPause89(rule)==2)return true;
        MarkDirectListPause89(rule,true);return false;
    }

    private void BeginDirectListActivation89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule,JsonElement properties)
    {
        MarkDirectListPause89(rule,false);
        var list=session.Entry.Rule(rule.RuleIndex)??throw new InvalidDataException("Authored list descriptor disappeared.");
        foreach(int child in list.Children)ResetDirectSimultaneousChild89(session,session.Entry.Rule(child)!);
        if(OwnComplete83(rule))
        {
            // Ordered.Update returns before child unpause; Simultaneous.Pause
            // unpauses all children before its Update sees current completion.
            if(rule.ClassName=="SimultaneousListRule")foreach(int child in list.Children)StartRule(session,session.Entry.Rule(child)!);
            rule.State=CompiledSessionRuleState83.Ended;rule.Wait=null;return;
        }
        BeginDirectChildren83(session,rule,properties);
    }

    private void PauseDirectOrderedChild89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 current)
    {
        if(PauseCouplerBreakageRule98(session,current))return;
        if(TryPauseDirectTrigger90(session,current))return;
        if(TryPauseDirectStopStart89(session,current))return;
        if(TryPauseKnownWait89(session,current))return;
        if(TryPauseAdditionalList98(session,current)||AlreadyPausedDirectList89(session,current.RuleIndex))return;
        RetireDirectChildren83(session,session.Entry.Rule(current.RuleIndex)!);
        if(_host is CompiledSessionHostServices83 services)services.AuthoredRuleRetired?.Invoke(session.Id,current.RuleIndex,current.ClassName);
        current.Wait=null;current.State=CompiledSessionRuleState83.Ended;
    }
}
