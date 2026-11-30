#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void EditSurveyorSessionMode98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        bool isControl, SvDialog96 profile, Action restore,
        Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        var page = HudOptionsPage98(title, profile, restore);
        string field = isControl ? SessionModeRules98.ControlField : SessionModeRules98.RealismField;
        string[] choices = isControl ? ["Cab mode", "DCC mode", "Ask user"] : ["None", "Arcade", "Realistic"];
        int original = ReadRuleProperty98(rule, field), selected = original;
        page.Ok = () =>
        {
            try { if (selected != original) draft.SetRuleProperty(rule.SourceKey, field, JsonSerializer.SerializeToElement(selected)); }
            finally { restore(); }
        };
        const string key = "session-mode/value";
        page.Commands[key] = () =>
        {
            if (isControl)
            {
                selected = SessionModeRules98.NextControl(selected);
                if (_scene?.ViewerSim is { } preview)
                    preview.NativeDriverMode = selected == 0 ? (byte)1 : (byte)0;
                Describe();
            }
            else
                choose(title, choices, index => { selected = SessionModeRules98.RealismSelection(index); Describe(); },
                    Describe, Math.Clamp(selected, 0, choices.Length - 1));
        };
        Describe();

        void Describe()
        {
            string label = (uint)selected < choices.Length ? choices[selected] : isControl ? choices[2] : "";
            if (label.Length == 0) label = "Choose a level";
            page.RuleParagraphs98 =
                [[new(isControl ? "Train controls  " : "Derailment realism  "), new(label, new(key, title, 0))]];
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
