#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorNavigation98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string asset,
        string title, IReadOnlyDictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose,
        Func<IReadOnlyList<string>> trainChoices, Func<IReadOnlyList<string>> trackmarkChoices)
    {
        bool display = asset == NavigationRules98.DisplayAsset;
        var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
        var navigation = display ? NavigationRules98.ReadDisplay(rule.Instance) : null;
        var points = navigation?.Points.ToList();
        var translations = new Dictionary<string, string>(
            rule.NavigationSessionStrings98 ?? new Dictionary<string, string>(), StringComparer.Ordinal);
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        page.Ok = () =>
        {
            try
            {
                if (navigation is not null)
                {
                    var value = NavigationRules98.WriteDisplay(navigation with { Points = points!.ToArray() });
                    draft.SetNavigationRule98(rule.SourceKey, asset, value, translations);
                }
                else draft.SetNavigationRule98(rule.SourceKey, asset, JsonSerializer.SerializeToElement(data), null);
            }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            page.Commands.Clear();
            if (navigation is { } model) DescribePoints(model);
            else DescribeSet();
            ShowSurveyorDialog96(page);
        }

        RuleText98 Link(string id, string label, Action change, int? radio = null, bool? selected = null)
        {
            page.Commands[id] = change;
            return new(label, new(id, label, 0), Checked: selected, RadioValue: radio);
        }

        RuleText98 Text(string id, string caption, string value, Action<string> accept) =>
            Link(id, value.Length == 0 ? strings["lbl-select"] : value, () =>
            {
                var edit = NewSurveyorDialog96("PropEditString", caption);
                edit.RuleBehind98 = page;
                SetText96(edit, "NAME", caption);
                SetText96(edit, "EDIT", value);
                edit.Cancel = Describe;
                edit.Ok = () => { accept(Text96(edit, "EDIT")); Describe(); };
                ShowSurveyorDialog96(edit);
            });

        RuleText98 Pick(string id, string caption, string value, Func<IReadOnlyList<string>> choices, Action<int, string> accept) =>
            Link(id, value.Length == 0 ? strings["lbl-select"] : value, () =>
            {
                var items = choices().ToArray();
                choose(caption, items, index => { accept(index, items[index]); Describe(); },
                    Describe, Math.Max(0, Array.IndexOf(items, value)));
            });

        void DescribeSet()
        {
            string name = data["set"]!.GetValue<string>();
            var set = Text("set", strings["property-name-set"], name, value => data["set"] = value);
            string template = asset == NavigationRules98.CheckAsset ? strings["description"] : strings["lbl-main"];
            RuleText98[] parts;
            if (asset == NavigationRules98.CheckAsset)
            {
                bool check = data["check"]![0]!.GetValue<int>() != 0;
                parts = [set, Link("check", strings[check ? "description-param-complete" : "description-param-incomplete"],
                    () => { data["check"] = new JsonArray(check ? 0 : 1); Describe(); })];
            }
            else if (asset == NavigationRules98.VisibilityAsset)
            {
                bool show = data["state"]![0]!.GetValue<int>() != 0;
                parts = [Link("state", strings[show ? "lbl-main-show" : "lbl-main-hide"],
                    () => { data["state"] = new JsonArray(show ? 0 : 1); Describe(); }), set];
            }
            else parts = [set];

            var row = new List<RuleText98>();
            for (int index = 0; index < parts.Length; index++)
            {
                int marker = template.IndexOf("$" + index, StringComparison.Ordinal);
                row.Add(new(template[..marker]));
                row.Add(parts[index]);
                template = template[(marker + 2)..];
            }
            row.Add(new(template));
            page.RuleParagraphs98 = [row.ToArray()];
        }

        void DescribePoints(NavigationDisplay98 model)
        {
            string[] modes = ["mode-sequential", "mode-sequential-skip", "mode-non-sequential"];
            string[] icons = Enumerable.Range(0, 9).Select(i => strings["lbl-icon-name-" + i]).ToArray();
            List<RuleText98[]> rows =
            [
                [new(strings["lbl-heading"])],
                [new(strings["lbl-id"]), Text("set-id", strings["property-name-id"], model.Id,
                    value => navigation = model with { Id = value })],
                [new(strings["lbl-train-filter"]), Pick("train", strings["property-name-train"], model.Train,
                    () => [strings["lbl-none"], .. trainChoices()],
                    (index, value) => navigation = model with { Train = index == 0 ? "" : value })],
                [new(strings["lbl-mode"])]
            ];
            for (int index = 0; index < modes.Length; index++)
            {
                int mode = index;
                string link = modes[index];
                rows.Add([Link(link, strings["lbl-" + link], () => { navigation = model with { Mode = mode }; Describe(); },
                    mode, mode == model.Mode)]);
            }

            for (int index = 0; index < points!.Count; index++)
            {
                int slot = index;
                var point = points[slot];
                string suffix = (slot + 1).ToString(CultureInfo.InvariantCulture);
                rows.Add(
                [
                    new(strings["lbl-trackmark"]), Pick("trackmark-" + suffix, strings["property-name-trackmark"], point.Trackmark,
                        trackmarkChoices, (_, value) => points[slot] = point with { Trackmark = value }),
                    new(strings["lbl-icon"]), Pick("icon-" + suffix, strings["property-name-icon"], icons[point.Icon],
                        () => icons, (value, _) => points[slot] = point with { Icon = value })
                ]);
                rows.Add(
                [
                    new(strings["lbl-text"]), Text("text-" + suffix, strings["property-name-text"],
                        translations.GetValueOrDefault(point.TextToken, ""), value => translations[point.TextToken] = value),
                    Link("rem-" + suffix, "Remove", () => { points.RemoveAt(slot); Describe(); }),
                    Link("add-" + suffix, "Add", () => AddAfter(slot + 1))
                ]);
            }
            rows.Add([Link("add-" + (points.Count + 1).ToString(CultureInfo.InvariantCulture), "Add", () => AddAfter(points.Count))]);
            page.RuleParagraphs98 = rows.ToArray();

            void AddAfter(int next)
            {
                points.Insert(next, new NavigationPoint98("", 0, model.Id + "-text-" + model.NextToken.ToString(CultureInfo.InvariantCulture)));
                navigation = model with { NextToken = checked(model.NextToken + 1) };
                Describe();
            }
        }
    }
}
#endif
