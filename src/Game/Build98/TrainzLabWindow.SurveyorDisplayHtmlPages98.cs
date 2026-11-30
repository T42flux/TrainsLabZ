#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using static TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorSetHtmlPages98;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorDisplayHtmlPages98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var edit = new SurveyorDisplayHtmlPages98(rule.Instance);
        var assets = ReadSurveyorRuleHtmlAssets98();
        string[] names = assets.Select(asset => asset.Name).ToArray();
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
            try { if (changed) draft.SetDisplayHtmlPages98(rule.SourceKey, edit); }
            finally { restore(); }
        };
        Describe();

        void Change(Action action)
        {
            action();
            changed = true;
            Describe();
        }

        RuleText98 Link(string key, string label, Action action, bool? active = null)
        {
            page.Commands[key] = action;
            return new(label, new(key, label, 0), Checked: active, SourceCheckbox: active.HasValue);
        }

        void Pick(string caption, Action<SurveyorHtmlAsset98> accept, int initial = 0)
            => choose(caption, names, index => Change(() => accept(assets[index])), Describe, Math.Max(initial, 0));

        int AssetIndex(JsonObject row) => Array.FindIndex(assets, option => JsonNode.DeepEquals(option.Identity, row[HtmlAsset]));

        RuleText98 PageLink(string key, string caption, JsonObject row)
        {
            string value = row[PageName]?.GetValue<string>() ?? "index";
            return Link(key, value + ".html", () =>
            {
                var field = NewSurveyorDialog96("PropEditString", caption);
                field.RuleBehind98 = page;
                SetText96(field, "NAME", caption);
                SetText96(field, "EDIT", value);
                field.Cancel = Describe;
                field.Ok = () => Change(() => row[PageName] = Text96(field, "EDIT"));
                ShowSurveyorDialog96(field);
            });
        }

        void Describe()
        {
            page.Commands.Clear();
            List<RuleText98[]> rows =
            [
                [new(strings["page-list-display-name"])],
                [new(strings["page-list-column0"] + "    "), new(strings["page-list-column1"])]
            ];
            foreach (var pair in edit.Pages)
            {
                var row = pair.Value!.AsObject();
                int index = AssetIndex(row);
                string label = index >= 0 ? names[index] : row[HtmlAsset]?["kuid"]?.GetValue<string>() ?? "";
                rows.Add([PageLink("display-html/page/" + pair.Key, strings["page-item-name-pagename"], row), new("    " + label + "    "),
                    Link("display-html/delete/" + pair.Key, strings["page-list-delete"], () => Change(() => edit.Pages.Remove(pair.Key)))]);
            }
            rows.Add([Link("display-html/add", strings["page-list-add"], () => Pick(strings["page-list-name-add"], item => edit.Add(item.Identity)))]);
            rows.Add([Link("display-html/add-all", strings["page-list-add-all"], () => Pick(strings["page-list-name-add-all"], item =>
            {
                foreach (string entry in item.OrderedPages)
                    edit.Add(item.Identity, entry);
            }))]);
            rows.Add([Link("display-html/delete-all", strings["page-list-delete-all"], () => Change(edit.Pages.Clear))]);
            rows.Add([new(strings["browser-param-display-name"])]);
            foreach (var option in edit.Options)
            {
                string state = option.Value!.GetValue<string>();
                string name = state[2..].ToLowerInvariant();
                bool checkedValue = state[0] == '1';
                rows.Add([Link("display-html/option/" + name, strings["browser-param-item-" + name],
                    () => Change(() => edit.Options[option.Key] = (checkedValue ? "0" : "1") + state[1..]), checkedValue)]);
            }
            var hidden = edit.HiddenButton;
            int selected = AssetIndex(hidden);
            var field = PageLink("display-html/hidden/page", strings["hidden-button-name-pagename"], hidden);
            var asset = Link("display-html/hidden/asset", selected >= 0 ? names[selected] : strings["hidden-button-blank-string"],
                () => Pick(strings["hidden-button-name-pageasset"], item => hidden[HtmlAsset] = item.Identity.DeepClone(), selected));
            rows.Add(Regex.Split(strings["hidden-button-html-property"], @"(\$[01])")
                .Select(part => part == "$0" ? field : part == "$1" ? asset : new RuleText98(part)).ToArray());
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
