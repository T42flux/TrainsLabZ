#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorMultiJunction98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var editor = _surveyorEditor90 ?? throw new InvalidOperationException("Surveyor is not open.");
        string[] junctions = editor.SetJunctionChoices98();
        string[] directions = [strings["multi-junc-setting-left"], strings["multi-junc-setting-center"],
            strings["multi-junc-setting-right"], strings["multi-junc-setting-any"]];
        var original = SurveyorAuthoring93.ReadMultiJunctions98(rule.Instance);
        var items = original.ToList();
        bool originalAll = SurveyorAuthoring93.MultiJunctionAll98(rule.Instance);
        bool all = originalAll;
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        page.Ok = () =>
        {
            try
            {
                if (all != originalAll || !original.SequenceEqual(items))
                    draft.SetMultiJunctionRule98(rule.SourceKey, all, items);
            }
            finally { restore(); }
        };
        Describe();

        string[] Available() => junctions.Where(name => items.All(item => item.Name != name)).ToArray();

        RuleText98 Link(string key, string caption, Action edit)
        {
            page.Commands[key] = edit;
            return new(caption, new(key, caption, 0));
        }

        void Describe()
        {
            page.Commands.Clear();
            string mode = strings["multi-junc-mode-html-property-" + (all ? "true" : "false")];
            int open = mode.IndexOf("$0", StringComparison.Ordinal);
            int close = mode.IndexOf("$1", StringComparison.Ordinal);
            string nameHeading = ShowVariablePlain98(strings["multi-junc-align-column0"]).TrimEnd();
            string settingHeading = ShowVariablePlain98(strings["multi-junc-align-column1"]).TrimEnd();
            string blank = ShowVariablePlain98(strings["multi-junc-setting-blank-string"]);
            // The original junction table pads the two content columns with two spaces.
            float Width(string text) => _ui!.AndroidTextWidth(text + "  ", .85f);
            float nameWidth = items.Select(item => Width(item.Name)).Append(Width(nameHeading)).Max();
            float settingWidth = items.Select(item => Width(item.Direction < 0 ? blank : directions[item.Direction]))
                .Append(Width(settingHeading)).Max() + 6;
            List<RuleText98[]> rows =
            [
                [new(mode[..open]), Link("multijunc/boolValue", mode[(open + 2)..close], () => { all = !all; Describe(); }),
                    new(mode[(close + 2)..])],
                [new(nameHeading, CellWidth: nameWidth), new(settingHeading, CellWidth: settingWidth)]
            ];
            for (int i = 0; i < items.Count; i++)
            {
                int index = i;
                var item = items[index];
                string key = "junclist/" + item.Name.Replace(' ', '-').ToLowerInvariant() + "/";
                string setting = item.Direction < 0 ? blank : directions[item.Direction];
                rows.Add([new(item.Name, CellWidth: nameWidth),
                    Link(key + "juncstate/itemName", setting, () => choose(strings["multi-junc-setting-name-itemname"],
                        directions, value => { items[index] = item with { Direction = value }; Describe(); }, Describe,
                        Math.Max(0, item.Direction))) with { CellWidth = settingWidth },
                    Link(key + "delete", ShowVariablePlain98(strings["multi-junc-align-delete"]), () =>
                    {
                        items.RemoveAt(index);
                        Describe();
                    })]);
            }
            rows.Add([Link("junclist/add", strings["multi-junc-align-add"], () =>
            {
                string[] choices = Available();
                choose(strings["multi-junc-align-name-add"], choices,
                    index => { items.Add(new(choices[index], -1)); Describe(); }, Describe, 0);
            })]);
            rows.Add([Link("junclist/addAll", strings["multi-junc-align-add-all"], () =>
            {
                items.AddRange(Available().Select(name => new SurveyorJunctionCondition98(name, -1)));
                Describe();
            })]);
            rows.Add([Link("junclist/deleteAll", strings["multi-junc-align-delete-all"], () =>
            {
                items.Clear();
                Describe();
            })]);
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
