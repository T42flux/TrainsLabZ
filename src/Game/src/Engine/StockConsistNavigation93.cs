using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

public sealed record StockConsistAssociation93(string SessionId,int RuleIndex,IReadOnlyList<string> VehicleNames)
{public string Objective=>"session:"+SessionId+":rule:"+RuleIndex;}
public sealed record StockConsistMember93(string SourceKey,string Name);

/// <summary>Read-only operation guidance for an admitted original strict named
/// consist objective. Never chooses an arbitrary wagon, mutates a consist or
/// completes a rule. Ambiguous/multi-operation situations intentionally do not
/// invent an operation order.</summary>
public static class StockConsistNavigation93
{
    private const string Library="8ca099c8ca3a7374637edf39c626f9f6c7f46ae534ed75f8b35febe0cbb0a9a7";
    public static IReadOnlyList<StockConsistAssociation93> Bind(CompiledSessionCatalog83 catalogue,string id,byte[] actualSource)
    {
        if(!StockObjectiveNavigation93.Supports(id))return Array.Empty<StockConsistAssociation93>();
        catalogue.ValidateOrThrow();var entry=catalogue.SessionMap[id];
        if(actualSource.Length>8*1024*1024||Convert.ToHexString(SHA256.HashData(actualSource)).ToLowerInvariant()!=entry.DataSha256)
            throw new InvalidDataException("Operation guidance source differs from the admitted original session.");
        using var source=JsonDocument.Parse(actualSource);var document=source.RootElement;
        if(document.GetProperty("schema").GetString()!="original-authored-session/1"||document.GetProperty("id").GetString()!=id||document.GetProperty("kuid").GetString()!=entry.Kuid||document.GetProperty("sourceSha256").GetString()!=entry.SourceSha256)
            throw new InvalidDataException("Operation guidance original source identity differs.");
        var rules=document.GetProperty("semantics").GetProperty("rules");var result=new List<StockConsistAssociation93>();
        foreach(var rule in entry.Rules.Where(r=>r.ScriptClass=="ConsistCheckRule"))
        {
            if(rule.LibrarySha256!=Library||rule.ProgramKey is null||!catalogue.ProgramMap.TryGetValue(rule.ProgramKey,out var program)||program.ScriptClass!=rule.ScriptClass||program.LibrarySha256!=Library||program.ContentSha256!=rule.ProgramSha256)
                throw new InvalidDataException("Operation guidance original class/program/library differs.");
            var original=rules[rule.RuleIndex];var node=JsonNode.Parse(original.GetProperty("instance").GetRawText())!.AsObject();foreach(string key in node.Select(p=>p.Key).Where(k=>k.StartsWith("__",StringComparison.Ordinal)).ToArray())node.Remove(key);
            var properties=JsonSerializer.SerializeToElement(rule.Properties);
            if(original.GetProperty("recordId").GetInt32()!=rule.RecordId||!JsonNode.DeepEquals(node,JsonNode.Parse(properties.GetRawText())))
                throw new InvalidDataException("Operation guidance properties differ from original instance.");
            if(properties.GetProperty("strictcheck/").GetProperty("genericboolhandler.boolvalue")[0].GetInt32()!=1)continue;
            var definition=properties.GetProperty("traindef/");
            // Other original filter domains need their own target selection;
            // do not silently ignore them while deriving a named target set.
            if(definition.GetProperty("traindef/filtertrains")[0].GetInt32()!=1||
                definition.GetProperty("traindef/driver/").GetProperty("traindef/driver/itemslist").EnumerateObject().Any()||
                definition.GetProperty("traindef/vehicletype/").GetProperty("traindef/vehicletype/itemslist").EnumerateObject().Any())continue;
            var names=definition.GetProperty("traindef/specvehicle/").GetProperty("traindef/specvehicle/itemslist").EnumerateObject().Select(p=>p.Value.GetString()).ToArray();
            if(names.Length==0||names.Any(string.IsNullOrWhiteSpace)||names.Distinct(StringComparer.Ordinal).Count()!=names.Length)continue;
            result.Add(new(id,rule.RuleIndex,names.Select(n=>n!).ToArray()));
        }
        return result.AsReadOnly();
    }
    public static SessionNavigationPoint93? Current(StockConsistAssociation93 goal,IReadOnlyList<StockConsistMember93> all,IReadOnlySet<string> selectedManagerKeys)
    {
        if(selectedManagerKeys.Count==0)return null;var desired=new HashSet<string>(StringComparer.Ordinal);
        foreach(string name in goal.VehicleNames)
        {var matches=all.Where(c=>c.Name==name).ToArray();if(matches.Length!=1||!desired.Add(matches[0].SourceKey))return null;}
        if(!desired.Overlaps(selectedManagerKeys))return null;
        var missing=all.Where(c=>desired.Contains(c.SourceKey)&&!selectedManagerKeys.Contains(c.SourceKey)).ToArray();
        var extra=all.Where(c=>selectedManagerKeys.Contains(c.SourceKey)&&!desired.Contains(c.SourceKey)).ToArray();
        if(missing.Length>0&&extra.Length==0)
            return new("port93-"+goal.SessionId+"-consist-"+goal.RuleIndex,goal.Objective,"vehicle:"+missing[0].SourceKey,SessionNavigationIcon93.Couple,"Couple to "+missing[0].Name);
        if(missing.Length==0&&extra.Length>0)
            return new("port93-"+goal.SessionId+"-consist-"+goal.RuleIndex,goal.Objective,"vehicle:"+extra[0].SourceKey,SessionNavigationIcon93.Decouple,"Separate the vehicles required by the objective");
        return null;
    }
}
