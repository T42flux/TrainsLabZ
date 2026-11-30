using System.Net;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

internal static class ObjectiveRules98
{
    internal const string NewAsset = "-19:2039:0", ClearAsset = "-19:2040:0", RemoveAsset = "-19:2041:0";
    internal const string NewClass = "ObjectiveNewRule", ClearClass = "ObjectiveClearRule", RemoveClass = "ObjectiveRemoveRule";
    internal const string NameField = "objectivenewrule.objectivename", NewId = "objectivenewrule.objectiveuniqueid";
    internal const string RemoveId = "objectiveremoverule.objectiveuniqueid", IconField = "objectivenewrule.objectiveasset";

    internal static JsonElement Fresh(string asset)
    {
        var fields = new Dictionary<string,object> { ["scenariobehavior.stateflags"] = new[] { 1 } };
        if (asset == NewAsset)
        {
            fields[NameField] = "";
            fields[NewId] = "";
        }
        if (asset == RemoveAsset) fields[RemoveId] = "";
        return JsonSerializer.SerializeToElement(fields);
    }
}

internal sealed record SessionObjective98(string Id, string Name, JsonElement? Icon);

public sealed partial class GslHost
{
    private const string ObjectiveLibrary98 = "-19:10198";
    private const string ObjectivePage98 = "objective-list";
    private List<SessionObjective98> _objectives98 = [];
    private sealed record ObjectiveSaved98(JsonElement Properties);
    internal IReadOnlyList<SessionObjective98> Objectives98 => _objectives98;
    internal bool ObjectiveButtonAvailable98 { get; private set; }

    internal JsonElement ObjectiveListProperties98()
    {
        var result = new Dictionary<string,object> { ["objectives.objectivecount"] = new[] { _objectives98.Count } };
        for (int i = 0; i < _objectives98.Count; i++)
        {
            var item = _objectives98[i];
            var row = new Dictionary<string,object> { ["objective.uniqueid"] = item.Id, ["objective.name"] = item.Name };
            if (item.Icon.HasValue) row["objective.asset"] = item.Icon.Value;
            result["objectives.objectives" + i.ToString(System.Globalization.CultureInfo.InvariantCulture)] = row;
        }
        return JsonSerializer.SerializeToElement(result);
    }

    private static List<SessionObjective98> PrepareObjectives98(ObjectiveSaved98? saved,bool readLive)
    {
        var entries = new List<SessionObjective98>();
        if (saved is null) return entries;
        var data = saved.Properties;
        int count = data.GetProperty("objectives.objectivecount")[0].GetInt32();
        if (count < 0 || data.EnumerateObject().Count()-1 != count)
            throw new InvalidDataException("Invalid objective count in the session save.");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        for (int i=0;i<count;i++)
        {
            var row = data.GetProperty("objectives.objectives"+i.ToString(System.Globalization.CultureInfo.InvariantCulture));
            string id=row.GetProperty("objective.uniqueid").GetString() ?? throw new InvalidDataException("Missing objective ID.");
            string name=row.GetProperty("objective.name").GetString() ?? throw new InvalidDataException("Missing objective name.");
            if (!ids.Add(id)) throw new InvalidDataException("Duplicate saved objective ID.");
            JsonElement? icon = row.TryGetProperty("objective.asset",out var asset) ? asset : null;
            if (icon.HasValue && (string.IsNullOrEmpty(asset.GetProperty("kuid").GetString()) ||
                asset.GetProperty("version").GetInt32() is <0 or >127)) throw new InvalidDataException("Invalid objective icon.");
            // A fresh original ObjectiveList ignores a nonempty property soup.
            // The in-process rollback must restore the pre-transaction values.
            if (readLive) entries.Add(new(id,name,icon?.Clone()));
        }
        return entries;
    }

    private CompiledSessionEffectResult83 ApplyObjectiveRule98(CompiledSessionEffectRequest83 request)
    {
        ObjectiveButtonAvailable98 = true;
        var data = request.Properties;
        switch (request.ClassName)
        {
            case ObjectiveRules98.NewClass:
                string id = data.GetProperty(ObjectiveRules98.NewId).GetString()!;
                string name = data.GetProperty(ObjectiveRules98.NameField).GetString()!;
                var entry = new SessionObjective98(id,name,data.TryGetProperty(ObjectiveRules98.IconField,out var icon) ? icon.Clone() : null);
                int index = _objectives98.FindIndex(o => o.Id == id);
                if (index >= 0)
                {
                    _objectives98[index] = entry;
                    break; // The original returns before refreshing an open window on replacement.
                }
                _objectives98.Add(entry);
                RefreshObjectiveBrowser98();
                break;
            case ObjectiveRules98.RemoveClass:
                string remove = data.GetProperty(ObjectiveRules98.RemoveId).GetString()!;
                _objectives98.RemoveAll(o => o.Id == remove);
                RefreshObjectiveBrowser98();
                break;
            case ObjectiveRules98.ClearClass:
                _objectives98.Clear();
                RefreshObjectiveBrowser98();
                break;
            default: throw new InvalidDataException("Unsupported objective operation.");
        }
        compiledSessionsBaseCalls83++;
        return new(true);
    }

    private string RenderObjectiveList98()
    {
        var html = new StringBuilder();
        foreach (var objective in _objectives98)
        {
            if (objective.Icon is { } icon)
            {
                string key = MessagePopupIcon98.BrowserKeyFor(icon.GetProperty("kuid").GetString()!,icon.GetProperty("version").GetInt32());
                if (directBrowserAssetImages83.TryGetValue(ObjectiveLibrary98,out var images) && images.ContainsKey(key))
                    html.Append("<img width=32 height=32 kuid='").Append(key).Append("'> ");
            }
            html.Append("<font color=#FFFFFF>").Append(WebUtility.HtmlEncode(objective.Name)).Append("</font>");
        }
        return html.ToString();
    }

    private int? VisibleObjectiveBrowser98() => directBrowsers83.Values
        .FirstOrDefault(b => b.View.Owner == "ObjectiveList" && b.View.Visible)?.View.Id;

    private void RefreshObjectiveBrowser98()
    {
        if (VisibleObjectiveBrowser98() is int id)
            ChangeDirectBrowser83(id,view => view with { Html = RenderObjectiveList98() });
    }

    internal void ToggleObjectives98()
    {
        if (!ObjectiveButtonAvailable98) return;
        if (VisibleObjectiveBrowser98() is int id) CloseDirectBrowser83(id);
        else OpenDirectSessionBrowser83(ObjectiveLibrary98,ObjectivePage98,RenderObjectiveList98(),
            [100,100,500,500],0,[0,0],owner:"ObjectiveList");
    }
}
