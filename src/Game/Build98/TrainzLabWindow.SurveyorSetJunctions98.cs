#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorSetJunctions98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var editor = _surveyorEditor90 ?? throw new InvalidOperationException("Surveyor is not open.");
        string[] junctions = editor.SetJunctionChoices98();
        string[] directions = [strings["junction-setting-left"], strings["junction-setting-center"],
            strings["junction-setting-right"], strings["junction-setting-none"]];
        var items = SurveyorAuthoring93.ReadSetJunctions98(rule.Instance).ToList();
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleScroll98 = true;
        page.RuleBlackText98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        bool dirty = false;
        page.Ok = () =>
        {
            try { if (dirty) draft.SetJunctionRuleItems98(rule.SourceKey, items); }
            finally { restore(); }
        };
        Describe();

        void Change(Action action)
        {
            action();
            dirty = true;
            Describe();
        }

        string[] Available() => junctions.Where(name => items.All(item => item.Name != name)).ToArray();

        RuleText98 Link(string key, string text, Action action)
        {
            page.Commands[key] = action;
            return new(text, new(key, text, 0));
        }

        void Describe()
        {
            page.Commands.Clear();
            List<RuleText98[]> rows =
            [
                [new(strings["set-junctions-display-name"])],
                [new(strings["set-junctions-column0"] + "     "), new(strings["set-junctions-column1"] + "     "),
                    new(strings["set-junctions-column2"])]
            ];
            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                var item = items[index];
                string id = "junction/" + i.ToString(CultureInfo.InvariantCulture);
                string setting = item.Direction < 0 ? strings["junction-setting-blank-string"] : directions[item.Direction];
                string locked = strings[item.Locked ? "junction-lock-html-bool-true" : "junction-lock-html-bool-false"];
                rows.Add([new(item.Name),
                    Link(id + "/setting", setting, () => choose(strings["junction-setting-name-itemname"], directions,
                        value => Change(() => items[index] = item with { Direction = value }), Describe, Math.Max(0, item.Direction))),
                    Link(id + "/lock", locked, () => Change(() => items[index] = item with { Locked = !item.Locked })),
                    Link(id + "/delete", strings["set-junctions-delete"], () => Change(() => items.RemoveAt(index)))]);
            }
            rows.Add([Link("junction/add", strings["set-junctions-add"], () =>
            {
                string[] choices = Available();
                choose(strings["set-junctions-name-add"], choices,
                    index => Change(() => items.Add(new(choices[index], -1, true))), Describe, 0);
            })]);
            rows.Add([Link("junction/add-all", strings["set-junctions-add-all"], () => Change(() =>
                items.AddRange(Available().Select(name => new SurveyorJunctionSetting98(name, -1, true)))))]);
            rows.Add([Link("junction/delete-all", strings["set-junctions-delete-all"], () => Change(items.Clear))]);
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
