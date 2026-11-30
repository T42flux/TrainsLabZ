using System.Text.Json;

namespace TrainzLab.Engine;

internal static class StopStartCheckpointLinks89
{
    static readonly JsonSerializerOptions Options=CheckpointMathJson83.Create(new(){PropertyNameCaseInsensitive=true,IncludeFields=true,MaxDepth=256});
    static string Text(JsonElement row,string name)=>row.GetProperty(name).GetString()??throw new InvalidDataException("Missing StopStart checkpoint identity.");
    internal static void Validate(CompiledSessionCatalog83 catalog,InProcessCheckpoint83.Document document)
    {
        if(!document.Sections.TryGetValue("sessions",out var ss)||!document.Sections.TryGetValue("session-conditions",out var cs)||!document.Sections.TryGetValue("driver-setup",out var ds))return; // ordinary owner inventory validator still governs old/missing sections
        var sessions=JsonSerializer.Deserialize<CompiledSessionRuntime83.Checkpoint83>(ss.State.GetRawText(),Options)??throw new InvalidDataException("Null StopStart session carrier.");
        var conditions=cs.State.GetProperty("conditions");var actors=ds.State.GetProperty("actors");
        var visited=new HashSet<string>(StringComparer.Ordinal);
        foreach(var session in sessions.Sessions)foreach(var rule in session.Rules)
        {
            if(rule.ClassName!="WaitTrainStopStart")continue;
            string? tag=rule.Locals.Count>11&&rule.Locals[11]is{Kind:SnapshotLocal83.KindString} local?local.StringValue:null;
            string key=session.Id+":"+rule.RuleIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
            JsonElement frame=default;
            bool has=conditions.TryGetProperty(key,out var state)&&state.TryGetProperty("stopStart",out frame)&&frame.ValueKind!=JsonValueKind.Null;
            bool tagged=tag?.StartsWith("authored-stopstart89/1:",StringComparison.Ordinal)==true;
            if(!has&&!tagged)continue; // old ambiguous condition state is NOT migrated
            if(!has||tag is not("authored-stopstart89/1:unpaused"or"authored-stopstart89/1:paused")||rule.Pc!=2||rule.Wait is not null)
                throw new InvalidDataException("Tagged StopStart lost its exact coroutine/phase.");
            var saved=JsonSerializer.Deserialize<GeneratedStopStartState89>(frame.GetRawText(),Options)??throw new InvalidDataException("Null StopStart frame.");
            GeneratedStopStartCycle89.Validate(saved);
            if(!catalog.SessionMap.TryGetValue(session.Id,out var entry)||entry.Rule(rule.RuleIndex)is not{}source||source.ScriptClass!=rule.ClassName||source.LibrarySha256!=saved.SourceSha256||
                Text(state,"sessionId")!=session.Id||state.GetProperty("ruleIndex").GetInt32()!=rule.RuleIndex||Text(state,"className")!=rule.ClassName||Text(state,"librarySha256")!=source.LibrarySha256||
                !actors.TryGetProperty(rule.Id,out var actor)||Text(actor,"sessionId")!=session.Id||actor.GetProperty("ruleIndex").GetInt32()!=rule.RuleIndex||Text(actor,"className")!=rule.ClassName||Text(actor,"librarySha256")!=source.LibrarySha256)
                throw new InvalidDataException("StopStart source/endpoint checkpoint ownership differs.");
            uint identity=actor.GetProperty("identity").GetUInt32();
            if(identity is 0 or uint.MaxValue||saved.TrainReferences.Contains(identity)||(saved.OtherReferences??[]).Contains(identity)||
                !long.TryParse(rule.Locals.Count>21?rule.Locals[21].StringValue:null,out long serial)||serial!=state.GetProperty("activationSerial").GetInt64()||
                state.GetProperty("cursor").GetUInt64()>sessions.LastDeliveredSequence||saved.Running==1&&rule.State is not(CompiledSessionRuleState83.Waiting or CompiledSessionRuleState83.Faulted))
                throw new InvalidDataException("StopStart saved actor/frame/activation/cursor aliases another owner.");
            var sniff=JsonSerializer.Deserialize<uint[]>(state.GetProperty("sniffedManagers").GetRawText(),Options)!;
            if(!sniff.Order().SequenceEqual(saved.SniffedManagers.Order()))throw new InvalidDataException("StopStart sniff registry and source frame differ.");
            GeneratedStopStartCycle89.ValidateDetached(JsonSerializer.SerializeToElement(source.Properties??new()),saved);visited.Add(key);
        }
        foreach(var pair in conditions.EnumerateObject())
            if(pair.Value.TryGetProperty("stopStart",out var frame)&&frame.ValueKind!=JsonValueKind.Null&&!visited.Contains(pair.Name))throw new InvalidDataException("Orphan original StopStart coroutine.");
    }
}
