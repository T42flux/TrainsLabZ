using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build95 (user, 10 Nov 2026) UI additions: the Debug Settings page's drop-down debug menu, and the random
/// original route-layout drawing shown in the browser preview when no route is selected.</summary>
public sealed partial class TrainzLabWindow
{
    // ---- Debug settings: drop-down debug menu ------------------------------------------------------------------------
    // The debug overlay pages were reachable only with Shift+C / F1-F6 / F9 on a keyboard, so phones could never open
    // them. The Debug Settings page lists them in a drop-down.
    private static readonly string[] DebugMenuItems95 =
        { "Off", "Overview", "Log", "Route", "VM / trains", "Geometry", "Audio / system", "Export debug log" };
    private const float DebugMenuX95 = 652f, DebugMenuY95 = 150f, DebugMenuW95 = 160f, DebugMenuRow95 = 22f;
    private bool _debugMenuOpen95;
    private int DebugMenuCount95
    {
        get
        {
#if TRAINZLAB_SURVEYOR_90S1
            if(_shellState==ShellStateKind.Surveyor&&_surveyorDesktop90 is not null)
                return DebugMenuItems95.Length+1;
#endif
            return DebugMenuItems95.Length;
        }
    }
    private string DebugMenuCurrent95 => _debug is { Visible: true } overlay ? DebugMenuItems95[Math.Clamp(overlay.Tab + 1, 1, 6)] : "Off";

    private void LayoutDebugMenu95(float w, float h)
    {
        var box = SettingsSourceTextPoint(w, h, DebugMenuX95, DebugMenuY95 + 18);
        DriverButton("settings-debug95", "", box.X, box.Y, DebugMenuW95 * box.Density, DebugMenuRow95 * box.Density,
            () => _debugMenuOpen95 = !_debugMenuOpen95);
        if (!_debugMenuOpen95) return;
        for (int i = 0; i < DebugMenuCount95; i++)
        {
            int item = i;
            var p = SettingsSourceTextPoint(w, h, DebugMenuX95, DebugMenuY95 + 18 + (i + 1) * DebugMenuRow95);
            DriverButton("settings-debug95-" + i, "", p.X, p.Y, DebugMenuW95 * p.Density, DebugMenuRow95 * p.Density,
                () => SelectDebugMenu95(item));
        }
    }

    private void SelectDebugMenu95(int item)
    {
        _debugMenuOpen95 = false;
#if TRAINZLAB_SURVEYOR_90S1
        if(item==DebugMenuItems95.Length&&_shellState==ShellStateKind.Surveyor&&_surveyorDesktop90 is { } editor)
        {
            CloseNativeSettings(true);
            if(!_shellSettingsOpen)editor.OpenLegacyPanel93("Track");
            return;
        }
#endif
        if (_debug is null) return;
        if (item <= 0) { _debug.Visible = false; return; }
        if (item == DebugMenuItems95.Length - 1) { ExportDebug(); return; }
        _debug.Visible = true; _debug.Tab = item - 1; _debug.Scroll = 0;
    }

    private void DrawDebugMenu95(float w, float h)
    {
        var label = SettingsSourceTextPoint(w, h, DebugMenuX95, DebugMenuY95);
        _ui!.AndroidText(label.X, label.Y, "Debug menu", Vector4.One, label.Density, 1, 1, 0x101u); _settingsTextDrawn.Add("Debug menu");
        var box = SettingsSourceTextPoint(w, h, DebugMenuX95, DebugMenuY95 + 18); float d = box.Density;
        _ui.Rect(box.X, box.Y, DebugMenuW95 * d, DebugMenuRow95 * d, new Vector4(.137f, .243f, .298f, 1));
        _ui.Rect(box.X, box.Y + (DebugMenuRow95 - 1) * d, DebugMenuW95 * d, d, new Vector4(.6f, .67f, .72f, 1));
        string current = DebugMenuCurrent95;
        _ui.AndroidText(box.X + 6 * d, box.Y + 3 * d, current, new Vector4(.95f, .78f, .36f, 1), d, 1, 1, 0x101u); _settingsTextDrawn.Add(current);
        // Drop-down arrow: a small downward triangle drawn from rects (no extra art).
        float ax = box.X + (DebugMenuW95 - 16) * d, ay = box.Y + 8 * d;
        for (int r = 0; r < 5; r++) _ui.Rect(ax + r * d, ay + r * d, (10 - 2 * r) * d, d, Vector4.One);
        if (!_debugMenuOpen95) return;
        for (int i = 0; i < DebugMenuCount95; i++)
        {
            var p = SettingsSourceTextPoint(w, h, DebugMenuX95, DebugMenuY95 + 18 + (i + 1) * DebugMenuRow95);
            string labelText = i==DebugMenuItems95.Length?"Manual Track Tools...":DebugMenuItems95[i];
            bool selected = labelText == current;
            _ui.Rect(p.X, p.Y, DebugMenuW95 * p.Density, DebugMenuRow95 * p.Density,
                selected ? new Vector4(85 / 255f, 85 / 255f, 238 / 255f, .95f) : i % 2 == 0 ? new Vector4(.11f, .2f, .25f, .97f) : new Vector4(.137f, .243f, .298f, .97f));
            _ui.AndroidText(p.X + 6 * p.Density, p.Y + 3 * p.Density, labelText, Vector4.One, p.Density, 1, 1, 0x101u);
            _settingsTextDrawn.Add(labelText);
        }
    }

    // ---- Browser: random original route-layout drawing when no route is selected ------------------------------------
    // The original shows one of its route track-plan drawings (browser_thumbnail_0..3) in the preview box at first boot
    // and whenever no route is selected, chosen at random.
    private int _layoutThumb95 = Random.Shared.Next(4);
    private bool _layoutThumbShown95;
    private string BrowserLayoutThumb95()
    {
        if (!_layoutThumbShown95) { _layoutThumbShown95 = true; }
        string name = "browser_thumbnail_" + _layoutThumb95 + ".png";
        return Art(name) is null ? "browser_no_thumbnail93.png" : name;
    }
    private void NoteRouteSelected95()
    {
        // A new random drawing the next time the preview has no route.
        if (_layoutThumbShown95) { _layoutThumbShown95 = false; _layoutThumb95 = (_layoutThumb95 + 1 + Random.Shared.Next(3)) % 4; }
    }
}
