#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorTrainControl98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> labels, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var editor = _surveyorEditor90 ?? throw new InvalidOperationException("Surveyor is not open.");
        var values = SurveyorSetHtmlPages98.Parse(rule.Instance);
        string train = CompiledSessionProperties83.Text(rule.Instance, "train");
        int command = (int)CompiledSessionProperties83.Number(rule.Instance, "cmd", 1);
        int mode = (int)CompiledSessionProperties83.Number(rule.Instance, "automode", NativeTrainControl.Manual);
        bool stop = CompiledSessionProperties83.Flag(rule.Instance, "stoptrain");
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
                values["train"] = train;
                values["cmd"] = new JsonArray(command);
                values["automode"] = new JsonArray(mode);
                if (stop) values["stoptrain"] = new JsonArray(1);
                else values.Remove("stoptrain");
                draft.SetTypedRuleInstance98(rule.SourceKey, "122381:10009:1", JsonSerializer.SerializeToElement(values));
            }
            finally { restore(); }
        };
        const string trainLink = "train-control/train", modeLink = "train-control/control", stopLink = "train-control/stoptrain";
        void Change(Action edit) { edit(); dirty = true; Describe(); }
        page.Commands[trainLink] = () =>
        {
            string[] options = editor.TrainControlLocomotives98().Where(name => name != train).ToArray();
            choose(labels["specify"], options, selected => Change(() => train = options[selected]), Describe, 0);
        };
        page.Commands[modeLink] = () => Change(() => mode = mode is >= 1 and <= 4 ? mode % 4 + 1 : mode);
        page.Commands[stopLink] = () => Change(() => stop = !stop);
        page.Commands["train-control/cmd/1"] = () => Change(() => command = 1);
        page.Commands["train-control/cmd/2"] = () => Change(() => command = 2);
        Describe();

        void Describe()
        {
            RuleText98 Radio(int value, string label) => new(label, new("train-control/cmd/" + value, label, 0),
                Checked: command == value, RadioValue: value);
            string modeLabel = labels.GetValueOrDefault("control_" + mode, "unknown!!");
            string[] modeText = labels["desc_autopilot"].Split("$0", 2, StringSplitOptions.None);
            var rows = new List<RuleText98[]>
            {
                new[] { new RuleText98(labels["heading"]) },
                new[] { new RuleText98(labels["target"] + " " + train + " "),
                    new RuleText98(labels["specify"], new(trainLink, labels["specify"], 0)) },
                new[] { Radio(1, labels["cmd_setautopilot"]) },
                new[] { Radio(2, labels["cmd_turnaround"]) }
            };
            if (command == 1) rows.Add([new(modeText[0]), new(modeLabel, new(modeLink, labels["cmd_setautopilot"], 0)), new(modeText[1])]);
            else if (command == 2) rows.Add([new(labels["desc_turnaround"])]);
            rows.Add([new(labels["cmd_stoptrain"], new(stopLink, labels["cmd_stoptrain"], 0), Checked: stop, SourceCheckbox: true)]);
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
