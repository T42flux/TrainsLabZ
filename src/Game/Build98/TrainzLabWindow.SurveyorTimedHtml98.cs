#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private static (int Number, string Variable) TimedHtmlScalar98(string input, int previous)
        => input.Length != 0 && (char.IsAsciiDigit(input[0]) || input[0] is '+' or '-')
            ? (RuleIntegerText98(input), "")
            : (previous, input);

    private void EditSurveyorTimedHtml98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> labels, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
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
            try { if (changed) draft.SetTimedHtml98(rule.SourceKey, JsonSerializer.SerializeToElement(data)); }
            finally { restore(); }
        };
        Describe();

        RuleText98 Link(string key, string caption, Action run)
        {
            string id = "timed-html/" + key;
            page.Commands[id] = run;
            return new(caption, new(id, caption, 0));
        }

        void EditText(string key, string value, Action<string> apply)
        {
            var entry = NewSurveyorDialog96("PropEditString", key);
            entry.RuleBehind98 = page;
            entry.Edit["EDIT"] = new NativeSettingsEditor(false, 40);
            SetText96(entry, "NAME", key);
            SetText96(entry, "EDIT", value);
            string displayed = Text96(entry, "EDIT");
            entry.Cancel = Describe;
            entry.Ok = () =>
            {
                string submitted = Text96(entry, "EDIT");
                // Keep original control bytes in stored variables when the field is opened and accepted unchanged.
                if (submitted != displayed)
                {
                    apply(submitted);
                    changed = true;
                }
                Describe();
            };
            ShowSurveyorDialog96(entry);
        }

        void Describe()
        {
            page.Commands.Clear();
            int selected = Array.FindIndex(assets, asset => JsonNode.DeepEquals(asset.Identity, data["html-kuid"]));
            string assetName = selected >= 0 ? assetNames[selected] : labels["asset-select"];
            string pageName = data["html-page"]!.GetValue<string>();
            if (pageName.Length == 0) pageName = "index";
            List<RuleText98[]> rows =
            [
                [new(labels["html-title"])],
                [new(labels["asset-header"] + " "), Link("assetname", assetName, () =>
                    choose("assetname", assetNames, index =>
                    {
                        data["html-kuid"] = assets[index].Identity.DeepClone();
                        changed = true;
                        Describe();
                    }, Describe, Math.Max(0, selected)))],
                [new(labels["page-header"] + " "), Link("pagename", pageName + ".html", () =>
                    EditText("pagename", pageName, value => data["html-page"] = value))]
            ];
            foreach (string key in new[] { "duration", "left", "top", "width", "height" })
            {
                int number = data[key]![0]!.GetValue<int>();
                string variable = data["v" + key]!.GetValue<string>();
                string value = variable.Length == 0 ? number.ToString(CultureInfo.InvariantCulture) : variable;
                rows.Add([new(labels[key + "-header"] + " "), Link(key, value, () => EditText(key, value, input =>
                {
                    var scalar = TimedHtmlScalar98(input, number);
                    data[key] = new JsonArray(scalar.Number);
                    data["v" + key] = scalar.Variable;
                }))]);
            }
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
