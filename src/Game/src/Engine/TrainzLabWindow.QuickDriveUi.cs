using OpenTK.Mathematics;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>
/// TOOLBAR-TT-2 / UI-FIX-2: the original Driver QuickDrive window, the 12/6
/// entry Driver options toolbar and the turntable presentation controls.
///
/// QuickDrive reference: Driver/QuickDrive/19-38-08-128 (Control Type), measured
/// at native 3020x1440 in artifacts/cmp-ui-20261021T073101Z. UI-FIX-2 replaces
/// the old fixed 680x680 pixel design with the reference dialog's own aspect and
/// a design space equal to the reference dialog in native pixels (1380x1293).
/// Every interior coordinate below is a measured reference pixel relative to the
/// dialog origin (35,127), so the whole window is a uniform scale of the frame:
///
///  * dialog: left 1.16 %W, top 8.82 %H, height 89.72 %H, aspect 1.0673
///  * nav well (90,118,331,1043); page well (424,118,866,1043)
///    (22 October measured border correction; old Y53 occluded the title)
///  * selected band (102,130+96i,306,90), source cselect #52889F (82,136,159);
///    first row text anchor158, pitch96; band width22.17 %
///  * DCC card (552,158,212,255) aspect 0.831; Cab card (909,168,266,238)
///    aspect 1.118; card gap 146; DCC top 10 above Cab (the reference stagger)
///  * headings ink top 448 centred over each card; body ink top 500;
///    bullet block ink top 616; line pitch 39
///  * accept button native source quad (1299,1335), 67 px; frame skin2.4x
///
/// The card art is the reference's own 3-D render, extracted at native 1:1 by
/// tools/content/extract_quickdrive_art.py (RGBA, panel keyed out). The shipped
/// flat vector pair was a different subject for Cab Mode and is not used.
///
/// Toolbar reference: Driver/Toolbar/Menus/13-53-26-466 (12 entries) and
/// 16-30-44-541 (6 entries). UI-FIX-2 uses the measured viewport metrics:
/// panel top 5.49 %H, height 67.64 %H, left 79.54 %W, right 99.21 %W (width
/// 19.67 %W), row pitch 5.00 %H, text inset 18.52 % of panel W, icon 3.26 %H at
/// 4.38 % of panel W, and 2 px dark #18303C group separators.
/// </summary>
public sealed partial class TrainzLabWindow
{
    // ---- QuickDrive state -------------------------------------------------
    private bool _quickDriveTipOpen;
    private bool _quickDriveTipsEnabled = true;
    private bool _quickDriveTipsDismissed;
    private bool _quickDriveTipAutoShown;
    private bool _quickDriveWasOpen;
    private int _quickDriveControlMode;
    private bool _scheduleInfoVisible;
    // Drivers page scroll offset in design pixels (reference has a scrollbar,
    // not Previous/Next paging).
    private float _quickDriveDriversScroll;

    // ---- Drivers page measured geometry (reference-pixel design units) -----
    // Reference: Driver/QuickDrive/Screenshot_2026-10-20-19-38-17-310 (native
    // 3200x1440; dialog origin (35,127)). Measured in
    // ja-lab/artifacts/team-scan-20261021/next-batch/driver-panel/SPEC.md:
    // heading ink starts (489,135); first row ink top 185; assigned-row pitch
    // 124-125 with three lines at pitch 38; name-only rows 86-87; checkbox
    // 41x41 at x494 (native 529 - 35); portrait 73x76 at x548 (native 583);
    // text ink left x688 (native 723); scrollbar at native x1290-1318.
    internal const float QdDrvHeadingX = 489f;
    internal const float QdDrvHeadingInkTop = 135f;
    internal const float QdDrvListTop = 158f;
    internal const float QdDrvListBottom = 1140f;
    internal const float QdDrvCheckboxX = 494f;
    internal const float QdDrvBox = 41f;
    internal const float QdDrvPortraitX = 548f;
    internal const float QdDrvPortraitW = 73f;
    internal const float QdDrvPortraitH = 76f;
    internal const float QdDrvTextX = 688f;
    internal const float QdDrvLinePitch = 16f * 2.4f;
    internal const float QdDrvRowAssigned = 52f * 2.4f;
    internal const float QdDrvRowNameOnly = 36f * 2.4f;
    internal const float QdDrvScrollX = 518f * 2.4f;
    internal const float QdDrvScrollW = 16f * 2.4f;
    internal const float QdDrvRowX = 460f;
    internal const float QdDrvRowW = 800f;
    // The Select-driver modal still owns its measured flat checkbox surface.
    private static readonly Vector4 QdCheckboxFill = new(.02f, .05f, .06f, .22f);
    private static readonly Vector4 QdCheckboxEdge = new(.13f, .17f, .18f, .88f);

    /// <summary>Measured reference row model for the QuickDrive Drivers page.</summary>
    internal sealed record DriverPageRow(DriverAssignment Driver, Train? AssignedTrain,
        float H,NativeQuickDriveRouteTarget? NativeTarget=null,string? NativeName=null,string? AssignedLabel=null)
    {
        internal bool IsAssigned=>AssignedTrain is not null||NativeTarget is not null;
        internal bool IsUsed=>Driver.SourceVmOwned;
        internal string AssignedName=>NativeName??AssignedTrain?.Name??"";
    }

    // ---- AVD-6 phase 1: reference "Available Driver Commands" page ----------
    // Measured from Driver/QuickDrive/Screenshot_2026-10-20-19-38-19-931
    // (native 3200x1440: heading ink x524..944 / y262..288, row pitch 86-87,
    // checkbox ~41x41 at x529, command icon x595..657, name ink x724, scrollbar
    // at the page-well right edge). Design units = native px minus the dialog
    // origin (35,127).
    internal const float QdCmdHeadingX = 491.4f;
    internal const float QdCmdHeadingInkTop = 137.4f;
    internal const float QdCmdListTop = 158f;
    internal const float QdCmdListBottom = 1140f;
    // Actual original IBrowser source-markup fixture: adjacent32px command
    // images start36 logical units apart, repeated whole client paints.
    // Keep fractional86.4 reference pixels; rounding accumulates up the list.
    internal const float QdCmdRowPitch = 36f * 2.4f;
    internal const float QdCmdRowOffset = 22f;
    internal const float QdCmdIconX = 553f;
    internal const float QdCmdIconSize = 76.8f;
    // Common CheckBox86 uses original24px source images when Right12 is true
    // (original1572dc(12) returns1). Actual browser quads share the icon top
    // and begin28 logical units to its left;32px source alpha includes relief.
    internal const float QdCmdCheckboxQuadX = QdCmdIconX - 28f * 2.4f;
    internal const float QdCmdCheckboxQuadSize = 24f * 2.4f;
    internal const float QdCmdTextX = 691f;
    internal const float QdCmdScrollX = QdDrvScrollX;
    internal const float QdCmdScrollW = QdDrvScrollW;
    internal const float QdScrollTop = 49f * 2.4f;
    internal const float QdScrollBottom = 484f * 2.4f;
    internal const float QdCmdRowX = 460f;
    internal const float QdCmdRowW = 800f;
    private float _quickDriveCommandsScroll;

    /// <summary>One reference command row: catalog identity and the world's
    /// global command-asset availability, independent of driver orders.</summary>
    internal sealed record CommandPageRow(string Kuid, string Name, string Icon,
        bool IsUsed);

    internal string QuickDriveCommandsHeading => "Available Driver Commands";

    internal List<CommandPageRow> BuildCommandPageRows()
    {
        var rows = new List<CommandPageRow>();
        foreach (var pair in _commandCatalog.OrderBy(
            p => p.Value.Name, StringComparer.OrdinalIgnoreCase))
            rows.Add(new CommandPageRow(pair.Key, pair.Value.Name,
                pair.Value.Icon,
                _sim?.DriverCommandAssets.IsUsed(pair.Key) == true));
        return rows;
    }

    internal IReadOnlyList<CommandPageRow> QuickDriveCommandRows
        => BuildCommandPageRows();

    internal IReadOnlyList<string> QuickDriveCommandNames
        => BuildCommandPageRows().Select(r => r.Name).ToArray();

    /// <summary>Acceptance helper: click the checklist row with this command name.</summary>
    internal bool ActivateCommandRow(string name)
    {
        int index = BuildCommandPageRows().FindIndex(r => r.Name == name);
        if (index < 0) return false;
        _quickDriveCommandsScroll = 0f;
        if (!_shellControls.Any(c => c.Id == "quick-command-" + index))
            return false;
        ShellSyntheticClick("quick-command-" + index);
        return true;
    }

    /// <summary>Original QuickDrive command checklist changes the world asset
    /// list. It never creates/removes orders in any driver's queue.</summary>
    private void ToggleDriverCommand(string kuid)
    {
        if (_sim is null || !_sim.DriverCommandAssets.Initialized || !QuickDriveRouteEditingAllowed()) return;
        if (!_commandCatalog.TryGetValue(kuid, out var definition)) return;
        bool used = !_sim.DriverCommandAssets.IsUsed(kuid);
        if (!_sim.DriverCommandAssets.SetUsed(kuid, used)) return;
        PlayerMessage(definition.Name + (used ? " is available to drivers." : " is no longer available to drivers."));
        _sessionDirty = true;
    }

    private void DrawQuickDriveCommands(float x, float y, float s, float w,
        float h)
    {
        var ui = _ui!;
        QuickDriveNativeText(x + QdCmdHeadingX * s,
            y + QdCmdHeadingInkTop * s,
            "Available Driver Commands", ShellInk, s);
        List<CommandPageRow> rows = BuildCommandPageRows();
        float viewTop = QdCmdListTop, viewBottom = QdCmdListBottom;
        float view = viewBottom - viewTop;
        float total = rows.Count * QdCmdRowPitch + QdCmdRowOffset;
        float maxScroll = MathF.Max(0f, total - view);
        _quickDriveCommandsScroll =
            Math.Clamp(_quickDriveCommandsScroll, 0f, maxScroll);
        float yy = viewTop - _quickDriveCommandsScroll;
        // The original checklist scrolls inside its page well. Clip both ink
        // and row feedback; a partially visible row never covers the heading
        // or the footer when scrolling.
        ui.BeginClip(x + QdPageWellRect.X * s,y + viewTop * s,
            MathF.Min(QdPageWellRect.W, QdCmdScrollX - QdPageWellRect.X) * s, view * s);
        for (int i = 0; i < rows.Count; i++)
        {
            CommandPageRow row = rows[i];
            float top = yy;
            yy += QdCmdRowPitch;
            if (top + QdCmdRowOffset + QdCmdRowPitch < viewTop) continue;
            if (top + QdCmdRowOffset > viewBottom) break;
            if (_shellControls.FirstOrDefault(c=>c.Id=="quick-command-"+i) is {} rowControl)
                DrawUiRowState(rowControl);
            // Preserve the original complete checkbox image, including its
            // relief and tick. UI14 joins actual CustomGlyph BGRA pixels to
            // the existing source PNG; this is separate from Driver rows.
            DriverImage(row.IsUsed ? "hud_settings_checkbox_on.png" : "hud_settings_checkbox_off.png",
                x + QdCmdCheckboxQuadX * s, y + (top + QdCmdRowOffset) * s,
                QdCmdCheckboxQuadSize * s, QdCmdCheckboxQuadSize * s);
            if (!string.IsNullOrEmpty(row.Icon) && Art(row.Icon) is UiImage icon)
                ui.Image(icon, x + QdCmdIconX * s,
                    y + (top + QdCmdRowOffset) * s,
                    QdCmdIconSize * s, QdCmdIconSize * s, Vector4.One);
            QuickDriveNativeText(x + QdCmdTextX * s,
                y + (top + 26f) * s,
                row.Name, ShellInk, s,0x82u);
        }
        ui.EndClip();
        DrawQuickDriveScrollbar(x,y,s,"quick-command",_quickDriveCommandsScroll,maxScroll);
    }

    // ---- QuickDrive measured child design space ---------------------------
    // Keep the independently fitted child canvas separate from the outer
    // browser frame. Original API execution with the verified Oct4 saved
    // client rect50,100..550,550 after BS_OK5 yields outer14,53..591,605.
    // UI8/QUICKDRIVE-NATIVE-PROPOSAL.md retains the actual source/repeat proof.
    internal const float QdDesignW = 1380f;
    internal const float QdDesignH = 1293f;
    internal const float QdOuterNativeX = 14f, QdOuterNativeY = 53f;
    internal const float QdOuterNativeW = 577f, QdOuterNativeH = 552f;

    // Interior rectangles in reference-pixel design units, dialog-relative.
    internal static readonly (float X, float Y, float W, float H) QdNavWellRect =
        (38f*2.4f,49f*2.4f,138f*2.4f,435f*2.4f);
    internal static readonly (float X, float Y, float W, float H) QdPageWellRect =
        (177f*2.4f,49f*2.4f,361f*2.4f,435f*2.4f);
    internal static readonly (float X, float Y, float W, float H) QdNavBandRect =
        (102f, 130f, 306f, 90f);
    internal static readonly (float X, float Y, float W, float H) QdDccArtRect =
        (211.490005f*2.4f,55f*2.4f,128f*2.4f,128f*2.4f);
    internal static readonly (float X, float Y, float W, float H) QdCabArtRect =
        (371.980011f*2.4f,55f*2.4f,128f*2.4f,128f*2.4f);
    internal const float QdNavPitch = 96f;
    internal const float QdNavTextInkTop = 160.4f;
    internal const float QdNavTextX = 115.4f;
    internal const float QdHeadingInkTop = 450.4f;
    internal const float QdBodyInkTop = 500f;
    internal const float QdBulletInkTop = 616f;
    internal const float QdLinePitch = 39f;
    internal const float QdWrapWidth = 328f;
    internal const float QdDccTextX = 539.4f;
    internal const float QdCabTextX = 868.8f;
    internal const float QdDccHeadingCentre = 658f;
    internal const float QdCabHeadingCentre = 1042f;
    // Executed original lyrWindowFrame painter66fd88 and hit-test66dc00.
    // Paint crops are24x25; source hit cells differ from the painted bounds.
    internal static readonly (float X,float Y,float W,float H) QdClosePaintNative83=(543,3,24,25);
    internal static readonly (float X,float Y,float W,float H) QdMinimizePaintNative83=(515,3,24,25);
    internal static readonly (float X,float Y,float W,float H) QdCloseHitNative83=(546,4,21,28);
    internal static readonly (float X,float Y,float W,float H) QdMinimizeHitNative83=(516,4,23,28);
    internal const float QdAcceptCentreX = (QdOuterNativeW-74f)*QdFrameSkinScale;
    internal const float QdAcceptCentreY = (QdOuterNativeH-34f)*QdFrameSkinScale;
    internal const float QdAcceptSize = 28f*QdFrameSkinScale;
    internal const float QdFrameSkinScale = 2.4f;
    internal static readonly Vector4 QdNavBandFill =
        new(82 / 255f, 136 / 255f, 159 / 255f, 1f);

    // ---- Toolbar measured design space ------------------------------------
    // Measured from Driver/Toolbar/Menus 13-53-26-466, 16-30-44-541 and
    // 19-39-24-805 at the matched 1600x763 aspect (see SPEC.md / RECEIPT.md in
    // artifacts/AVD-3-toolbar-20261021T162500Z). Row pitch is 38.15 px,
    // group gaps are 19.1 px and the plate ends at 558.5 px or 329.6 px.
    // The earlier 42.9 px edge measurement fixes the row layout. The painted
    // plate starts below the Driver bar, which owns that measured edge.
    internal const float TbPanelTopFraction = .0549f;
    internal const float TbPanelHeightFraction = .6764f;
    internal const float TbPanelLeftFraction = .7954f;
    internal const float TbPanelRightFraction = .9921f;
    internal const float TbRowPitchFraction = .05f;
    internal const float TbPanelPadFraction = .01319f;
    internal const float TbGroupGapFraction = .025f;
    internal const float TbTextScale = 1.05f;
    internal const float TbTextInsetFraction = .1852f;
    internal const float TbTextBaselineNudge = 1.9f;
    internal const float TbIconCentreFraction = .0779f;
    internal const int TbSeparatorHeight = 2;
    internal static readonly Vector4 TbSeparatorColor =
        new(40 / 255f, 68 / 255f, 81 / 255f, 1f);
    /// <summary>Canvas size (px in the 1600x763 reference space) per toolbar icon,
    /// derived from the reference ink extent and the source asset's transparent
    /// margin. The twelve glyphs are the original kuid 447264 source icons; the
    /// menu previously used six of them plus six dark HUD button sprites.</summary>
    internal static readonly Dictionary<string, (float W, float H)> TbIconCanvasPx = new()
    {
        ["hud_source_kuid_447264_1101_icon.png"] = (29.67f, 29.39f),  // session instructions (page)
        ["hud_source_kuid_447264_1094_icon.png"] = (27.13f, 26.54f),  // commodity picker (tag)
        ["hud_source_kuid_447264_1113_icon.png"] = (29.67f, 29.39f),  // schedule information (timetable)
        ["hud_source_kuid_447264_1098_icon.png"] = (28.82f, 26.64f),  // message window (speaker)
        ["hud_source_kuid_447264_1097_icon.png"] = (27.31f, 28.97f),  // junction overlays (?)
        ["hud_source_kuid_447264_1093_icon.png"] = (28.55f, 27.86f),  // metric units (boot)
        ["hud_source_kuid_447264_1114_icon.png"] = (28.69f, 30.52f),  // dim headlight (bulb, rays)
        ["hud_source_kuid_447264_1088_icon.png"] = (29.39f, 30.28f),  // bright headlight (bulb, long rays)
        ["hud_source_kuid_447264_1086_icon.png"] = (28.26f, 24.93f),  // sound horn
        ["hud_source_kuid_447264_1089_icon.png"] = (24.49f, 29.52f),  // bell
        ["hud_source_kuid_447264_1099_icon.png"] = (30.65f, 28.65f),  // reverse train facing
        ["hud_source_kuid_447264_1095_icon.png"] = (28.96f, 27.75f),  // decouple mode
    };

    // ---- Toolbar state ----------------------------------------------------
    private sealed record ToolbarEntry(string Text, string Icon, int Group,
        Action Action, bool Enabled, string? Reason);
    internal sealed record ToolbarRow(string Text, string Icon, float X, float Y,
        float W, float H, bool Enabled);
    private readonly List<ToolbarRow> _toolbarRows = new();
    private readonly List<ToolbarEntry> _toolbarEntries = new();

    internal IReadOnlyList<ToolbarRow> ToolbarRows => _toolbarRows;
    internal bool ToolbarMenuShort => _toolbarEntries.Count == 6;
    internal int ToolbarEntryCount => _toolbarEntries.Count;
    internal IReadOnlyList<string> ToolbarEntryTexts =>
        _toolbarEntries.Select(e => e.Text).ToArray();
    internal int[] ToolbarGroupSizes => _driverToolsOpen&&_sourceToolsGroups83 is{}g?g:ToolbarGroups(_toolbarShort);
    internal bool QuickDriveTipOpen => _quickDriveTipOpen;
    internal bool QuickDriveTipsEnabled => _quickDriveTipsEnabled;
    internal bool QuickDriveTipsDismissed => _quickDriveTipsDismissed;
    internal int QuickDriveControlMode => _quickDriveControlMode;
    internal bool HeadlightDim => ActiveShellTrain() is {Highbeam:false};
    internal bool ScheduleInfoVisible => _scheduleInfoVisible;

    // ---- geometry the acceptance scenario measures (UI-FIX-2 / F10) -------
    // build97-fix3: the Driver tools drop-down keeps the original's proportions on phones too (user: "not like the original";
    // the phone preset drew it 10% larger and the menu ran down over the drive controls). Every row is kept.
    private float ToolbarMetricWidth88(float w) => w;
    private float ToolbarMetricHeight88(float h) => h;
    internal float ToolbarMenuLeft(float w) => w - ToolbarMetricWidth88(w) * (1-TbPanelLeftFraction);
    // Requested Build93 size adjustment. One factor feeds every row, paint,
    // footer, title drag and default rectangle; do not shrink just the skin.
    private const float Build93QuickDriveSize=.94f;
    internal float QuickDriveScale(float h) => QuickDriveScale87(h)*Build93QuickDriveSize;
    internal static (float X, float Y, float W, float H) QuickDriveDialogRect(
        float w, float h)
    {
        // Uniform reference-height mapping is the desktop viewport adapter;
        // Native title movement/remembered positions use the dedicated83
        // owner. Native DPI/effective resize permission remain separate.
        float density = 2.4f * MathF.Max(.2f, h / 1440f)*Build93QuickDriveSize;
        return (QdOuterNativeX * density, QdOuterNativeY * density,
            QdOuterNativeW * density, QdOuterNativeH * density);
    }
    internal static (float X, float Y, float W, float H) ScaleRect(
        (float X, float Y, float W, float H) rect, float x, float y, float s)
        => (x + rect.X * s, y + rect.Y * s, rect.W * s, rect.H * s);
    internal (float X, float Y, float W, float H) QuickDriveNavBandRect(float w,
        float h)
    {
        var (x, y, s) = QuickDriveBounds(w, h);
        return (x + QdNavBandRect.X * s,
            y + (QdNavBandRect.Y + QuickDriveVisualRow921(_quickDriveTab) * QdNavPitch) * s,
            QdNavBandRect.W * s, QdNavBandRect.H * s);
    }
    internal (float X, float Y, float W, float H) QuickDriveDccArtRect(float w,
        float h)
    {
        var (x, y, s) = QuickDriveBounds(w, h);
        return ScaleRect(QdDccArtRect, x, y, s);
    }
    internal (float X, float Y, float W, float H) QuickDriveCabArtRect(float w,
        float h)
    {
        var (x, y, s) = QuickDriveBounds(w, h);
        return ScaleRect(QdCabArtRect, x, y, s);
    }
    private float ToolbarPanelTop98 => AuthoredDriverMenuOffset98 + DriverMenuHeight83;
    internal (float X, float Y, float W, float H) ToolbarPanelRect(float w, float h)
    {
        float left = ToolbarMenuLeft(w);
        float right = w - ToolbarMetricWidth88(w) * (1-TbPanelRightFraction);
        float top = ToolbarPanelTop98;
        return (left, top, right - left, ToolbarPanelBottom(h) - top);
    }
    /// <summary>Plate bottom in UI units: last row bottom plus the measured bottom
    /// pad. The 6-entry plate therefore ends at ~329 px at 1600x763 (reference
    /// 329.6), while the 12-entry plate ends at ~558 px (reference 558.5).</summary>
    internal float ToolbarPanelBottom(float h) =>
        _toolbarRows.Count == 0
            ? ToolbarMetricHeight88(h) * (TbPanelTopFraction + TbPanelHeightFraction)
            : _toolbarRows[^1].Y + _toolbarRows[^1].H + ToolbarMetricHeight88(h) * TbPanelPadFraction;
    internal float ToolbarRowPitch(float h) => ToolbarMetricHeight88(h) * TbRowPitchFraction;
    internal float ToolbarGroupGap(float h) => ToolbarMetricHeight88(h) * TbGroupGapFraction;
    internal float ToolbarTextInset(float w) =>
        ToolbarMetricWidth88(w) * (TbPanelRightFraction - TbPanelLeftFraction) * TbTextInsetFraction;
    internal float ToolbarIconCentre(float w) =>
        ToolbarMenuLeft(w) +
        ToolbarMetricWidth88(w) * (TbPanelRightFraction - TbPanelLeftFraction) * TbIconCentreFraction;

    /// <summary>Test/rebuild helper: click the open toolbar row whose visible
    /// text matches (dynamic labels such as Hide/Show message window).</summary>
    internal bool ActivateToolbarEntry(string label)
    {
        int index = _toolbarEntries.FindIndex(e => e.Text == label);
        if (index < 0 || !_shellControls.Any(c => c.Id == "tools-" + index))
            return false;
        ShellSyntheticClick("tools-" + index);
        return true;
    }
    internal float ToolbarMenuHeight =>
        _toolbarEntries.Count == 0 || _toolbarRows.Count == 0 ? 0f :
        ToolbarPanelBottom(ShellUiH) - ToolbarPanelTop98;
    /// <summary>True when the opaque plate covers the telemetry region; the
    /// original menu hides the HUD rather than showing a sliver beside it.</summary>
    internal bool ToolbarMenuClipsHud(float w) =>
        _driverToolsOpen && _toolbarEntries.Count > 0 &&
        w * TbPanelRightFraction >= w * .94f;

    private static readonly string[] ToolbarFullOrder =
    {
        "Toggle session instructions", "Show commodity picker",
        "Toggle schedule information", "Show message window",
        "Hide junction overlays", "Switch to metric units",
        "Dim headlight", "Bright headlight", "Sound Horn",
        "Start ringing bell", "Reverse train facing", "Enable decouple mode",
    };
    private static readonly string[] ToolbarShortOrder =
    {
        "Toggle session instructions", "Show commodity picker",
        "Show message window", "Hide junction overlays",
        "Switch to metric units", "Enable decouple mode",
    };
    private static readonly string[] ToolbarIcons =
    {
        "hud_source_kuid_447264_1101_icon.png",
        "hud_source_kuid_447264_1094_icon.png",
        "hud_source_kuid_447264_1113_icon.png",
        "hud_source_kuid_447264_1098_icon.png",
        "hud_source_kuid_447264_1097_icon.png",
        "hud_source_kuid_447264_1093_icon.png",
        "hud_source_kuid_447264_1114_icon.png",
        "hud_source_kuid_447264_1088_icon.png",
        "hud_source_kuid_447264_1086_icon.png",
        "hud_source_kuid_447264_1089_icon.png",
        "hud_source_kuid_447264_1099_icon.png",
        "hud_source_kuid_447264_1095_icon.png",
    };

    // -------------------------------------------------------- tool bar layout
    private void LayoutDriverTools(float w, float h)
    {
        BuildToolbarEntries();
        _toolbarRows.Clear();
        float left = ToolbarMenuLeft(w);
        float right = w - ToolbarMetricWidth88(w) * (1-TbPanelRightFraction);
        float rowHeight = ToolbarRowPitch(h);
        float gap = ToolbarGroupGap(h);
        float y = ToolbarMetricHeight88(h) * (TbPanelTopFraction + TbPanelPadFraction);
        int groupLeft = 0;
        int groupIndex = 0;
        for (int index = 0; index < _toolbarEntries.Count; index++)
        {
            if (groupLeft == 0 && groupIndex > 0)
                y += gap;
            ToolbarEntry entry = _toolbarEntries[index];
            string id = "tools-" + index;
            DriverButton(id, "", left, y, right - left, rowHeight,
                () => { _driverToolsOpen = false; entry.Action(); },
                "hud_toolbar_hit.png", entry.Enabled, entry.Reason);
            _shellControls[^1].HitOnly = true;
            _toolbarRows.Add(new ToolbarRow(entry.Text, entry.Icon, left, y,
                right - left, rowHeight, entry.Enabled));
            groupLeft++;
            y += rowHeight;
            if (groupLeft == GroupSize(groupIndex))
            {
                groupLeft = 0;
                groupIndex++;
            }
        }
    }

    private static int[] ToolbarGroups(bool shortMenu) =>
        shortMenu ? new[] { 3, 2, 1 } : new[] { 4, 2, 6 };
    private bool _toolbarShort;
    private int GroupCount() => ToolbarGroupSizes.Length;
    private int GroupSize(int group)
    {
        int[] groups = ToolbarGroupSizes;
        return group < groups.Length ? groups[group] : 0;
    }

    private void BuildToolbarEntries()
    {
        if(TryBuildSourceToolbarEntries83()){AppendCabAccessTools89();return;}
        _toolbarEntries.Clear();
        // The reference short menu is the no-driver/no-portrait state; the full
        // list appears with an assigned driver (13-53-26 has the portrait,
        // 16-30-44 has none).
        _toolbarShort = ActiveShellTrain()?.Driver is null;
        string[] order = _toolbarShort ? ToolbarShortOrder : ToolbarFullOrder;
        Train? train = ActiveShellTrain();
        bool live = train is not null;
        foreach (string raw in order)
        {
            string text = raw;
            if (raw == "Show message window")
                text = _messageWindowVisible ? "Hide message window" : "Show message window";
            else if(raw=="Show commodity picker")
                text=_commodityPickerOpen78?"Hide commodity picker":"Show commodity picker";
            else if (raw == "Hide junction overlays")
                text = _junctionOverlayVisible ? "Hide junction overlays" : "Show junction overlays";
            else if (raw == "Switch to metric units")
                text = _shellSettings.MetricUnits ? "Switch to imperial units" : "Switch to metric units";
            string iconFile = ToolbarIcons[Math.Clamp(
                Array.FindIndex(ToolbarFullOrder, x => x == raw), 0,
                ToolbarIcons.Length - 1)];
            Action action;
            bool enabled = true;
            string? reason = null;
            switch (raw)
            {
                case "Toggle session instructions":
                    action = () => _driverAuxWindow =
                        _driverAuxWindow == "Session instructions" ? null : "Session instructions";
                    break;
                case "Show commodity picker":
                    action = ToggleCommodityPicker78;
                    break;
                case "Toggle schedule information":
                    action = () =>
                    {
                        _scheduleInfoVisible = !_scheduleInfoVisible;
                        PlayerMessage(_scheduleInfoVisible
                            ? "Schedule information shown."
                            : "Schedule information hidden.");
                    };
                    break;
                case "Show message window":
                    action = () => SetDriverMessageWindowVisible(!_messageWindowVisible);
                    break;
                case "Hide junction overlays":
                    action = () => _junctionOverlayVisible = !_junctionOverlayVisible;
                    break;
                case "Switch to metric units":
                    action = () => ToggleShellSetting("metric");
                    break;
                case "Dim headlight":
                    action = () => SetHeadlightMode(dim: true);
                    enabled = live;
                    reason = live ? null : "No active train.";
                    break;
                case "Bright headlight":
                    action = () => SetHeadlightMode(dim: false);
                    enabled = live;
                    reason = live ? null : "No active train.";
                    break;
                case "Sound Horn":
                    action = () => { if (train is not null) HornBlast(train); };
                    enabled = live;
                    reason = live ? null : "No active train.";
                    break;
                case "Start ringing bell":
                    action = () => { if (train is not null) ToggleBell(train); };
                    enabled = live;
                    reason = live ? null : "No active train.";
                    break;
                case "Reverse train facing":
                    action = ReverseTrainCommand;
                    enabled = live;
                    reason = live ? null : "No active train.";
                    break;
                case "Enable decouple mode":
                    action = ToggleDecoupleMode;
                    enabled = live && train!.Vehicles.Count > 1 &&
                        train.Driver is not null;
                    reason = !live ? "No active train."
                        : train!.Vehicles.Count <= 1 ? "Select a coupled train."
                        : "Assign a driver to this consist first.";
                    break;
                default:
                    action = () => { _uncouplePage = 0; _driverAuxWindow = "Uncouple"; };
                    enabled = live && train!.Vehicles.Count > 1;
                    reason = !live ? "No active train." : "Select a coupled train.";
                    break;
            }
            _toolbarEntries.Add(new ToolbarEntry(text, iconFile,
                GroupOf(raw), action, enabled, reason));
        }
        _sourceToolsGroups83=ToolbarGroups(_toolbarShort);
        AppendCabAccessTools89();
    }

    private int GroupOf(string raw)
    {
        string[] order = _toolbarShort ? ToolbarShortOrder : ToolbarFullOrder;
        int[] groups = ToolbarGroupSizes;
        int index = Array.IndexOf(order, raw);
        int at = 0;
        for (int g = 0; g < groups.Length; g++)
        {
            at += groups[g];
            if (index < at) return g;
        }
        return groups.Length - 1;
    }

    private void SetHeadlightMode(bool dim)
    {
        Train? train = ActiveShellTrain();
        if (train is null)
        {
            PlayerMessage("No active train.");
            return;
        }
        train.Headlight = true;
        train.Highbeam = !dim;
        _gslHost?.SendControl(_consistIndex, head: true,highbeam:!dim);
        PlayerMessage(dim ? "Headlights dimmed." : "Headlights bright.");
    }

    // ------------------------------------------------------- QuickDrive layout
    private (float X, float Y, float S) QuickDriveBounds(float w, float h)
    {
        float s = QuickDriveScale(h);
        var rect = CurrentQuickDriveDialogRect83(w, h);
        return (rect.X, rect.Y, s);
    }

    private void LayoutQuickDrive(float w, float h)
    {
        PrepareQuickDriveWindow83(w,h);
        _shellControls.Clear();
        var (x, y, s) = QuickDriveBounds(w, h);
        void Button(string id, string label, float px, float py, float pw,
            float ph, Action? action, bool enabled = true, string? reason = null,
            string? icon = null)
        {
            DriverButton(id, label, x + px * s, y + py * s, pw * s, ph * s,
                action, icon, enabled, reason);
            _shellControls[^1].FontScale = 1.02f;
        }
        var closeHit=QdCloseHitNative83;var minimizeHit=QdMinimizeHitNative83;
        Button("quick-close", "", closeHit.X*QdFrameSkinScale,closeHit.Y*QdFrameSkinScale,
            closeHit.W*QdFrameSkinScale,closeHit.H*QdFrameSkinScale,CloseQuickDriveFromUser111);
        Button("quick-minimize", "", minimizeHit.X*QdFrameSkinScale,minimizeHit.Y*QdFrameSkinScale,
            minimizeHit.W*QdFrameSkinScale,minimizeHit.H*QdFrameSkinScale,MinimizeQuickDrive);
        if (_quickDriveMinimized)
            return;
        if (!_quickDriveOpen)
            _quickDriveWasOpen = false;
        if (!_quickDriveWasOpen)_quickDriveWasOpen = true;
        if (_quickDriveTipOpen)
        {
            LayoutQuickDriveTips(w, h);
            return;
        }
        if (_quickDriveTipOpen == false && _quickDriveWasOpen &&
            (_quickDriveOpen == false))
            _quickDriveWasOpen = false;
        string[] tabs = QuickDriveTabs92;
        bool editingAllowed=QuickDriveEditingPolicyAllows111;
        if(!editingAllowed&&_quickDriveTab!=5)_quickDriveTab=0;
        for (int i = 0; i < tabs.Length; i++)
        {
            if(!editingAllowed&&i is not (0 or 5))continue;
            int tab = i;
            Button("quick-tab-" + i, "", QdNavBandRect.X,
                QdNavBandRect.Y + QuickDriveVisualRow921(i) * QdNavPitch, QdNavBandRect.W,
                QdNavBandRect.H,
                () => { ResetQuickDriveDateInput98();_environmentEditor921=_environmentSlider921=null;_quickDriveTab = tab; },
                icon: "hud_toolbar_hit.png");
        }
        if (_quickDriveTab == 0)
        {
            Button("quick-dcc", "", QdDccArtRect.X, QdDccArtRect.Y,
                QdDccArtRect.W, QdDccArtRect.H,
                () => {if(!_compiledControlModeLocked83)_quickDriveControlMode = 0;}, icon: "hud_toolbar_hit.png");
            Button("quick-cab", "", QdCabArtRect.X, QdCabArtRect.Y,
                QdCabArtRect.W, QdCabArtRect.H,
                () => {if(!_compiledControlModeLocked83&&ReadQuickDriveCab98().Allowed)_quickDriveControlMode = 1;},
                enabled:ReadQuickDriveCab98().Allowed,icon:"hud_toolbar_hit.png");
        }
        else if (_quickDriveTab == 1 && _sim is not null)
        {
            // AVD-7: the reference "Current consists on the route" page with
            // per-row Clone/Delete/Driver actions (measured in ConsistsUi.cs).
            LayoutQuickDriveConsists(x, y, s);
        }
        else if (_quickDriveTab == 2)
        {
            LayoutQuickDriveNewTrain(x,y,s);
        }
        else if (_quickDriveTab == 3)
        {
            // Original page: "Available Drivers" with checkbox / portrait /
            // three text lines per assigned driver and a scrollbar; no paging
            // and no separate unassign control (reference 19-38-17-310).
            List<DriverPageRow> rows = BuildDriverPageRows();
            float viewTop = QdDrvListTop, viewBottom = QdDrvListBottom;
            float total = 0f;
            foreach (DriverPageRow row in rows) total += row.H;
            float maxScroll = MathF.Max(0f, total - (viewBottom - viewTop));
            _quickDriveDriversScroll = Math.Clamp(_quickDriveDriversScroll, 0f, maxScroll);
            // Reserve the painted scrollbar gutter for its own controls.
            float textHitWidth = MathF.Min(QdDrvRowX + QdDrvRowW,
                maxScroll > 0f ? QdDrvScrollX : float.PositiveInfinity) - QdDrvTextX;
            float yy = viewTop - _quickDriveDriversScroll;
            for (int i = 0; i < rows.Count; i++)
            {
                DriverPageRow row = rows[i];
                float top = yy;
                yy += row.H;
                if (top + row.H < viewTop) continue;
                if (top > viewBottom) break;
                DriverAssignment def = row.Driver;
                bool enabled = QuickDriveEditingPolicyAllows111;
                float visibleTop=MathF.Max(viewTop,top);
                float visibleHeight=MathF.Min(viewBottom,top+row.H)-visibleTop;
                if(visibleHeight<=0f)continue;
                // Original drivers-N links toggle an asset; only the location
                // text has the distinct setlocation/drivers-N chooser link.
                Button("quick-driver-" + i, "", QdDrvRowX, visibleTop, QdDrvTextX-QdDrvRowX, visibleHeight,
                    () => ToggleQuickDriveDriverAsset111(def), enabled,
                    enabled ? null : "QuickDrive editing is disabled in this session.");
                _shellControls[^1].HitOnly=true;
                float nameHeight=DriverNativeLines83(def.Name,_driverBodyWidth83,0x82u).Count*QdDrvLinePitch;
                float nameTop=MathF.Max(viewTop,top+26),nameBottom=MathF.Min(viewBottom,top+26+nameHeight);
                if(nameBottom>nameTop)
                {
                    Button("quick-driver-name-"+i,"",QdDrvTextX,nameTop,textHitWidth,nameBottom-nameTop,
                        ()=>ToggleQuickDriveDriverAsset111(def),enabled,"QuickDrive editing is disabled in this session.");
                    _shellControls[^1].HitOnly=true;
                }
                if(row.IsUsed)
                {
                    float locationTop=MathF.Max(viewTop,top+26+nameHeight);
                    float locationBottom=MathF.Min(viewBottom,top+26+nameHeight+DriverNativeLines83(
                        row.IsAssigned?row.AssignedName:"Not in a vehicle",_driverBodyWidth83,0x82u).Count*QdDrvLinePitch);
                    if(locationBottom>locationTop)
                    {
                        Button("quick-driver-location-"+i,"",QdDrvTextX,locationTop,textHitWidth,locationBottom-locationTop,
                            ()=>OpenQuickDriveVehicle111(def),enabled,"QuickDrive editing is disabled in this session.");
                        _shellControls[^1].HitOnly=true;
                    }
                }
            }
            // Keep scrollbar input under the same natural-overflow condition as its painter.
            if(maxScroll>0f)
            {
                Button("quick-driver-scrollup", "", QdDrvScrollX, QdScrollTop,
                    QdDrvScrollW, QdDrvScrollW,
                    () => _quickDriveDriversScroll = MathF.Max(0f,
                        _quickDriveDriversScroll - 96f), icon: "hud_toolbar_hit.png");
                Button("quick-driver-scrolldown", "", QdDrvScrollX,
                    QdScrollBottom - QdDrvScrollW, QdDrvScrollW, QdDrvScrollW,
                    () => _quickDriveDriversScroll = MathF.Min(maxScroll,
                        _quickDriveDriversScroll + 96f), icon: "hud_toolbar_hit.png");
            }
        }
        else if (_quickDriveTab == 4)
        {
            // Reference "Available Driver Commands" checklist: one row per
            // installed command (catalog order by name), checkbox = the asset
            // exists in the world's DriverCommand list, with the measured scrollbar.
            List<CommandPageRow> rows = BuildCommandPageRows();
            float viewTop = QdCmdListTop, viewBottom = QdCmdListBottom;
            float view = viewBottom - viewTop;
            float total = rows.Count * QdCmdRowPitch + QdCmdRowOffset;
            float maxScroll = MathF.Max(0f, total - view);
            _quickDriveCommandsScroll =
                Math.Clamp(_quickDriveCommandsScroll, 0f, maxScroll);
            float yy = viewTop - _quickDriveCommandsScroll;
            for (int i = 0; i < rows.Count; i++)
            {
                float top = yy;
                yy += QdCmdRowPitch;
                if (top + QdCmdRowOffset + QdCmdRowPitch < viewTop) continue;
                if (top + QdCmdRowOffset > viewBottom) break;
                string kuid = rows[i].Kuid;
                float visibleTop=MathF.Max(viewTop,top+QdCmdRowOffset);
                float visibleHeight=MathF.Min(viewBottom,top+QdCmdRowOffset+QdCmdRowPitch)-visibleTop;
                if(visibleHeight<=0f)continue;
                Button("quick-command-" + i, "", QdCmdRowX, visibleTop, MathF.Min(QdCmdRowW, QdCmdScrollX - QdCmdRowX),
                    visibleHeight, () => ToggleDriverCommand(kuid),
                    _sim?.DriverCommandAssets.Initialized == true,
                    "The session command-asset list has not been initialized.");
                _shellControls[^1].HitOnly=true;
            }
            Button("quick-command-scrollup", "", QdCmdScrollX, QdScrollTop,
                QdCmdScrollW, QdCmdScrollW,
                () => _quickDriveCommandsScroll = MathF.Max(0f,
                    _quickDriveCommandsScroll - QdCmdRowPitch),
                icon: "hud_toolbar_hit.png");
            Button("quick-command-scrolldown", "", QdCmdScrollX,
                QdScrollBottom - QdCmdScrollW, QdCmdScrollW, QdCmdScrollW,
                () => _quickDriveCommandsScroll = MathF.Min(maxScroll,
                    _quickDriveCommandsScroll + QdCmdRowPitch),
                icon: "hud_toolbar_hit.png");
        }
        if(_quickDriveTab==5)LayoutQuickDriveEnvironment92(x,y,s);
        Button("quick-ok", "", QdAcceptCentreX - QdAcceptSize / 2,
            QdAcceptCentreY - QdAcceptSize / 2, QdAcceptSize, QdAcceptSize, () =>
        {
            // fix7: accepting QuickDrive commits the selected control type whichever tab is shown. Before,
            // changing tab before OK lost an accepted DCC/Cab change in both directions. The authored lock and
            // the compiled selection checkpoint stay inside ApplyQuickDriveControlMode.
            ApplyQuickDriveControlMode();
            CommitEnvironmentDraft92();
            CloseQuickDriveFromUser111();
        });
        Button("quick-cancel","",(QdOuterNativeW-50f)*QdFrameSkinScale,
            (QdOuterNativeH-48f)*QdFrameSkinScale,28*QdFrameSkinScale,28*QdFrameSkinScale,
            CloseQuickDriveFromUser111);
        ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(
            new(x,y,QdOuterNativeW*QdFrameSkinScale*s,QdOuterNativeH*QdFrameSkinScale*s),QdFrameSkinScale*s,true),"quick-ok","quick-cancel");
        if(QuickDriveNestedOpen111)LayoutQuickDriveNested111(w,h);
        // AVD-7: the Select-driver dialog owns the top-most controls while open.
        if (SelectDriverModalOpen) LayoutSelectDriverModal(w, h);
    }

    private void ApplyQuickDriveControlMode()
    {
        CompleteCompiledControlSelection83();
        if(_compiledControlModeLocked83)return;
        ApplyNativeWorldService("world-dcc",JsonSerializer.SerializeToElement(
            new{enabled=_quickDriveControlMode==0}));
        _shellConsumerLog.Add("QuickDrive control type committed: "+(_quickDriveControlMode==0?"DCC":"Cab"));
    }

    private void LayoutQuickDriveTips(float w, float h)
    {
        var (tx, ty, tw, th) = TipBounds(w, h);
        float s = tw / 1614f;
        _shellControls.Clear();
        DriverButton("quick-tip-toggle", "", tx + 100 * s, ty + (_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen?530:587+QuickDriveHelpGrowth111) * s,
            57.6f * s, 57.6f * s, () => _quickDriveTipDontShow111 = !_quickDriveTipDontShow111,
            "hud_toolbar_hit.png");
        _shellControls[^1].HitOnly=true;
        DriverButton("quick-tip-accept", "", tx + (_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen?1505:1506) * s,
            ty + (_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen?603:660+QuickDriveHelpGrowth111) * s, 67 * s, 67 * s, AcceptQuickDriveTip,
            "hud_toolbar_hit.png");
        _shellControls[^1].HitOnly=true;
         DriverButton("quick-tip-close", "", tx + 1537 * s, ty + (_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen?6:5) * s,
             59 * s, 59 * s, CloseQuickDriveHelp111,
             "hud_toolbar_hit.png");
         _shellControls[^1].HitOnly=true;
        ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(new(tx,ty,tw,th),QdFrameSkinScale*s,false),"quick-tip-accept");
     }

    private void AcceptQuickDriveTip()
    {
        AdvanceQuickDriveHelp111();
    }

    private (float X, float Y, float W, float H) TipBounds(float w, float h)
    {
        // Welcome reference 19-56-56: frame703,341 /1614x760 native.
        // Keep its measured aspect and vertical anchor; the old .11H anchor
        // put the tip over the QuickDrive title instead of in the centre.
        float helpHeight = _quickDriveHelpPage111 == QuickDriveHelpPage111.Welcome
            ? 777f : 760f + QuickDriveHelpGrowth111; // measured original Welcome lower rim
        float s=RemainingMobileScale87
            ?RemainingFixedScale87(w,h,1614f,_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen?718f:helpHeight,MobileUiMetricHeight87(h)/1440f)
            :MathF.Min(h/1440f,(w-24f)/1614f);
        bool reopen=_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen;
        float growth=QuickDriveHelpGrowth111;
        float tw=1614f*s,th=(reopen?718f:helpHeight)*s;
        float top=(reopen?369f:341f-growth/2)*s;
        return ((w-tw)/2f,RemainingMobileScale87?Math.Clamp(top,0,MathF.Max(0,h-th)):top,tw,th);
    }

    private void SelectTurntablePresentation()
    {
        if (_scene is null || _scene.Turntables.Tables.Count == 0)
            return;
        _turntableIndex = (_turntableIndex + 1) % _scene.Turntables.Tables.Count;
        TurntableNetwork.Table table = _scene.Turntables.Tables[_turntableIndex];
        SelectDriverCameraCore98("Free roaming view", authoredMapOverlay: false, immediateWorldView: true);
        TeleportCamera(table.Record.Pivot, new Vector3(0f, 46f, 6f));
        // The roaming entry initialized the continuous radius from the previous camera pose.
        ResetContinuousMap93();
        _driverNotice = TurntableName +
            ": [ / ] or , / . rotate; K locks. Stop and fit the whole train on deck.";
        _driverAuxWindow = null;
        CompleteQuickDriveWindow83();
        _quickDriveOpen = false;
    }

    // ----------------------------------------------------------- auxiliary
    private void LayoutDriverAux(float w, float h)
    {
        _shellControls.Clear();
        float cw = MathF.Min(620, w - 28), ch = MathF.Min(420, h - 60);
        float x = (w - cw) / 2, y = (h - ch) / 2;
        DriverButton("aux-close", "", x + cw - 42, y + ch - 40, 32, 32,
            () => _driverAuxWindow = null);
        if (_driverAuxWindow == "Uncouple")
        {
            LayoutMembershipControls(x, y, cw, ch);
        }
    }

    // Original source atlas starts three pixels inside each32px state cell.
    // Minimise starts at row127; row151 belongs to Maximise, a different glyph.
    private void DrawQuickDriveFrameButton83(string id,float x,float y,float s,bool minimize)
    {
        if(Art("hud_standard-dialog.png") is not UiImage atlas)return;
        UiControl? c=_shellControls.FirstOrDefault(c=>c.Id==id);
        var state=c is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(c);
        var rect=minimize?QdMinimizePaintNative83:QdClosePaintNative83;
        float density=QdFrameSkinScale*s;int sx=3+state.StandardColumn,sy=minimize?127:101;
        _ui!.ImageRegion(atlas,x+rect.X*density,y+rect.Y*density,rect.W*density,rect.H*density,
            sx,sy,24,25,Vector4.One);
        RecordUiButtonPaint(c,state,"hud_standard-dialog.png",sx,sy);
    }

    // ------------------------------------------------------------- drawing
    private void DrawDriverDialogs(float w, float h)
    {
        if (QuickDrivePlacementOpen)
        {
            DrawQuickDrivePlacement(w,h);
            if (_quickDriveTipOpen) DrawQuickDriveTips(w,h,QuickDriveScale(h));
            return;
        }
        if (!_quickDriveOpen)_quickDriveWasOpen = false;
        if (_quickDriveTipOpen && (!_quickDriveOpen || _quickDriveMinimized))
        {
            DrawQuickDriveTips(w,h,QuickDriveScale(h));
            return;
        }
        if (_quickDriveOpen && !_quickDriveMinimized)
        {
            var (x, y, s) = QuickDriveBounds(w, h);
            var outer = ScaledQuickDriveDialogRect87(w, h);
            NativeBrowserFrame(x, y, outer.W, outer.H, QdFrameSkinScale * s);
            DrawQuickDriveTitle(x, y, s, w, h);
            DrawQuickDriveFrameButton83("quick-minimize",x,y,s,true);
            DrawQuickDriveFrameButton83("quick-close",x,y,s,false);
            DrawQuickDriveChrome(x, y, s, w, h);
            DrawQuickDrivePage(x, y, s, w, h);
            float density = QdFrameSkinScale * s;
            DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(
                new(x,y,QdOuterNativeW*density,QdOuterNativeH*density),density,true),"quick-ok","quick-cancel");
            if(QuickDriveNestedOpen111)DrawQuickDriveNested111(w,h);
            // The modal guide paints after the other Driver dialogs.
        }
        if (_scheduleInfoVisible && _shellState == ShellStateKind.Driver)
            DrawScheduleInfo(w, h);
        DrawCommodityPicker78(w,h);
        if (_driverAuxWindow is not null)
        {
            float cw = MathF.Min(620, w - 28), ch = MathF.Min(420, h - 60);
            float x = (w - cw) / 2, y = (h - ch) / 2;
            NativeDialog(x, y, cw, ch, _driverAuxWindow);
            NativeWell(x + 22, y + 40, cw - 44, ch - 96);
            IEnumerable<string> lines = _driverAuxWindow == "Uncouple"
                ? new[] { "Stop the train, then select a coupling to detach." }
                : _driverAuxWindow == "Driver commands"
                ? new[]
                {
                    ActiveShellTrain()?.Driver?.Name ?? "No driver",
                    ActiveShellTrain()?.Driver?.Refusal ?? "Commands retain their original properties.",
                }
                : _driverAuxWindow == "Session instructions"
                ? new[]
                {
                    _shellSession?.Name ?? "Free Drive",
                    _shellSession?.Description ?? "",
                    _shellSession?.RulesDetail ?? "No authored session instructions were exported.",
                }
                : _driverAuxWindow is "Trainz Help" or "Control help"
                ? new[]{"Use the speed dial to drive; return it to neutral to stop.",
                    "Hold the horn button to sound the active locomotive's horn.",
                    "Hold right-click on the ground to move the free camera.",
                    "Move the held pointer to steer; Rotate turns in place.",
                    "Use Main menu to save or leave the driving session."}
                : Array.Empty<string>();
            float yy = y + 54;
            foreach (string line in lines)
            {
                _ui!.Text(x + 34, yy, Fit(line, (cw - 68) / 8), ShellInk, .8f);
                yy += 30;
                if (yy > y + ch - 70) break;
            }
            DrawUiDialogSprite("aux-close", "hud_cancel_but_off.png",
                x + cw - 42, y + ch - 40, 32);
        }
        if (_driverFindOpen)DrawFindObject(w,h);
        if (_quickDriveTipOpen) DrawQuickDriveTips(w,h,QuickDriveScale(h));
    }

    /// <summary>Reference title band: the frame's top band carries a centred
    /// raised plate (the original "QuickDrive" caption), registered against
    /// the source atlas at270x40 native pixels.</summary>
    private void DrawQuickDriveTitle(float x, float y, float s, float w, float h)
    {
        float density=2.4f*s;
        // Actual lyrWindowFrame66fd88 title plate: local230,0 /116x21,
        // source93,154 /128x21 with10px rigid caps. Native title setter and
        // complete frame packets independently repeat; no screenshot stretch.
        SkinSlice("hud_standard-dialog.png",x+230*density,y,116*density,21*density,
            93,154,128,21,10,0,10,0,density);
        // Actual frame width is577 native pixels; the old575-pixel design
        // width shifted the caption left. Original frame paint emits Q at
        // native269,56 with this centred width and three-pixel top inset.
        float frameWidth=CurrentQuickDriveDialogRect83(w,h).W;
        _ui!.AndroidText(x+(frameWidth-_ui.AndroidTextWidth("QuickDrive",density))/2,
            y+3*density,"QuickDrive",Vector4.One,density);
    }

    // Native Skia14 bitmap core bearings (alpha>128), ASCII32..126.
    // These convert measured visible-ink columns to padded glyph origins;
    // the original integer advances and uniform density stay unchanged.
    private static readonly byte[] QdNativeLeftBearings =
    {
        0,2,2,2,2,2,2,2,2,1,1,1,1,1,2,1,2,2,2,2,1,2,2,1,
        2,2,2,1,1,2,2,2,2,1,2,2,2,2,2,2,2,2,1,2,2,2,2,2,
        2,2,2,2,1,2,1,1,2,1,1,2,1,1,2,1,2,2,2,2,2,2,2,2,
        2,2,0,2,2,2,2,2,2,2,2,2,1,2,1,1,1,1,1,1,2,1,2,
    };

    private void QuickDriveNativeText(float inkX,float inkY,string text,Vector4 colour,float scale,
        uint nativeFontFlags=0x80u)
    {
        float density=2.4f*scale;
        // Original QuickDrive links/headers explicitly use FFFFFF. The
        // captured body shares that untinted native bitmap appearance; the
        // desktop ShellInk tint darkened and blue-shifted the glyph twice.
        if(colour==ShellInk)colour=Vector4.One;
        int first=text.Length>0 && text[0]>=32 && text[0]<127?text[0]-32:'?'-32;
        _ui!.AndroidText(inkX-QdNativeLeftBearings[first]*density,
            inkY-2*density+scale,text,colour,density,1,1,nativeFontFlags,snapNativeRaster:true);
    }

    private float DrawQuickDriveNativeWrapped(float inkX,float inkY,float width,
        string text,Vector4 colour,float scale,float linePitch)
    {
        string line="";float density=2.4f*scale;
        foreach(string word in text.Split(' ',StringSplitOptions.RemoveEmptyEntries))
        {
            string next=line.Length==0?word:line+" "+word;
            if(line.Length>0 && _ui!.AndroidTextWidth(next,density)>width)
            {QuickDriveNativeText(inkX,inkY,line,colour,scale);inkY+=linePitch;line=word;}
            else line=next;
        }
        if(line.Length>0){QuickDriveNativeText(inkX,inkY,line,colour,scale);inkY+=linePitch;}
        return inkY;
    }

    // DriverUi delegates these later generic-control labels here, preserving
    // their existing callback, enabled state, hit bounds and row feedback.
    private bool DrawQuickDriveNativeControlText(UiControl c,float w,float h)
    {
        if(!_quickDriveOpen || _quickDriveMinimized)return false;
        bool action=c.Id.StartsWith("quick-consist-") &&
            (c.Id.EndsWith("-clone")||c.Id.EndsWith("-delete")||c.Id.EndsWith("-driver"));
        if(!action && c.Id is not "quick-add" and not "hud-turntable")return false;
        float scale=QuickDriveScale(h);
        DrawUiRowState(c);
        QuickDriveNativeText(c.X+(action?17f:10f)*scale,
            c.Y+(action?19f:6f)*scale,c.Text,
            c.Enabled?ShellInk:new Vector4(.55f,.6f,.6f,1),scale);
        return true;
    }

    /// <summary>Legacy sizing for the separate tips/modal surfaces. Main
    /// QuickDrive pages use the original Android font and natural advances.</summary>
    private static float TextPixels(float h) => MathF.Max(.5f, h / 900f);
    private static float HeadingPixels(float h) => MathF.Max(.5f, 1.18f * h / 900f);
    private static float NavPixels(float h) => MathF.Max(.5f, 1.18f * h / 900f);

    /// <summary>Original background-style1: sixteen-pixel source, eight-pixel
    /// rigid quadrants and constant centre UV0.5. Client scaling cancels to
    /// native pixels; convert once to the reference-pixel density. The measured
    /// destination rectangles already include the original four-pixel expansion.</summary>
    private void QuickDriveWell(float x,float y,float width,float height,float scale)
    {
        // The source skin has a translucent centre. Backdrop HUD/status glyphs
        // must not bleed through a dialog's client surface.
        _ui!.Rect(x+4*scale,y+4*scale,width-8*scale,height-8*scale,new Vector4(.16f,.29f,.36f,1));
        SkinSlice("hud_background-well.png",x,y,width,height,
            0,0,16,16,8,8,8,8,QdFrameSkinScale*scale);
    }

    private void DrawQuickDriveChrome(float x, float y, float s, float w, float h)
    {
        // Recessed wells: native dark top at245, left125/459; the source
        // flat center and transparent padding retain the original narrow rims.
        QuickDriveWell(x + QdNavWellRect.X * s, y + QdNavWellRect.Y * s,
            QdNavWellRect.W * s, QdNavWellRect.H * s,s);
        QuickDriveWell(x + QdPageWellRect.X * s, y + QdPageWellRect.Y * s,
            QdPageWellRect.W * s, QdPageWellRect.H * s,s);
        // The selected band uses original source #52889F, measured 306x90 with the
        // first row at 12.38 % of the dialog height.
        _ui!.Rect(x + QdNavBandRect.X * s,
            y + (QdNavBandRect.Y + QuickDriveVisualRow921(_quickDriveTab) * QdNavPitch) * s,
            QdNavBandRect.W * s, QdNavBandRect.H * s, QdNavBandFill);
        string[] tabs = QuickDriveTabs92;
        // Paired native1258/FBO3020 measurements: nav ink was one native
        // pixel left on every page; first/last captions were also one pixel high.
        // Keep the source glyph advances, row bands and hit rectangles unchanged.
        float[] inkTop={QdNavTextInkTop,352f,448f,545.4f,641.4f,256f};
        for (int i = 0; i < tabs.Length; i++)
        {
            if(!QuickDriveEditingPolicyAllows111&&i is not (0 or 5))continue;
            UiControl? tab=_shellControls.FirstOrDefault(c=>c.Id=="quick-tab-"+i);
            if(tab is not null)
            {
                var feedback=UiButtonFeedback(tab,i==_quickDriveTab);
                // Keep the measured persistent selected band. Other nav rows
                // use the existing authored row skin for discrete pointer
                // feedback; exact original nav hover raster is still unverified.
                if(!feedback.Selected)DrawUiRowState(tab);
                RecordUiButtonPaint(tab,feedback,"quickdrive-nav");
            }
            QuickDriveNativeText(x+QdNavTextX*s,y+inkTop[i]*s,
                tabs[i],ShellInk,s);
        }
    }

    private void DrawQuickDrivePage(float x, float y, float s, float w, float h)
    {
        if(_quickDriveTab==5){DrawQuickDriveEnvironment92(x,y,s);return;}
        if (_quickDriveTab == 0)
        {
            DrawQuickDriveControlType(x, y, s, w, h);
            return;
        }
        if (_quickDriveTab == 1)
        {
            DrawQuickDriveConsists(x, y, s, w, h);
            return;
        }
        if (_quickDriveTab == 3)
        {
            DrawQuickDriveDrivers(x, y, s, w, h);
            return;
        }
        if (_quickDriveTab == 4)
        {
            DrawQuickDriveCommands(x, y, s, w, h);
            return;
        }
        if (_quickDriveTab == 2)
        {
            DrawQuickDriveNewTrain(x,y,s);
            return;
        }
        string heading = _quickDriveTab switch
        {
            1 => "Current consists on the route",
            2 => "Add a new train from the consist list :",
            _ => "Commands for the selected train:",
        };
        QuickDriveNativeText(x+442*s,y+135*s,heading,ShellInk,s);
        // Page button labels are drawn by the shell control pass (the same
        // DrawUiRowState/text path build-63 used), so they are not repeated here.
    }

    /// <summary>Rows for the original "Available Drivers" page: the roster is
    /// alphabetical; an assigned driver carries the consist's name and its
    /// "Train NN - name" line exactly as the reference frame shows. The
    /// reference wraps a line that overflows the page well and grows the row by
    /// one 38 px line (measured on Dave's row in 19-38-17-310).</summary>
    internal List<DriverPageRow> BuildDriverPageRows()
    {
        var rows = new List<DriverPageRow>();
        if (_sim is null) return rows;
        // Source RefreshDriversPageHTML has one row per Asset. It displays
        // the first world actor for that asset and a used tick independently
        // of whether the actor currently has a vehicle.
        var actors=_sim.NativeDrivers.Drivers.Where(d=>d.SourceVmOwned).ToArray();
        var available=_driverCatalog.Select(def=>actors.FirstOrDefault(d=>d.Kuid==def.Kuid)??def);
        foreach (DriverAssignment d in available.OrderBy(
            d => d.Name, StringComparer.OrdinalIgnoreCase))
        {
            Train? assigned = _sim.Trains.FirstOrDefault(
                t => !t.Consumed&&t.Driver is not null && t.Driver.IdentityKey == d.IdentityKey);
            var native=assigned is null?_sim.QuickDriveRouteTargets().FirstOrDefault(target=>target.Manager is NativeManagerClone&&
                ReferenceEquals(_sim.QuickDriveRouteDriver(target),d)):null;
            string? nativeName=assigned?.Vehicles.FirstOrDefault(c=>c.SourceKey==d.VehicleKey)?.Name;
            if(native is not null&&_sim.TryQuickDriveRouteMembers(native,out var members))
                nativeName=members.FirstOrDefault(c=>c.SourceKey==d.VehicleKey)?.Name;
            string? label=assigned is not null?$"Train {RouteConsistNumber(assigned)} - {assigned.Name}":
                native is not null?$"Train {native.ManagerIdentity} - {nativeName}":null;
            rows.Add(new DriverPageRow(d,assigned,QdDrvRowNameOnly,native,nativeName,label));
        }
        return MeasureDriverPageRows83(rows);
    }

    /// <summary>Wrapped line count for an assigned row's "Train NN - name"
    /// line at the reference page-well width.</summary>
    private int DriverLabelWrapLines(string label)
        =>DriverNativeLines83(label,_driverBodyWidth83,0x80u).Count;

    internal string QuickDriveDriversHeading => "Available Drivers";
    internal IReadOnlyList<DriverPageRow> QuickDriveDriverRows =>
        BuildDriverPageRows();
    /// <summary>Rendered-row evidence for the Available Drivers page: rows and
    /// portraits actually emitted in the last paint (AVD-7f).</summary>
    internal int DriverPageRowsDrawn { get; private set; }
    /// <summary>AVD-7g: the roster rows are clipped to the page well/list view.</summary>
    internal bool DriverListClipActive { get; private set; }
    internal int DriverPagePortraitsDrawn { get; private set; }
    /// <summary>Measured label advance and available page-well width in screen
    /// pixels, for the wrapped-line acceptance check.</summary>
    internal float DriverLabelPixelWidth(string label) =>
        _ui is null ? 0f : _ui.AndroidTextWidth(label,2.4f*QuickDriveScale(ShellUiH));
    internal float DriverLabelAvailableWidth
    {
        get{BuildDriverPageRows();return _driverBodyWidth83*2.4f*QuickDriveScale(ShellUiH);}
    }

    private void DrawQuickDriveDrivers(float x, float y, float s, float w,
        float h)
    {
        var ui = _ui!;
        List<DriverPageRow> rows = BuildDriverPageRows();
        float total = 0f;
        foreach (DriverPageRow row in rows) total += row.H;
        float viewTop = QdDrvListTop, viewBottom = QdDrvListBottom;
        float view = viewBottom - viewTop;
        float maxScroll = MathF.Max(0f, total - view);
        // Original fixed500x450 client: natural16-native-pixel overflow
        // changes heading219,108 ->217,108 and first label304,128 ->300,128.
        // These conditional source anchors preserve existing source image
        // quads for the ordinary overflowing roster; no global text nudge.
        bool hasScrollbar=maxScroll>0f;
        float headingDx=(hasScrollbar?1f:3f)*2.4f;
        float labelDx=(hasScrollbar?1f:5f)*2.4f;
        float imageDx=hasScrollbar?0f:4.8f;
        QuickDriveNativeText(x+(QdDrvHeadingX+headingDx)*s,
            y+(QdDrvHeadingInkTop+2.4f)*s,"Available Drivers",ShellInk,s);
        _quickDriveDriversScroll = Math.Clamp(_quickDriveDriversScroll, 0f, maxScroll);
        DriverPageRowsDrawn = 0;
        DriverPagePortraitsDrawn = 0;
        float yy = viewTop - _quickDriveDriversScroll;
        // AVD-7g: the list view ends at QdDrvListBottom; clip so a
        // partially visible last row cannot leak portraits/labels below it.
        ui.BeginClip(x + QdPageWellRect.X * s, y + viewTop * s,
            (hasScrollbar ? MathF.Min(QdPageWellRect.W, QdDrvScrollX - QdPageWellRect.X)
                : QdPageWellRect.W) * s, view * s);
        DriverListClipActive = true;
        for (int i = 0; i < rows.Count; i++)
        {
            DriverPageRow row = rows[i];
            float top = yy;
            yy += row.H;
            if (top + row.H < viewTop) continue;
            if (top > viewBottom) break;
            // The feedback goes behind the portrait/labels. The generic HUD
            // pass skips these hit-only rows instead of painting a blank
            // highlighted plate over the already rendered roster content.
            if (_shellControls.FirstOrDefault(c=>c.Id=="quick-driver-"+i) is {} rowControl)
                DrawUiRowState(rowControl);
            // The original RefreshDriversPageHTML uses the same Common.CheckBox
            // helper as Commands: complete source24px image with relief/tick.
            // Original19-38-17 first-row quad fits native521,307 /57.6px.
            // These are source-image quads, including transparent source padding.
            DriverImage(row.IsUsed ? "hud_settings_checkbox_on.png" : "hud_settings_checkbox_off.png",
                x + (QdCmdCheckboxQuadX + imageDx) * s, y + (top + QdCmdRowOffset) * s,
                QdCmdCheckboxQuadSize * s, QdCmdCheckboxQuadSize * s);
            // AVD-7f: the original Available-Drivers list shows the portrait for
            // every driver, assigned or not (only the tick is assignment state).
            if (Art(row.Driver.Portrait) is UiImage portrait)
            {
                ui.Image(portrait, x + (QdDrvPortraitX + imageDx) * s,
                    y + (top + (row.H - QdDrvPortraitH) * .5f) * s,
                    QdDrvPortraitW * s, QdDrvPortraitH * s, Vector4.One);
                DriverPagePortraitsDrawn++;
            }
            DriverPageRowsDrawn++;
            float textX = x + (QdDrvTextX + labelDx) * s;
            float ty=y+(top+26f)*s;
            void Lines(string value,uint flags)
            {
                foreach(string line in DriverNativeLines83(value,_driverBodyWidth83,flags))
                {
                    QuickDriveNativeText(textX,ty,line,ShellInk,s,nativeFontFlags:flags);
                    ty+=QdDrvLinePitch*s;
                }
            }
            Lines(row.Driver.Name,0x82u);
            if(row.IsUsed)
            {
                Lines(row.IsAssigned?row.AssignedName:"Not in a vehicle",0x82u);
                Lines(row.IsAssigned?row.AssignedLabel!:" ",0x80u);
            }
        }
        ui.EndClip();
        if(hasScrollbar)DrawQuickDriveScrollbar(x,y,s,"quick-driver",_quickDriveDriversScroll,maxScroll);
    }

    // The original uses the compact Surveyor/GUI scrollbar art, also used by
    // generic browsers. The AI driver-panel arrows are a different64x32 asset.
    // Native capture registration: up1278,245/37x38 r=.928; down1278,1251/37x37
    // r=.912; round thumb1277,284/38x37 r=.955. A long proportional rectangle
    // was never present in the original. Keep the original fixed circular knob.
    private void DrawQuickDriveScrollbar(float x,float y,float s,string prefix,float scroll,float maxScroll)
    {
        var geometry=ScrollKnobGeometry88(prefix,scroll,maxScroll);if(geometry.W<=0)return;
        float tx=geometry.X,top=geometry.Top-geometry.H,size=geometry.H;
        float bottom=geometry.Top+geometry.Travel+2*size;
        // Actual original IBrowser submission: the translucent track spans
        // half an arrow inside each end, rather than covering transparent arrow
        // pixels/the lower well rim. Native local482,10..498,429; RGBA51/51/51/165.
        _ui!.Rect(tx,top+size*.5f,size,bottom-top-size,
            new Vector4(51f/255f,51f/255f,51f/255f,165f/255f));
        void Arrow(string id,string direction,float ay)
        {
            UiControl? c=_shellControls.FirstOrDefault(c=>c.Id==id);
            var feedback=c is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(c);
            string file="hud_native_arrow"+direction+"_"+feedback.OnOff+".png";
            if(Art(file) is UiImage im)
            {
                _ui.Image(im,tx,ay,size,size,Vector4.One);
                RecordUiButtonPaint(c,feedback,file);
            }
        }
        Arrow(prefix+"-scrollup","up",top);
        Arrow(prefix+"-scrolldown","down",bottom-size);
        float knobY=geometry.Y;
        if(Art("hud_native_scrollbar.png") is UiImage thumb)
            _ui.Image(thumb,tx,knobY,size,size,Vector4.One);
    }

    // Reference copy. The line breaks are the original frame's visible breaks
    // (Driver/QuickDrive/19-38-08-128); the full sentences are kept in
    // QdCopyDccBody/QdCopyCabBody and asserted against these lines.
    internal const string QdCopyDccBody = "Ride the rails using simplified controls.";
    internal const string QdCopyCabBody =
        "Jump in the cab for a realistic driving experience!";
    internal static readonly string[][] QdDccBulletLines =
    {
        new[] { "Speed dial control" },
        new[] { "Simple physics", "model" },
        new[] { "Easier to operate" },
    };
    internal static readonly string[][] QdCabBulletLines =
    {
        new[] { "Full working cab", "controls" },
        new[] { "Real world physics" },
        new[] { "For the experienced", "user" },
    };
    internal static readonly string[] QdCabBodyLines =
        { "Jump in the cab", "for a realistic", "driving experience!" };
    internal static readonly string[] QdDccRows =
        { "DCC Mode" };
    internal static readonly string[] QdCabRows = { "Cab Mode" };

    // Executed original Cab/DCC14 -> native IBrowser glyph quads. Image tags
    // explicitly author128x128; original1184 TGA pixels preserve source alpha.
    // Positions are frame-native; do not add fitted visible-ink bearings.
    internal static readonly (string Text,float X,float Y,uint Flags)[] QdControlTypeNativeRows83 =
    {
        ("DCC Mode",240.490005f,185f,0x81u),
        ("Cab Mode",401.980001f,185f,0x81u),
        ("Ride the rails using",222.299998f,207f,0x80u),
        ("simplified controls.",222.299998f,223f,0x80u),
        ("Speed dial control",222.299998f,255f,0x80u),
        ("Simple physics",222.299998f,271f,0x80u),
        ("model",222.299998f,287f,0x80u),
        ("Easier to operate",222.299998f,303f,0x80u),
        ("Jump in the cab",359.5f,207f,0x80u),
        ("for a realistic",359.5f,223f,0x80u),
        ("driving experience!",359.5f,239f,0x80u),
        ("Full working cab",359.5f,271f,0x80u),
        ("controls",359.5f,287f,0x80u),
        ("Real world physics",359.5f,303f,0x80u),
        ("For the experienced",359.5f,319f,0x80u),
        ("user",359.5f,335f,0x80u),
    };
    private void DrawQuickDriveControlType(float x,float y,float s,float w,float h)
    {
        var ui=_ui!;float density=2.4f*s;
        var (cabAllowed,achievement)=ReadQuickDriveCab98();
        string dcc=_quickDriveControlMode==0||!cabAllowed?"hud_qd1184_dcc_on83.png":"hud_qd1184_dcc_off83.png";
        string cab=!cabAllowed?"hud_qd1184_cab_dis83.png":
            _quickDriveControlMode==0?"hud_qd1184_cab_off83.png":"hud_qd1184_cab_on83.png";
        if(Art(dcc) is UiImage dccArt)
            ui.Image(dccArt,x+QdDccArtRect.X*s,y+QdDccArtRect.Y*s,QdDccArtRect.W*s,QdDccArtRect.H*s,Vector4.One);
        if(Art(cab) is UiImage cabArt)
            ui.Image(cabArt,x+QdCabArtRect.X*s,y+QdCabArtRect.Y*s,QdCabArtRect.W*s,QdCabArtRect.H*s,Vector4.One);
        foreach(var row in QdControlTypeNativeRows83)
        {
            if(!cabAllowed&&row.X>350&&row.Y>185)continue;
            ui.AndroidText(x+row.X*density,y+row.Y*density,row.Text,
                Vector4.One,density,1,1,row.Flags,snapNativeRaster:true);
        }
#if TRAINZLAB_SURVEYOR_90S1
        if(!cabAllowed&&SessionRulePropertyStrings98("401543:1184:0") is { } strings)
        {
            float textY=y+207*density;
            string message=strings["cabmodeblurb-dis"].Replace("$0",achievement,StringComparison.Ordinal);
            foreach(string line in MaintenanceStatusLayout93.Wrap(message,154*density,8,
                value=>ui.AndroidTextWidth(value,density)))
            {
                ui.AndroidText(x+359.5f*density,textY,line,Vector4.One,density);
                textY+=16*density;
            }
        }
#endif
    }

    private float DrawWrapped(float x, float y, float width, string text,
        float pixel, float lineHeight)
    {
        var ui = _ui!;
        string[] words = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        string current = "";
        foreach (string word in words)
        {
            string candidate = current.Length == 0 ? word : current + " " + word;
            if (current.Length > 0 && ui.TextWidth(candidate, pixel) > width)
            {
                ui.Text(x, y, current, ShellInk, pixel);
                y += lineHeight;
                current = word;
            }
            else current = candidate;
        }
        if (current.Length > 0)
        {
            ui.Text(x, y, current, ShellInk, pixel);
            y += lineHeight;
        }
        return y;
    }

    private void DrawQuickDriveTips(float w, float h, float s)
    {
        var (tx, ty, tw, th) = TipBounds(w, h);
        float ns=tw/1614f;
        // Original HelpPopup215a54 uses the same FullWindow6b1470 frame
        // as Browser, with its separate OK overlay. The frame atlas carries
        // its inset panel; DlgHelpPopup declares no extra background well.
        NativeBrowserFrame(tx,ty,tw,th,QdFrameSkinScale*ns);
        DrawUiAtlasButton("quick-tip-close", tx + 1537 * ns, ty + (_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen?6:5) * ns,
            59 * ns, 100);
        DrawQuickDriveHelpContent111(tx,ty,tw,th,ns);
        float toggleY = ty + (_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen?530:587+QuickDriveHelpGrowth111) * ns;
        // DlgHelpPopup uses texture 6411 with toggle and the IRadio default additive mode.
        UiControl? toggleControl = _shellControls.FirstOrDefault(c => c.Id == "quick-tip-toggle");
        uint pointer = toggleControl is null ? 0 : UiPointerState(toggleControl);
        var togglePaint = NativeUiRadioFeedback.Evaluate(toggleControl?.Enabled ?? true,
            _quickDriveTipDontShow111 ^ ((pointer & 2) != 0), pointer, true);
        string toggleFile = togglePaint.BaseFrame == 1 ? "hud_source6411_on111.png" : "hud_source6411_off111.png";
        float toggleX = tx + 100 * ns;
        float toggleSize = 57.6f * ns;
        var toggleTint = new Vector4(togglePaint.Grey, togglePaint.Grey, togglePaint.Grey, 1);
        if (togglePaint.BaseAdditive && Art(toggleFile) is UiImage disabledToggle)
            _ui!.ImageAdditive(disabledToggle, toggleX, toggleY, toggleSize, toggleSize, toggleTint);
        else
            DriverImage(toggleFile, toggleX, toggleY, toggleSize, toggleSize, toggleTint);
        if (togglePaint.Additive && Art("hud_buttonglow.png") is UiImage toggleGlow)
            _ui!.ImageAdditive(toggleGlow, toggleX, toggleY, toggleSize, toggleSize, Vector4.One);
        QuickDriveNativeText(tx + 188 * ns, ty + (_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen?544:602+QuickDriveHelpGrowth111) * ns, "Don't show this tip again",
            ShellInk, ns);
        DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(tx,ty,tw,th),QdFrameSkinScale*ns,false),"quick-tip-accept",firstRow:_quickDriveHelpQueue111.Count>0?32:64);
    }

    private void DrawScheduleInfo(float w, float h)
    {
        var (x, y, width, height, s) = DriverAiBounds(w, h);
        string text = $"Schedule: {_shellSession?.Name ?? "Free Drive"} | " +
            $"{_environment.TimeOfDayHours:00.00} h | rate {_environment.Rate:0}x";
        _ui!.Rect(x, y - 30 * s, width, 24 * s, new Vector4(.13f, .22f, .27f, .85f));
        _ui.Text(x + 8 * s, y - 26 * s, Fit(text, width / (8.5f * s)),
            ShellInk, .75f * s);
    }

    // ---------------------------------------------- toolbar menu presentation
    /// <summary>Draw the opaque 12/6 entry plate over the HUD, below the Driver bar.</summary>
    private void DrawToolbarMenuSurface(float w, float h)
    {
        if (!_driverToolsOpen || _ui is null || _toolbarRows.Count == 0)
            return;
        var (left, top, width, height) = ToolbarPanelRect(w, h);
        float metricHeight = ToolbarMetricHeight88(h);
        NativeDriverMenu98(left, top, width, height);
        float edgeInset = 3 * DriverDp;
        float innerWidth = width - 2 * edgeInset;
        // Dark 2 px rules at the measured 4|2|6 / 3|2|1 group boundaries.
        float gap = ToolbarGroupGap(h);
        int[] groups = ToolbarGroupSizes;
        int at = 0;
        for (int g = 0; g < groups.Length - 1; g++)
        {
            at += groups[g];
            if (at - 1 < 0 || at - 1 >= _toolbarRows.Count) continue;
            float sepY = _toolbarRows[at].Y - gap * .5f - TbSeparatorHeight * .5f;
            _ui.Rect(left + edgeInset, sepY, innerWidth, TbSeparatorHeight, TbSeparatorColor);
        }
        float textInset = ToolbarTextInset(w);
        float iconCentre = ToolbarIconCentre(w);
        for (int i = 0; i < _toolbarRows.Count; i++)
        {
            ToolbarRow row = _toolbarRows[i];
            UiControl? control = _shellControls.FirstOrDefault(c => c.Id == "tools-" + i);
            bool hover = control is not null && UiHover(control);
            if (hover)
                _ui.Rect(left + edgeInset, row.Y + 1, innerWidth, row.H - 2,
                    new Vector4(1f, 1f, 1f, .10f));
            Vector4 ink = row.Enabled ? Vector4.One : new Vector4(.55f, .60f, .62f, 1f); // build97: original white menu text
            if (Art(row.Icon) is UiImage icon)
            {
                if (!TbIconCanvasPx.TryGetValue(row.Icon, out var size))
                {
                    size = (29.45f * icon.Width / 32f, 29.45f * icon.Height / 32f);
                }
                float iw = size.W * metricHeight / 763f;
                float ih = size.H * metricHeight / 763f;
                _ui.Image(icon, iconCentre - iw / 2f, row.Y + (row.H - ih) / 2f,
                    iw, ih, row.Enabled ? Vector4.One : new Vector4(.5f, .5f, .5f, .8f));
            }
            // Same native14px face as the adjacent QuickDrive entry. The
            // source cap is24-26px at3020x1440, not a fixed desktop atlas.
            float density = 2.4f * metricHeight / 1440f;
            _ui.AndroidText(left + textInset,
                row.Y + (row.H - 18f*density) / 2f, row.Text, ink, density);
        }
    }
}
