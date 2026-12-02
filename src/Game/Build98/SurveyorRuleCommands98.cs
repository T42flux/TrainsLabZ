#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    internal readonly record struct DriverCommandKey98(string Key,int Version);

    internal static DriverCommandKey98[] DecodeDriverCommands98(JsonElement commands)
    {
        if(commands.ValueKind!=JsonValueKind.Object)
            throw new InvalidDataException("The Driver Command rule requires a command soup.");
        var rows=commands.EnumerateObject().Where(row=>!row.Name.StartsWith("__",StringComparison.Ordinal))
            .OrderBy(row=>int.TryParse(row.Name,NumberStyles.None,CultureInfo.InvariantCulture,out int index)?index:-1).ToArray();
        var commandsInOrder=new DriverCommandKey98[rows.Length];
        for(int i=0;i<rows.Length;i++)
        {
            var row=rows[i];
            if(row.Name!=i.ToString(CultureInfo.InvariantCulture)||row.Value.ValueKind!=JsonValueKind.Object||
                row.Value.EnumerateObject().Count()!=1||!row.Value.TryGetProperty("kuid",out var identity)||
                identity.ValueKind!=JsonValueKind.Object||identity.EnumerateObject().Count()!=2||
                !identity.TryGetProperty("kuid",out var key)||key.ValueKind!=JsonValueKind.String||
                !identity.TryGetProperty("version",out var version)||!version.TryGetInt32(out int kuVersion))
                throw new InvalidDataException("A Driver Command row differs from its original KUID field layout.");
            commandsInOrder[i]=new(key.GetString()!,kuVersion);
        }
        ValidateDriverCommandKeys98(commandsInOrder);
        return commandsInOrder;
    }

    private static void ValidateDriverCommandKeys98(IReadOnlyList<DriverCommandKey98> commands)
    {
        if(commands.Count>4096||commands.Select(value=>value.Key).Distinct(StringComparer.Ordinal).Count()!=commands.Count)
            throw new InvalidDataException("Driver Command entries must be unique and bounded.");
        foreach(var command in commands)
        {
            string[] words=command.Key.Split(':');
            if(words.Length!=2||!int.TryParse(words[0],NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out _)||
                !uint.TryParse(words[1],NumberStyles.None,CultureInfo.InvariantCulture,out _)||command.Version is <0 or >127)
                throw new InvalidDataException("Driver Command rows carry a numeric KUID and version.");
        }
    }

    internal static void ValidateDriverCommandSoup98(JsonElement before,JsonElement after)
    {
        if(before.GetRawText()==after.GetRawText())return;
        _=DecodeDriverCommands98(after);
        var originalMetadata=before.EnumerateObject().Where(row=>row.Name.StartsWith("__",StringComparison.Ordinal));
        var editedMetadata=after.EnumerateObject().Where(row=>row.Name.StartsWith("__",StringComparison.Ordinal));
        if(!originalMetadata.Select(row=>(row.Name,row.Value.GetRawText())).SequenceEqual(
            editedMetadata.Select(row=>(row.Name,row.Value.GetRawText()))))
            throw new InvalidDataException("Driver Command source metadata is read-only.");
    }

    internal void SetDriverRuleCommands98(string sourceKey,IReadOnlyList<DriverCommandKey98> commands)
    {
        Permit(SurveyorScope93.Session);
        bool highland = HighlandRetainedSessionRules98.Applies(_document);
        int index;
        if (highland)
        {
            index = Array.FindIndex(_document.Rules, rule => rule.SourceKey == sourceKey && rule.Kuid == HighlandRetainedDriverCommands98.Asset);
            if (index < 0) throw new InvalidOperationException("Select the original Highland Driver Command rule.");
        }
        else
        {
            var graph=RequireRuleAdmission93();
            var node=graph.Nodes.Single(row=>row.SourceKey==sourceKey);
            if(SurveyorRuleStructure93.DescribeTemplate98(graph,node).GetProperty("resolvedScriptAsset").GetString()!="-3:10057:0")
                throw new InvalidOperationException("Only Driver Command uses the editable command list.");
            index = node.RuntimeIndex;
        }
        ValidateDriverCommandKeys98(commands);
        var rule=_document.Rules[index];
        var oldCommands=rule.Instance.GetProperty("commands");
        var nextCommands=new JsonObject();
        for(int i=0;i<commands.Count;i++)
        {
            var command=commands[i];
            nextCommands[i.ToString(CultureInfo.InvariantCulture)]=new JsonObject
            {
                ["kuid"]=new JsonObject { ["kuid"]=command.Key,["version"]=command.Version }
            };
        }
        foreach(var metadata in oldCommands.EnumerateObject().Where(row=>row.Name.StartsWith("__",StringComparison.Ordinal)))
            nextCommands[metadata.Name]=JsonNode.Parse(metadata.Value.GetRawText());
        var properties=JsonNode.Parse(rule.Instance.GetRawText())!.AsObject();
        properties["commands"]=nextCommands;
        var beforeModified=rule.Instance.GetProperty("drivercommandrule.modified");
        var modified=JsonSerializer.SerializeToElement(new[]{1});
        ValidatePropertyShape(beforeModified,modified);
        properties["drivercommandrule.modified"]=new JsonArray(1);
        var rules=_document.Rules.ToArray();
        rules[index]=rule with{Instance=JsonSerializer.SerializeToElement(properties)};
        if (highland) HighlandRetainedSessionRules98.Validate(rule, rules[index]);
        Commit(_document with{Rules=rules},"Edit available Driver Commands");
    }
}
#endif
