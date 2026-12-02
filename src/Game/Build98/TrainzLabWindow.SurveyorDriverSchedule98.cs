#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorDriverSchedule98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var original = SurveyorSetHtmlPages98.Parse(rule.Instance);
        var values = original.DeepClone().AsObject();
        var selector = values["s_driver"]!.AsObject();
        var modes = values["s_options"]!.AsObject();
        var portraits = TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter
            .ReadChoices(_options.AssetsDir, _options.StateDir);
        var setup = draft.Snapshot().Rules.FirstOrDefault(row => row.Kuid == "-16:2025")?.Instance;
        var namedDrivers = setup is { } setupSoup && setupSoup.TryGetProperty("drivers", out var rows)
            ? rows.EnumerateObject().Where(row => uint.TryParse(row.Name, out _))
                .OrderBy(row => uint.Parse(row.Name, CultureInfo.InvariantCulture))
                .Select(row => (Name: CompiledSessionProperties83.Text(row.Value, "name"),
                    Identity: CompiledSessionProperties83.Find(row.Value, "driver"))).ToArray()
            : [];
        string[] choices = setup is null ? [] : namedDrivers.Length != 0 ? namedDrivers.Select(row => row.Name).ToArray() :
            portraits.Select(row => row.Name).ToArray();
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        page.Ok = () =>
        {
            try { if (!JsonNode.DeepEquals(original, values)) draft.SetDriverSchedule98(rule.SourceKey, values); }
            finally { restore(); }
        };
        Describe();

        RuleText98 Link(string key, string text, Action action, string? asset)
        {
            page.Commands[key] = action;
            if (asset is not null) EnsureSurveyorRuleImage98(asset);
            return new(text, new(key, text, 0), Picture: asset);
        }

        void Describe()
        {
            page.Commands.Clear();
            string name = selector["t_driver"]?.GetValue<string>() ?? "";
            string? portrait;
            if (name.Length == 0) portrait = portraits.FirstOrDefault()?.Image;
            else if (namedDrivers.FirstOrDefault(row => row.Name == name).Identity is { } identity)
            {
                string key = CompiledSessionProperties83.Scalar(identity);
                int version = identity.ValueKind == JsonValueKind.Object && identity.TryGetProperty("version", out var revision) &&
                    revision.TryGetInt32(out int value) ? value : 0;
                portrait = (portraits.FirstOrDefault(row => row.BaseKey == key && row.Version == version) ??
                    portraits.FirstOrDefault(row => row.BaseKey == key && row.Source is null))?.Image;
            }
            else portrait = portraits.FirstOrDefault(row => row.Name == name)?.Image;
            if (portrait is null && setup is not null && name.Length != 0)
            {
                selector["t_driver"] = "";
                name = "";
                portrait = portraits.FirstOrDefault()?.Image;
            }
            string caption = strings["str_property_select_driver"];
            List<RuleText98[]> body =
            [
                [new(strings["html_description_header1"] + " "), new((name.Length == 0 ? strings["str_driver_undefined"] : name) + " "),
                    Link("driver", portrait is null ? strings["html_description_missing_asset"] : "", () =>
                        choose(caption, choices, index => { selector["t_driver"] = choices[index]; Describe(); }, Describe,
                            Math.Max(0, Array.IndexOf(choices, name))), portrait)],
                [new(strings["html_description_header2"])]
            ];
            // The original Driver Schedule HTML reserves 80 units for its embedded order bar.
            AppendSurveyorDriverQueue98(page, draft, body, values["driver-commands"]!.AsObject(), "/schedule", Link, choose, Describe, Describe);
            for (int index = 1; index <= 4; index++)
            {
                int selected = index;
                string key = "option" + index.ToString(CultureInfo.InvariantCulture);
                string label = strings["str_" + key];
                page.Commands[key] = () =>
                {
                    for (int option = 1; option <= 4; option++)
                        modes["option" + option.ToString(CultureInfo.InvariantCulture)] = new JsonArray(option == selected ? 1 : 0);
                    Describe();
                };
                bool active = ((modes[key] as JsonArray)?[0]?.GetValue<int>() ?? (index == 1 ? 1 : 0)) != 0;
                body.Add([new(label, new(key, label, 0), Checked: active, RadioValue: selected)]);
            }
            page.RuleParagraphs98 = body.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
