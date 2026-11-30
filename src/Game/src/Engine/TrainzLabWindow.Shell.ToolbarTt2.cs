using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    /// <summary>
    /// TOOLBAR-TT-2 acceptance scenarios: the exact 12/6 entry Driver options
    /// toolbar (two reference frames), the QuickDrive Control Type page + tips
    /// window, and the in-world turntable presentation (reference frame + c04
    /// clip). Kept in its own partial so the large Shell scenario switch only
    /// gains three dispatch cases.
    /// </summary>
    private void BuildToolbarTt2Scenario(string name,
        Action<string, Action?, Func<bool>?, int> stepRaw,
        Action<string> click,
        Action<string> capture,
        Action<string, Func<bool>, Func<string>?> assertRaw,
        Action<int, string> waitFrames,
        Action<ShellStateKind, string, int> waitState)
    {
        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 900) => stepRaw(label, run, done, max);
        void Assert(string label, Func<bool> ok, Func<string>? detail = null) => assertRaw(label, ok, detail);

        switch (name)
        {
            case "toolbar-menu":
            {
                Step("load toolbar route", () => BeginShellLoad(
                    _shellMenu!.Sessions("outback-australia").First()));
                waitState(ShellStateKind.Driver, "toolbar route", 4800);
                waitFrames(6, "toolbar driver frames");
                Step("reference presentation fixture", () =>
                {
                    _shellSettings.MetricUnits = false;
                    _messageWindowVisible = false;
                    _junctionOverlayVisible = true;
                    _scheduleInfoVisible = false;
                    if(ActiveShellTrain() is {} lampTrain)lampTrain.Highbeam=true;
                    _driverAuxWindow = null;
                    _driverToolsOpen = false;
                });
                Step("no driver means the short menu", () =>
                    RecordShellCheck("short toolbar has no assigned driver",
                        ActiveShellTrain()?.Driver is null, null));
                click("hud-tools");
                waitFrames(3, "short toolbar layout");
                Assert("short toolbar has exactly six entries", () =>
                    ToolbarEntryCount == 6 && ToolbarRows.Count == 6 &&
                    ToolbarMenuShort,
                    () => $"entries={ToolbarEntryCount} rows={ToolbarRows.Count} " +
                        $"short={ToolbarMenuShort}");
                Assert("short toolbar order is the original 6", () =>
                    string.Join("|", ToolbarEntryTexts) ==
                    "Toggle session instructions|Show commodity picker|" +
                    "Show message window|Hide junction overlays|" +
                    "Switch to metric units|Enable decouple mode",
                    () => string.Join("|", ToolbarEntryTexts));
                Assert("short toolbar groups are 3|2|1 with two separators", () =>
                    ToolbarGroupSizes.SequenceEqual(new[] { 3, 2, 1 }),
                    () => string.Join("|", ToolbarGroupSizes));
                // AVD-3 numeric battery: measured 1600x763 reference targets from
                // artifacts/AVD-3-toolbar-20261021T162500Z/SPEC.md §e. Values scale
                // with the window, so the same checks hold at any capture size.
                void AssertToolbarBattery(bool shortMenu)
                {
                    float w = ShellUiW, h = ShellUiH;
                    float sx = w / 1600f, sy = h / 763f;
                    var (px, _, pw, _) = ToolbarPanelRect(w, h);
                    float right = px + pw;
                    string tag = shortMenu ? "short" : "full";
                    Assert($"{tag} toolbar plate left/right are 1272.6/1586.4 px", () =>
                        MathF.Abs(px - 1272.6f * sx) <= 2f * sx &&
                        MathF.Abs(right - 1586.4f * sx) <= 2f * sx,
                        () => $"left={px:F1} right={right:F1} ui={w:F0}x{h:F0}");
                    // AVD-3's 42.9 px sample is the bar's bottom border. The
                    // original dropdown has a separate edge immediately below it.
                    Assert($"{tag} toolbar plate starts below the bar and ends at " +
                        $"{(shortMenu ? 329.6f : 558.5f):F1} px", () =>
                    {
                        // The plate bottom is row-derived, so recompute it when the
                        // assertion runs (setup-time rows are empty/other variant).
                        var (_, top, _, height) = ToolbarPanelRect(ShellUiW, ShellUiH);
                        return MathF.Abs(top - (AuthoredDriverMenuOffset98 + DriverMenuHeight83)) <= .01f &&
                            MathF.Abs(top + height -
                                (shortMenu ? 329.6f : 558.5f) * sy) <= 3f * sy;
                    }, () =>
                    {
                        var (_, top, _, height) = ToolbarPanelRect(ShellUiW, ShellUiH);
                        return $"top={top:F1} barBottom={AuthoredDriverMenuOffset98 + DriverMenuHeight83:F1} bottom={top + height:F1} " +
                            $"rows={ToolbarRows.Count}";
                    });
                    int[] groups = ToolbarGroups(shortMenu);
                    int expectedRows = groups.Sum();
                    Assert($"{tag} toolbar rows use the measured 38.15 px pitch " +
                        "with 19.1 px group gaps", () =>
                    {
                        if (ToolbarRows.Count != expectedRows) return false;
                        float pitch = 38.15f * sy;
                        float groupGap = 19.1f * sy;
                        int at = 0;
                        for (int g = 0; g < groups.Length; g++)
                        {
                            for (int k = 0; k < groups[g] - 1; k++)
                            {
                                int i = at + k;
                                if (MathF.Abs(ToolbarRows[i + 1].Y -
                                    ToolbarRows[i].Y - pitch) > .6f * sy)
                                    return false;
                            }
                            at += groups[g];
                            if (g < groups.Length - 1 && at < ToolbarRows.Count &&
                                MathF.Abs(ToolbarRows[at].Y - (ToolbarRows[at - 1].Y +
                                    ToolbarRows[at - 1].H) - groupGap) > 1.2f * sy)
                                return false;
                        }
                        return true;
                    }, () => ToolbarRows.Count == 0 ? "no rows" :
                        $"rows={ToolbarRows.Count} first={ToolbarRows[0].Y:F1} " +
                        $"gapH={ToolbarGroupGap(ShellUiH):F2}");
                    Assert($"{tag} toolbar first/last label centres are the measured ones", () =>
                        ToolbarRows.Count > 0 &&
                        MathF.Abs(ToolbarRows[0].Y + ToolbarRows[0].H / 2f -
                            69.9f * sy) <= 2f * sy &&
                        MathF.Abs(ToolbarRows[^1].Y + ToolbarRows[^1].H / 2f -
                            (shortMenu ? 297.0f : 526.4f) * sy) <= 3f * sy,
                        () => ToolbarRows.Count == 0 ? "no rows" :
                            $"first={(ToolbarRows[0].Y + ToolbarRows[0].H / 2f):F1} " +
                            $"last={(ToolbarRows[^1].Y + ToolbarRows[^1].H / 2f):F1}");
                    Assert($"{tag} toolbar text/icon metrics and separator colours are the measured ones", () =>
                    {
                        float panelW = right - px;
                        return MathF.Abs(ToolbarTextInset(w) - 58.3f * sx) <= 2f * sx &&
                            MathF.Abs(ToolbarIconCentre(w) - px - 24.5f * sx) <= 2f * sx &&
                            MathF.Abs(TbTextScale - 1.05f) < .001f &&
                            MathF.Abs(panelW - 314.7f * sx) <= 1.5f * sx &&
                            ToolbarRows.All(r => Art(r.Icon) is not null) &&
                            ToolbarRows.All(r => TbIconCanvasPx.ContainsKey(r.Icon)) &&
                            MathF.Abs(TbSeparatorColor.X * 255f - 40f) < .6f &&
                            MathF.Abs(TbSeparatorColor.Y * 255f - 68f) < .6f &&
                            MathF.Abs(TbSeparatorColor.Z * 255f - 81f) < .6f;
                    }, () => $"textInset={ToolbarTextInset(w):F1} " +
                        $"iconCentre={ToolbarIconCentre(w) - px:F1} " +
                        $"rows={ToolbarRows.Count} " +
                        $"icons={ToolbarRows.Count(r => Art(r.Icon) is not null)}/" +
                        $"{ToolbarRows.Count}");
                }
                AssertToolbarBattery(shortMenu: true);
                Assert("opaque toolbar plate still clips the telemetry", () =>
                    ToolbarMenuClipsHud(ShellUiW),
                    () => $"clip={ToolbarMenuClipsHud(ShellUiW)} " +
                        $"ui={ShellUiW:F0}");
                capture("toolbar-short-6");
                Step("close the short menu", () =>
                {
                    if (_driverToolsOpen)
                        ShellSyntheticClick("hud-tools");
                });
                waitFrames(2, "short menu closed");
                Step("assign the first driver", () =>
                {
                    _quickDriveOpen = true;
                    _quickDriveTab = 3;
                });
                waitFrames(2, "driver page");
                click("quick-driver-0");
                waitFrames(2, "driver assigned");
                Step("open QuickDrive and close it again", () =>
                {
                    _quickDriveOpen = true;
                });
                waitFrames(2, "quickdrive reopen");
                click("quick-close");
                waitFrames(2, "quickdrive closed");
                Assert("assigned driver selects the full toolbar", () =>
                    ActiveShellTrain()?.Driver is not null,
                    () => $"driver={ActiveShellTrain()?.Driver?.Name ?? "(none)"}");
                click("hud-tools");
                waitFrames(3, "full toolbar layout");
                Assert("full toolbar has exactly twelve entries", () =>
                    ToolbarEntryCount == 12 && ToolbarRows.Count == 12 &&
                    !ToolbarMenuShort,
                    () => $"entries={ToolbarEntryCount} rows={ToolbarRows.Count} " +
                        $"short={ToolbarMenuShort}");
                Assert("full toolbar order is the original 12", () =>
                    string.Join("|", ToolbarEntryTexts) ==
                    "Toggle session instructions|Show commodity picker|" +
                    "Toggle schedule information|Show message window|" +
                    "Hide junction overlays|Switch to metric units|" +
                    "Dim headlight|Bright headlight|Sound Horn|" +
                    "Start ringing bell|Reverse train facing|Enable decouple mode",
                    () => string.Join("|", ToolbarEntryTexts));
                Assert("full toolbar groups are 4|2|6 with two separators", () =>
                    ToolbarGroupSizes.SequenceEqual(new[] { 4, 2, 6 }),
                    () => string.Join("|", ToolbarGroupSizes));
                // UI-FIX-2 / F5+F10: measured panel metrics instead of a px count.
                AssertToolbarBattery(shortMenu: false);
                Step("clear the assignment banner for the reference capture", () =>
                    _playerMessages.Clear());
                waitFrames(2, "clean toolbar capture");
                capture("toolbar-full-12");
                // The schedule toggle is a live presentation state.
                Step("activate schedule entry", () =>
                    RecordShellCheck("schedule entry activated",
                        ActivateToolbarEntry("Toggle schedule information"), null));
                waitFrames(3, "schedule state");
                Assert("schedule information toggles on", () => ScheduleInfoVisible,
                    () => $"visible={ScheduleInfoVisible}");
                capture("toolbar-schedule-on");
                click("hud-tools");
                waitFrames(2, "toolbar reopen");
                Step("activate schedule entry again", () =>
                    RecordShellCheck("schedule entry activated again",
                        ActivateToolbarEntry("Toggle schedule information"), null));
                waitFrames(2, "schedule hidden");
                Assert("schedule information toggles off", () => !ScheduleInfoVisible);
                // Message window entry uses its live Hide/Show label.
                click("hud-tools");
                waitFrames(2, "toolbar reopen 2");
                Step("activate message window entry", () =>
                    RecordShellCheck("message entry activated",
                        ActivateToolbarEntry("Show message window"), null));
                waitFrames(2, "message shown");
                Assert("toolbar message entry shows the original window",
                    () => _messageWindowVisible);
                capture("toolbar-message-window");
                click("hud-tools");
                waitFrames(2, "toolbar reopen 3");
                Step("activate hide message entry", () =>
                    RecordShellCheck("hide message entry activated",
                        ActivateToolbarEntry("Hide message window"), null));
                waitFrames(2, "message hidden");
                Assert("toolbar message entry hides the window", () => !_messageWindowVisible);
                // Headlight dim/bright are distinct live toolbar states.
                click("hud-tools");
                waitFrames(2, "toolbar reopen 4");
                Step("activate dim headlight", () =>
                    RecordShellCheck("dim entry activated",
                        ActivateToolbarEntry("Dim headlight"), null));
                waitFrames(2, "dim headlight");
                Assert("dim headlight entry reaches the train", () =>
                    HeadlightDim && ActiveShellTrain()!.Headlight,
                    () => $"dim={HeadlightDim} head={ActiveShellTrain()?.Headlight}");
                click("hud-tools");
                waitFrames(2, "toolbar reopen 5");
                Step("activate bright headlight", () =>
                    RecordShellCheck("bright entry activated",
                        ActivateToolbarEntry("Bright headlight"), null));
                waitFrames(2, "bright headlight");
                Assert("bright headlight entry reaches the train", () =>
                    !HeadlightDim && ActiveShellTrain()!.Headlight,
                    () => $"dim={HeadlightDim} head={ActiveShellTrain()?.Headlight}");
                // Units entry closes on use and changes the real setting.
                // The step actions run at frame boundaries, so the before value must be
                // captured inside the same queued step as the activation (a plain capture
                // here can run before the queued fixture below it).
                string unitsBefore = "";
                click("hud-tools");
                waitFrames(2, "toolbar reopen 6");
                Step("activate units entry", () =>
                {
                    unitsBefore = _shellSettings.EffectiveUnitMode;
                    RecordShellCheck("units entry activated",
                        ActivateToolbarEntry("Switch to metric units") ||
                        ActivateToolbarEntry("Switch to imperial units"), null);
                });
                waitFrames(2, "units changed");
                Assert("toolbar units entry changes the real setting", () =>
                    _shellSettings.EffectiveUnitMode != unitsBefore,
                    () => $"{unitsBefore}->{_shellSettings.EffectiveUnitMode}");
                // AVD-3 Trainz Settings layout battery: same reference aspect,
                // opened from the Driver so the frozen HUD stays behind it.
                Step("open Trainz Settings over the frozen Driver", () => OpenNativeSettings());
                waitFrames(3, "settings frame");
                Assert("driver path opens the measured Trainz Settings frame", () =>
                {
                    if (!_shellSettingsOpen || _scene is null) return false;
                    float w = ShellUiW, h = ShellUiH;
                    // AVD-3b: the settings dialog is a fixed-pixel skin centred
                    // near 11 %H, not a scaled 1600x763 bitmap; only its Y origin
                    // tracks the window height. Size checks are size-independent.
                    var (dx, dy, dw, dh) = SettingsNativeDialogRect(w, h);
                    float originY = h * .11f;
                    return MathF.Abs(dx - 63.2f) <= 3f &&
                        MathF.Abs(dy - (originY - 3.0f)) <= 3f &&
                        MathF.Abs(dw - 1104.6f) <= 6f &&
                        MathF.Abs(dh - 656.2f) <= 6f;
                }, () =>
                {
                    var (dx, dy, dw, dh) = SettingsNativeDialogRect(ShellUiW, ShellUiH);
                    return $"frame {dx:F1},{dy:F1} {dw:F1}x{dh:F1} " +
                        $"open={_shellSettingsOpen} scene={_scene is not null}";
                });
                Assert("settings category bands use original full300-unit TABS width and52/53/53 pitch", () =>
                {
                    float[] tops=[121,173,226,279];
                    for(int row=0;row<4;row++)
                    {
                        var (bx,by,bw,bh)=SettingsRowBandRect(row);
                        // Original repeated133ce8 packets, client86,111 +
                        // TABS10,10, measured before implementation(UI17).
                        if(MathF.Abs(bx-(96*2.4f-SettingsReferenceX)/2.58f)>.01f||
                            MathF.Abs(by-(tops[row]*2.4f-SettingsReferenceY)/2.58f)>.01f||
                            MathF.Abs(bw-720/2.58f)>.01f||MathF.Abs(bh-124.8f/2.58f)>.01f)return false;
                    }
                    return true;
                }, () =>
                {
                    float s = SettingsScreenScale(ShellUiW, ShellUiH);
                    var (dx, _, _, _) = SettingsNativeDialogRect(ShellUiW, ShellUiH);
                    float originX = dx - SettingsFrameDX * s;
                    var (bx, by, bw, bh) = SettingsRowBandRect(0);
                    return $"band {originX + bx * s:F1},{ShellUiH * .11f + by * s:F1} " +
                        $"{bw * s:F1}x{bh * s:F1} pitch={SettingsRowPitch * s:F1}";
                });
                Assert("settings scrim, tick inset and footer are the measured ones", () =>
                {
                    float w = ShellUiW, h = ShellUiH;
                    var close = _shellControls.FirstOrDefault(c => c.Id == "settings-close");
                    var cancel = _shellControls.FirstOrDefault(c => c.Id == "settings-cancel");
                    if (close is null || cancel is null) return false;
                    return MathF.Abs(SettingsScrim.W - .50f) < .005f &&
                        MathF.Abs(SettingsTickInset.X * 255f - 36f) < 1f &&
                        MathF.Abs(SettingsTickInset.Y * 255f - 62f) < 1f &&
                        MathF.Abs(SettingsTickInset.Z * 255f - 75f) < 1f &&
                        MathF.Abs(close.W - 35.57f * w / 1600f) <= 1f &&
                        MathF.Abs(close.H - close.W) < .1f &&
                        MathF.Abs(cancel.W - 35f * w / 1600f) <= 1f &&
                        MathF.Abs(close.X + close.W / 2f - 1072f * w / 1600f) <= 1.5f &&
                        MathF.Abs(close.Y + close.H / 2f -
                            (h * .11f + 608.8f * w / 1600f)) <= 1.5f &&
                        MathF.Abs(cancel.X + cancel.W / 2f - 1120.6f * w / 1600f) <= 1.5f;
                }, () =>
                {
                    var close = _shellControls.FirstOrDefault(c => c.Id == "settings-close");
                    return close is null ? "no footer control" :
                        $"close={close.X + close.W / 2f:F1},{close.Y + close.H / 2f:F1} " +
                        $"size={close.W:F1} scrim={SettingsScrim.W:F2}";
                });
                Assert("settings General page still carries the original copy", () =>
                    _settingsTab == 0 &&
                    SettingsTextDrawn.Contains("Planet Auran login details") &&
                    SettingsTextDrawn.Contains("No Planet Auran login details set."));
                capture("settings-driver-general-avd3");
                Step("show the Sound page for the 3D tick", () => _settingsTab = 2);
                waitFrames(3, "sound page");
                Assert("settings Sound page still carries the original copy", () =>
                    SettingsTextDrawn.Contains("Sound Volume:") &&
                    SettingsTextDrawn.Contains("Enable 3D sound effects:"));
                capture("settings-driver-sound-avd3");
                Step("close Trainz Settings", () => CloseNativeSettings(false));
                waitFrames(3, "settings closed");
                Assert("settings closes back to the frozen Driver", () =>
                    !_shellSettingsOpen && _scene is not null);
                break;
            }
            case "turntable-ui":
            {
                Step("load turntable route", () => BeginShellLoad(
                    _shellMenu!.Sessions("outback-australia").First()));
                waitState(ShellStateKind.Driver, "turntable route", 4800);
                waitFrames(6, "turntable driver frames");
                Step("select world deck through the existing desktop U command owner", () =>
                {
                    if(!TrySelectTurntablePresentation())throw new InvalidOperationException("Desktop turntable selection was refused.");
                });
                waitFrames(4, "turntable presentation");
                Assert("turntable opens in world without a modal dialog", () =>
                    !_quickDriveOpen && _driverAuxWindow is null &&
                    !_shellControls.Any(c => c.Id.StartsWith("aux-")),
                    () => $"quick={_quickDriveOpen} aux={_driverAuxWindow ?? "(null)"} " +
                        $"controls={string.Join(",", _shellControls.Select(c => c.Id))}");
                Assert("turntable deck is selected in world", () =>
                    _scene is not null && _turntableIndex >= 0 &&
                    TurntablePresentationVisible &&
                    TurntablePresentationIndex == _turntableIndex &&
                    TurntablePresentationTriangles > 100,
                    () => $"index={_turntableIndex} " +
                        $"visible={TurntablePresentationVisible} " +
                        $"triangles={TurntablePresentationTriangles} " +
                        $"tables={_scene?.Turntables.Tables.Count}");
                Assert("turntable camera is top-down over the pivot", () =>
                {
                    if (_scene is null || _turntableIndex < 0 || _camera is null)
                        return false;
                    Vector3 pivot = _scene.Turntables.Tables[_turntableIndex]
                        .Record.Pivot;
                    Vector3 offset = _camera.Position - pivot;
                    return offset.Y > 30f &&
                        new Vector2(offset.X, offset.Z).Length < 12f &&
                        _driverCameraMode == "Free roaming view";
                }, () => _camera is null || _scene is null || _turntableIndex < 0
                    ? "no camera/deck"
                    : $"{_camera.Position} pivot " +
                      $"{_scene.Turntables.Tables[_turntableIndex].Record.Pivot}");
                Assert("turntable label is the constant white object name", () =>
                    TurntableName == "Turntable 150" &&
                    TurntablePresentationRing > 4f &&
                    TurntablePresentationTurning == 0,
                    () => $"'{TurntableName}' ring={TurntablePresentationRing:F2} " +
                        $"turning={TurntablePresentationTurning}");
                // WORLD-FIX-1: the measured reference arc presentation.
                Assert("turntable arcs use the measured 0.50 alpha and 0.15 R band", () =>
                {
                    Vector4 red = TurntableOverlay.TurnRed;
                    Vector4 green = TurntableOverlay.TurnGreen;
                    bool colours =
                        MathF.Abs(red.X - 234 / 255f) < .002f &&
                        MathF.Abs(red.Y - 77 / 255f) < .002f &&
                        MathF.Abs(red.Z - 38 / 255f) < .002f &&
                        MathF.Abs(green.X - 52 / 255f) < .002f &&
                        MathF.Abs(green.Y - 210 / 255f) < .002f &&
                        MathF.Abs(green.Z - 8 / 255f) < .002f;
                    float radius = MathF.Max(2.5f,
                        TurntablePresentationRing * TurntableOverlay.ArrowRadiusFactor);
                    float band = MathF.Max(0.4f,
                        radius * TurntableOverlay.ArrowBandWidth);
                    bool bandOk = TurntablePresentationRing > 4f &&
                        MathF.Abs(TurntableOverlay.ArrowRadiusFactor - .64f) < 1e-3f &&
                        MathF.Abs(TurntableOverlay.ArrowBandWidth - .15f) < 1e-3f &&
                        MathF.Abs(TurntableOverlay.ArrowSweepDeg - 64f) < 1e-3f &&
                        MathF.Abs(band / radius - .15f) < 1e-3f &&
                        MathF.Abs(TurntableOverlay.ArrowHeadLengthBands - 1.55f) < 1e-3f &&
                        MathF.Abs(TurntableOverlay.ArrowHeadHalfWidthBands - 1.15f) < 1e-3f &&
                        band > 0f;
                    _turntableArcBand = band;
                    return colours && bandOk &&
                        MathF.Abs(TurntableOverlay.ArrowAlpha - .50f) < 1e-3f;
                }, () => $"alpha={TurntableOverlay.ArrowAlpha:F2} " +
                         $"band={TurntableOverlay.ArrowBandWidth:F3} R " +
                         $"({_turntableArcBand:F2} m over radius " +
                         $"{(TurntablePresentationRing * TurntableOverlay.ArrowRadiusFactor):F1} m), " +
                         $"sweep={TurntableOverlay.ArrowSweepDeg:F0} deg, head " +
                         $"{TurntableOverlay.ArrowHeadLengthBands:F2}x/" +
                         $"{TurntableOverlay.ArrowHeadHalfWidthBands:F2}x band; " +
                         $"red={TurntableOverlay.TurnRed} green={TurntableOverlay.TurnGreen}");
                Assert("turntable label uses the measured 0.97 %H glyph cell", () =>
                    MathF.Abs(TurntableLabelTextScale - .5625f) < 1e-3f &&
                    MathF.Abs(24f * TurntableLabelTextScale - 13.5f) < .01f,
                    () => $"labelScale={TurntableLabelTextScale:F4} cell=" +
                        $"{24f * TurntableLabelTextScale:F1} px (reference " +
                        "119x14 px at 3200 = 0.97 %H, ~9 px bbox at 1600x900)");
                capture("turntable-idle-topdown");
                Step("unlock selected deck", () =>
                {
                    if (_scene is null || _turntableIndex < 0) return;
                    TurntableNetwork.Table table =
                        _scene.Turntables.Tables[_turntableIndex];
                    if (table.Locked)
                    {
                        var unlocked = _scene.Turntables.SetLocked(table, false);
                        RecordShellCheck("turntable unlocked for rotation",
                            unlocked.Accepted, unlocked.Reason);
                    }
                });
                Step("command clockwise rotation", () =>
                {
                    if (_scene is null || _turntableIndex < 0) return;
                    TurntableNetwork.Table table =
                        _scene.Turntables.Tables[_turntableIndex];
                    var result = _scene.Turntables.MoveToAdjacentAlignment(table,
                        true, (IEnumerable<Train>?)_sim?.Trains ??
                        Enumerable.Empty<Train>());
                    RecordShellCheck("turntable clockwise command accepted",
                        result.Accepted, result.Reason);
                });
                waitFrames(24, "clockwise deck motion");
                Assert("clockwise deck paints the green live arrow", () =>
                    TurntablePresentationTurning == 1 &&
                    _scene!.Turntables.Tables[_turntableIndex].Moving,
                    () => $"turning={TurntablePresentationTurning} " +
                        $"v={_scene?.Turntables.Tables[_turntableIndex]
                            .SignedVelocityDegPerSec:F2} " +
                        $"moving={_scene?.Turntables.Tables[_turntableIndex].Moving}");
                capture("turntable-clockwise-green");
                Step("command anticlockwise rotation", () =>
                {
                    if (_scene is null || _turntableIndex < 0) return;
                    TurntableNetwork.Table table =
                        _scene.Turntables.Tables[_turntableIndex];
                    var result = _scene.Turntables.MoveToAdjacentAlignment(table,
                        false, (IEnumerable<Train>?)_sim?.Trains ??
                        Enumerable.Empty<Train>());
                    RecordShellCheck("turntable anticlockwise command accepted",
                        result.Accepted, result.Reason);
                });
                waitFrames(70, "anticlockwise deck motion");
                Assert("anticlockwise deck paints the green live arrow", () =>
                    TurntablePresentationTurning == -1,
                    () => $"turning={TurntablePresentationTurning} " +
                        $"v={_scene?.Turntables.Tables[_turntableIndex]
                            .SignedVelocityDegPerSec:F2}");
                capture("turntable-anticlockwise-green");
                Step("wait for the deck to stop", null, () =>
                    _scene is null || _turntableIndex < 0 ||
                    !_scene.Turntables.Tables[_turntableIndex].Moving, 2400);
                waitFrames(4, "idle deck");
                Assert("idle deck returns both arrows to red", () =>
                    TurntablePresentationTurning == 0,
                    () => $"turning={TurntablePresentationTurning}");
                capture("turntable-idle-red");
                Assert("turntable stays a world presentation after rotation", () =>
                    TurntablePresentationVisible &&
                    _driverAuxWindow is null &&
                    !_shellControls.Any(c => c.Id.StartsWith("aux-turn")),
                    () => $"visible={TurntablePresentationVisible} " +
                        $"aux={_driverAuxWindow ?? "(null)"}");
                break;
            }
        }
    }
}
