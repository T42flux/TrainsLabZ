using System.Text.Json;
namespace TrainzLab.Engine;
public sealed partial class TrainzLabWindow
{
    private bool TryReadCompiledQuickDriveEditingPolicy104(GslHost host,out bool preplanned,out string? refusal)
    {
        preplanned=false;refusal="The selected session has no current QuickDrive editing policy.";
        if(host.RouteQuickDrive115 is not null&&_scene?.Assets.RouteQuickDrive115==host.RouteQuickDrive115&&_sim is not null)
            return host.TryReadRouteQuickDriveEditing115(_sim,out preplanned,out refusal);
        if(!host.IsInProcess83||_sim is null||!ReferenceEquals(host.NativeServiceWorld,_sim)||
            host.CurrentSession is not{Bound:true}profile||host.DirectSessionRuntime83 is not{}runtime||
            !runtime.UsesDirectAuthoredPrograms||!runtime.Sessions.TryGetValue(profile.Id,out var session)||
            session.Entry.SourceSha256!=profile.SourceSha256||session.Entry.Kuid!=profile.Kuid)return false;
        var rules=session.Rules.Values.Where(r=>r.ClassName=="QuickDrive").ToArray();
        if(rules.Length!=1)return false;
        var rule=rules[0];var descriptor=session.Entry.Rule(rule.RuleIndex);
        if(descriptor?.ScriptClass!="QuickDrive"||descriptor.InstanceId(profile.Id)!=rule.Id||
            descriptor.ProgramKey!=rule.ProgramKey||rule.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused||
            rule.PropertiesJson is null)return false;
        // Original QuickDrive.SetProperties PC134..148 reads
        // isPrePlannedSession into m_isPrePlannedSession. These are the actual
        // bound rule properties (also retained by its typed continuation), not
        // the unrelated legacy CaptureSessionRuntime.ruleStates field schema.
        try
        {
            using var document=JsonDocument.Parse(rule.PropertiesJson);
            if(CompiledSessionProperties83.Find(document.RootElement,"ispreplannedsession")is not{}flag)return false;
            if(flag.ValueKind==JsonValueKind.Array)
            {if(flag.GetArrayLength()!=1)return false;flag=flag[0];}
            if(flag.ValueKind is JsonValueKind.True or JsonValueKind.False)preplanned=flag.GetBoolean();
            else if(flag.ValueKind==JsonValueKind.Number&&flag.TryGetDouble(out double value)&&double.IsFinite(value))preplanned=value!=0;
            else return false;
        }
        catch(JsonException){return false;}
        refusal=null;return true;
    }
}
