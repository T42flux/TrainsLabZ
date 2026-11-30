#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.RegularExpressions;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorFlash98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title, bool icons,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var original = SurveyorAuthoring93.ReadFlashRule98(rule.Instance, icons);
        var settings = original;
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        EnsureSurveyorRuleImage98("profile-rules/radiobutton-off.png");
        EnsureSurveyorRuleImage98("profile-rules/radiobutton-on.png");
        page.Ok = () =>
        {
            try { if (original != settings) draft.SetFlashRule98(rule.SourceKey, icons, settings); }
            finally { restore(); }
        };
        Describe();

        void Change(bool timed, SurveyorFlashChoice98 choice)
        {
            settings = timed ? settings with { Timed = choice } : settings with { Toggle = choice };
            Describe();
        }

        RuleText98 Link(string id, string display, string caption, Action edit)
        {
            page.Commands[id] = edit;
            return new(display, new(id, caption, 0));
        }

        void Describe()
        {
            page.Commands.Clear();
            string intro = icons ? "flash-icon-display-name" : "flash-panel-group-display-name";
            page.RuleParagraphs98 = [[new(ShowVariablePlain98(strings[intro]))], Terms(true), Terms(false)];
            ShowSurveyorDialog96(page);
        }

        RuleText98[] Terms(bool timed)
        {
            var entry = timed ? settings.Timed : settings.Toggle;
            int mode = timed ? 0 : 1;
            string root = timed ? "time/item/" : "onOff/item/";
            string prefix = "flash-" + (icons ? "icon-" : "panel-") + (timed ? "time" : "onoff");
            string blank = ShowVariablePlain98(strings[prefix + "-blank-string"]);
            int panelCount = icons ? 4 : 6;
            string[] panels = Enumerable.Range(0, panelCount).Select(i =>
                strings[prefix + "-item" + i.ToString(CultureInfo.InvariantCulture)]).ToArray();
            string panelCaption = strings[prefix + "-name-itemname"];
            string? panel = entry.Panel >= 0 && entry.Panel < panels.Length ? panels[entry.Panel] : null;
            var panelLink = Link(root + "itemName", panel is null ? blank : strings[panel], panelCaption, () =>
                choose(panelCaption, panels.Select(id => strings[id]).ToArray(), selected =>
                    Change(timed, selected == entry.Panel ? entry : entry with { Panel = selected, Icon = -1 }), Describe,
                    Math.Clamp(entry.Panel, 0, panels.Length - 1)));
            RuleText98 control;
            if (timed)
            {
                string caption = strings[prefix + "-name-duration"];
                string shown = entry.Value.ToString(CultureInfo.InvariantCulture);
                control = Link(root + "duration", shown, caption, () => EditDuration(entry, caption, shown));
            }
            else
            {
                string shown = strings[prefix + (entry.Value != 0 ? "-html-true" : "-html-false")];
                control = Link(root + "startStop", shown, shown, () => Change(false, entry with { Value = entry.Value == 0 ? 1 : 0 }));
            }
            RuleText98[] fields = timed ? [panelLink, control] : [control, panelLink];
            if (icons)
            {
                string caption = strings[prefix + "-name-subitem"];
                string[] labels = panel is null ? [] : Enumerable.Range(0, entry.Panel is 1 or 2 ? 4 : 7)
                    .Select(index => strings[panel + "-item-" + strings[panel + "-item" +
                        index.ToString(CultureInfo.InvariantCulture)].ToLowerInvariant()]).ToArray();
                string selected = entry.Icon >= 0 && entry.Icon < labels.Length ? labels[entry.Icon] : blank;
                var iconLink = Link(root + "subItem", selected, caption, () =>
                {
                    if (labels.Length == 0)
                    {
                        choose(caption, [strings[prefix + "-empty-sub-list"]], _ => Describe(), Describe, 0);
                        return;
                    }
                    choose(caption, labels, choice => Change(timed, entry with { Icon = choice }), Describe,
                        Math.Clamp(entry.Icon, 0, labels.Length - 1));
                });
                fields = timed ? [iconLink, panelLink, control] : [control, iconLink, panelLink];
            }
            string radio = "itemSetting/" + mode.ToString(CultureInfo.InvariantCulture);
            page.Commands[radio] = () => { settings = settings with { Mode = mode }; Describe(); };
            List<RuleText98> row = [new("", new(radio, "", 0), Checked: settings.Mode == mode, RadioValue: mode, HangingIndent: true)];
            foreach (string part in Regex.Split(strings[prefix + "-html-property"], @"(\$[012])"))
                if (part.Length > 0) row.Add(part is "$0" or "$1" or "$2" ? fields[part[1] - '0'] : new(part));
            return row.ToArray();
        }

        void EditDuration(SurveyorFlashChoice98 before, string title, string shown)
        {
            var entry = NewSurveyorDialog96("PropEditValue", title);
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", title);
            SetText96(entry, "EDIT", shown);
            int Input() => RuleIntegerText98(Text96(entry, "EDIT"));
            void Step(int step)
            {
                int value = Math.Clamp(Input(), 1, 20);
                SetText96(entry, "EDIT", Math.Clamp(value + step, 1, 20).ToString(CultureInfo.InvariantCulture));
            }
            entry.Commands["DECV"] = () => Step(-1);
            entry.Commands["INCV"] = () => Step(1);
            entry.Cancel = Describe;
            entry.Ok = () => Change(true, before with { Value = Math.Max(1, Input()) });
            ShowSurveyorDialog96(entry);
        }
    }
}
#endif
