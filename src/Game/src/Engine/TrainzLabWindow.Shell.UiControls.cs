using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>UI-CONTROLS-1 acceptance (ORACLE-2 high items): the two original round touch
/// camera controls in the normal driver/Chase view, the recovered Internal View/cab camera
/// mode, the original quit/save confirmation dialogs with Cancel/default safety, humanised
/// refusal text and 1600x900 captures. The scenario drives the same live HUD/menu/camera
/// consumers a player uses; nothing here sets a test-only HUD flag except the documented
/// no-save fixture, which temporarily removes the route session to reproduce the authentic
/// viewer/no-save state and restores it in the next step.</summary>
public sealed partial class TrainzLabWindow
{
    private void BuildUiControlsScenario(
        Action<string, Action?, Func<bool>?, int> queuedStep,
        Action<string> queuedClick,
        Action<string> queuedCapture,
        Action<string, Func<bool>, Func<string>?> queuedCheck,
        Action<int, string> queuedWaitFrames,
        Action<ShellStateKind, string, int> queuedWaitState)
    {
        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 900)
            => queuedStep(label, run, done, max);
        void Click(string id) => queuedClick(id);
        void Capture(string name) => queuedCapture(name);
        void Check(string label, Func<bool> ok, Func<string>? detail = null)
            => queuedCheck(label, ok, detail);
        void WaitFrames(int frames, string what) => queuedWaitFrames(frames, what);
        void WaitState(ShellStateKind state, string what, int max = 2400)
            => queuedWaitState(state, what, max);
        UiControl? Ctl(string id) => _shellControls.FirstOrDefault(c => c.Id == id);

        Check("UI-CONTROLS-1 capture size is 1600x900",
            () => ClientSize.X == 1600 && ClientSize.Y == 900,
            () => $"{ClientSize.X}x{ClientSize.Y}");
        Step("load the original Outback driver session",
            () => BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        WaitState(ShellStateKind.Driver, "UI controls", 4800);
        WaitFrames(5, "driver HUD settled");
        Check("UI-CONTROLS-1 native VM is live", () => _gslHost is { Available: true },
            () => $"available={_gslHost?.Available}");

        // (a) The two original camera controls are present in the default Chase view.
        // Design-unit values are measured from orig-0919-a (3051x1373 @ density 2.4):
        // x 116 px = 48.3 dp, size 133 px = 55.4 dp, tops 300/515 px = 125/214.6 dp.
        // Independent atlas fit to five 3200x1440 originals, cropped to 3020x1440:
        // at 1600x763 the cells are x61,y163/285,size81; scale with viewport height.
        Check("UI-CONTROLS-1 both original touch camera controls are present in Chase view",
            () => !FreeCameraActive && _driverCameraMode == "Chase view" &&
                Ctl("hud-free-move") is not null && Ctl("hud-free-look") is not null &&
                Ctl("hud-free-move")!.Icon is not null && Ctl("hud-free-look")!.Icon is not null,
            () => "mode=" + _driverCameraMode + " active=" + FreeCameraActive +
                " controls=" + string.Join(",", _shellControls.Select(c => c.Id)));
        Check("UI-CONTROLS-1 camera controls use independently measured frame fractions",
            () => Ctl("hud-free-move") is { } move && Ctl("hud-free-look") is { } look &&
                Math.Abs(move.X / (ClientSize.Y / 763f) - 61f) < .01f &&
                Math.Abs(move.Y / (ClientSize.Y / 763f) - 163f) < .01f &&
                Math.Abs(look.Y / (ClientSize.Y / 763f) - 285f) < .01f &&
                Math.Abs(move.W / (ClientSize.Y / 763f) - 81f) < .01f &&
                look.X == move.X && look.W == move.W,
            () =>
            {
                UiControl? move = Ctl("hud-free-move"), look = Ctl("hud-free-look");
                return move is null || look is null ? "control missing"
                    : $"move=({move.X:F1},{move.Y:F1}) size={move.W:F1} look y={look.Y:F1} viewport={ClientSize}";
            });
        Capture("ui-controls-driver-camera-buttons");

        // Functional: the move control enters the original roaming camera, and the
        // controls survive the return to Chase (the old free-roam-only gate did not).
        Click("hud-free-move");
        WaitFrames(2, "roaming entry");
        Check("UI-CONTROLS-1 the move control enters the real roaming camera",
            () => FreeCameraRoaming && _driverCameraMode == "Free roaming view" &&
                _cameraService.Mode == NativeCameraService.CAMERA_ROAMING &&
                DriverButtonSelected("hud-free-move"),
            () => $"roaming={FreeCameraRoaming} mode={_driverCameraMode} " +
                $"owner={_cameraService.Mode}");
        Capture("ui-controls-driver-camera-move");
        Step("return to the Chase camera", () => SelectDriverCamera("Chase view"));
        WaitFrames(2, "chase layout");
        Check("UI-CONTROLS-1 both controls remain after leaving free roam",
            () => !FreeCameraActive && Ctl("hud-free-move") is not null &&
                Ctl("hud-free-look") is not null &&
                !DriverButtonSelected("hud-free-move") && !DriverButtonSelected("hud-free-look"),
            () => "active=" + FreeCameraActive + " controls=" +
                string.Join(",", _shellControls.Select(c => c.Id)));

        // (b) Internal View through the original camera menu. The entry must be
        // enabled and publish the decoded World.CAMERA_INTERNAL owner; the camera
        // must be a real finite driver-eye pose, not a stale/black view.
        Click("hud-camera");
        WaitFrames(1, "camera menu");
        Check("camera menu exposes the mobile Cab interior view entry",
            () => Ctl("hud-view-0") is { Enabled: true } entry &&
                entry.Text == "Cab interior view" && DriverCameraModes[0]=="Internal View",
            () => Ctl("hud-view-0") is { } entry
                ? $"text='{entry.Text}' enabled={entry.Enabled} reason='{entry.DisabledReason}'"
                : "hud-view-0 missing");
        Capture("ui-controls-camera-menu");
        Click("hud-view-0");
        WaitFrames(3, "internal view pose");
        Check("UI-CONTROLS-1 Internal View is selected and publishes CAMERA_INTERNAL",
            () => _driverCameraMode == "Internal View" && !FreeCameraActive &&
                _cameraService.Mode == NativeCameraService.CAMERA_INTERNAL &&
                _camera is not null && float.IsFinite(_camera.Position.X) &&
                float.IsFinite(_camera.Position.Y) && float.IsFinite(_camera.Position.Z) &&
                _camera.Position.Y > 1.5f,
            () => $"mode={_driverCameraMode} owner={_cameraService.Mode} " +
                $"pos={_camera?.Position} yaw={_camera?.Yaw:F3} pitch={_camera?.Pitch:F3}");
        Check("UI-CONTROLS-1 Internal View is a live driver-eye pose on the train",
            () =>
            {
                Train? train = ActiveShellTrain();
                if (train is null || _camera is null || _network is null) return false;
                float distance = (_camera.Position - _network.PositionAt(train.FrontPose)).Length;
                return distance < 6f && MathF.Abs(_camera.Pitch + .085f) < .01f;
            },
            () =>
            {
                Train? train = ActiveShellTrain();
                return train is null || _camera is null || _network is null ? "no train"
                    : $"distance={(_camera.Position - _network.PositionAt(train.FrontPose)).Length:F2}m " +
                      $"pitch={_camera.Pitch:F3}";
            });
        Capture("ui-controls-internal-view");
        Step("return to the Chase camera after Internal View",
            () => SelectDriverCamera("Chase view"));
        WaitFrames(2, "chase after internal view");

        // (c) Save-overwrite confirmation. Seed the fixed local slot once without the
        // player prompt, then use the real menu action for the overwrite case.
        Step("seed the first saved game", () =>
        {
            PauseShell("ui-controls-save-seed");
            SaveShellSession();
        });
        Check("UI-CONTROLS-1 seed save commits", () => _shellMessage == "Session saved.",
            () => _shellMessage);
        DateTime saveBefore = default;
        Step("record the existing save", () => saveBefore = File.GetLastWriteTimeUtc(ShellSavePath));
        Click("hud-menu");
        WaitFrames(1, "driver menu");
        Click("hud-menu-save");
        WaitFrames(2, "overwrite confirmation");
        Check("UI-CONTROLS-1 saving over an existing slot asks with the original replace text",
            () => DriverConfirmOpenForAcceptance &&
                DriverConfirmTitleForAcceptance == UiSaveGameTitle &&
                DriverConfirmBodyForAcceptance.Contains(
                    $"replace the previous saved game called '{BrowserSessionsText.DefaultSaveName}'", StringComparison.Ordinal) &&
                DriverConfirmBodyForAcceptance.Contains("Are you sure?", StringComparison.Ordinal) &&
                Ctl("confirm-cancel") is { Text: UiWantsaveCancel } &&
                Ctl("confirm-accept") is { Text: UiWantsaveSave },
            () => $"open={DriverConfirmOpenForAcceptance} title='{DriverConfirmTitleForAcceptance}' " +
                $"body='{DriverConfirmBodyForAcceptance}' controls=" +
                string.Join(",", _shellControls.Select(c => c.Id)));
        Capture("ui-controls-save-overwrite");
        Click("confirm-cancel");
        WaitFrames(2, "cancelled overwrite");
        Check("UI-CONTROLS-1 cancelling the overwrite keeps the existing save and state",
            () => !DriverConfirmOpenForAcceptance && File.Exists(ShellSavePath) &&
                File.GetLastWriteTimeUtc(ShellSavePath) == saveBefore &&
                _shellState == ShellStateKind.Paused,
            () => $"open={DriverConfirmOpenForAcceptance} state={_shellState} " +
                $"mtime={File.GetLastWriteTimeUtc(ShellSavePath):O} before={saveBefore:O}");

        // Accepting replaces the slot and does not leave the dialog behind.
        Click("hud-menu");
        WaitFrames(1, "driver menu for accepted overwrite");
        Click("hud-menu-save");
        WaitFrames(2, "accepted overwrite dialog");
        Click("confirm-accept");
        WaitFrames(2, "overwrite written");
        Check("UI-CONTROLS-1 confirming the overwrite writes the new save",
            () => !DriverConfirmOpenForAcceptance && _shellMessage == "Session saved." &&
                File.Exists(ShellSavePath) &&
                File.GetLastWriteTimeUtc(ShellSavePath) >= saveBefore,
            () => $"open={DriverConfirmOpenForAcceptance} message='{_shellMessage}' " +
                $"exists={File.Exists(ShellSavePath)}");

        // Quit/exit unsaved-changes prompt, with Cancel preserving the live state.
        Step("resume the session for the quit checks", () => ResumeShell("ui-controls-quit"));
        Step("apply an unsaved manual command", () => SetDriverDcc(.15f));
        WaitFrames(2, "unsaved command applied");
        float dccBefore = 0f, speedAtDialog = 0f;
        Train? trainBefore = null;
        string modeBefore = "";
        Step("record the state to preserve", () =>
        {
            dccBefore = _driverDcc;
            trainBefore = ActiveShellTrain();
            modeBefore = _driverCameraMode;
        });
        Click("hud-menu");
        WaitFrames(1, "driver menu for quit");
        Click("hud-exit-driver");
        WaitFrames(2, "unsaved quit confirmation");
        Step("record the frozen speed while the dialog owns the session",
            () => speedAtDialog = ActiveShellTrain()?.Speed ?? 0f);
        Check("UI-CONTROLS-1 Exit Driver asks the original save-first question, titleless",
            () => DriverConfirmOpenForAcceptance &&
                DriverConfirmTitleForAcceptance == "" &&
                !DriverConfirmUsesTitlePlateForAcceptance &&
                DriverConfirmBodyForAcceptance == UiWarnQuitAndLoseChanges &&
                Ctl("confirm-secondary") is { Text: UiWantsaveDontSave } &&
                Ctl("confirm-accept") is { Text: UiWantsaveSave } &&
                Ctl("confirm-cancel") is { Text: UiWantsaveCancel } &&
                Ctl("confirm-close") is not null,
            () => $"open={DriverConfirmOpenForAcceptance} title='{DriverConfirmTitleForAcceptance}' " +
                $"body='{DriverConfirmBodyForAcceptance}' controls=" +
                string.Join(",", _shellControls.Select(c => c.Id)));
        Check("UI-CONTROLS-1 Exit Driver popup uses the measured frame, pill and icon geometry",
            () =>
            {
                Vector4 box = DriverConfirmBoxForAcceptance;
                Vector4 icon = DriverConfirmIconBoxForAcceptance;
                if (!DriverConfirmOpenForAcceptance || box.Z <= 0f || box.W <= 0f) return false;
                // AVD-4 measured frame: 1198x463 native of the 3020x1440 game area.
                if (MathF.Abs(box.Z / ShellUiW - 1198f / 3020f) > .0015f) return false;
                if (MathF.Abs(box.W / ShellUiH - 463f / 1440f) > .0015f) return false;
                UiControl? dont = Ctl("confirm-secondary");
                UiControl? save = Ctl("confirm-accept");
                UiControl? cancel = Ctl("confirm-cancel");
                if (dont is null || save is null || cancel is null) return false;
                // reference order: Don't Save (left) | Save (middle) | Cancel (right)
                if (!(dont.X < save.X && save.X < cancel.X)) return false;
                // three identical measured 217x59 pills on one baseline
                if (MathF.Abs(dont.W - save.W) > .5f || MathF.Abs(save.W - cancel.W) > .5f) return false;
                if (MathF.Abs(dont.Y - save.Y) > .5f || MathF.Abs(save.Y - cancel.Y) > .5f) return false;
                if (MathF.Abs(dont.H - box.W * (59f / 463f)) > .5f) return false;
                if (MathF.Abs(dont.Y - (box.Y + box.W * (260f / 463f))) > .5f) return false;
                // measured round no-entry icon: 77x76 native at frame-relative (114,144)
                if (MathF.Abs(icon.Z / box.Z - 77f / 1198f) > .002f) return false;
                if (MathF.Abs(icon.X - (box.X + box.Z * (114f / 1198f))) > .5f) return false;
                // measured round X close: 48x48 native at frame-relative (1125,14)
                UiControl? close = Ctl("confirm-close");
                if (close is null) return false;
                if (MathF.Abs(close.W - box.Z * (48f / 1198f)) > .5f) return false;
                return MathF.Abs(close.X - (box.X + box.Z * (1125f / 1198f))) <= .5f;
            },
            () => $"box={DriverConfirmBoxForAcceptance} icon={DriverConfirmIconBoxForAcceptance} " +
                $"ui={ShellUiW}x{ShellUiH} controls=" +
                string.Join(",", _shellControls.Where(c => c.Id.StartsWith("confirm-"))
                    .Select(c => $"{c.Id}@{c.X:F1},{c.Y:F1},{c.W:F1},{c.H:F1}")));
        Capture("ui-controls-quit-unsaved");
        Click("confirm-cancel");
        WaitFrames(2, "cancelled quit");
        Check("UI-CONTROLS-1 cancelling Exit Driver preserves the session and controls",
            () => !DriverConfirmOpenForAcceptance && _shellState == ShellStateKind.Driver &&
                _driverDcc == dccBefore && _driverCameraMode == modeBefore &&
                ReferenceEquals(ActiveShellTrain(), trainBefore) &&
                Ctl("hud-free-move") is not null && Ctl("hud-free-look") is not null,
            () => $"open={DriverConfirmOpenForAcceptance} state={_shellState} dcc={_driverDcc} " +
                $"sameTrain={ReferenceEquals(ActiveShellTrain(), trainBefore)} " +
                $"speed={ActiveShellTrain()?.Speed} frozen={speedAtDialog} mode={_driverCameraMode}");

        // No-save path: the authentic viewer/no-save state is a live scene without a
        // route session. Reproduce that state for the dialog and restore it immediately.
        ShellSession? savedSession = null;
        Step("simulate the no-save viewer location", () =>
        {
            savedSession = _shellSession;
            _shellSession = null;
        });
        Click("hud-menu");
        WaitFrames(1, "driver menu for no-save");
        Click("hud-exit-driver");
        WaitFrames(2, "no-save confirmation");
        Check("UI-CONTROLS-1 Exit Driver asks the original no-save question, titleless",
            () => DriverConfirmOpenForAcceptance &&
                DriverConfirmTitleForAcceptance == "" &&
                !DriverConfirmUsesTitlePlateForAcceptance &&
                DriverConfirmBodyForAcceptance == UiWarnQuitNoSave &&
                Ctl("confirm-cancel") is { Text: UiNoSaveCancel } &&
                Ctl("confirm-accept") is { Text: UiNoSaveDontSave } &&
                Ctl("confirm-secondary") is null &&
                Ctl("confirm-close") is not null,
            () => $"open={DriverConfirmOpenForAcceptance} title='{DriverConfirmTitleForAcceptance}' " +
                $"body='{DriverConfirmBodyForAcceptance}' controls=" +
                string.Join(",", _shellControls.Select(c => c.Id)));
        Capture("ui-controls-quit-no-save");
        Click("confirm-cancel");
        WaitFrames(2, "cancelled no-save quit");
        Step("restore the route session after the no-save fixture", () =>
        {
            _shellSession = savedSession;
            savedSession = null;
        });

        // Application Exit uses the same gate; cancel must not arm the app exit.
        Click("hud-menu");
        WaitFrames(1, "driver menu for app exit");
        // The mobile driver menu has only Exit Driver. Exercise the shared
        // application quit-confirmation owner independently of that menu.
        Step("request application exit",RequestExitShellAppWithConfirmation);
        WaitFrames(2, "app exit confirmation");
        Check("UI-CONTROLS-1 Exit asks before ending the app and Cancel is safe",
            () => DriverConfirmOpenForAcceptance &&
                DriverConfirmTitleForAcceptance == "" &&
                !DriverConfirmUsesTitlePlateForAcceptance &&
                !_shellExitArmed,
            () => $"open={DriverConfirmOpenForAcceptance} title='{DriverConfirmTitleForAcceptance}' " +
                $"exitArmed={_shellExitArmed}");
        Capture("ui-controls-app-exit");
        Click("confirm-cancel");
        WaitFrames(2, "cancelled app exit");
        Check("UI-CONTROLS-1 cancelling Exit leaves the app running",
            () => !DriverConfirmOpenForAcceptance && !_shellExitArmed &&
                _shellState == ShellStateKind.Driver,
            () => $"open={DriverConfirmOpenForAcceptance} armed={_shellExitArmed} " +
                $"state={_shellState}");

        // Humanised refusal: force an invalid save location and prove the raw exception
        // never reaches the driver message.
        string? oldOverride = null;
        Step("force an invalid save location", () =>
        {
            oldOverride = _browserSaveOverride;
            _browserSaveOverride = Path.Combine(Path.GetTempPath(),
                "ui-controls-1-invalid\0", "quick.json");
            PauseShell("ui-controls-refusal");
            SaveShellSession();
        });
        Check("UI-CONTROLS-1 save refusal is human-readable without raw exception text",
            () => _shellMessage.StartsWith("Save refused:", StringComparison.Ordinal) &&
                (_shellMessage.Contains("save location is not valid", StringComparison.Ordinal) ||
                 _shellMessage.Contains("could not be written", StringComparison.Ordinal)) &&
                !_shellMessage.Contains("Exception", StringComparison.Ordinal) &&
                !_shellMessage.Contains("   at ", StringComparison.Ordinal) &&
                _shellMessage.Length < 160,
            () => $"message='{_shellMessage}' length={_shellMessage.Length}");
        Capture("ui-controls-save-refusal");
        Step("restore the real save location", () =>
        {
            _browserSaveOverride = oldOverride;
            _shellMessage = "";
            if (_shellState == ShellStateKind.Paused) ResumeShell("ui-controls-refusal");
        });
        WaitFrames(2, "restored driver HUD");

        // The controls must still be present at the end of the flow.
        Check("UI-CONTROLS-1 driver view still shows both original camera controls",
            () => !FreeCameraActive && Ctl("hud-free-move") is not null &&
                Ctl("hud-free-look") is not null,
            () => "controls=" + string.Join(",", _shellControls.Select(c => c.Id)));
        Capture("ui-controls-final-driver");
    }
}
