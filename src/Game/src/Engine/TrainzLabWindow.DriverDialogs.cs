using System.Globalization;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

/// <summary>Original driver quit/save confirmation dialogs and the human-readable refusal
/// surface. The strings are the recovered original English table entries
/// (<c>InterfaceText.txt</c>), not new wording:
/// <list type="bullet">
/// <item><c>$drvr_warn_quit_and_lose_changes</c> "Do you wish to save before ending the current session?"</item>
/// <item><c>$drvr_warn_quit_no_save</c> "Save is not available at this location. End the current session?"</item>
/// <item><c>$drvr_warn_replace</c> "This will replace the previous saved game called '$(SAVE_NAME)'. Are you sure?"</item>
/// <item><c>$dlg_wantsave_save</c>/_dontsave/_cancel, <c>$dlg_nosave_dontsave</c>/_cancel</item>
/// <item><c>$drvr_default_session_name</c> "save game" for the fixed local slot</item>
/// <item><c>$drvr_cant_save</c> "Unable to save at this location."</item>
/// </list>
/// Cancel is the safe default and the only action Escape can choose; no destructive
/// action is reachable by pressing Enter without an explicit click.</summary>
public sealed partial class TrainzLabWindow
{
    internal const string UiWarnQuitAndLoseChanges =
        "Do you wish to save before ending the current session?";
    internal const string UiWarnQuitNoSave =
        "Save is not available at this location. End the current session?";
    internal const string UiWarnReplaceFormat =
        "This will replace the previous saved game called '{0}'.\n\nAre you sure?";
    internal const string UiWantsaveSave = "Save";
    internal const string UiWantsaveDontSave = "Don't Save";
    internal const string UiWantsaveCancel = "Cancel";
    internal const string UiNoSaveDontSave = "End Session";
    internal const string UiNoSaveCancel = "Cancel";
    internal const string UiDefaultSessionName = BrowserSessionsText.DefaultSaveName;
    internal const string UiCantSave = "Unable to save at this location.";
    internal const string UiSaveGameTitle = "Save Game...";

    private enum DriverConfirmKind { None, QuitUnsaved, QuitNoSave, SaveOverwrite }

    private DriverConfirmKind _driverConfirmKind;
    private bool _driverSaveNameOpen;
    private string _driverSaveName = "";
    private string _shellSaveName = "";
    private string? _driverSaveNameError;
    private Action? _driverSaveNameAfter;
    private bool _driverSaveNameWasPaused;
    internal bool DriverSaveNameOpenForAcceptance => _driverSaveNameOpen;
    internal string DriverSaveNameForAcceptance => _driverSaveName;
    internal string DriverSaveNameErrorForAcceptance => _driverSaveNameError ?? "";
    private string _driverConfirmTitle = "";
    private string _driverConfirmBody = "";
    private string _driverConfirmAcceptLabel = "";
    private string _driverConfirmCancelLabel = UiWantsaveCancel;
    private string? _driverConfirmSecondaryLabel;
    private Action? _driverConfirmAccept;
    private Action? _driverConfirmSecondary;
    private bool _driverConfirmWasPaused;
    /// <summary>True once the live session has advanced/been commanded since the last
    /// completed save or restore. A paused, just-restored session stays clean.</summary>
    private bool _sessionDirty;

    // AVD-4 measured quit-popup geometry, from Driver/Save-and-Exit/
    // Screenshot_2026-10-20-20-00-38-437 (3200x1440; game area 3020x1440):
    // frame 1198x463 at (911,485), NO title plate, no-entry icon 77x76 at (114,144)
    // relative to the frame, body line 874 px wide at (215,166), three 217x59 pills
    // at x 125/574/838, y 260, labels centred, round X close 48x48 at (1125,14).
    private const float QuitFrameNativeW = 1198f;
    private const float QuitFrameNativeH = 463f;
    private static readonly float[] QuitPillNativeX = { 125f, 574f, 838f };
    private Vector4 _driverConfirmBox;
    private Vector4 _driverConfirmIconBox;
    private bool ResponsiveDriverConfirm92 => _driverConfirmKind==DriverConfirmKind.SaveOverwrite;

    private bool DriverConfirmOpen => _driverConfirmKind != DriverConfirmKind.None;
    private bool DriverSaveNameOwnsInput98=>_driverSaveNameOpen&&!DriverConfirmOpen;

    /// <summary>Save is available for a real route session. A loaded viewer scene or a
    /// session without a durable save slot reports the original "save is not available
    /// at this location" state instead of writing a partial file.</summary>
    private bool DriverSaveAvailable =>
        _scene is not null && _sim is not null && _network is not null &&
        _camera is not null && _shellSession is not null;

    internal bool DriverConfirmOpenForAcceptance => DriverConfirmOpen;
    internal string DriverConfirmBodyForAcceptance => _driverConfirmBody;
    internal string DriverConfirmTitleForAcceptance => _driverConfirmTitle;
    internal bool SessionDirtyForAcceptance => _sessionDirty;
    /// <summary>AVD-4: rendered dialog box in UI px (X,Y,W,H) for the measured quit/
    /// end-session and responsive overwrite variants.</summary>
    internal Vector4 DriverConfirmBoxForAcceptance => _driverConfirmBox;
    /// <summary>AVD-4: measured round no-entry icon box (X,Y,W,H) in UI px.</summary>
    internal Vector4 DriverConfirmIconBoxForAcceptance => _driverConfirmIconBox;
    /// <summary>Use the original titleless warning frame, never the oversized
    /// generic titled panel introduced for phone confirmations in92.</summary>
    internal bool DriverConfirmUsesTitlePlateForAcceptance => false;

    private string DriverSaveDisplayName(string path)
    {
        // The port keeps one fixed local slot (quick.json); the displayed name is
        // the name confirmed in the Save Driver Session dialog and persisted with
        // the snapshot. Legacy/direct saves without a stored name keep the
        // reference row name "game-state-snapshot".
        if (!string.IsNullOrWhiteSpace(_shellSaveName)) return _shellSaveName;
        var doc = SnapshotStore.Load(path, out _);
        if (!string.IsNullOrWhiteSpace(doc?.Ui?.SaveName)) return doc.Ui.SaveName!;
        string stem = Path.GetFileNameWithoutExtension(path);
        return stem.Equals("quick", StringComparison.OrdinalIgnoreCase)
            ? UiDefaultSessionName : stem;
    }

    /// <summary>Acceptance fixture for the editable save name: the same append/
    /// backspace helpers the window text/keyboard path uses, callable without an
    /// OS text event so the scenario can prove the field is editable.</summary>
    internal void ShellSyntheticText(string text) => AppendDriverSaveName(text);

    internal void ShellSyntheticBackspace()
    {
        if (!DriverSaveNameOwnsInput98 || _driverSaveName.Length == 0) return;
        int previous = StringInfo.ParseCombiningCharacters(_driverSaveName)[^1];
        _driverSaveName = _driverSaveName[..previous];
        _driverSaveNameError = null;
    }

    private void AppendDriverSaveName(string text)
    {
        if (!DriverSaveNameOwnsInput98) return;
        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value < 32 || rune.Value == 127) continue;
            if (_driverSaveName.Length + rune.Utf16SequenceLength > 80) break;
            _driverSaveName += rune.ToString();
            _driverSaveNameError = null;
        }
    }

    /// <summary>The driver menu's "Save Game..." action. Every request shows the
    /// reference Save Driver Session naming dialog; accepting an existing slot asks
    /// with <c>$drvr_warn_replace</c> and leaves the file untouched on cancel.</summary>
    private void RequestSaveShellSession()
    {
        if (DriverConfirmOpen || _driverSaveNameOpen) return;
        OpenDriverSaveNameDialog(null);
    }

    /// <summary>Save, and only then run the caller's continuation. A refused or
    /// cancelled save never closes the app or leaves the session.</summary>
    private void RequestSaveThen(Action after)
    {
        if (DriverConfirmOpen || _driverSaveNameOpen) return;
        OpenDriverSaveNameDialog(after);
    }

    /// <summary>Reference Driver/Save-Session/Screenshot_2026-10-20-19-39-11-016.jpg:
    /// "Save Driver Session" frame, editable prefilled name
    /// "&lt;session&gt; - dd-MM-yyyy, HH.mm" and round check/X. Every save is
    /// named here; only accepting the check can ask to replace an existing slot.</summary>
    private void OpenDriverSaveNameDialog(Action? after)
    {
        if (DriverConfirmOpen || _driverSaveNameOpen) return;
        string session = _shellSession is null ? "Session" : BrowserSessionName(_shellSession);
        _driverSaveName = BrowserSessionsText.DefaultSaveNameFor(session, DateTime.Now);
        _driverSaveNameError = null;
        _driverSaveNameAfter = after;
        _driverSaveNameWasPaused = _shellState == ShellStateKind.Paused;
        if (_shellState == ShellStateKind.Driver)
            PauseShell("save-name");
        CloseDriverToolbarMenus();CloseQuickDrive();
        _driverFindOpen = false;
        _driverAuxWindow = null;
        _driverSaveNameOpen = true;
    }

    private void AcceptDriverSaveName()
    {
        if (!DriverSaveNameOwnsInput98) return;
        string name = _driverSaveName.Trim();
        if (name.Length == 0)
        {
            _driverSaveNameError = "Enter a name for this saved session.";
            return;
        }
        if(File.Exists(ShellSavePath))
        {
            // Save Game always opens the original naming/list window first.
            // Only its explicit check action can request replacement. Cancel
            // returns to that window without changing the file or its name.
            ShowDriverConfirm(DriverConfirmKind.SaveOverwrite,UiSaveGameTitle,
                string.Format(UiWarnReplaceFormat,DriverSaveDisplayName(ShellSavePath)),
                UiWantsaveSave,()=>CompleteDriverSaveName(name),UiWantsaveCancel);
            return;
        }
        CompleteDriverSaveName(name);
    }

    private void CompleteDriverSaveName(string name)
    {
        Action? after = _driverSaveNameAfter;
        bool wasPaused = _driverSaveNameWasPaused;
        _driverSaveNameOpen = false;
        _driverSaveNameError = null;
        string previousName=_shellSaveName;
        _shellSaveName = name;
        if(!SaveShellSession())
        {
            _shellSaveName=previousName;
            _driverSaveNameOpen=true;
            _driverSaveNameError=_shellMessage;
            return;
        }
        _driverSaveNameAfter = null;
        after?.Invoke();
        if (!wasPaused && !_driverSaveNameOpen && !DriverConfirmOpen &&
            _shellState == ShellStateKind.Paused && _scene is not null)
            ResumeShell("save-name-accept");
    }

    private void CancelDriverSaveName()
    {
        if (!_driverSaveNameOpen) return;
        bool wasPaused = _driverSaveNameWasPaused;
        _driverSaveNameOpen = false;
        _driverSaveNameAfter = null;
        _driverSaveNameError = null;
        if (!wasPaused && _shellState == ShellStateKind.Paused && _scene is not null)
            ResumeShell("save-name-cancel");
    }

    /// <summary>Backspace/Enter for the editable name. Escape is handled by
    /// <see cref="ShellHandleEscape"/> as Cancel, so no key alone can save over an
    /// existing slot.</summary>
    internal void ShellDialogKeyInput()
    {
        if (!DriverSaveNameOwnsInput98) return;
        if (KeyboardState.IsKeyPressed(Keys.Backspace)) ShellSyntheticBackspace();
        if (KeyboardState.IsKeyPressed(Keys.Enter) || KeyboardState.IsKeyPressed(Keys.KeyPadEnter))
            AcceptDriverSaveName();
    }

    private void RequestExitDriverWithConfirmation() =>
        RequestSessionExit(ReturnToMenu);

    private void RequestExitShellAppWithConfirmation() =>
        RequestSessionExit(ExitShellApp);

    /// <summary>Quit/end-session gate. A live session with unsaved progress asks the
    /// original save-first question; a session with no save location asks the original
    /// no-save question. Cancelling never unloads, saves or changes the session.
    /// AVD-4: the quit popup is titleless in the reference frame, so the dialog title is
    /// the empty string (the frame's version has no title plate inscription).</summary>
    private void RequestSessionExit(Action exit)
    {
        if (DriverConfirmOpen || _driverSaveNameOpen) return;
        if (_scene is null)
        {
            exit();
            return;
        }
        if (!DriverSaveAvailable)
        {
            ShowDriverConfirm(DriverConfirmKind.QuitNoSave, "", UiWarnQuitNoSave,
                UiNoSaveDontSave, exit, UiNoSaveCancel);
            return;
        }
        if (!_sessionDirty)
        {
            exit();
            return;
        }
        ShowDriverConfirm(DriverConfirmKind.QuitUnsaved, "",
            UiWarnQuitAndLoseChanges, UiWantsaveSave,
            () => RequestSaveThen(exit), UiWantsaveCancel, UiWantsaveDontSave, exit);
    }

    private void ShowDriverConfirm(DriverConfirmKind kind, string title, string body,
        string acceptLabel, Action accept, string cancelLabel,
        string? secondaryLabel = null, Action? secondary = null)
    {
        _driverConfirmKind = kind;
        _driverConfirmTitle = title;
        _driverConfirmBody = body;
        _driverConfirmAcceptLabel = acceptLabel;
        _driverConfirmCancelLabel = cancelLabel;
        _driverConfirmSecondaryLabel = secondaryLabel;
        _driverConfirmAccept = accept;
        _driverConfirmSecondary = secondary;
        _driverConfirmWasPaused = _shellState == ShellStateKind.Paused;
        if (_shellState == ShellStateKind.Driver)
            PauseShell("driver-confirm");
        CloseDriverToolbarMenus();CloseQuickDrive();
        _driverFindOpen = false;
        _driverAuxWindow = null;
    }

    private void CancelDriverConfirm()
    {
        if (!DriverConfirmOpen) return;
        bool wasPaused = _driverConfirmWasPaused;
        ClearDriverConfirm();
        if (!wasPaused && _shellState == ShellStateKind.Paused && !_driverSaveNameOpen &&
            _scene is not null)
            ResumeShell("driver-confirm-cancel");
    }

    private void AcceptDriverConfirm()
    {
        if (!DriverConfirmOpen) return;
        Action? action = _driverConfirmAccept;
        bool wasPaused = _driverConfirmWasPaused;
        ClearDriverConfirm();
        action?.Invoke();
        if (!wasPaused && !DriverConfirmOpen && !_driverSaveNameOpen && _shellState == ShellStateKind.Paused &&
            _scene is not null)
            ResumeShell("driver-confirm-accept");
    }

    private void AcceptDriverConfirmSecondary()
    {
        if (!DriverConfirmOpen) return;
        Action? action = _driverConfirmSecondary;
        bool wasPaused = _driverConfirmWasPaused;
        ClearDriverConfirm();
        action?.Invoke();
        if (!wasPaused && !DriverConfirmOpen && !_driverSaveNameOpen && _shellState == ShellStateKind.Paused &&
            _scene is not null)
            ResumeShell("driver-confirm-secondary");
    }

    private void ClearDriverConfirm()
    {
        _driverConfirmKind = DriverConfirmKind.None;
        _driverConfirmTitle = "";
        _driverConfirmBody = "";
        _driverConfirmAccept = null;
        _driverConfirmSecondary = null;
        _driverConfirmSecondaryLabel = null;
    }

    /// <summary>Modal layout: the dialog owns every control while open, so no HUD
    /// action can be clicked behind it. Cancel is selected (safe default).</summary>
    private void LayoutDriverConfirm(float w, float h)
    {
        _driverBackdropControls.AddRange(_shellControls);
        if (ResponsiveDriverConfirm92)
        {
            LayoutDriverConfirmOverwrite(w, h);
            return;
        }
        LayoutDriverConfirmQuit(w, h);
    }

    /// <summary>AVD-4: the reference quit/end-session popup, measured from
    /// Driver/Save-and-Exit/Screenshot_2026-10-20-20-00-38-437 (game area 3020x1440):
    /// 1198x463 frame at (911,485) = 0.396689w x 0.321528h, no title plate, round
    /// no-entry icon + one body line, three identical 217x59 dark pill buttons
    /// left->right Don't Save / Save / Cancel, and a round X close. Sizes are
    /// viewport fractions so the measured geometry holds at every window size.</summary>
    private void LayoutDriverConfirmQuit(float w, float h)
    {
        _shellControls.Clear();
        float nativeScale=MathF.Min(w/3020f,h/1440f);
        float dw=QuitFrameNativeW*nativeScale,dh=QuitFrameNativeH*nativeScale;
        float dx=(w-dw)/2f,dy=(h-dh)/2f-3.5f*nativeScale;
        float pillW = dw * (217f / QuitFrameNativeW), pillH = dh * (59f / QuitFrameNativeH);
        float pillY = dy + dh * (260f / QuitFrameNativeH);
        void Pill(string id, string label, int slot, Action action)
            => AddControl(new UiControl
            {
                Id = id, Text = label,
                X = dx + dw * (QuitPillNativeX[slot] / QuitFrameNativeW),
                Y = pillY, W = pillW, H = pillH, OnClick = action,
                Selected = id == "confirm-cancel",
            });
        if (_driverConfirmSecondaryLabel is { } secondary)
        {
            // reference order: Don't Save | Save | Cancel
            Pill("confirm-secondary", secondary, 0, AcceptDriverConfirmSecondary);
            Pill("confirm-accept", _driverConfirmAcceptLabel, 1, AcceptDriverConfirm);
            Pill("confirm-cancel", _driverConfirmCancelLabel, 2, CancelDriverConfirm);
        }
        else
        {
            // no-save wording has no reference frame: keep the measured pill art with
            // End Session in the left slot and Cancel in the right slot.
            Pill("confirm-accept", _driverConfirmAcceptLabel, 0, AcceptDriverConfirm);
            Pill("confirm-cancel", _driverConfirmCancelLabel, 2, CancelDriverConfirm);
        }
        float closeSize = dw * (48f / QuitFrameNativeW);
        AddControl(new UiControl
        {
            Id = "confirm-close", Text = "",
            X = dx + dw * (1125f / QuitFrameNativeW),
            Y = dy + dh * (14f / QuitFrameNativeH),
            W = closeSize, H = closeSize, OnClick = CancelDriverConfirm,
        });
        _driverConfirmBox = new Vector4(dx, dy, dw, dh);
        _driverConfirmIconBox = new Vector4(
            dx + dw * (114f / QuitFrameNativeW),
            dy + dh * (144f / QuitFrameNativeH),
            dw * (77f / QuitFrameNativeW),
            dh * (77f / QuitFrameNativeH));
    }

    /// <summary>Responsive port confirmation: shared paint/hit geometry, original
    /// skins, readable wrapped native glyphs and separated touch-sized actions.</summary>
    private void LayoutDriverConfirmOverwrite(float w, float h)
    {
        _shellControls.Clear();
        // The positively referenced original is the save-before-exit popup.
        // This two-action variant reuses its frame/art/font, with only measured
        // text-flow growth for long names; no claim of an unseen overwrite raster.
        float s=MathF.Min(w/3020f,h/1440f),dw=QuitFrameNativeW*s;
        int lines=WrapNativeDriverDialog(_driverConfirmBody,874*s,2.4f*s).Count;
        float growth=MathF.Max(0,lines-1)*38,dh=(QuitFrameNativeH+growth)*s;
        float dx=(w-dw)/2,dy=(h-dh)/2-3.5f*s;
        void Pill(string id,string label,int slot,Action action)
            =>AddControl(new UiControl{Id=id,Text=label,X=dx+QuitPillNativeX[slot]*s,
                Y=dy+(260+growth)*s,W=217*s,H=59*s,OnClick=action,Selected=id=="confirm-cancel",HitOnly=true});
        Pill("confirm-accept",_driverConfirmAcceptLabel,1,AcceptDriverConfirm);
        Pill("confirm-cancel",_driverConfirmCancelLabel,2,CancelDriverConfirm);
        AddControl(new UiControl{Id="confirm-close",Text="",X=dx+1125*s,Y=dy+14*s,W=48*s,H=48*s,
            OnClick=CancelDriverConfirm,HitOnly=true});
        _driverConfirmBox=new(dx,dy,dw,dh);_driverConfirmIconBox=new(dx+114*s,dy+144*s,77*s,77*s);
        ApplyNativeDialogFooterHits926(NativeDialogFooter926.AtFrame(_driverConfirmBox,2.4f*s,true),"confirm-accept","confirm-cancel");
    }

    /// <summary>Reference Driver/Save-Session: 560x360 frame, editable name well
    /// at the top, empty list well below, round check/X bottom-right and the X
    /// close on the title bar.</summary>
    private void LayoutDriverSaveNameDialog(float w, float h)
    {
        // Modal input retires the controls, while their HUD art remains behind it.
        _driverBackdropControls.AddRange(_shellControls);
        _shellControls.Clear();
        float ds = w / 1600f, dw = 593.907f * ds, dh = 402.119f * ds;
        float dx = (w-dw)/2f-.795f*ds, dy = (h-dh)/2f-1.325f*ds;
        AddControl(new UiControl
        {
            Id = "save-name-field", Text = _driverSaveName, X = dx + 48 * ds, Y = dy + 62 * ds,
            W = dw - 104 * ds, H = 29 * ds, OnClick = () => { },
        });
        AddControl(new UiControl
        {
            Id = "save-name-accept", Text = "", HitOnly=true,
            X = dx + 482.119f * ds, Y = dy + 341.192f * ds, W = 35.497f * ds, H = 35.497f * ds,
            OnClick = AcceptDriverSaveName, Enabled = _driverSaveName.Trim().Length > 0,
        });
        AddControl(new UiControl
        {
            Id = "save-name-cancel", Text = "", HitOnly=true,
            X = dx + 530.331f * ds, Y = dy + 342.252f * ds, W = 35.497f * ds, H = 35.497f * ds,
            OnClick = CancelDriverSaveName,
        });
        AddControl(new UiControl
        {
            Id = "save-name-close", Text = "", HitOnly=true,
            X = dx + 547.285f * ds, Y = dy + 3.179f * ds, W = 31.258f * ds, H = 31.258f * ds,
             OnClick = CancelDriverSaveName,
         });
        var footer926=NativeDialogFooter926.AtFrame(new(dx,dy,dw,dh),1.2715f*ds,true);
        ApplyNativeDialogFooterHits926(footer926,"save-name-accept","save-name-cancel");
     }

    private void DrawDriverSaveNameDialog(float w, float h)
    {
        if (!_driverSaveNameOpen) return;
        float ds = w / 1600f, dw = 593.907f * ds, dh = 402.119f * ds;
        float dx = (w-dw)/2f-.795f*ds, dy = (h-dh)/2f-1.325f*ds;
        _ui!.Rect(0, 0, w, h, new Vector4(0, 0, 0, .45f));
        NativeSaveDriverDialog(dx, dy, dw, dh, BrowserSessionsText.SaveDriverSessionTitle, 1.2715f*ds);
        // Reference at1600x763: name well x550..1040,y241..270;
        // list x550..1040,y282..504; name ink y249..261. The old
        // generic28-unit inset made both wells44px too wide.
        NativeWell(dx+48*ds,dy+62*ds,dw-104*ds,29*ds,ds);
        // Original name's first F ink starts at native1064,y471. The
        // desktop atlas made Free Drive wider and started7nativepx left.
        float nameX=dx+58.9f*ds,nameWidth=dw-118.9f*ds,nameScale=1.2715f*ds;
        // Native text fields clip to their well and scroll the edited tail into
        // view. A character-count ellipsis neither fits glyphs nor preserves the
        // displayed editable text (wide80-character names escaped the frame).
        float scroll=MathF.Max(0,_ui.AndroidTextWidth(_driverSaveName,nameScale)-nameWidth);
        _ui.BeginClip(nameX,dy+65*ds,nameWidth,23*ds);
        _ui.AndroidText(nameX-scroll,dy+68*ds,_driverSaveName,Vector4.One,nameScale);
        _ui.EndClip();
        if (_driverSaveNameError is { Length: > 0 } error)
            _ui.Text(dx + 40 * ds, dy + 100 * ds, error, ShellAmber, .75f * ds);
        // The source PNG centre is opaque(41,74,91). Painting an approximate
        // flat rectangle over this well obscured its native corners/shadows;
        // the shared late-HUD overlap guard owns Paused text, not an art cover.
        NativeWell(dx+48*ds,dy+103*ds,dw-104*ds,dh-180*ds,ds);
        DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(new(dx,dy,dw,dh),1.2715f*ds,true),"save-name-accept","save-name-cancel");
        DrawUiAtlasButton("save-name-close",dx+547.285f*ds,dy+3.179f*ds,31.258f*ds,100);
    }

    // AVD-4 measured inks: body text core (212,222,227) from the reference quit frame;
    // pill label face is the original near-white metal-label ink.
    // Reference-measured native bitmap tint; do not tint sampled antialias
    // colours again. The native default-widget producer is a separate proof.
    private static readonly Vector4 DriverDialogBodyInk = Vector4.One;
    private static readonly Vector4 DriverDialogLabelInk = new(.90f, .90f, .90f, 1f);

    private void DrawDriverConfirm(float w, float h)
    {
        if (!DriverConfirmOpen) return;
        if (ResponsiveDriverConfirm92)
        {
            DrawDriverConfirmOverwrite(w, h);
            return;
        }
        DrawDriverConfirmQuit(w, h);
    }

    /// <summary>AVD-4: measured quit popup. The scene dim in the reference frame is a
    /// uniform 0.50 of the undimmed brightness (5 spot measurements vs the sander
    /// frames), not the old 0.45. The frame is drawn titleless; body/icon/label
    /// positions are the measured native offsets scaled by the dialog box.</summary>
    private void DrawDriverConfirmQuit(float w, float h)
    {
        float dx = _driverConfirmBox.X, dy = _driverConfirmBox.Y;
        float dw = _driverConfirmBox.Z, dh = _driverConfirmBox.W;
        float ds = w / 1600f;
        _ui!.Rect(0, 0, w, h, new Vector4(0, 0, 0, .50f));
        // titleless frame: the reference top band is blank metal (no title plate)
        // Original corner registration: left907/right2113, bottom~950 at
        // 3020x1440. Correct the frame alone; the measured controls and ink
        // already have the right absolute anchors inside the content box.
        float frameScale=dw/QuitFrameNativeW;
        NativeInsetDialogFrame(dx-4*frameScale,dy,dw+8*frameScale,
            dh+3*frameScale,2.4f*frameScale);
        float density = 2.4f * frameScale;
        // The measured215px offset is the first ink, not the glyph quad;
        // native D has a two-pixel left bearing at the selected density.
        float bodyX = dx + dw * (215f / QuitFrameNativeW) - 2f * density;
        float bodyY = dy + 168f*frameScale;
        float bodyW = dw * (874f / QuitFrameNativeW);
        // Original874px ink occupies878.4px of native14px glyph advances.
        // Wrapping at the ink width incorrectly orphaned "session?".
        if(_driverConfirmBody==UiWarnQuitAndLoseChanges)
            bodyW=MathF.Max(bodyW,_ui.AndroidTextWidth(_driverConfirmBody,density));
        foreach (string line in WrapNativeDriverDialog(_driverConfirmBody, bodyW, density))
        {
            _ui.AndroidText(bodyX, bodyY - 2f * density, line, DriverDialogBodyInk, density);
            bodyY += 38f * frameScale;
        }
        NativeNoEntryIcon(_driverConfirmIconBox.X, _driverConfirmIconBox.Y,
            MathF.Min(_driverConfirmIconBox.Z, _driverConfirmIconBox.W));
        foreach (UiControl c in _shellControls.Where(c => c.Id.StartsWith("confirm-")))
        {
            if (c.Id == "confirm-close"||ResponsiveDriverConfirm92) continue;
            float tint = UiDown(c) ? .88f : UiHover(c) ? 1.10f : 1f;
            NativePill(c.X, c.Y, c.W, c.H, ds, tint);
            float advance = _ui.AndroidTextWidth(c.Text, density);
            _ui.AndroidText(c.X + (c.W - advance) / 2f,
                c.Y + c.H * (12f / 59f), c.Text, DriverDialogLabelInk, density);
        }
        if(ResponsiveDriverConfirm92)
            DrawNativeDialogFooter926(NativeDialogFooter926.AtFrame(_driverConfirmBox,density,true),"confirm-accept","confirm-cancel");
        DrawDriverConfirmClose();
    }

    private IReadOnlyList<string> WrapNativeDriverDialog(string text,float width,float density)
    {
        var lines=new List<string>();
        foreach(string paragraph in text.Split('\n'))
        {
            string line="";
            foreach(string word in paragraph.Split(' ',StringSplitOptions.RemoveEmptyEntries))
            {
                if(_ui!.AndroidTextWidth(word,density)>width)
                {
                    if(line.Length>0){lines.Add(line);line="";}
                    foreach(char ch in word)
                    {
                        if(line.Length>0&&_ui.AndroidTextWidth(line+ch,density)>width){lines.Add(line);line="";}
                        line+=ch;
                    }
                    continue;
                }
                string next=line.Length==0?word:line+" "+word;
                if(line.Length>0 && _ui!.AndroidTextWidth(next,density)>width)
                {lines.Add(line);line=word;}
                else line=next;
            }
            lines.Add(line);
        }
        return lines;
    }

    /// <summary>AVD-4: round X close, measured 48x48 native at frame-relative
    /// (1125,14); the shipped standard-buttons atlas supplies the original X disc.</summary>
    private void DrawDriverConfirmClose()
    {
        UiControl? close=_shellControls.FirstOrDefault(c=>c.Id=="confirm-close");
        if(close is null || Art("hud_standard-dialog.png") is not UiImage atlas)return;
        // Same outer frame passed to NativeInsetDialogFrame above. Original
        // WindowFrame close uses3,101/24x25, distinct from footer cancel art.
        float frameScale=_driverConfirmBox.Z/QuitFrameNativeW;
        uint pointer=UiHover(close)?1U:0U;
        if(_uiPressedControl==close.Id && UiPointerDown)pointer|=2;
        var q=NativeWindowFrameClose83.Plan(_driverConfirmBox.X-4*frameScale,
            _driverConfirmBox.Y,_driverConfirmBox.Z+8*frameScale,
            2.4f*frameScale,pointer);
        _ui!.ImageRegion(atlas,q.X,q.Y,q.W,q.H,
            q.SourceX,q.SourceY,q.SourceW,q.SourceH,Vector4.One);
        RecordUiButtonPaint(close,UiButtonFeedback(close),
            "hud_standard-dialog.png",q.SourceX,q.SourceY);
    }

    /// <summary>Explicit port usability layout, not claimed original overwrite raster.</summary>
    private void DrawDriverConfirmOverwrite(float w, float h)
    {
        DrawDriverConfirmQuit(w,h);
    }

    private IReadOnlyList<string> WrapDriverDialog(string text, float width, float scale)
    {
        var lines = new List<string>();
        foreach (string paragraph in text.Split('\n'))
        {
            if (paragraph.Length == 0) { lines.Add(""); continue; }
            string line = "";
            foreach (string word in paragraph.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                string next = line.Length == 0 ? word : line + " " + word;
                if (line.Length > 0 && _ui!.TextWidth(next, scale) > width)
                {
                    lines.Add(line);
                    line = word;
                }
                else line = next;
            }
            if (line.Length > 0) lines.Add(line);
        }
        return lines;
    }

    /// <summary>Map engine refusals to player text. Raw exception detail is written to the
    /// run log by the caller and never shown in the driver message/dialog.</summary>
    internal static string HumanReadableRefusal(Exception error, bool saving)
    {
        string verb = saving ? "saved" : "restored";
        string message = error.Message;
        if (error is FileNotFoundException or DirectoryNotFoundException)
            return "No saved game was found for this route.";
        if (error is UnauthorizedAccessException)
            return "The save folder is not writable.";
        if (error is JsonException)
            return "This saved game is damaged or was written by an incompatible version.";
        if (error is NotSupportedException)
            return "This saved game uses content that is not supported yet.";
        if (error is InvalidDataException)
        {
            if (message.Contains("identity", StringComparison.OrdinalIgnoreCase) ||
                message.Contains("route", StringComparison.OrdinalIgnoreCase))
                return "This saved game belongs to a different route or content version.";
            return "This saved game is damaged or was written by an incompatible version.";
        }
        if (error is IOException)
            return saving
                ? "The saved game could not be written to disk."
                : "The saved game could not be read from disk.";
        if (error is ArgumentException)
            return "The save location is not valid.";
        if (error is InvalidOperationException &&
            message.Contains("No active simulation", StringComparison.OrdinalIgnoreCase))
            return UiCantSave;
        if (error is InvalidOperationException &&
            message.Contains("No route", StringComparison.OrdinalIgnoreCase))
            return "No route is loaded.";
        return $"The session could not be {verb}. Details were written to the log.";
    }
}
