#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private static readonly (int Value, string Label)[] OriginalSignalStates98 =
    [
        (-1, "automatic"), (0, "stop"), (1, "stop_cont"), (2, "caution_left"),
        (3, "caution_right"), (4, "caution"), (11, "advance_caution_left"),
        (12, "advance_caution_right"), (7, "advance_caution"), (5, "proceed_left"),
        (6, "proceed_right"), (8, "proceed"), (9, "slow"), (10, "medium")
    ];

    private void EditSurveyorSignalRule98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        Dictionary<string, string> strings, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        const string signalProperty = "setsignalextendedrule.signalname";
        const string stateProperty = "setsignalextendedrule.signalstate";
        var editor = _surveyorEditor90 ?? throw new InvalidOperationException("Surveyor is not open.");
        string[] signals = editor.SetSignalChoices98();
        string[] labels = OriginalSignalStates98.Select(state => strings["state_" + state.Label]).ToArray();
        string originalName = CompiledSessionProperties83.Text(rule.Instance, signalProperty);
        int originalState = checked((int)CompiledSessionProperties83.Number(rule.Instance, stateProperty, -1));
        string signalName = originalName;
        int stateValue = originalState;
        var page = NewSurveyorDialog96("Properties");
        page.RuleBehind98 = profile;
        page.RuleScroll98 = true;
        page.RuleBlackText98 = true;
        page.Hidden.UnionWith(["LYRL", "LYRS", "EDGS"]);
        SetText96(page, "NAME", title);
        page.Cancel = restore;
        page.Ok = () =>
        {
            try
            {
                if (signalName != originalName)
                    draft.SetRuleProperty(rule.SourceKey, signalProperty, JsonSerializer.SerializeToElement(signalName));
                if (stateValue != originalState)
                    draft.SetRuleProperty(rule.SourceKey, stateProperty, JsonSerializer.SerializeToElement(stateValue));
            }
            finally { restore(); }
        };
        page.Commands["signal/"] = () => choose(strings["property_name_signal"], signals, index =>
        {
            signalName = signals[index];
            Describe();
        }, Describe, Math.Max(0, Array.IndexOf(signals, signalName)));
        page.Commands["state/"] = () => choose(strings["property_name_state"], labels, index =>
        {
            stateValue = OriginalSignalStates98[index].Value;
            Describe();
        }, Describe, StateIndex());
        Describe();

        int StateIndex() => Math.Max(0, Array.FindIndex(OriginalSignalStates98, item => item.Value == stateValue));

        void Describe()
        {
            RuleText98[] choices;
            if (signalName.Length == 0)
            {
                string missing = strings["html_no_signal"];
                choices = [new(missing, new("signal/", missing, 0))];
            }
            else
            {
                string state = labels[StateIndex()];
                choices = [new(strings["html_set_signal"] + " "),
                    new(signalName, new("signal/", signalName, 0)), new(" " + strings["html_to"] + " "),
                    new(state, new("state/", state, 0))];
            }
            page.RuleParagraphs98 = [[new(strings["heading_0"])], [new(" ")], [new(strings["heading_1"])],
                [new(" ")], [new(strings["heading_2"])], [new(" ")], choices];
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
