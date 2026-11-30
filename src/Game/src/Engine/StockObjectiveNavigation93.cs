using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public enum StockGoalObservation93 { Unknown, Inactive, Pending, Satisfied, Failed }
internal sealed record StockStopVariableGate98(int RuleIndex,string Name,int Comparison,double Amount);
public sealed record StockStopAssociation93(string Id,string SessionId,string TargetKey,
    int ApproachRule,int StopRule,string TriggerName,string Text)
{
    internal StockStopVariableGate98? VariableGate98 { get; init; }
    public string ApproachObjective=>"session:"+SessionId+":rule:"+ApproachRule;
    public string StopObjective=>"session:"+SessionId+":rule:"+StopRule;
}

/// <summary>Port-authored guidance derived from the actual original objective
/// graph. Only a real trigger with a direct once-current stop continuation is a
/// stop destination; unrelated/AI triggers never become player objectives.</summary>
public static class StockObjectiveNavigation93
{
    public const string Provenance="Build93 port-authored stop guidance, derived from admitted original rule/target source; not an original navigation declaration.";
    private const string TriggerLibrary="b5461577e2b574cad99bb2125a3042225bc936120ec9721e23a2cf6bb5362186";
    private const string StopLibrary="0c2e0b54a03015f047786b2816a91a8f2e084052d18b86d333dfd8da0411c31c";
    public static bool Supports(string id)=>id is "61119-100002" or "61119-100008" or "447264-100004" or "447264-100006" or "447264-100002" or "61119-100001";
    public static IReadOnlyList<StockStopAssociation93> Bind(CompiledSessionCatalog83 catalogue,string sessionId,
        byte[] actualSource,Func<string,bool> actualCanonicalTarget)
    {
        if(!Supports(sessionId))return Array.Empty<StockStopAssociation93>();
        if(actualSource.Length>8*1024*1024)throw new InvalidDataException("Bounded stock objective source exceeded.");
        catalogue.ValidateOrThrow();var entries=catalogue.Sessions.Where(s=>s.SessionId==sessionId).ToArray();
        if(entries.Length!=1)throw new InvalidDataException("Stock objective session missing/ambiguous.");var entry=entries[0];
        if(Hash(actualSource)!=entry.DataSha256)throw new InvalidDataException("Actual stock objective source differs from its admitted catalogue hash.");
        using var document=JsonDocument.Parse(actualSource);var source=document.RootElement;
        if(source.GetProperty("schema").GetString()!="original-authored-session/1"||source.GetProperty("id").GetString()!=sessionId||source.GetProperty("kuid").GetString()!=entry.Kuid||source.GetProperty("sourceSha256").GetString()!=entry.SourceSha256)
            throw new InvalidDataException("Original stock objective identity differs.");
        var sourceRules=source.GetProperty("semantics").GetProperty("rules");var objects=source.GetProperty("semantics").GetProperty("objects").EnumerateArray().ToArray();
        void Program(CompiledSessionRuleDescriptor83 rule,string expectedClass,string expectedLibrary)
        {
            if(rule.ScriptClass!=expectedClass||rule.LibrarySha256!=expectedLibrary||!rule.RecordId.HasValue||rule.ProgramKey is null||!catalogue.ProgramMap.TryGetValue(rule.ProgramKey,out var program)||program.ScriptClass!=rule.ScriptClass||program.LibrarySha256!=rule.LibrarySha256||program.ContentSha256!=rule.ProgramSha256)
                throw new InvalidDataException("Stock goal has no matching admitted original class/program/library.");
            var native=sourceRules[rule.RuleIndex];
            if(native.GetProperty("recordId").GetInt32()!=rule.RecordId||!PropertiesMatch(native.GetProperty("instance"),JsonSerializer.SerializeToElement(rule.Properties)))
                throw new InvalidDataException("Compiled stock goal differs from original instance bytes.");
        }
        var result=new List<StockStopAssociation93>();
        foreach(var approach in entry.Rules.Where(r=>r.ScriptClass=="TriggerCheckRule"))
        {
            var stops=approach.Children.Select(entry.Rule).Where(r=>r is not null&&r.ScriptClass=="WaitTrainStopStart")
                .Select(r=>(Stop:r!, Gate:(StockStopVariableGate98?)null)).ToList();
            // Local Passenger's terminal target is the only admitted nested
            // path: trigger 97 -> one-shot score check 98 -> stop 99.
            if(sessionId=="447264-100004"&&approach.RuleIndex==97&&approach.Children.SequenceEqual(new[]{98})&&
                entry.Rule(98) is { Parent:97, ScriptClass:"VariableCheckRule" } gate&&gate.Children.SequenceEqual(new[]{99})&&
                entry.Rule(99) is { Parent:98, ScriptClass:"WaitTrainStopStart" } terminal)
            {
                const string variableLibrary="33b0f301683afb6ba6b61b1a389cdc56fc79326b0ad5a1e5d52e4b9313d1bef2";
                Program(gate,"VariableCheckRule",variableLibrary);
                var check=CompiledSessionProperties83.Object(gate);
                string variable=CompiledSessionProperties83.Text(check,"variablecheckrule.checkvariable");
                int action=checked((int)CompiledSessionProperties83.Number(check,"variablecheckrule.checkaction"));
                double amount=CompiledSessionProperties83.Number(check,"variablecheckrule.checkamount");
                if(variable=="score"&&action==4&&amount==70&&
                    !CompiledSessionProperties83.Flag(check,"variablecheckrule.m_pollingbehavior"))
                    stops.Add((terminal,new(98,variable,action,amount)));
            }
            if(stops.Count==0)continue;Program(approach,"TriggerCheckRule",TriggerLibrary);
            var properties=JsonSerializer.SerializeToElement(approach.Properties);var names=properties.GetProperty("triggerslist/").GetProperty("triggerslist/triggerslist").EnumerateObject().Select(p=>p.Value.GetString()).Where(n=>!string.IsNullOrWhiteSpace(n)).Select(n=>n!).Distinct(StringComparer.Ordinal).ToArray();
            foreach(var (stop,variableGate) in stops)
            {
                if(stop.Parent!=(variableGate?.RuleIndex??approach.RuleIndex))
                    throw new InvalidDataException("Stock stop is not this trigger's actual continuation.");
                Program(stop,"WaitTrainStopStart",StopLibrary);
                var stopProperties=JsonSerializer.SerializeToElement(stop.Properties);
                if(stopProperties.GetProperty("startstop/").GetProperty("genericboolhandler.boolvalue")[0].GetInt32()!=1)continue; // A start/move instruction is not a stop target.
                foreach(string name in names)
                {
                    if(variableGate is not null&&name!="S1 P1 End")continue;
                    var targets=objects.Where(o=>o.GetProperty("kuid").GetString()=="-1:6132"&&o.GetProperty("placement").GetProperty("name").GetString()==name).ToArray();
                    if(targets.Length!=1)continue; // Unknown or genuinely ambiguous original destinations are not guessed.
                    int record=targets[0].GetProperty("recordId").GetInt32();string target="route:profile:"+entry.Kuid+":"+record;
                    if(!actualCanonicalTarget(target))continue;
                    result.Add(new("port93-"+sessionId+"-stop-"+stop.RuleIndex+"-"+record,sessionId,target,approach.RuleIndex,stop.RuleIndex,name,"Stop at "+name)
                    { VariableGate98=variableGate });
                }
            }
        }
        return result.AsReadOnly();
    }
    private static bool PropertiesMatch(JsonElement original,JsonElement compiled)
    {
        var a=System.Text.Json.Nodes.JsonNode.Parse(original.GetRawText())!.AsObject();
        foreach(string key in a.Select(p=>p.Key).Where(k=>k.StartsWith("__",StringComparison.Ordinal)).ToArray())a.Remove(key);
        return System.Text.Json.Nodes.JsonNode.DeepEquals(a,System.Text.Json.Nodes.JsonNode.Parse(compiled.GetRawText()));
    }
    public static SessionNavigationPoint93? Current(StockStopAssociation93 association,StockGoalObservation93 approach,StockGoalObservation93 stop)
    {
        if(stop is StockGoalObservation93.Satisfied or StockGoalObservation93.Failed||approach==StockGoalObservation93.Failed)return null;
        string? objective=stop==StockGoalObservation93.Pending?association.StopObjective:approach==StockGoalObservation93.Pending?association.ApproachObjective:null;
        return objective is null?null:new(association.Id,objective,association.TargetKey,SessionNavigationIcon93.Stop,association.Text);
    }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
