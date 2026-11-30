#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record SurveyorBooleanField98(string? Group, string Caption, bool Checkbox);

    private void EditSurveyorBooleanRule98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string identity, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore)
    {
        const string propertyName = "genericboolhandler.boolvalue";
        SurveyorBooleanField98[] fields = identity switch
        {
            "-18:1222:0" => [new("runonce/", "minimap-run-once-html-checkbox", true), new("waitminimap/", "wait-minimap-html-property-", false)],
            "-18:1248:0" => [new(null, "minimap-onoff-html-property-", false)],
            "-18:1257:0" => [new(null, "derail-run-once-html-checkbox", true)],
            _ => throw new InvalidOperationException("No original boolean rule schema for " + identity)
        };
        bool[] original = fields.Select(field => CompiledSessionProperties83.Flag(
            field.Group is null ? rule.Instance : rule.Instance.GetProperty(field.Group), propertyName)).ToArray();
        var values = (bool[])original.Clone();
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleBlackText98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        page.Ok = () =>
        {
            try
            {
                for (int index = 0; index < fields.Length; index++)
                {
                    if (values[index] == original[index]) continue;
                    var property = JsonSerializer.SerializeToElement(values[index] ? 1 : 0);
                    if (fields[index].Group is { } group)
                        draft.SetRulePropertyPath93(rule.SourceKey, [group, propertyName], property);
                    else draft.SetRuleProperty(rule.SourceKey, propertyName, property);
                }
            }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            page.Commands.Clear();
            var rows = new List<RuleText98[]>();
            for (int index = 0; index < fields.Length; index++)
            {
                int slot = index;
                var field = fields[slot];
                string key = "bool:" + (field.Group ?? propertyName);
                bool active = values[slot];
                page.Commands[key] = () => { values[slot] = !values[slot]; Describe(); };
                if (field.Checkbox)
                {
                    string text = strings[field.Caption];
                    rows.Add([new(text, new(key, text, 0), active, SourceCheckbox: true)]);
                    continue;
                }
                string description = strings[field.Caption + (active ? "true" : "false")];
                int start = description.IndexOf("$0", StringComparison.Ordinal);
                int end = description.IndexOf("$1", StringComparison.Ordinal);
                string link = description[(start + 2)..end];
                rows.Add([new(description[..start]), new(link, new(key, link, 0)), new(description[(end + 2)..])]);
            }
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
