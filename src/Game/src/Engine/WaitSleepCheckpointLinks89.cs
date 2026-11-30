using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

internal static class WaitSleepCheckpointLinks89
{
    const string Prefix="authored-wait-sleep89/1:";
    const string Library="a5f797e3cc2a643631f7223f62e7eeeb624ac3c520ccb41b90f778ad2b6fee9c";
    static readonly JsonSerializerOptions Options=CheckpointMathJson83.Create(new(){PropertyNameCaseInsensitive=true,IncludeFields=true,MaxDepth=256});
    internal static void Validate(CompiledSessionCatalog83 catalog,InProcessCheckpoint83.Document document)
    {
        if(!document.Sections.TryGetValue("session-conditions",out var cs)||!document.Sections.TryGetValue("sessions",out var ss))return;
        Dictionary<string,NativeWaitSleepState89> jobs=new(StringComparer.Ordinal);
        if(cs.State.TryGetProperty("waitSleeps",out var raw)&&raw.ValueKind!=JsonValueKind.Null)
            jobs=JsonSerializer.Deserialize<Dictionary<string,NativeWaitSleepState89>>(raw.GetRawText(),Options)??throw new InvalidDataException("Null original Wait Sleep registry.");
        if(jobs.Count>4096)throw new InvalidDataException("Original Wait Sleep registry exceeds its source bounds.");
        var saved=JsonSerializer.Deserialize<CompiledSessionRuntime83.Checkpoint83>(ss.State.GetRawText(),Options)??throw new InvalidDataException("Null original Wait source runtime.");
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var session in saved.Sessions)foreach(var rule in session.Rules)
        {
            string key=session.Id+":"+rule.RuleIndex.ToString(CultureInfo.InvariantCulture);
            string? tag=rule.Locals.Count>12&&rule.Locals[12]is{Kind:SnapshotLocal83.KindString} local?local.StringValue:null;
            bool tagged=tag?.StartsWith(Prefix,StringComparison.Ordinal)==true;
            if(!tagged)
            {
                if(jobs.ContainsKey(key))throw new InvalidDataException("Native Wait Sleep lost its source frame tag.");
                continue; // Untagged old R10/native VM saves are NOT guessed/migrated.
            }
            if(rule.ClassName!="Wait"||!catalog.SessionMap.TryGetValue(session.Id,out var entry)||entry.Rule(rule.RuleIndex)is not{}source||source.ScriptClass!="Wait"||source.LibrarySha256!=Library)
                throw new InvalidDataException("Native Wait Sleep tag belongs to another source class.");
            string rest=tag![Prefix.Length..];bool sleeping=rest.StartsWith("sleep:",StringComparison.Ordinal);
            bool finished=rest.StartsWith("finished:",StringComparison.Ordinal);
            if(!sleeping&&!finished||!long.TryParse(rest.AsSpan(sleeping?6:9),NumberStyles.None,CultureInfo.InvariantCulture,out long sequence)||sequence<=0||
                !saved.Counters.TryGetValue("Waits",out long admittedWaits)||sequence>admittedWaits)
                throw new InvalidDataException("Malformed original Wait Sleep lifetime tag.");
            if(finished)
            {
                if(jobs.ContainsKey(key)||rule.Pc==3)throw new InvalidDataException("Finished original Wait still owns a sleeping frame.");
                continue;
            }
            if(!jobs.TryGetValue(key,out var job)||job.SessionId!=session.Id||job.RuleIndex!=rule.RuleIndex||job.Sequence!=sequence||job.LibrarySha256!=Library||job.ResumePc!=112||
                rule.Pc!=3||rule.Wait is not{Kind:CompiledSessionWaitKind83.Time} wait||wait.Sequence!=sequence||wait.CreatedClockSeconds!=job.CreatedClock||wait.DueClockSeconds!=job.DueClock||
                rule.State is not(CompiledSessionRuleState83.Waiting or CompiledSessionRuleState83.Faulted)||
                rule.Locals.Count<=8||rule.Locals[7]is not{Kind:SnapshotLocal83.KindFloat,FloatValue:1}||
                rule.Locals[8]is not{Kind:SnapshotLocal83.KindString} pause||pause.StringValue is not("authored-wait-pause89/1:unpaused"or"authored-wait-pause89/1:paused"))
                throw new InvalidDataException("Original Wait Sleep and source rule no longer share one continuation.");
            if(!document.Sections.TryGetValue("driver-setup",out var ds)||!ds.State.GetProperty("actors").TryGetProperty(rule.Id,out var actor)||
                actor.GetProperty("sessionId").GetString()!=session.Id||actor.GetProperty("ruleIndex").GetInt32()!=rule.RuleIndex||
                actor.GetProperty("className").GetString()!="Wait"||actor.GetProperty("librarySha256").GetString()!=Library||actor.GetProperty("identity").GetUInt32()!=job.Actor)
                throw new InvalidDataException("Original Wait Sleep has no exact saved native rule actor.");
            seen.Add(key);
        }
        if(jobs.Keys.Any(key=>!seen.Contains(key)))throw new InvalidDataException("Orphan native Wait Sleep method frame.");
    }
}
