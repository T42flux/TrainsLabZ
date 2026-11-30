#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using static TrainzLab.Engine.SourceSpeedingCheck98;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorSpeedingCheck98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> labels, SvDialog96 profile, Action restore)
    {
        var values = SurveyorSetHtmlPages98.Parse(rule.Instance);
        int units = values[UnitsTag]?[0]?.GetValue<int>() ?? 2;
        float tolerance = values[ToleranceTag]?[0]?.GetValue<float>() ?? DefaultTolerance;
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleBlackText98 = true;
        page.RuleScroll98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        bool dirty = false;
        page.Ok = () =>
        {
            try
            {
                if (!dirty) return;
                values[ToleranceTag] = new JsonArray(tolerance);
                values[UnitsTag] = new JsonArray(units);
                draft.SetTypedRuleInstance98(rule.SourceKey, "60850:89004:1", JsonSerializer.SerializeToElement(values));
            }
            finally { restore(); }
        };
        const string toleranceLink = "speeding/tolerance", unitsLink = "speeding/units";
        page.Commands[toleranceLink] = EditTolerance;
        page.Commands[unitsLink] = () =>
        {
            units = NextUnits(units);
            dirty = true;
            Describe();
        };
        Describe();

        string Format(float number) => number.ToString("R", CultureInfo.InvariantCulture);

        void Describe()
        {
            string label = labels[units switch { 1 => "html_description_units_kph", 2 => "html_description_units_mph", _ => "html_description_units_mps" }];
            page.RuleParagraphs98 = [[new(labels["html_heading"])],
                Regex.Split(labels["html_description"], @"(\$[01])").Select(part => part switch
                {
                    "$0" => new RuleText98(Format(DisplayedTolerance(tolerance, units)), new(toleranceLink, labels["str_property_name_tolerance"], 0)),
                    "$1" => new RuleText98(label, new(unitsLink, labels["str_property_name_units"], 0)),
                    _ => new RuleText98(part)
                }).ToArray()];
            ShowSurveyorDialog96(page);
        }

        void EditTolerance()
        {
            string label = labels["str_property_name_tolerance"];
            var entry = NewSurveyorDialog96("PropEditValue", label);
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", label);
            SetText96(entry, "EDIT", Format(DisplayedTolerance(tolerance, units)));
            entry.Cancel = Describe;
            float Read() => float.TryParse(Text96(entry, "EDIT"), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) &&
                float.IsFinite(value) ? Math.Clamp(value, 0, 1000) : 0;
            void Step(float delta) => SetText96(entry, "EDIT", Format(Math.Clamp(Read() + delta, 0, 1000)));
            entry.Commands["DECV"] = () => Step(-.1f);
            entry.Commands["INCV"] = () => Step(.1f);
            entry.Ok = () =>
            {
                tolerance = StoredTolerance(Read(), units);
                dirty = true;
                Describe();
            };
            ShowSurveyorDialog96(entry);
        }
    }
}
#endif
