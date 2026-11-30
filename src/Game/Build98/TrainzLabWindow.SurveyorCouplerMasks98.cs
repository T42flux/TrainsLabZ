#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorCouplerMasks98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var editor = _surveyorEditor90 ?? throw new InvalidOperationException("Surveyor is not open.");
        var names = editor.NativeTrains93.SelectMany(train => train.Vehicles).Select(vehicle => vehicle.Name).ToArray();
        var original = SurveyorCouplerMasks98.Read(rule.Instance);
        var items = original.ToList();
        var titles = rule.Instance.GetProperty(SurveyorCouplerMasks98.Titles).EnumerateObject()
            .Select(title => ShowVariablePlain98(title.Value.GetString()!)).ToArray();
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        page.Ok = () =>
        {
            try { if (!items.SequenceEqual(original)) draft.SetCouplerMaskItems98(rule.SourceKey, items); }
            finally { restore(); }
        };
        Describe();

        string[] Available() => names.Where(name => items.All(item => item.Name != name)).ToArray();

        RuleText98 Link(string key, string text, string caption, Action action)
        {
            page.Commands[key] = () =>
            {
                action();
                Describe();
            };
            return new(text, new(key, caption, 0));
        }

        void Describe()
        {
            page.Commands.Clear();
            List<RuleText98[]> rows = [[new("Set coupling and uncoupling permissions for individual vehicles.")]];
            if (titles.Length > 0)
                rows.Add(titles.Select(heading => new RuleText98(heading + "    ")).ToArray());
            for (int index = 0; index < items.Count; index++)
            {
                int row = index;
                var item = items[row];
                string id = "coupler/" + row.ToString(CultureInfo.InvariantCulture);
                var display = new List<RuleText98> { new(item.Name + "  ") };
                for (int end = 0; end < 4; end++)
                {
                    int selected = end;
                    string action = end < 2 ? "Coupling" : "Uncoupling";
                    string endpoint = end % 2 == 0 ? "front" : "back";
                    string caption = action + " " + endpoint;
                    string state = item.Locked(end) ? "locked" : "unlocked";
                    display.Add(Link(id + "/" + end.ToString(CultureInfo.InvariantCulture),
                        caption + " " + state, caption,
                        () => items[row] = item with { Locks = item.Locks ^ (1 << selected) }));
                    display.Add(new("  "));
                }
                display.Add(Link(id + "/delete", "Remove", "Remove vehicle", () => items.RemoveAt(row)));
                rows.Add(display.ToArray());
            }
            page.Commands["coupler/add"] = () =>
            {
                var choices = Available();
                choose("Vehicles", choices, index => { items.Add(new(choices[index], 0)); Describe(); }, Describe, 0);
            };
            rows.Add([new("Add Vehicle", new("coupler/add", "Select a vehicle", 0))]);
            rows.Add([Link("coupler/add-all", "Add All", "Add all vehicles", () =>
                items.AddRange(Available().Select(name => new SurveyorCouplerMask98(name, 0))))]);
            rows.Add([Link("coupler/delete-all", "Delete All", "Remove all vehicles", items.Clear)]);
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
