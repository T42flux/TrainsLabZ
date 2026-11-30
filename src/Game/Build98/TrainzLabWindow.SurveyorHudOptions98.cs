#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorListRule98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string identity,
        RuleArt98 visual, SvDialog96 profile, Action restore)
    {
        var page = HudOptionsPage98(visual.Title, profile, restore);
        page.RuleParagraphs98 = [[new(visual.Description)]];
        if (identity == SurveyorGlobalRuleTemplates98.ProgressiveList)
        {
            const string key = SurveyorGlobalRuleTemplates98.ProgressMode;
            int original = ReadRuleProperty98(rule, key);
            int mode = original;
            Describe();
            page.Commands[key] = () =>
            {
                mode = AuthoredListRule98.AdvanceProgressMode(mode);
                Describe();
            };
            page.Ok = () =>
            {
                if (mode != original)
                    draft.SetRuleProperty(rule.SourceKey, key, JsonSerializer.SerializeToElement(mode));
                restore();
            };

            void Describe()
            {
                string label = mode switch
                {
                    0 => "Restart from the first child",
                    1 => "Repeat the last child",
                    2 => "Stop after the last child",
                    _ => throw new InvalidDataException("Progressive List mode is outside the original range.")
                };
                page.RuleParagraphs98 = [[new(visual.Description)], [new(label, new(key, "End of list", 0))]];
            }
        }
        ShowSurveyorDialog96(page);
    }

    private void EditSurveyorHudPanel98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        int original = SourceHudOptions98.PanelIndex(rule.Instance), selected = original;
        bool originalShow = CompiledSessionProperties83.Flag(rule.Instance, SourceHudOptions98.ShowPanelKey), show = originalShow;
        string[] options = SourceHudOptions98.Panels.Select(id => strings[id]).ToArray();
        var page = HudOptionsPage98(title, profile, restore);
        page.Ok = () =>
        {
            try { if (selected != original || show != originalShow) draft.SetHudPanelRule98(rule.SourceKey, selected, show); }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            const string toggle = "hud-panel/showHide", item = "hud-panel/itemName";
            string caption = strings["show-hide-panel-name-itemname"];
            string display = SourceHudOptions98.Panel(selected) is { } id ? strings[id]
                : ShowVariablePlain98(strings["show-hide-panel-blank-string"]);
            string template = strings["show-hide-panel-html-property-" + (show ? "true" : "false")];
            int open = template.IndexOf("$0", StringComparison.Ordinal), close = template.IndexOf("$1", StringComparison.Ordinal);
            int panel = template.IndexOf("$2", StringComparison.Ordinal);
            page.Commands[toggle] = () => { show = !show; Describe(); };
            page.Commands[item] = () => choose(caption, options, index => { selected = index; Describe(); },
                Describe, Math.Clamp(selected, 0, options.Length - 1));
            page.RuleParagraphs98 =
            [
                [new(template[..open]), new(template[(open + 2)..close], new(toggle, strings["show-hide-panel-name-showhide"], 0)),
                    new(template[(close + 2)..panel]), new(display, new(item, caption, 0)), new(template[(panel + 2)..])]
            ];
            ShowSurveyorDialog96(page);
        }
    }

    private void EditSurveyorMinimapOptions98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore)
    {
        bool[] original = SourceHudOptions98.MapSettings(rule.Instance);
        var settings = (bool[])original.Clone();
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        EnsureSurveyorRuleImage98("profile-rules/checkbox-off.png");
        EnsureSurveyorRuleImage98("profile-rules/checkbox-on.png");
        page.Ok = () =>
        {
            try { if (!settings.SequenceEqual(original)) draft.SetMinimapOptionsRule98(rule.SourceKey, settings); }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            List<RuleText98[]> rows = [[new(strings["minimap-display-name"])]];
            for (int i = 0; i < settings.Length; i++)
            {
                int index = i;
                string key = "itemSetting/" + SourceHudOptions98.IndexKey(index);
                string text = strings["minimap-item-" + SourceHudOptions98.MapItems[index].Id];
                page.Commands[key] = () => { settings[index] = !settings[index]; Describe(); };
                rows.Add([new(text, new(key, text, 0), Checked: settings[index], SourceCheckbox: true)]);
            }
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }

    private SvDialog96 HudOptionsPage98(string title, SvDialog96 profile, Action restore)
    {
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleBlackText98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        page.Ok = restore;
        return page;
    }
}
#endif
