#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    // QuickDrive.gs declares these three fields and writes them in GetProperties.
    // Older source profiles omit them, so keep their original shape until edited.
    internal static readonly IReadOnlyDictionary<string,(int Maximum,int Default)> QuickDriveClock98 =
        new Dictionary<string,(int,int)>(StringComparer.Ordinal)
        {
            ["startup-timehour"]=(23,10), ["startup-timemins"]=(59,0), ["startup-timerate"]=(15,1)
        };

    internal void SetQuickDriveClock98(string sourceKey,string key,int value)
        => SetQuickDriveExtra98(sourceKey,key,JsonSerializer.SerializeToElement(new[]{value}));

    internal void SetQuickDriveExtra98(string sourceKey,string key,JsonElement value)
    {
        Permit(SurveyorScope93.Session);
        var graph=RequireRuleAdmission93();
        var node=graph.Nodes.Single(row=>row.SourceKey==sourceKey);
        if(SurveyorRuleStructure93.DescribeTemplate98(graph,node).GetProperty("resolvedScriptAsset").GetString()!="401543:1184:0"||
            !ValidQuickDriveExtra98(key,value))
            throw new InvalidDataException("The value does not fit the original QuickDrive property.");
        var rules=_document.Rules.ToArray();
        var rule=rules[node.RuntimeIndex];
        var instance=JsonNode.Parse(rule.Instance.GetRawText())!.AsObject();
        instance[key]=JsonNode.Parse(value.GetRawText());
        rules[node.RuntimeIndex]=rule with{Instance=JsonSerializer.SerializeToElement(instance)};
        Commit(_document with{Rules=rules},"Edit QuickDrive property");
    }

    private static bool ValidQuickDriveExtra98(string key,JsonElement value)
    {
        if(QuickDriveClock98.TryGetValue(key,out var descriptor))
            return value.ValueKind==JsonValueKind.Array&&value.GetArrayLength()==1&&
                value[0].TryGetInt32(out int clock)&&clock>=0&&clock<=descriptor.Maximum;
        return key switch
        {
            "cab-requirement-name" => value.ValueKind==JsonValueKind.String,
            "cab-requirement-kuid" => value.ValueKind==JsonValueKind.Null||
                value.ValueKind==JsonValueKind.Object&&value.EnumerateObject().Count()==2&&
                value.TryGetProperty("kuid",out var id)&&id.ValueKind==JsonValueKind.String&&
                value.TryGetProperty("version",out var version)&&version.TryGetInt32(out int v)&&
                IsQuickDriveAchievementGroup98(id.GetString(),v),
            _ => false
        };
    }

    private static bool IsQuickDriveAchievementGroup98(string? id,int version) => id switch
    {
        "-1:4294967295" => version==127, // Original null KUID in the Local Passenger Service profile.
        "447264:100008" or "447264:100009" => version==0,
        _ => false
    };

    private static JsonProperty[] ValidateQuickDriveAddedFields98(JsonElement original,JsonProperty[] updated)
    {
        var retained=new List<JsonProperty>(updated.Length);
        foreach(var entry in updated)
        {
            if(original.TryGetProperty(entry.Name,out _))
            {
                retained.Add(entry);
                continue;
            }
            if(QuickDriveClock98.ContainsKey(entry.Name)||entry.Name is "cab-requirement-name" or "cab-requirement-kuid")
            {
                if(!ValidQuickDriveExtra98(entry.Name,entry.Value))
                    throw new InvalidDataException("The authored QuickDrive property has an invalid shape.");
            }
            else retained.Add(entry);
        }
        return retained.ToArray();
    }
}
#endif
