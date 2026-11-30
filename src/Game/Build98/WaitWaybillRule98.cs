using System.Text.Json;
using System.Text.Json.Nodes;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

internal static partial class WaitWaybillRule98
{
    private const string Defaults = "{\"runonce/\":{\"configassethandler.configprefix\":\"waybill-run-once\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1249\",\"version\":127},\"genericboolhandler.boolvalue\":[0]},\"waitwaybill/\":{\"configassethandler.configprefix\":\"wait-waybill\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1249\",\"version\":127},\"genericboolhandler.boolvalue\":[1]},\"scenariobehavior.stateflags\":[1]}";
    internal static readonly Dictionary<string,string> Labels = new(StringComparer.Ordinal)
    {
        ["description"] = "Waits for the Waybill window to open/close.",
        ["description_info_true"] = "Waits for the Waybill window to be <i>opened</i>.",
        ["description_info_false"] = "Waits for the Waybill window to be <i>closed</i>.",
        ["waybill-run-once-html-checkbox"] = "Trigger rule once",
        ["waybill-run-once-html-prefix"] = "<table cellpadding=0 cellspacing=0><tr height=1></tr><tr><td width=1></td><td><font color=#000000>",
        ["waybill-run-once-html-sufix"] = "</font></td></tr></table>",
        ["wait-waybill-html-property-true"] = "Wait for the Waybill window to be $0opened$1.",
        ["wait-waybill-html-property-false"] = "Wait for the Waybill window to be $0closed$1.",
        ["wait-waybill-html-prefix"] = "<table cellpadding=0 cellspacing=0><tr><td width=4></td><td><font color=#000000>",
        ["wait-waybill-html-sufix"] = "</font></td></tr></table>",
    };
    internal const string Asset = "-18:1249:0";
    internal const string Class = "WaitWaybillScreen";
    internal const string OnceGroup = "runonce/";
    internal const string PageGroup = "waitwaybill/";
    internal const string Bool = DriverCommandRules98.Bool;
    internal static JsonElement Fresh() => JsonSerializer.Deserialize<JsonElement>(Defaults);
    internal static bool RunOnce(JsonElement data) => CompiledSessionProperties83.Flag(data.GetProperty(OnceGroup), Bool);
    internal static bool WaitForOpen(JsonElement data) => CompiledSessionProperties83.Flag(data.GetProperty(PageGroup), Bool);
}

public sealed partial class TrainzLabWindow
{
#if TRAINZLAB_SURVEYOR_90S1
    private void EditWaitWaybill98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title, SvDialog96 profile, Action restore)
    {
        var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
        var once = data[WaitWaybillRule98.OnceGroup]!.AsObject();
        var shown = data[WaitWaybillRule98.PageGroup]!.AsObject();
        var page = HudOptionsPage98(title, profile, restore);
        EnsureSurveyorRuleImage98("profile-rules/checkbox-off.png");
        EnsureSurveyorRuleImage98("profile-rules/checkbox-on.png");
        page.Ok = () =>
        {
            try
            {
                if (!JsonNode.DeepEquals(data, SurveyorSetHtmlPages98.Parse(rule.Instance)))
                    draft.SetTypedRuleInstance98(rule.SourceKey, WaitWaybillRule98.Asset, JsonSerializer.SerializeToElement(data));
            }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            const string onceKey = "runOnce/boolValue", shownKey = "waitWaybill/boolValue";
            bool runOnce = once[WaitWaybillRule98.Bool]![0]!.GetValue<int>() != 0;
            bool open = shown[WaitWaybillRule98.Bool]![0]!.GetValue<int>() != 0;
            string caption = WaitWaybillRule98.Labels["waybill-run-once-html-checkbox"];
            string description = WaitWaybillRule98.Labels["wait-waybill-html-property-" + (open ? "true" : "false")];
            int start = description.IndexOf("$0", StringComparison.Ordinal);
            int end = description.IndexOf("$1", StringComparison.Ordinal);
            string action = description[(start + 2)..end];
            page.Commands[onceKey] = () => { once[WaitWaybillRule98.Bool] = new JsonArray(runOnce ? 0 : 1); Describe(); };
            page.Commands[shownKey] = () => { shown[WaitWaybillRule98.Bool] = new JsonArray(open ? 0 : 1); Describe(); };
            page.RuleParagraphs98 =
            [
                [new(caption, new(onceKey, caption, 0), Checked: runOnce, SourceCheckbox: true)],
                [new(description[..start]), new(action, new(shownKey, action, 0)), new(description[(end + 2)..])]
            ];
            ShowSurveyorDialog96(page);
        }
    }
#endif
}
