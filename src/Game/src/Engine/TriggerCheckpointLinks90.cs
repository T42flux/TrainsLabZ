using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

internal static class TriggerCheckpointLinks90
{
    static readonly JsonSerializerOptions Options=CheckpointMathJson83.Create(new(){PropertyNameCaseInsensitive=true,IncludeFields=true,MaxDepth=256});
    internal static void Validate(CompiledSessionCatalog83 catalog,InProcessCheckpoint83.Document document)
    {
        if(!document.Sections.TryGetValue("sessions",out var ss)||!document.Sections.TryGetValue("session-conditions",out var cs))return;
        var sessions=JsonSerializer.Deserialize<CompiledSessionRuntime83.Checkpoint83>(ss.State.GetRawText(),Options)??throw new InvalidDataException("Null Trigger source runtime.");
        var conditions=cs.State.GetProperty("conditions");var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var session in sessions.Sessions)foreach(var rule in session.Rules)
        {
            string key=session.Id+":"+rule.RuleIndex.ToString(CultureInfo.InvariantCulture);
            string? tag=rule.Locals.Count>11&&rule.Locals[11]is{Kind:SnapshotLocal83.KindString} local?local.StringValue:null;
            bool tagged=tag?.StartsWith("authored-trigger90/1:",StringComparison.Ordinal)==true;JsonElement frame=default;
            bool has=conditions.TryGetProperty(key,out var state)&&state.TryGetProperty("triggerSource",out frame)&&frame.ValueKind!=JsonValueKind.Null;
            if(!tagged&&!has)continue; // existing untagged/legacy condition path is not reinterpreted
            if(rule.ClassName!="TriggerCheckRule"||!has||tag is not("authored-trigger90/1:unpaused"or"authored-trigger90/1:paused")||
                rule.Pc!=2||rule.Wait is not null||!catalog.SessionMap.TryGetValue(session.Id,out var entry)||entry.Rule(rule.RuleIndex)is not{}source||source.LibrarySha256!=TriggerSourceCycle90.Library)
                throw new InvalidDataException("Original Trigger lost its exact source frame/pause provenance.");
            var saved=JsonSerializer.Deserialize<TriggerSourceState90>(frame.GetRawText(),Options)??throw new InvalidDataException("Null original Trigger method frame.");
            TriggerSourceCycle90.Validate(saved);
            if(state.GetProperty("sessionId").GetString()!=session.Id||state.GetProperty("ruleIndex").GetInt32()!=rule.RuleIndex||
                state.GetProperty("className").GetString()!="TriggerCheckRule"||state.GetProperty("librarySha256").GetString()!=saved.SourceSha256||
                state.GetProperty("cursor").GetUInt64()>sessions.LastDeliveredSequence||
                !long.TryParse(rule.Locals.Count>21?rule.Locals[21].StringValue:null,NumberStyles.Integer,CultureInfo.InvariantCulture,out long serial)||serial!=state.GetProperty("activationSerial").GetInt64()||
                saved.Running&&rule.State is not(CompiledSessionRuleState83.Waiting or CompiledSessionRuleState83.Faulted))
                throw new InvalidDataException("Original Trigger source/activation/cursor/thread ownership differs.");
            if(!document.Sections.TryGetValue("driver-setup",out var ds)||!ds.State.GetProperty("actors").TryGetProperty(rule.Id,out var actor)||
                actor.GetProperty("sessionId").GetString()!=session.Id||actor.GetProperty("ruleIndex").GetInt32()!=rule.RuleIndex||actor.GetProperty("className").GetString()!="TriggerCheckRule"||
                actor.GetProperty("librarySha256").GetString()!=saved.SourceSha256||actor.GetProperty("identity").GetUInt32()is 0 or uint.MaxValue)
                throw new InvalidDataException("Original Trigger has no exact saved native rule actor.");
            seen.Add(key);
        }
        foreach(var item in conditions.EnumerateObject())
            if(item.Value.TryGetProperty("triggerSource",out var frame)&&frame.ValueKind!=JsonValueKind.Null&&!seen.Contains(item.Name))
                throw new InvalidDataException("Orphan original Trigger method frame.");
    }
}
