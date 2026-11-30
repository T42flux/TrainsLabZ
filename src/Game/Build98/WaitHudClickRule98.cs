using System.Text.Json;
using System.Text.Json.Nodes;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

internal static partial class WaitHudClickRule98
{
    private const string OriginalDefaults = "{\"runonce/\":{\"configassethandler.configprefix\":\"wait-panel-run-once\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1219\",\"version\":127},\"genericboolhandler.boolvalue\":[0]},\"iconwait/\":{\"configassethandler.configprefix\":\"wait-panel-icon\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1219\",\"version\":127},\"enumeratedpropertyhandler.itemindex\":[-1],\"enumeratedpropertyhandler.itemslist\":{\"0\":\"panel-bottom-right\",\"1\":\"panel-camera-controls\",\"2\":\"panel-dcc-controls\"},\"enumeratedmultipropertyhandler.subitemindex\":[-1]},\"scenariobehavior.stateflags\":[1]}";
    internal const string EmptyChoice = "Choose a HUD panel first!";
    internal static readonly Panel[] Panels =
    [
        new("Bottom Right Menu", [new("Messages", "btn/message"), new("Map", "btn/minimap"), new("Commodities", "btn/commodities"), new("Decoupling", "btn/decouple"), new("Waybill", "btn/waybills"), new("View Schedule", "btn/schedule"), new("View Driver Help", "btn/help")]),
        new("Camera Controls", [new("Cab View", "view-0/"), new("External View", "view-1/"), new("Tracking View", "view-2/"), new("Free Roaming", "view-3/")]),
        new("DCC Controls", [new("Speed Dial", "dial/dcc"), new("Pantographs", "button/pants"), new("Lights", "button/lights"), new("Horn", "button/horn"), new("Stop", "button/stop")]),
    ];
    internal const string Asset = "-18:1219:0";
    internal const string Class = "WaitForClickOnHUDIcon";
    internal const string OnceGroup = "runonce/";
    internal const string IconGroup = "iconwait/";
    internal const string OnceField = "genericboolhandler.boolvalue";
    internal const string PanelIndex = "enumeratedpropertyhandler.itemindex";
    internal const string IconIndex = "enumeratedmultipropertyhandler.subitemindex";
    internal sealed record Icon(string Title, string Token);
    internal sealed record Panel(string Title, Icon[] Icons);

    internal static JsonElement Fresh() => JsonSerializer.Deserialize<JsonElement>(OriginalDefaults);
    internal static bool RunOnce(JsonElement data) => CompiledSessionProperties83.Flag(data.GetProperty(OnceGroup), OnceField);

    internal static bool? Match(JsonElement data, string url)
    {
        if (url.Length < 8) return null;
        var values = data.GetProperty(IconGroup);
        int panel = ReadIndex(values, PanelIndex);
        int icon = ReadIndex(values, IconIndex);
        if (panel < 0 || panel >= Panels.Length || icon < 0 || icon >= Panels[panel].Icons.Length) return null;
        return url.AsSpan(7).SequenceEqual(Panels[panel].Icons[icon].Token.AsSpan());
    }

    internal static int ReadIndex(JsonElement values, string field) =>
        checked((int)CompiledSessionProperties83.Number(values, field, -1));
}

public sealed partial class GslHost
{
    internal void PostBrowserUrl98(string url)
    {
        if (IsInProcess83 && NativePostedRouter is { } router)
        {
            // The current C# HUD and window browser adapters do not allocate
            // individual GS Browser actors. This receiver accepts a null sender.
            if (!router.Post(0, 0, "Browser-URL", url))
                throw new InvalidOperationException("Browser URL event was refused: " + url);
        }
        else compiledSessions83?.Deliver(new(0, 0, 0, "Browser-URL", url));
    }
}

public sealed partial class TrainzLabWindow
{
    private void PostHudControlUrl98(string control)
    {
        string? url = control switch
        {
            "hud-view-0" => "live://view-0/",
            "hud-view-1" => "live://view-1/",
            "hud-view-2" => "live://view-2/",
            "hud-view-3" => "live://view-3/",
            "hud-pantographs" => "live://button/pants",
            "hud-dcc" => "live://dial/dcc",
            "hud-decouple" => "live://btn/decouple",
            "hud-stop" => "live://button/stop",
            "hud-lights" => "live://button/lights",
            "hud-horn" => "live://button/horn",
            _ => null
        };
        if (url is not null && _shellState is ShellStateKind.Driver or ShellStateKind.Paused)
            _gslHost?.PostBrowserUrl98(url);
    }

#if TRAINZLAB_SURVEYOR_90S1
    private void EditWaitHudClick98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        SvDialog96 profile, Action restore, Action<string,IReadOnlyList<string>,Action<int>,Action,int> choose)
    {
        var original = rule.Instance;
        var data = SurveyorSetHtmlPages98.Parse(original);
        var once = data[WaitHudClickRule98.OnceGroup]!.AsObject();
        var selection = data[WaitHudClickRule98.IconGroup]!.AsObject();
        var page = HudOptionsPage98(title, profile, restore);
        var panels = WaitHudClickRule98.Panels;
        page.Ok = () =>
        {
            try
            {
                var edited = JsonSerializer.SerializeToElement(data);
                if (!JsonNode.DeepEquals(data, SurveyorSetHtmlPages98.Parse(original)))
                    draft.SetTypedRuleInstance98(rule.SourceKey, WaitHudClickRule98.Asset, edited);
            }
            finally { restore(); }
        };
        Describe();

        RuleText98 Link(string name, string caption, Action action, bool? tick = null)
        {
            page.Commands[name] = action;
            return new(caption, new(name, caption, 0), Checked: tick, SourceCheckbox: tick.HasValue);
        }

        void Describe()
        {
            bool runOnce = once[WaitHudClickRule98.OnceField]![0]!.GetValue<int>() != 0;
            int panelIndex = selection[WaitHudClickRule98.PanelIndex]![0]!.GetValue<int>();
            int iconIndex = selection[WaitHudClickRule98.IconIndex]![0]!.GetValue<int>();
            var current = panelIndex >= 0 && panelIndex < panels.Length ? panels[panelIndex] : null;
            var iconNames = current?.Icons.Select(icon=>icon.Title).ToArray() ?? [WaitHudClickRule98.EmptyChoice];
            string iconTitle = current is not null && iconIndex >= 0 && iconIndex < iconNames.Length
                ? iconNames[iconIndex] : "click to select";
            page.Commands.Clear();
            page.RuleParagraphs98 =
            [
                [Link("runOnce/boolValue", "Trigger rule once", () =>
                {
                    once[WaitHudClickRule98.OnceField] = new JsonArray(runOnce ? 0 : 1);
                    Describe();
                }, runOnce)],
                [new("Wait for a click on "),
                 Link("iconWait/subItem", iconTitle, () =>
                    choose("Icon", iconNames, selected =>
                    {
                        if (current is not null)
                            selection[WaitHudClickRule98.IconIndex] = new JsonArray(selected);
                        Describe();
                    }, Describe, Math.Max(0, iconIndex))),
                 new(" in "),
                 Link("iconWait/itemName", current?.Title ?? "click to select", () =>
                    choose("HUD Panel", panels.Select(panel=>panel.Title).ToArray(), selected =>
                    {
                        selection[WaitHudClickRule98.PanelIndex] = new JsonArray(selected);
                        selection[WaitHudClickRule98.IconIndex] = new JsonArray(-1);
                        Describe();
                    }, Describe, Math.Max(0, panelIndex)))]
            ];
            ShowSurveyorDialog96(page);
        }
    }
#endif
}
