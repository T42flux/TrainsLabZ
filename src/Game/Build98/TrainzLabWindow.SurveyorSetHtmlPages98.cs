#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using static TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorSetHtmlPages98;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record SurveyorHtmlAsset98(string Name, JsonObject Identity, string[] OrderedPages);

    private SurveyorHtmlAsset98[] ReadSurveyorRuleHtmlAssets98()
    {
        using var catalog = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir, "ui", "profile-rules", "html-assets.json")));
        var installed = TrainzLab.Assets.ClassicSourceGroundTextures98.HtmlAsset.ReadCatalogue(_options.StateDir);
        var stock = catalog.RootElement.EnumerateArray().Select(asset => new SurveyorHtmlAsset98(
            asset.GetProperty("name").GetString()!, Parse(asset.GetProperty("identity")),
            asset.TryGetProperty("orderedPages", out var pages) ? pages.EnumerateArray().Select(item => item.GetString()!).ToArray() : [])).ToArray();
        var local = installed.Values.OrderBy(row => row.Source.Key.User).ThenBy(row => row.Source.Key.Content)
            .ThenBy(row => row.Source.Key.Version).Select(row => new SurveyorHtmlAsset98(row.Source.Name,
                new JsonObject { ["kuid"] = row.Identity, ["version"] = (int)row.Source.Key.Version }, row.OrderedPages()));
        return stock.Concat(local)
            .DistinctBy(row => (row.Identity["kuid"]!.GetValue<string>(), row.Identity["version"]!.GetValue<int>())).ToArray();
    }

    private void EditSurveyorSetHtmlPages98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var edit = new SurveyorSetHtmlPages98(rule.Instance);
        var assets = ReadSurveyorRuleHtmlAssets98();
        string[] assetNames = assets.Select(asset => asset.Name).ToArray();
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleBlackText98 = true;
        page.RuleScroll98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        bool changed = false;
        page.Ok = () =>
        {
            try { if (changed) draft.SetHtmlPages98(rule.SourceKey, edit); }
            finally { restore(); }
        };
        Describe();

        void Change(Action action)
        {
            action();
            changed = true;
            Describe();
        }

        RuleText98 Link(string key, string caption, Action action, bool? active = null, int? radio = null, bool box = false)
        {
            page.Commands[key] = action;
            return new(caption, new(key, caption, 0), Checked: active, RadioValue: radio, SourceCheckbox: box);
        }

        RuleText98 Radio(int index, string label = "")
            => Link("set-html/radio/" + index, label, () => Change(() => edit.Select(index)), edit.Selected == index, radio: index);

        RuleText98[] Format(string key, params RuleText98[] fields) => Regex.Split(strings[key], @"(\$[01])")
            .Where(part => part.Length != 0)
            .Select(part => part is "$0" or "$1" ? fields[part[1] - '0'] : new RuleText98(part)).ToArray();

        void EditText(string title, JsonObject holder, string key)
        {
            var entry = NewSurveyorDialog96("PropEditString", title);
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", title);
            SetText96(entry, "EDIT", holder[key]?.GetValue<string>() ?? "");
            entry.Cancel = Describe;
            entry.Ok = () => Change(() => holder[key] = Text96(entry, "EDIT"));
            ShowSurveyorDialog96(entry);
        }

        RuleText98 NameField(string path, string labels, JsonObject holder)
        {
            string value = holder["0"]?.GetValue<string>() ?? "";
            string text = (value.Length == 0 ? strings[labels + "-blank-0"] : value) + ".html";
            return Link(path, text, () => EditText(strings[labels + "-name-string/0"], holder, "0"));
        }

        RuleText98[] MessageRow(int index, string labels, bool appendExtension)
        {
            var group = edit.Group(index);
            int selected = Array.FindIndex(assets, asset => JsonNode.DeepEquals(asset.Identity, group[HtmlAsset]));
            string assetName = selected >= 0 ? assetNames[selected] : strings[labels + "-blank-string"];
            var assetField = Link($"set-html/{index}/asset", assetName, () =>
                choose(strings[labels + "-name-pageasset"], assetNames,
                    i => Change(() => group[HtmlAsset] = assets[i].Identity.DeepClone()), Describe, Math.Max(selected, 0)));
            var pageField = Link($"set-html/{index}/name", (group[PageName]?.GetValue<string>() ?? "") + (appendExtension ? ".html" : ""),
                () => EditText(strings[labels + "-name-pagename"], group, PageName));
            return [Radio(index), ..Format(labels + "-html-property", pageField, assetField)];
        }

        void Describe()
        {
            page.Commands.Clear();
            var operation = edit.Group(0);
            string[] operations = operation[EnumItems]!.AsObject().Select(item => strings[item.Value!.GetValue<string>()]).ToArray();
            int selectedOperation = operation[EnumIndex]![0]!.GetValue<int>();
            var command = Link("set-html/operation", selectedOperation >= 0 && selectedOperation < operations.Length
                ? operations[selectedOperation] : strings["page-operation-blank-string"],
                () => choose(strings["page-operation-name-itemname"], operations,
                    i => Change(() => operation[EnumIndex] = new JsonArray(i)), Describe, Math.Max(0, selectedOperation)));
            List<RuleText98[]> rows =
            [
                [new(strings["page-group-display-name"])],
                [Radio(0), ..Format("page-operation-html-property", command)],
                [Radio(1), ..Format("set-page-display-1", NameField("set-html/page", "set-page", edit.Group(1)[StringList]!.AsObject()))],
                [Radio(2, strings["page-group-item-browserparam"])]
            ];
            foreach (string field in new[] { "close", "scroll", "visible" })
            {
                var parameter = edit.Group(2)[Groups[2] + field + "/"]!;
                bool enabled = parameter[BoolValue]![0]!.GetValue<int>() != 0;
                string label = "browser-" + field + "-html-property-" + (enabled ? "true" : "false");
                // These templates wrap their inline link in $0 and $1.
                string[] parts = Regex.Split(strings[label], @"\$[01]");
                rows.Add([new(parts[0]), Link("set-html/browser/" + field, parts[1],
                    () => Change(() => parameter[BoolValue] = new JsonArray(enabled ? 0 : 1))), new(parts[2])]);
            }

            var flags = edit.Group(3);
            rows.Add([Radio(3), ..Format("page-flags-name-display-1", NameField("set-html/flag-page", "page-flags-name",
                flags[Groups[3] + "name/"]![StringList]!.AsObject()))]);
            var checklist = flags[Groups[3] + "setting/"]!["checklistpropertyhandler.items"]!.AsObject();
            foreach (var item in checklist)
            {
                string state = item.Value!.GetValue<string>();
                string flag = state[2..];
                bool enabled = state[0] == '1';
                rows.Add([Link("set-html/flag/" + flag, strings["page-flags-check-item-" + flag],
                    () => Change(() => checklist[item.Key] = (enabled ? "0" : "1") + state[1..]), enabled, box: true)]);
            }

            rows.Add(MessageRow(4, "msg-box-asset", appendExtension: true));
            rows.Add(MessageRow(5, "msg-box-text", appendExtension: false));
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
