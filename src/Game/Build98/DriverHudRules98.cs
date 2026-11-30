using System.Text.Json;
using System.Text.Json.Nodes;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

internal static partial class DriverHudRules98
{
    private const string MainMenuDefaults = "{\"configassethandler.configprefix\":\"driver-menu-onoff\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1211\",\"version\":127},\"genericboolhandler.boolvalue\":[1],\"scenariobehavior.stateflags\":[1]}";
    private const string IconDefaults = "{\"enabledisablemode/\":{\"configassethandler.configprefix\":\"hud-icons-enable\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1212\",\"version\":127},\"genericboolhandler.boolvalue\":[1]},\"bottomrightmenu/\":{\"configassethandler.configprefix\":\"panel-bottom-right\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1212\",\"version\":127},\"checklistpropertyhandler.displayname\":\"Bottom Right Menu:\",\"checklistpropertyhandler.items\":{\"0\":\"1/message\",\"1\":\"1/minimap\",\"2\":\"1/commodities\",\"3\":\"1/decouple\",\"4\":\"1/waybills\",\"5\":\"1/schedule\",\"6\":\"1/help\"}},\"cameracontrols/\":{\"configassethandler.configprefix\":\"panel-camera-controls\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1212\",\"version\":127},\"checklistpropertyhandler.displayname\":\"Camera Controls:\",\"checklistpropertyhandler.items\":{\"0\":\"1/cab_View\",\"1\":\"1/chase_View\",\"2\":\"1/traking_View\",\"3\":\"1/free_roaming_View\"}},\"dcccontrols/\":{\"configassethandler.configprefix\":\"panel-dcc-controls\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1212\",\"version\":127},\"checklistpropertyhandler.displayname\":\"DCC Controls:\",\"checklistpropertyhandler.items\":{\"0\":\"1/pants\",\"1\":\"1/lights\",\"2\":\"1/horn\",\"3\":\"1/stop\"}},\"scenariobehavior.stateflags\":[1]}";
    internal static readonly IReadOnlyDictionary<string, string> IconCaptions = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["bottomRightMenu/itemSetting/0"] = "Messages",
        ["bottomRightMenu/itemSetting/1"] = "Map",
        ["bottomRightMenu/itemSetting/2"] = "Commodities",
        ["bottomRightMenu/itemSetting/3"] = "Decoupling",
        ["bottomRightMenu/itemSetting/4"] = "Waybill",
        ["bottomRightMenu/itemSetting/5"] = "View Schedule",
        ["bottomRightMenu/itemSetting/6"] = "View Driver Help",
        ["cameraControls/itemSetting/0"] = "Cab View",
        ["cameraControls/itemSetting/1"] = "Chase View",
        ["cameraControls/itemSetting/2"] = "Tracking View",
        ["cameraControls/itemSetting/3"] = "Free Roaming",
        ["dccControls/itemSetting/0"] = "Pantographs",
        ["dccControls/itemSetting/1"] = "Lights",
        ["dccControls/itemSetting/2"] = "Horn",
        ["dccControls/itemSetting/3"] = "Stop",
    };
    internal const string MainMenuAsset = "-18:1211:0";
    internal const string MainMenuClass = "DriverMainMenuOptions";
    internal const string MainMenuPanel = "driver-main-menu-bar";
    internal const string BoolField = "genericboolhandler.boolvalue";
    internal const string IconAsset = "-18:1212:0";
    internal const string IconClass = "EnableDisableHUDIcons";
    internal const string IconMode = "enabledisablemode/";
    internal const string IconItems = "checklistpropertyhandler.items";
    internal const string Dcc = "dcccontrols/";
    internal static readonly (string Field, string Link)[] IconGroups =
        [("bottomrightmenu/", "bottomRightMenu"), ("cameracontrols/", "cameraControls"), (Dcc, "dccControls")];

    internal static JsonElement FreshMainMenu() => JsonSerializer.Deserialize<JsonElement>(MainMenuDefaults);
    internal static bool ShowMainMenu(JsonElement values) => CompiledSessionProperties83.Flag(values, BoolField, true);
    internal static JsonElement FreshIcons() => JsonSerializer.Deserialize<JsonElement>(IconDefaults);
    internal static bool EnableIcons(JsonElement values) =>
        CompiledSessionProperties83.Flag(values.GetProperty(IconMode), BoolField, true);

    internal static IEnumerable<string> SelectedIcons(JsonElement values, string field)
    {
        foreach (var entry in values.GetProperty(field).GetProperty(IconItems).EnumerateObject())
            if (entry.Value.GetString() is { Length: > 2 } item && item.StartsWith("1/", StringComparison.Ordinal))
                yield return item[2..];
    }

    internal static float MenuTargetY(float height, bool visible) => visible ? 0f : (-1f - height) - 32f;

    internal static float MenuSlideFactor(float now, float previous, bool snap) =>
        snap || previous < 0f ? 1f : MathF.Min(1f, (now - previous) * 5f);

    internal static float MenuSlideY(float current, float height, bool visible, float factor)
    {
        float distance = MenuTargetY(height, visible) - current;
        float shift = distance * factor;
        return current + shift;
    }

    internal static (bool Visible, float Last) MenuPointerRequest(float width, float height, float right, float x,
        float y, float now, float last, bool visible, bool partial, bool pinned, bool dependent)
    {
        if (pinned || y < height && (!partial || width * x < right))
            return (visible || width >= 600f, now);
        if (!dependent && (y > height || now - last > 3f))
            return (false, last);
        return (visible, last);
    }
}

public sealed partial class TrainzLabWindow
{
    private float _authoredDriverMenuY98;
    private float _authoredDriverMenuTop98;
    private float _authoredDriverMenuBottom98 = DriverMenuNativeHeight98;
    private float _authoredDriverMenuClock98, _authoredDriverMenuEdge98;
    private bool _authoredDriverMenuWanted98 = true;
    private bool AuthoredDriverMenuVisible98 => CompiledHudPanelVisible83(DriverHudRules98.MainMenuPanel);
    private bool AuthoredDriverMenuOnScreen98 => _authoredDriverMenuBottom98 > 0f;
    private float AuthoredDriverMenuOffset98 => _authoredDriverMenuTop98 * (DriverBaseDp * DriverToolbarScale);

    private void AdvanceAuthoredDriverMenu98(float elapsed)
    {
        if (_shellState is not (ShellStateKind.Driver or ShellStateKind.Paused)) return;
        float scale = DriverBaseDp * DriverToolbarScale;
        if (scale <= 0f) return;
        float previous = _authoredDriverMenuClock98;
        _authoredDriverMenuClock98 += elapsed;
        float height = _authoredDriverMenuBottom98 - _authoredDriverMenuTop98;
        float width = ShellUiW;
        bool wasWanted = _authoredDriverMenuWanted98;
        (_authoredDriverMenuWanted98, _authoredDriverMenuEdge98) = DriverHudRules98.MenuPointerRequest(width,
            height * scale, width, 0f, UiPointer.Y, _authoredDriverMenuClock98, _authoredDriverMenuEdge98,
            _authoredDriverMenuWanted98, partial:false, pinned:AuthoredDriverMenuVisible98, dependent:false);
        if (wasWanted && !_authoredDriverMenuWanted98) CloseDriverToolbarMenus();
        _authoredDriverMenuY98 = DriverHudRules98.MenuSlideY(_authoredDriverMenuY98, height,
            _authoredDriverMenuWanted98, DriverHudRules98.MenuSlideFactor(_authoredDriverMenuClock98,previous,false));
        float movement = _authoredDriverMenuY98 - _authoredDriverMenuTop98;
        _authoredDriverMenuTop98 += movement;
        _authoredDriverMenuBottom98 += movement;
    }

    private void SettleAuthoredDriverMenu98()
    {
        _authoredDriverMenuWanted98 = AuthoredDriverMenuVisible98;
        _authoredDriverMenuY98 = DriverHudRules98.MenuTargetY(DriverMenuNativeHeight98, _authoredDriverMenuWanted98);
        _authoredDriverMenuTop98 = _authoredDriverMenuY98;
        _authoredDriverMenuBottom98 = _authoredDriverMenuTop98 + DriverMenuNativeHeight98;
        _authoredDriverMenuClock98 = _authoredDriverMenuEdge98 = 0f;
    }

    private void SetAuthoredDriverMenu98(bool visible)
    {
        _authoredDriverMenuWanted98 = visible;
        if (visible) _compiledHudPanels83.Remove(DriverHudRules98.MainMenuPanel);
        else
        {
            _compiledHudPanels83[DriverHudRules98.MainMenuPanel] = false;
            CloseDriverToolbarMenus();
        }
    }

    private string? AuthoredControlKey98(string id) => (CabHudActive, id) switch
    {
        (true, "hud-lights") => "authored-cab-button/lights",
        (true, "hud-horn") => "authored-cab-button/horn",
        (false, "hud-lights") => "authored-dcc-button/lights",
        (false, "hud-horn") => "authored-dcc-button/horn",
        (false, "hud-stop") => "authored-dcc-button/stop",
        _ => null
    };

    private bool AuthoredControlEnabled98(string id) =>
        AuthoredControlKey98(id) is not { } key || CompiledHudPanelVisible83(key);

    private void ApplyAuthoredDriverIconRule98(JsonElement values)
    {
        bool enable = DriverHudRules98.EnableIcons(values);
        // The stock module has no browser for the rule's bottom-right or
        // camera panel keys. Its controls library looks up exact element IDs.
        foreach (string id in DriverHudRules98.SelectedIcons(values, DriverHudRules98.Dcc))
        {
            string? control = id switch
            {
                "lights" => "hud-lights",
                "horn" => "hud-horn",
                "stop" when !CabHudActive => "hud-stop",
                _ => null
            };
            if (control is null || AuthoredControlKey98(control) is not { } key) continue;
            if (enable) _compiledHudPanels83.Remove(key);
            else _compiledHudPanels83[key] = false;
        }
    }

#if TRAINZLAB_SURVEYOR_90S1
    private void EditDriverMainMenu98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        SvDialog96 profile, Action restore)
    {
        const string link = "boolValue";
        var page = HudOptionsPage98(title, profile, restore);
        bool initial = DriverHudRules98.ShowMainMenu(rule.Instance), visible = initial;
        page.Commands[link] = () =>
        {
            visible = !visible;
            Describe();
        };
        page.Ok = () =>
        {
            try
            {
                if (visible != initial)
                    draft.SetRuleProperty(rule.SourceKey, DriverHudRules98.BoolField,
                        JsonSerializer.SerializeToElement(visible ? 1 : 0));
            }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            page.RuleParagraphs98 =
            [
                [new(visible ? "Show" : "Hide", new(link, "Driver menu bar", 0)),
                 new(" the Driver menu bar.")]
            ];
            ShowSurveyorDialog96(page);
        }
    }

    private void EditDriverHudIcons98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        SvDialog96 profile, Action restore)
    {
        var properties = SurveyorSetHtmlPages98.Parse(rule.Instance);
        var mode = properties[DriverHudRules98.IconMode]!.AsObject();
        var page = HudOptionsPage98(title, profile, restore);
        page.RuleScroll98 = true;
        page.Ok = () =>
        {
            try
            {
                if (!JsonNode.DeepEquals(properties, SurveyorSetHtmlPages98.Parse(rule.Instance)))
                    draft.SetTypedRuleInstance98(rule.SourceKey, DriverHudRules98.IconAsset, JsonSerializer.SerializeToElement(properties));
            }
            finally { restore(); }
        };
        Describe();

        void Describe()
        {
            const string toggle = "enableDisableMode/boolValue";
            bool enable = mode[DriverHudRules98.BoolField]![0]!.GetValue<int>() != 0;
            page.Commands.Clear();
            page.Commands[toggle] = () =>
            {
                mode[DriverHudRules98.BoolField] = new JsonArray(enable ? 0 : 1);
                Describe();
            };
            List<RuleText98[]> rows =
            [
                [new(enable ? "Enable" : "Disable", new(toggle, "HUD icon action", 0)), new(" selected HUD icons.")]
            ];
            foreach (var (field, link) in DriverHudRules98.IconGroups)
            {
                var group = properties[field]!.AsObject();
                var items = group[DriverHudRules98.IconItems]!.AsObject();
                rows.Add([new(group["checklistpropertyhandler.displayname"]!.GetValue<string>())]);
                foreach (var item in items)
                {
                    string index = item.Key;
                    string value = item.Value!.GetValue<string>();
                    bool checkedValue = value[0] == '1';
                    string id = link + "/itemSetting/" + index;
                    string caption = DriverHudRules98.IconCaptions[id];
                    page.Commands[id] = () =>
                    {
                        items[index] = (checkedValue ? "0" : "1") + value[1..];
                        Describe();
                    };
                    rows.Add([new(caption, new(id, caption, 0), Checked: checkedValue, SourceCheckbox: true)]);
                }
            }
            page.RuleParagraphs98 = rows.ToArray();
            ShowSurveyorDialog96(page);
        }
    }
#endif
}
