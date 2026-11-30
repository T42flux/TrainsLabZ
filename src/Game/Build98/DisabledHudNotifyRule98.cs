using System.Text.Json;
using System.Text.Json.Nodes;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

internal static partial class DisabledHudNotifyRule98
{
    private const string OriginalDefaults = "{\"runonce\":{\"configassethandler.configprefix\":\"disabled-run-once\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1210\",\"version\":127},\"genericboolhandler.boolvalue\":[0]},\"anyspecific\":{\"configassethandler.configprefix\":\"disabled-hud-icon\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1210\",\"version\":127},\"genericboolhandler.boolvalue\":[0]},\"bottomright\":{\"configassethandler.configprefix\":\"panel-bottom-right\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1210\",\"version\":127},\"checklistpropertyhandler.displayname\":\"Bottom Right Menu:\",\"checklistpropertyhandler.items\":{\"0\":\"1/btn/message\",\"1\":\"1/btn/minimap\",\"2\":\"1/btn/commodities\",\"3\":\"1/btn/decouple\",\"4\":\"1/btn/waybills\",\"5\":\"1/btn/schedule\",\"6\":\"1/btn/help\"}},\"cameracontrols\":{\"configassethandler.configprefix\":\"panel-camera-controls\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1210\",\"version\":127},\"checklistpropertyhandler.displayname\":\"Camera Controls:\",\"checklistpropertyhandler.items\":{\"0\":\"1/view-0\",\"1\":\"1/view-1\",\"2\":\"1/view-2\",\"3\":\"1/view-3\"}},\"dcccontrols\":{\"configassethandler.configprefix\":\"panel-dcc-controls\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1210\",\"version\":127},\"checklistpropertyhandler.displayname\":\"DCC Controls:\",\"checklistpropertyhandler.items\":{\"0\":\"1/button/pants\",\"1\":\"1/button/lights\",\"2\":\"1/button/horn\",\"3\":\"1/button/stop\"}},\"scenariobehavior.stateflags\":[1]}";
    private static readonly (string Control, string Url)[] DccReducedLinks =
    [
        ("hud-stop", "live://button/stop/disabled"),
        ("hud-decouple", "live://button/decouple/disabled"),
        ("hud-lights", "live://button/lights/disabled"),
        ("hud-horn", "live://button/horn/disabled"),
    ];
    private static readonly (string Control, string Url)[] DccLargeLinks =
    [
        ("hud-stop", "live://button/stop/disabled"),
        ("hud-decouple", "live://button/decouple/disabled"),
        ("hud-pantographs", "live://button/pantographs/disabled"),
        ("hud-reverse", "live://button/reversetrainfacing/disabled"),
        ("hud-bell", "live://button/bell/disabled"),
        ("hud-ditchlights", "live://button/ditchlights/disabled"),
        ("hud-lights", "live://button/lights/disabled"),
        ("hud-horn", "live://button/horn/disabled"),
    ];
    private static readonly (string Control, string Url)[] CabLargeLinks =
    [
        ("hud-decouple", "live://button/decouple/disabled"),
        ("hud-cab-sander", "live://button/sander/disabled"),
        ("hud-lights", "live://button/lights/disabled"),
        ("hud-horn", "live://button/horn/disabled"),
    ];
    private static readonly Group[] Groups =
    [
        new("bottomright", "Bottom Right Menu:", [
            new("Messages", "bottomRightitemSetting/0"),
            new("Map", "bottomRightitemSetting/1"),
            new("Commodities", "bottomRightitemSetting/2"),
            new("Decoupling", "bottomRightitemSetting/3"),
            new("Waybill", "bottomRightitemSetting/4"),
            new("View Schedule", "bottomRightitemSetting/5"),
            new("View Driver Help", "bottomRightitemSetting/6"),
        ]),
        new("cameracontrols", "Camera Controls:", [
            new("Cab View", "cameraControlsitemSetting/0"),
            new("External View", "cameraControlsitemSetting/1"),
            new("Tracking View", "cameraControlsitemSetting/2"),
            new("Free Roaming", "cameraControlsitemSetting/3"),
        ]),
        new("dcccontrols", "DCC Controls:", [
            new("Pantographs", "dccControlsitemSetting/0"),
            new("Lights", "dccControlsitemSetting/1"),
            new("Horn", "dccControlsitemSetting/2"),
            new("Stop", "dccControlsitemSetting/3"),
        ]),
    ];
    internal static readonly EditorText Editor = new("Trigger rule once", "Rule is triggered when $0any$1 disabled HUD panel icon is clicked.", "Rule is triggered when any $0one of the following$1 HUD panel icons is disabled and clicked.", Groups);
    internal const string Asset = "-18:1210:0";
    internal const string Class = "DisabledHUDIconNotify";
    private const string OnceGroup = "runonce";
    private const string ModeGroup = "anyspecific";
    private const string BoxField = DriverHudRules98.BoolField;
    private const string ItemsField = DriverHudRules98.IconItems;
    private const string Prefix = "live://";
    private const string Suffix = "/disabled";
    internal sealed record Item(string Label, string Action);
    internal sealed record Group(string Key, string Title, Item[] Items);
    internal sealed record EditorText(string Once, string Any, string Specific, Group[] Groups);

    internal static JsonElement Fresh() => JsonSerializer.Deserialize<JsonElement>(OriginalDefaults);
    internal static bool RunOnce(JsonElement data) => CompiledSessionProperties83.Flag(data.GetProperty(OnceGroup), BoxField);

    internal static bool Match(JsonElement data, string? url)
    {
        if (url is null || url.Length <= Prefix.Length + Suffix.Length ||
            !url.StartsWith(Prefix, StringComparison.Ordinal) || !url.EndsWith(Suffix, StringComparison.Ordinal))
            return false;
        if (CompiledSessionProperties83.Flag(data.GetProperty(ModeGroup), BoxField)) return true;
        string token = url[Prefix.Length..^Suffix.Length];
        return Groups.Any(group => DriverHudRules98.SelectedIcons(data, group.Key).Any(selected =>
            selected == token || (token == "button/pantographs" && selected == "button/pants")));
    }

    internal static string? LinkForControl(string control, bool cab, bool reduced, bool phone)
    {
        if (phone) return null;
        if (cab)
            return reduced ? null : Array.Find(CabLargeLinks, entry => entry.Control == control).Url;
        return Array.Find(reduced ? DccReducedLinks : DccLargeLinks, entry => entry.Control == control).Url;
    }

}

public sealed partial class TrainzLabWindow
{
    private void PostDisabledHudControlUrl98(string control)
    {
        if (_shellState is not (ShellStateKind.Driver or ShellStateKind.Paused)) return;
        string? url = DisabledHudNotifyRule98.LinkForControl(control, CabHudActive,
            (_shellReferenceSize?.Y ?? ClientSize.Y) < 595, OperatingSystem.IsAndroid());
        if (url is not null) _gslHost?.PostBrowserUrl98(url);
    }

#if TRAINZLAB_SURVEYOR_90S1
    private void EditDisabledHudNotify98(SurveyorAuthoring93 draft, SurveyorRule93 rule,
        string title, SvDialog96 profile, Action restore)
    {
        var original = rule.Instance;
        var data = SurveyorSetHtmlPages98.Parse(original);
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        EnsureSurveyorRuleImage98("profile-rules/checkbox-off.png");
        EnsureSurveyorRuleImage98("profile-rules/checkbox-on.png");
        page.Ok = () =>
        {
            try
            {
                if (!JsonNode.DeepEquals(data, SurveyorSetHtmlPages98.Parse(original)))
                    draft.SetTypedRuleInstance98(rule.SourceKey, DisabledHudNotifyRule98.Asset, JsonSerializer.SerializeToElement(data));
            }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            var source = DisabledHudNotifyRule98.Editor;
            var once = data["runonce"]![DriverHudRules98.BoolField]!.AsArray();
            var mode = data["anyspecific"]![DriverHudRules98.BoolField]!.AsArray();
            bool runOnce = once[0]!.GetValue<int>() != 0;
            bool any = mode[0]!.GetValue<int>() != 0;
            page.Commands.Clear();
            RuleText98 Link(string action, string label, Action select, bool? check = null)
            {
                page.Commands[action] = () => { select(); Describe(); };
                return new(label, new(action, label, 0), Checked: check, SourceCheckbox: check.HasValue);
            }

            string message = any ? source.Any : source.Specific;
            int start = message.IndexOf("$0", StringComparison.Ordinal);
            int stop = message.IndexOf("$1", StringComparison.Ordinal);
            List<RuleText98[]> rows =
            [
                [Link("runOnceboolValue", source.Once, () => once[0] = runOnce ? 0 : 1, runOnce)],
                [new(message[..start]), Link("anySpecificboolValue", message[(start + 2)..stop],
                    () => mode[0] = any ? 0 : 1), new(message[(stop + 2)..])]
            ];
            foreach (var group in source.Groups)
            {
                rows.Add([new(group.Title)]);
                var items = data[group.Key]![DriverHudRules98.IconItems]!.AsObject();
                for (int index = 0; index < group.Items.Length; index++)
                {
                    string key = index.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    string value = items[key]!.GetValue<string>();
                    bool selected = value.StartsWith("1/", StringComparison.Ordinal);
                    var item = group.Items[index];
                    rows.Add([Link(item.Action, item.Label, () => items[key] = (selected ? "0" : "1") + value[1..], selected)]);
                }
            }
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
#endif
}
