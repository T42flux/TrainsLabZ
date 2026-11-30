#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using static TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorCameraEdit98;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorFade98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> labels, SvDialog96 profile, Action restore)
    {
        var values = SurveyorSetHtmlPages98.Parse(rule.Instance);
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleBlackText98 = true;
        page.RuleScroll98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        bool dirty = false, showHelp = false;
        page.Ok = () =>
        {
            try { if (dirty) draft.SetTypedRuleInstance98(rule.SourceKey, "190611:200000:0", JsonSerializer.SerializeToElement(values)); }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            var rows = new List<RuleText98[]>();
            foreach (string key in new[] { "red", "green", "blue", "alpha", "time" })
            {
                string id = "fade/" + key;
                string shown = key == "time" ? values[key]![0]!.GetValue<float>().ToString("R", CultureInfo.InvariantCulture)
                    : values[key]![0]!.GetValue<int>().ToString(CultureInfo.InvariantCulture);
                page.Commands[id] = () => Edit(key, shown);
                rows.Add([new(labels[key] + " : "), new(shown, new(id, labels[key], 0))]);
            }
            if (showHelp)
                for (int i = 0; i < 4; i++) rows.Add([new(labels["description" + i])]);
            else
            {
                page.Commands["fade/help"] = () => { showHelp = true; Describe(); };
                rows.Add([new(labels["help"], new("fade/help", labels["help"], 0))]);
            }
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }

        void Edit(string key, string shown)
        {
            bool duration = key == "time";
            var entry = NewSurveyorDialog96(duration ? "PropEditString" : "PropEditValue", labels[key]);
            entry.RuleBehind98 = page;
            SetText96(entry, "NAME", labels[key]);
            SetText96(entry, "EDIT", shown);
            entry.Cancel = Describe;
            int ColourValue() => Math.Clamp(RuleIntegerText98(Text96(entry, "EDIT")), 0, 100);
            if (!duration)
            {
                entry.Commands["DECV"] = () => SetText96(entry, "EDIT", Math.Max(0, ColourValue() - 1).ToString(CultureInfo.InvariantCulture));
                entry.Commands["INCV"] = () => SetText96(entry, "EDIT", Math.Min(100, ColourValue() + 1).ToString(CultureInfo.InvariantCulture));
            }
            entry.Ok = () =>
            {
                if (!duration)
                {
                    values[key] = new JsonArray(ColourValue());
                    dirty = true;
                }
                else if (float.TryParse(Text96(entry, "EDIT"), NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds) && float.IsFinite(seconds))
                {
                    values[key] = new JsonArray(seconds);
                    dirty = true;
                }
                Describe();
            };
            ShowSurveyorDialog96(entry);
        }
    }

    private void EditSurveyorSetCamera98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> labels, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var values = new SurveyorCameraEdit98(rule.Instance);
        var surveyor = _surveyorEditor90 ?? throw new InvalidOperationException("Surveyor is not open.");
        var vehicles = surveyor.TriggerFilterVehicles98().Select(item => item.Name).ToArray();
        var junctions = surveyor.SetJunctionChoices98();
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
            try { if (dirty) draft.SetTypedRuleInstance98(rule.SourceKey, "-18:1253:0", values.Save()); }
            finally { restore(); }
        };
        Describe();

        void Change(Action action)
        {
            action();
            dirty = true;
            Describe();
        }

        RuleText98 Link(string key, string caption, Action action, bool? selected = null, int? radio = null)
        {
            string id = "set-camera/" + key;
            page.Commands[id] = action;
            return new(caption, new(id, caption, 0), Checked: selected, RadioValue: radio, SourceCheckbox: selected.HasValue && !radio.HasValue);
        }

        RuleText98 Toggle(JsonObject items, string row, string key, string caption)
        {
            bool enabled = Enabled(items, row);
            return Link(key, caption, () => Change(() => SetFlag(items, row, !enabled)), enabled);
        }

        RuleText98[] TargetRow(int index, string kind, string[] options)
        {
            var target = values.TargetItem(index);
            string name = target[TargetName]?.GetValue<string>() ?? "";
            string prefix = "target-" + kind;
            string[] description = labels[prefix + "-object-html-property"].Split("$0", 2, StringSplitOptions.None);
            return [Link("target/" + kind + "/radio", "", () => Change(() => values.SelectTarget(index)),
                    values.Target[TargetIndex]![0]!.GetValue<int>() == index, index),
                new(description[0]), Link("target/" + kind + "/name", name.Length == 0 ? labels[prefix + "-blank-string"] : name,
                    () => choose(labels[prefix + "-name-gameobjectname"], options,
                        selected => Change(() => target[TargetName] = options[selected]), Describe, Math.Max(0, Array.IndexOf(options, name)))),
                new(description[1])];
        }

        void Describe()
        {
            page.Commands.Clear();
            var groups = values.Data[Items]!.AsObject();
            string[] modes = values.Mode[ModeItems]!.AsObject().Select(item => labels[item.Value!.GetValue<string>()]).ToArray();
            int mode = values.Mode[ModeIndex]![0]!.GetValue<int>();
            string[] modeText = labels["camera-view-html-property"].Split("$0", 2, StringSplitOptions.None);
            var rows = new List<RuleText98[]>
            {
                new[] { new RuleText98(labels["set-camera-display-name"]) },
                new[] { Toggle(groups, "0", "enable-target", labels["camera-target-display-name"]) },
                TargetRow(0, "vehicle", vehicles),
                TargetRow(1, "junction", junctions),
                new[] { Toggle(groups, "1", "enable-mode", modeText[0]),
                    Link("mode", mode >= 0 && mode < modes.Length ? modes[mode] : labels["camera-view-blank-string"],
                        () => choose(labels["camera-view-name-itemname"], modes,
                            selected => Change(() => values.Mode[ModeIndex] = new JsonArray(selected)), Describe, Math.Max(0, mode))),
                    new RuleText98(modeText[1]) },
                new[] { Toggle(groups, "2", "enable-flags", labels["camera-flags-display-name"]) }
            };
            var flags = values.Flags[FlagItems]!.AsObject();
            foreach (var item in flags)
            {
                string flag = item.Value!.GetValue<string>()[2..];
                rows.Add([Toggle(flags, item.Key, "flag/" + flag, labels["camera-flags-item-" + flag])]);
            }
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
