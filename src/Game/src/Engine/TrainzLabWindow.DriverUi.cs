using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _driverMenuOpen, _driverCameraOpen, _driverDccDragging;
    private string _driverCameraMode = "Chase view";
    private float _driverDcc;
    // U02: the AI command strip handles scroll the content. Original dp values
    // measured from the 3200x1440 reference (density 2.4) scale through
    // DriverDp. The native reference uses 2.4 pixels per logical unit; fit
    // this surface uniformly to desktop viewports. This is a viewport adapter,
    // not a claim about the original Android device-density selection law.
    private const float DriverBaseDp = 1.25f;
    private float DriverDp => 2.4f*MathF.Min((_shellReferenceSize?.X??ClientSize.X)/3020f,
        (_shellReferenceSize?.Y??ClientSize.Y)/1440f);
    // Preserve the measured1600x763 toolbar while resizing its entire surface,
    // including its dropdowns. A fixed bar left a45px gap above native popups.
    private float DriverToolbarScale => MathF.Min((_shellReferenceSize?.X??ClientSize.X)/1600f,
        (_shellReferenceSize?.Y??ClientSize.Y)/763f);
    private const float DriverMenuNativeHeight98 = 36.25f;
    private float DriverMenuHeight83=>DriverMenuNativeHeight98*DriverBaseDp*DriverToolbarScale;
    // Original lyrMenuBar and HUD frame use four rigid texels and stop before atlas row 75.
    private void NativeDriverMenu98(float x,float y,float w,float h)
        =>SkinSlice("hud_elements.png",x,y,w,h,0,32,128,43,4,4,4,4,DriverDp);
    private const float DriverOrderStep = 64f;
    private const float DriverCommandIconSize = 48f;
    /// <summary>The measured driver layout scale (dp), used by the R10-HUD acceptance's
    /// capture pixel samples.</summary>
    internal const float DriverDpForAcceptance = DriverBaseDp;
    private float _driverOrdersScroll;
    /// <summary>The 21 October original command recording positively shows the
    /// current queue. Earlier still-image-only marker evidence was incomplete.</summary>
    internal const bool DriverStripShowsQueueChips = true;
    internal int DriverChipsDrawnLastFrame;
    private float _driverOrdersViewportX, _driverOrdersViewportW;
    private readonly List<string> _driverOrdersFixture = new();
    private string _driverOwnerNotice="";
    private int _driverLastDccSign=1, _driverFindPage;
    private bool _driverFindOpen, _driverToolsOpen, _quickDriveOpen, _quickDriveMinimized, _quickDriveMenuOpen;
    private int _quickDriveTab;
    private string? _driverAuxWindow;
    private Vector3 _driverCameraOffset=new(-18,10,-18);
    private Vector3 _driverChaseTravel;
    private bool _driverCameraDragging, _driverCaptureJustStarted;
    private int _driverMouseCaptureWarmup83;
    private string _driverNotice = "";
    // LOADING-MSG-1: genuine player messages, separate from DebugLog. The
    // original surfaces are the green-lined message window (MSG-01, reference
    // Driver/Toolbar/Game-Messages/Screenshot_2026-10-20-20-00-21-124) and the
    // wide steel-blue in-world banner with centred white text (MSG-02,
    // Driver/Derailment-and-Disappearance-Sequence/Screenrecorder-...mp4 @2 s).
    // Engine diagnostics are never appended here.
    private readonly List<(string Text, double At)> _playerMessages = new();
    private bool _messageWindowVisible;
    private bool _driverHasNewMessages;
    private readonly NativeSystemMenuBlink _driverMessageBlink=new();
    private float? _driverMessageClockFixture;
    private float DriverMessageClock => _driverMessageClockFixture??(float)_shellWall.Elapsed.TotalSeconds;
    private string DriverToolsSprite => !SourceToolsManaged83&&_driverHasNewMessages?
        "hud_source_kuid_447264_1120_icon.png":SourceDriverToolsSprite83;
    private string DriverToolsTooltip => !SourceToolsManaged83&&_driverHasNewMessages
        ?"New message(s) available in the message window":_gslHost?.SystemMenu83?.Tooltip??"Additional tools menu";
    private void ResetDriverMessageIndicator()
    {_driverHasNewMessages=false;_driverMessageBlink.Reset();_driverMessageClockFixture=null;}
    private void SetDriverMessageWindowVisible(bool visible)
    {
        _messageWindowVisible=visible;
        // Original MiscToolsHUDlib MessageShow acknowledges its unread flag.
        // Actual WorldState44da88 swaps the icon without resetting IRadio's
        // existing deadline, so the normal icon can finish that same flash.
        if(visible)_driverHasNewMessages=false;
    }
    private void DrawDriverMessageIconFeedback(UiControl control)
    {
        float clock=DriverMessageClock;
        if(!_driverMessageBlink.Active(clock)||Art(DriverToolsSprite) is not {} image)return;
        // Both original1120/1104 source texture groups map frame0/1/2 to the
        // same icon. Original IRadio first draws frame0, then its frame2 either
        // SRC_ALPHA/ONE or SRC_ALPHA/ONE_MINUS_SRC_ALPHA while blinking.
        // Use that actual bitmap again; a generic circular glow is different.
        if(UiHover(control)||_uiRadioFeedbackDrawn.TryGetValue(control.Id, out var paint) && paint.HoverFrame ||
            _driverMessageBlink.Additive(clock))
            _ui!.ImageAdditive(image,control.X,control.Y,control.W,control.H,Vector4.One);
        else _ui!.Image(image,control.X,control.Y,control.W,control.H,Vector4.One);
    }
    internal IReadOnlyList<(string Text, double At)> PlayerMessages => _playerMessages;
    internal bool MessageWindowVisible => _messageWindowVisible;
    // The source MessageTicker Browser owns this live status surface. Manual
    // player-message history and its unread/window owner remain independent.
    internal bool PlayerStatusBannerVisible => SourceDriverTickerVisible83;
    private static readonly Vector4 PlayerMessageInk = new(0, 1, 0, 1);
    // Measured from the supplied 3200x1440 frames against the 3020x1440 game
    // viewport (device nav strip excluded), then expressed as frame fractions:
    //  message window x 180..1350, y 1085..1230
    //  in-world banner x 182..3019, y 1174..1226
    internal (float X, float Y, float W, float H) MessageWindowBounds(float w, float h)
        => (69*DriverDp,h-148*DriverDp,496*DriverDp,64*DriverDp);
    internal (float X, float Y, float W, float H) PlayerStatusBounds(float w, float h)
        => _gslHost?.DriverTicker83 is{}page
            ?(page.Rect[0]*DriverDp,page.Rect[1]*DriverDp,
                (page.Rect[2]-page.Rect[0])*DriverDp,(page.Rect[3]-page.Rect[1])*DriverDp)
            :(0,0,0,0);

    /// <summary>Names text that belongs to the engine diagnostic log. The player
    /// message window must never show these; scenarios assert the separation.</summary>
    internal static bool PlayerDiagnosticText(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        string[] needles = { "spline accuracy", "native-audio", "audio stub",
            "shell-check", "signal:-1", "seam bound", "unsupported membership",
            "Warning:", "DebugLog" };
        return needles.Any(n => text.Contains(n, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Record a genuine player-facing status/refusal. The short-lived
    /// driver notice keeps its existing HUD/tooltip consumers; the message
    /// surfaces read only this list, never DebugLog.</summary>
    private void PlayerMessage(string text,bool recordHistory=true)
        =>PublishPlayerMessage(text,recordHistory,sourceNotification:false);

    private void PublishPlayerMessage(string text,bool recordHistory,bool sourceNotification)
    {
        _driverNotice = text;
        if (string.IsNullOrWhiteSpace(text)) return;
        // Interface.Print already identifies a source notification. Its text can
        // contain user-authored names that happen to match a diagnostic prefix.
        if(!sourceNotification&&PlayerDiagnosticText(text))return;
        if(recordHistory&&_sim is not null&&_shellState is ShellStateKind.Driver or ShellStateKind.Paused)
        {_sim.DriverMessageEvents.History.Append(text);NotifySourceDriverHistory83();}
        double now = _shellWall.Elapsed.TotalSeconds;
        if (_playerMessages.Count > 0 && _playerMessages[^1].Text == text)
            _playerMessages[^1] = (text, now);
        else
        {
            _playerMessages.Add((text, now));
            if (_playerMessages.Count > 12)
                _playerMessages.RemoveAt(0);
        }
        DebugLog.Add(DebugSeverity.Info, "player-message", text);
        // Original MiscToolsHUDlib OnInterfaceDriverMessage: Tablet hidden
        // message window -> icon1120, BlinkSystemMenuIcon(11). Its actual
        // GetDeviceFormFactor consumer returns Tablet3 for this game variant.
        if(!SourceToolsManaged83&&!_messageWindowVisible && _shellState is ShellStateKind.Driver or ShellStateKind.Paused)
        {_driverHasNewMessages=true;_driverMessageBlink.Request(DriverMessageClock,11);}
    }
    private readonly List<UiControl> _driverBackdropControls = new();
    private Dictionary<string,string> _driverTrainIcons = new();
    private bool DriverOtherUiOwnsInput => ShellActive && (_shellSettingsOpen || _driverSettingsOpen || _driverMenuOpen || _driverCommandMenuOpen ||
        _driverCameraOpen || DriverFindVisible98 || _driverHelpOpen || _driverToolsOpen || (_quickDriveOpen && !_quickDriveMinimized) || _quickDriveTipOpen || QuickDriveNestedOpen111 || QuickDrivePlacementOpen || _quickDriveMenuOpen || _driverAuxWindow is not null || DriverConfirmOpen || _driverSaveNameOpen);
    private bool DriverUiOwnsInput => _cabAccessOpen89 || DriverOtherUiOwnsInput || _driverRosterOpen || _commandDragDriver78 is not null || SessionBrowserOwnsInput83 || GameplayAwardOwnsInput83;
    private bool DriverKeyboardBlocked => DebugTyping || DriverUiOwnsInput || SourceHelpOwnsInput78;
    private static readonly Vector4 DriverBlue = new(.13f,.25f,.30f,.96f);

    private void DriverButton(string id,string text,float x,float y,float w,float h,Action? action,string? image=null,bool enabled=true,string? reason=null)
        => AddControl(new UiControl { Id=id, Text=text, X=x,Y=y,W=w,H=h,OnClick=action,
            Icon=image is null?null:Art(image),Enabled=enabled,DisabledReason=reason,Accent=DriverBlue,
            SpriteStates=id!="driver-pause",Selected=DriverButtonSelected(id) });

    private bool DriverButtonSelected(string id) => id switch
    {
        "hud-menu"=>_driverMenuOpen,"hud-camera"=>_driverCameraOpen,
        "hud-quickdrive"=>_quickDriveMenuOpen,"hud-tools"=>_driverToolsOpen,"hud-help"=>_driverHelpOpen,
        "hud-ditchlights"=>SelectedDitchFlashing89,
        "hud-bell"=>SelectedDriverBell98(),"hud-lights"=>HasSelectedNativeRouteManager?((NativeManagerClone)_quickDriveNativeSelection!.Manager).State.MemberFlag!=0:ActiveShellTrain()?.Headlight??false,"hud-decouple"=>_decoupleMode,
        "hud-free-move"=>FreeCameraMoveSelected,
        "hud-free-look"=>FreeCameraRotateSelected,
        _=>id.StartsWith("hud-view-") && int.TryParse(id[9..],out int n) &&
            n==Array.IndexOf(DriverCameraModes,_driverCameraMode)
    };
    private bool SelectedDriverBell98()
    {
        if (_gslHost is not { IsInProcess83: true } host)
            return _bellOn;
        uint manager = HasSelectedNativeRouteManager
            ? _quickDriveNativeSelection!.ManagerIdentity
            : ActiveShellTrain()?.NativeIdentity ?? 0;
        return manager != 0 && host.InProcessBellState83(manager);
    }

    /// <summary>The original camera entries. "Internal View" is the recovered
    /// $cmra_view_intern label for the decoded World.CAMERA_INTERNAL mode; the older
    /// local "Cab interior view" string is still accepted for existing saves.</summary>
    internal static readonly string[] DriverCameraModes =
        { "Internal View", "Chase view", "Lineside view", "Free roaming view", "Map view" };
    private (float X,float Y,float S) DriverDccBounds(float w,float h)
    {
        float s=DriverDp;
        return (w-183*s,h-130*s,s);
    }
    // Vanilla CameraViewHUDlib chooses the toolbar glyph from the active view.
    private string DriverCameraSprite() => "hud_source_kuid_447264_" + (_driverCameraMode switch
    {
        "Internal View" or "Cab interior view" => "1115", "Chase view" => "1116",
        "Lineside view" => "1117", "Map view" => "1119", _ => "1118"
    }) + "_icon.png";
    private (float X,float Y,float Size) DriverDialBounds(float w,float h)
    {
        var(x,y,s)=DriverDccBounds(w,h);
        // Keep the original 90px dial; align its transparent sprite around the
        // knob centre in the supplied vanilla panel reference.
        return (x-s,y+s,90*s);
    }
    // Reference strip (mobile 3200x1440 @ density 2.4): band y 1253..1434,
    // left handle x 73.3 w 31.7, right handle x 1033.8 w 31.25, portrait block
    // x 4.2 w 60, all values in original dp and scaled once by DriverDp.
    private (float X,float Y,float W,float H,float S) DriverAiBounds(float w,float h)
    {
        float s=DriverDp;
        var(dccX,_,_)=DriverDccBounds(w,h);
        float x=64.2f*s;
        float right=dccX-10.4f*s;
        float bottom=h-2.5f*s;
        float height=75.4f*s;
        return (x,bottom-height,MathF.Max(20,right-x),height,s);
    }
    private (float X,float Y,float W,float H) DriverAiLeftHandle(float w,float h)
    {
        float s=DriverDp;
        float bottom=h-0.4f*s;
        return (73.3f*s,bottom-79.6f*s,31.7f*s,79.6f*s);
    }
    private (float X,float Y,float W,float H) DriverAiPortraitBlock(float w,float h)
    {
        float s=DriverDp;
        float bottom=h-2.5f*s;
        return (4.2f*s,bottom-95.5f*s,60f*s,95.5f*s);
    }
    private (float X,float Y,float W,float H) DriverAiPhoto(float w,float h)
    {
        float s=DriverDp;
        return (5*s,h-71*s,64*s,64*s);
    }
    private (float X,float Y,float W,float H) DriverAiTrainIcon(float w,float h)
    {
        float s=DriverDp;
        var p=DriverAiPortraitBlock(w,h);
        // Full original128x64 preview in its64x32 native quad. The visible
        // vehicle sits near source y24, centred in the black header at y8.
        return (p.X+p.W/2-32*s,p.Y-4*s,64*s,32*s);
    }
    private (float X,float Y,float W,float H) DriverAiRightHandle(float w,float h)
    {
        float s=DriverDp;
        var(dccX,_,_)=DriverDccBounds(w,h);
        float bottom=h-0.4f*s;
        return (dccX-(10.4f+31.25f)*s,bottom-79.6f*s,31.25f*s,79.6f*s);
    }

    private IReadOnlyList<string> DriverOrderItems()
        => _driverOrdersFixture.Count>0?_driverOrdersFixture:
            ActiveUiDriver() is{} driver?driver.Commands.Skip(driver.Index).Select(c=>c.Label).ToArray():Array.Empty<string>();
    private float DriverOrdersViewportWidth(float w,float h)
    {
        var l=DriverAiLeftHandle(w,h);var r=DriverAiRightHandle(w,h);
        return MathF.Max(0,r.X-(l.X+l.W));
    }
    private float DriverOrdersMaxScroll(float viewportW)
    {
        int n=DriverOrderItems().Count;
        return MathF.Max(0,n*DriverOrderStep*DriverDp-viewportW+55f*DriverDp);
    }
    private void ScrollDriverOrders(int direction)
    {
        ObserveDriverOrderScrollReset();
        if(DriverOrderItems().Count==0){ResetDriverOrderScroll();return;}
        if(direction!=0)RequestDriverOrderScroll(direction<0?1:2,"input-press");
    }
    private void SetDriverOrdersFixture(IEnumerable<string> items)
    {
        _driverOrdersFixture.Clear();_driverOrdersFixture.AddRange(items);
        ResetDriverOrderScroll();
    }

    private void LayoutNativeDriver(float w,float h)
    {
        if(LayoutCabAccessPanel89(w,h))return;
        if(_shellReferenceSize is null)ObserveDriverOrderScrollReset();
        if(_driverMenuOpen||_driverCameraOpen||_driverToolsOpen||_driverHelpOpen||(_quickDriveOpen&&!_quickDriveMinimized)||
            DriverFindVisible98||_shellSettingsOpen||DriverConfirmOpen||_driverSaveNameOpen)
            _quickDriveMenuOpen=false;
        SyncDriverHudMode();
        _driverBackdropControls.Clear();
        LayoutDriverMap(w,h);
        Train? t=ActiveShellTrain(); bool live=HasActiveUiManager;
        float s=DriverDp;
        float ts=DriverBaseDp*DriverToolbarScale;
        if (AuthoredDriverMenuOnScreen98)
        {
            float top = AuthoredDriverMenuOffset98;
            // Fit the menu inset and pause spacing to the supplied vanilla crop;
            // keep the round toolbar icons at their original proportions.
            DriverButton("hud-menu","Main menu",10.4f*ts,top+4.2f*ts,122.1f*ts,25.8f*ts,()=>ToggleDriverToolbarMenu("main"));
            // Full-source registration against the original paused toolbar:
            // native3020x1440 quad346,12,62 square ->1600x763 quad183.3,6.4,32.85.
            DriverButton("driver-pause","Pause",146.4f*ts,top+4.8f*ts,26.4f*ts,26.4f*ts,()=>{if(_shellState==ShellStateKind.Paused)ResumeShell("hud-button");else PauseShell("hud-button");},_shellState==ShellStateKind.Paused?"hud_pause_on.png":"hud_pause_off.png");
            // Driver controls are ready at world publication, independently of view streaming.
            DriverButton("hud-camera","Camera views",w-(161.2f+12.9f)*ts,top+6.3f*ts,25.8f*ts,25.8f*ts,()=>ToggleDriverToolbarMenu("camera"),DriverCameraSprite());
            DriverButton("hud-quickdrive","QuickDrive",w-(120f+12.9f)*ts,top+6.3f*ts,25.8f*ts,25.8f*ts,ToggleQuickDriveMenu,"hud_source_kuid2_401543_1185_127_user_rules.png");
            if(DriverToolsButtonVisible83)
                DriverButton("hud-tools",DriverToolsTooltip,w-(75f+12.9f)*ts,top+6.3f*ts,25.8f*ts,25.8f*ts,()=>ToggleSourceTools83(),DriverToolsSprite);
            DriverButton("hud-help","Help",w-(34.6f+12.9f)*ts,top+6.3f*ts,25.8f*ts,25.8f*ts,()=>ToggleDriverToolbarMenu("help"),"hud_native_help6261_frame0.png");
        }
        // The two original free-camera buttons from the shipped mobile touch HUD
        // (kuid 30501 12021, touch-interface-2.texture): the 4-way move icon at
        // atlas (0,0) and the turn icon at (64,0). The original driver frame
        // (orig-0919-a, 3051x1373) shows both in exterior 3-D views, not only in free
        // roam; the four Cab/Interior-and-Controls originals omit them. The
        // paused exterior frame (user-reference-original-hud.jpg) keeps them while
        // the driver HUD is hidden. Template fits against all five matched-aspect
        // camera references give x61, y163/285, and81px square at1600x763.
        // Preserve those viewport fractions and visibility across menu/dialog ownership.
        if(FreeCameraMoveButtonVisible && !DriverMapVisible)
            LayoutFreeCameraPad87(w,h,false);
        if(FreeCameraLookButtonVisible && !DriverMapVisible)
            LayoutFreeCameraPad87(w,h,true);
        if(DriverPortraitVisible98)LayoutDriverPortrait98(w,h);
        if(!DriverHudVisible)
        {
            // PAUSE-HUD-2: the HUD belongs to an active train/session, not the camera mode.
            // Without one (the original free-roam 11:04/11:05 viewer frames) only the top
            // bar and the two camera buttons remain; top-bar menus and user-opened dialogs
            // still lay out normally.
            LayoutCouplerMarkers(w,h);
        LayoutDriverMenus(w,h);
            LayoutDriverOverlays(w,h);
            LayoutDriverRoster(w,h);
        if(_driverCommandMenuOpen)LayoutDriverCommandMenu(w,h);
            LayoutSourceSessionBrowser83(w,h);
            RaiseDriverToolbarDropdowns98(); // Claude, 2 Dec 2026: the open drop-down takes clicks over the windows
            if(DriverConfirmOpen)LayoutDriverConfirm(w,h);
            else if(_driverSaveNameOpen)LayoutDriverSaveNameDialog(w,h);
            return;
        }
        // fix7: Cab mode (native driver mode 1) has its own original five-lever panel; no DCC hit area remains.
        if(CompiledBottomRightVisible83&&CabHudActive)LayoutCabHud20261104(w,h,live);
        else if(CompiledBottomRightVisible83)
        {
        var (x,y,ps)=DriverDccBounds(w,h);
        void DccButton(string id,string text,float px,float py,Action? action,string? image=null,bool enabled=true,string? reason=null)
            =>DriverButton(id,text,x+px*ps,y+py*ps,32*ps,32*ps,action is null?null:()=>{if(PlayerDrivingInputAllowed93)action();},image,enabled&&SelectedPlayerConsistHealthy93&&AuthoredControlEnabled98(id),reason);
        var dial=DriverDialBounds(w,h);
        DriverButton("hud-dcc","DCC controller",dial.X,dial.Y,dial.Size,dial.Size,()=>SetDriverDccFromMouse(),null,live&&SelectedPlayerConsistHealthy93,"No controllable active train");
        DccButton("hud-stop","Stop",100,8,()=>SetDriverDcc(0),"hud_btn_stop_off.png",live);
        ResolveDecoupleEntryGating(out bool decoupleEnabled,out string? decoupleReason);
        DccButton("hud-decouple",_decoupleMode?"Disable decouple mode":"Enable decouple mode",142,8,ToggleDecoupleMode,_decoupleMode?"hud_btn_decouple_on.png":"hud_btn_decouple_off.png",decoupleEnabled,decoupleReason);
        bool pantographs98=live&&ActiveTrainHasHudPantographs98();DccButton("hud-pantographs","Pantographs",100,48,pantographs98?new Action(CyclePantographs98):null,pantographs98&&ActivePantographState98()!=0?"hud_btn_pantographs_on.png":"hud_btn_pantographs_off.png",pantographs98,pantographs98?null:SteamPantographHudReason98()??PantographHudDisabledReason89());
        DccButton("hud-reverse","Reverse",142,48,ReverseTrainCommand,"hud_btn_reversetrainfacing_off.png",live);
        DccButton("hud-bell","Bell",16,92,()=>{if(!ToggleSelectedNativeRouteBell()&&t is not null)ToggleBell(t);},"hud_btn_bell_off.png",live);
        bool hasDitch89=live&&SelectedHasDitchLights89();
        DccButton("hud-ditchlights","Ditch lights",58,92,ToggleDitchLightsCommand89,"hud_btn_ditchlights_off.png",hasDitch89,hasDitch89?null:"Selected stock has no original ditch-light attachment.");
        DccButton("hud-lights","Headlights",100,92,ToggleHeadlightCommand,"hud_btn_lights_off.png",live);
        // Original TrainControlsHUDlib.OnBrowserURL calls Train.SoundHorn()
        // once for live://button/horn. A tap is a native pulse, not a short
        // keyboard-style hold whose mouse-up prematurely fades the sample.
        DccButton("hud-horn","Horn",142,92,SoundHudHorn83,"hud_btn_horn_off.png",live);
        }
        if(CompiledHudPanelVisible83("panel-driver-order-bar"))
        {
        var(lhx,lhy,lhw,lhh)=DriverAiLeftHandle(w,h);
        var(rhx,rhy,rhw,rhh)=DriverAiRightHandle(w,h);
        DriverButton("hud-orders","Scroll AI commands back",lhx,lhy,lhw,lhh,()=>ScrollDriverOrders(-1));
        DriverButton("hud-orders-right","Scroll AI commands forward",rhx,rhy,rhw,rhh,()=>ScrollDriverOrders(1));
        _driverOrdersViewportX=lhx+lhw;_driverOrdersViewportW=DriverOrdersViewportWidth(w,h);
        LayoutDriverOrderContents(w,h);
        }
        LayoutCouplerMarkers(w,h);
        LayoutDriverMenus(w,h);
        LayoutDriverOverlays(w,h);
        LayoutDriverRoster(w,h);
        if(_driverCommandMenuOpen)LayoutDriverCommandMenu(w,h);
        LayoutSourceSessionBrowser83(w,h);
        RaiseDriverToolbarDropdowns98(); // Claude, 2 Dec 2026: the open drop-down takes clicks over the windows
        if(DriverConfirmOpen)LayoutDriverConfirm(w,h);
        else if(_driverSaveNameOpen)LayoutDriverSaveNameDialog(w,h);
    }
    private bool DriverPortraitVisible98 =>
        (_shellState is ShellStateKind.Driver or ShellStateKind.Paused) &&
        HasActiveUiManager && CompiledHudPanelVisible83("panel-driver-order-bar");

    private void LayoutDriverPortrait98(float w,float h)
    {
        float s=DriverDp;
        // Original 0x44a544 uses the active roster's press bounds.
        float height=(_driverRosterOpen?96:192)*s;
        DriverButton("hud-train","Select driver",0,h-height,70*s,height,ToggleDriverRoster);
        var photo=DriverAiPhoto(w,h);
        AddControl(new UiControl {Id="hud-driver",Text="Select driver",X=photo.X,Y=photo.Y,W=photo.W,H=photo.H,
            HitOnly=true,OnClick=ToggleDriverRoster});
    }

    private void LayoutDriverOrderContents(float w,float h)
    {
        Train? t=ActiveShellTrain();float s=DriverDp,scroll=DriverOrderScrollPixels;
        DriverAssignment? queueDriver=ActiveUiDriver();
        int remaining=queueDriver is null?0:Math.Max(0,queueDriver.Commands.Count-queueDriver.Index);
        for(int i=0;i<remaining;i++)
        {
            int commandIndex=queueDriver!.Index+i;
            float commandX=_driverOrdersViewportX+(16+i*DriverOrderStep)*s-scroll;
            if(commandX+DriverCommandIconSize*s<=_driverOrdersViewportX || commandX>=_driverOrdersViewportX+_driverOrdersViewportW)continue;
            AddControl(new UiControl{Id="hud-queue-command-"+commandIndex,Text=queueDriver.Commands[commandIndex].Label,
                X=MathF.Max(commandX,_driverOrdersViewportX),Y=DriverAiBounds(w,h).Y+DriverAiBounds(w,h).H/2-DriverCommandIconSize*s/2,
                W=MathF.Min(commandX+DriverCommandIconSize*s,_driverOrdersViewportX+_driverOrdersViewportW)-MathF.Max(commandX,_driverOrdersViewportX),
                H=DriverCommandIconSize*s,HitOnly=true});
        }
        if(queueDriver is null)return;
        var bar=DriverAiBounds(w,h);
        for(int i=0;i<=remaining;i++)
        {
            int insertion=queueDriver.Index+i;bool terminal=i==remaining;
            float markerX=_driverOrdersViewportX+i*DriverOrderStep*s-scroll;
            float markerW=(terminal?72:16)*s;
            float left=MathF.Max(markerX,_driverOrdersViewportX),right=MathF.Min(markerX+markerW,_driverOrdersViewportX+_driverOrdersViewportW);
            if(right<=left)continue;
            AddControl(new UiControl{Id=terminal?"hud-queue":"hud-queue-marker-"+insertion,Text="Insert driver command",
                X=left,Y=bar.Y+bar.H/2-(terminal?24:16)*s,W=right-left,H=(terminal?48:32)*s,
                HitOnly=true,OnClick=()=>OpenSourceQueueMarker78(insertion)});
        }
    }

    /// <summary>QuickDrive, auxiliary windows and Find Object are user-invoked dialogs, not
    /// part of the driver HUD. They are laid out in both the full driver view and free roam
    /// (the original find-object tool remains usable there) while the underlying driver
    /// panels stay hidden.</summary>
    private bool WaybillCoveredByDriverTool98=>_quickDriveTipOpen||QuickDriveNestedOpen111||QuickDriveDeleteConfirmationOpen||
        QuickDrivePlacementOpen||_quickDriveOpen&&!_quickDriveMinimized||_driverAuxWindow is not null;
    private void LayoutDriverOverlays(float w,float h)
    {
        LayoutSourceMessages78(w,h);
        if(_quickDriveTipOpen){_driverBackdropControls.AddRange(_shellControls);LayoutQuickDriveTips(w,h);return;}
        if(QuickDriveNestedOpen111){_driverBackdropControls.AddRange(_shellControls);LayoutQuickDriveNested111(w,h);return;}
        if(QuickDriveDeleteConfirmationOpen){_driverBackdropControls.AddRange(_shellControls);LayoutQuickDriveRouteDelete(w,h);return;}
        if(QuickDrivePlacementOpen){_driverBackdropControls.AddRange(_shellControls);LayoutQuickDrivePlacement(w,h);return;}
        if(_quickDriveOpen&&!_quickDriveMinimized){_driverBackdropControls.AddRange(_shellControls);LayoutQuickDrive(w,h);return;}
        if(_driverAuxWindow is not null){_driverBackdropControls.AddRange(_shellControls);LayoutDriverAux(w,h);return;}
        if(DriverFindVisible98)LayoutFindObject(w,h);
        LayoutCommodityPicker78(w,h);
        LayoutSourceVehicleDetails78(w,h);
        LayoutSourceAchievements78(w,h);
        LayoutMinimizedWindows98(w,h);
        LayoutWaybillWindow98(w,h);
    }

    /// <summary>The three top-bar dropdowns (tools, camera views, main menu). Shared by the
    /// full driver HUD and the free-roam top bar, so a user can leave free roam through the
    /// original Camera views menu without the driver panels being drawn first.</summary>
    private void LayoutDriverMenus(float w,float h)
    {
        if (!_authoredDriverMenuWanted98 || !AuthoredDriverMenuOnScreen98) return;
        LayoutQuickDriveMenu(w);
        bool saveWorld88=_scene is not null&&_sim is not null&&_network is not null&&_camera is not null;
        if(_driverToolsOpen)LayoutDriverTools(w,h);
        if(_driverHelpOpen)LayoutReferenceHelp(w);
        if(_driverCameraOpen)
        {
            for(int i=0;i<DriverCameraModes.Length;i++)
            {
                string mode=DriverCameraModes[i];
                // Internal View is the recovered $cmra_view_intern entry for the decoded
                // World.CAMERA_INTERNAL mode. It uses the authentic cab camera transform
                // from the original interior asset (-1:101472); no cockpit geometry is
                // invented when the interior mesh is not imported.
                float scale=DriverToolbarScale;
                DriverButton("hud-view-"+i,mode=="Internal View"?"Cab interior view":mode,w-250*scale,(48+i*CameraMenuRow97)*scale,238*scale,CameraMenuRow97*scale,()=>SelectDriverCameraFromMenu98(mode)); // build97: original row pitch
                _shellControls[^1].FontScale=scale;
            }
        }
        if(_driverMenuOpen)
        {
            // Claude, 2 Dec 2026: the Main menu drop-down hangs from the toolbar, so it takes the toolbar's scale as the
            // Help and Camera views drop-downs do. w/1600 cancelled the HUD scale and ignored the window height, so at
            // HUD scale 1.25 (or in a wide or short window) it overlapped the bar and no longer matched its button.
            float ms=DriverToolbarScale;
            DriverButton("overlay-main-block92","",14*ms,46*ms,202*ms,246*ms,()=>{});
            _shellControls[^1].HitOnly=true;
            void Row(string id,string text,float top,Action? action,bool enabled=true,string? reason=null)
            {
                DriverButton(id,text,14*ms,top*ms,202*ms,38*ms,action,enabled:enabled,reason:reason);
                _shellControls[^1].FontScale=ms;
            }
            Row("hud-options","Options...",49.9f,()=>{_driverMenuOpen=false;OpenNativeSettings();});
            Row("hud-achievements","Achievements...",87.5f,OpenSourceAchievements78);
            Row("hud-menu-save","Save Game...",145f,()=>{_driverMenuOpen=false;RequestSaveShellSession();},saveWorld88);
            Row("hud-find","Find Object...",182.9f,OpenFindObject);
            Row("hud-exit-driver","Exit Driver",240.3f,RequestExitDriverWithConfirmation);
        }
    }

    private void SelectTurntableForUi()
    {
        if(_scene is null || _scene.Turntables.Tables.Count==0)return;
        _turntableIndex=(_turntableIndex+1)%_scene.Turntables.Tables.Count;
        _driverCameraMode="Free roaming view";
        if(_scene is not null && _camera is not null)
            TeleportCamera(_scene.Turntables.Tables[_turntableIndex].Record.Pivot,new Vector3(0,30,45));
        _driverNotice="Turntable: U selects; [ / ] rotate; K locks. Stop and fit the whole train on deck.";
        _driverAuxWindow="Turntable";
    }
    /// <summary>AVD-7: the HUD arrows select the next consist that actually has a
    /// driver (the reference clip swaps portrait+consist together) and never force a
    /// camera view - the old code set "Chase view" and reset the chase pose here.</summary>
    private void SelectDriverTrain()
    {
        if(_sim is null || _sim.Trains.Count==0)return;
        int start=_consistIndex;
        for(int step=1;step<=_sim.Trains.Count;step++)
        {
            int index=(start+step)%_sim.Trains.Count;
            if(_sim.Trains[index].Driver is null)continue;
            SelectActiveTrain(index);_driverOrdersScroll=0;return;
        }
        // No assigned driver anywhere: plain cycling, still camera-neutral.
        SelectActiveTrain((start+1)%_sim.Trains.Count);_driverOrdersScroll=0;
    }

    /// <summary>The one active-consist selection path (T key, driver portrait,
    /// QuickDrive consist list) so the dial, reverser sign and owner readback
    /// always describe the train that is actually selected.</summary>
    private void SelectActiveTrain(int index, string? selectedVehicleKey = null)
    {
        if(_sim is null || _sim.Trains.Count==0)return;
        int nextIndex = Math.Clamp(index, 0, _sim.Trains.Count - 1);
        for (int n = 0; n < _sim.Trains.Count &&
            (_sim.Trains[nextIndex].Consumed || _sim.Trains[nextIndex].Vehicles.Count == 0); n++)
            nextIndex = (nextIndex + 1) % _sim.Trains.Count;
        Train t=_sim.Trains[nextIndex];
        if(t.Consumed || t.Vehicles.Count == 0)return;
        // The clone is a separate manager even when its parent index is unchanged.
        bool rootChanged = _quickDriveNativeSelection is not null || _consistIndex != nextIndex;
        bool sameRoot = !rootChanged && ReferenceEquals(_activeSelectionSim, _sim);
        if (rootChanged && (_hornHeldActive || _nativeHornRequested))
            HornUp();
        _quickDriveNativeSelection = null;
        _consistIndex = nextIndex;
        RetireManualDecoupleSelection118(t);
        _activeSelectionSim=_sim;
        _activeSelectedVehicleKey=selectedVehicleKey is not null && t.Vehicles.Any(v=>v.SourceKey==selectedVehicleKey)
            ?selectedVehicleKey:t.Driver?.VehicleKey??t.Vehicles.FirstOrDefault()?.SourceKey;
        _driverDcc=t.VmDccThrottle??0;
        // At zero demand W/Up still uses the last direction of this consist.
        if (_driverDcc != 0 || !sameRoot)
            _driverLastDccSign = _driverDcc < 0 ? -1 : 1;
        _driverOwnerNotice="";
        if(t.ControlOwner!=TrainControlOwner.Manual)
        {
            _driverOwnerNotice=t.ControlNotice();
            _driverNotice=_driverOwnerNotice;
            Console.WriteLine($"train-control: selected [{t.ConsistIndex}] {t.Name}: {_driverOwnerNotice}");
        }
        ResetDriverChase();
    }
    private void SetAuthoredDriverMap98(bool visible)
    {
        if (_scene is null || _camera is null) return;
        if (visible == DriverMapVisible)
        {
            // Original Interface.SetMapView posts on every explicit request.
            if (_sim is { SourcePostedRouter: not null } && _gslHost is { IsInProcess83: true, Available: true } host &&
                _shellState is (ShellStateKind.Driver or ShellStateKind.Paused))
                host.PostDriverCameraEvent98("Interface-Event", visible ? "MapViewOn" : "MapViewOff");
            return;
        }
        // Interface.SetMapView toggles the overlay over the retained camera.
        string mode = visible ? "Map view" : _mapCameraModeBeforeOverlay ?? "Chase view";
        SelectDriverCameraCore98(mode, authoredMapOverlay: true);
    }

    private void SelectDriverCamera(string mode) => SelectDriverCameraCore98(mode, authoredMapOverlay: false);

    private void SelectDriverCameraCore98(string mode, bool authoredMapOverlay, bool immediateWorldView = false)
    {
        bool useContinuousMapTransition = !authoredMapOverlay && !immediateWorldView;
        float? mapReturnPitch = authoredMapOverlay && mode == "Free roaming view"
            ? _continuousMap93?.PreferredPitch : null;
        if (_chaseMapTransition98 || !useContinuousMapTransition) ResetContinuousMap93();
        _continuousMapSwitch93=false;
        if(mode=="Map view"&&DriverMapVisible){_driverCameraOpen=false;return;}
        if(useContinuousMapTransition&&mode=="Free roaming view"&&DriverMapVisible&&EnsureContinuousMapOwner93())
        {
            // An explicit Free Roaming choice changes the Map return owner.
            if(BeginContinuousZoom93(new(ShellUiW*.5f,ShellUiH*.5f)))
            {
                _mapCameraModeBeforeOverlay=mode;
                _continuousMap93!.RequestRadius(NativeRoamingCamera.NormalMaximumDollyDistance);
                UpdateContinuousMap93(0);
            }
            _driverCameraOpen=false;
            return;
        }
        if(useContinuousMapTransition&&mode=="Map view"&&FreeCameraActive&&EnsureContinuousMapOwner93())
        {_continuousMap93!.RequestFullMap();_driverCameraOpen=false;CancelFreeCameraGesture();return;}
        float previousPitch93=_camera?.Pitch??0;
        if(mode is not("Free roaming view" or "Map view"))ResetContinuousMap93();
        ReleaseCabControlPointer89();
        bool map=mode=="Map view";
        bool wasMap93=DriverMapVisible;
        SetDriverMapVisible(map,map);
        _driverCameraMode=mode;_driverCameraOpen=false;_driverCameraDragging=false;
        if(map)AdoptManualMap93(previousPitch93);
        // Choosing a camera mode dismisses the other top-bar dropdowns; the old free-roam
        // HUD-hide used to do this implicitly. Free roam no longer hides the HUD, so the
        // menu must be closed by the camera action itself.
        _driverMenuOpen=false;_driverToolsOpen=false;
        CancelFreeCameraGesture();
        // The free-roaming view enters the free-camera mode last used in this session
        // (AVD-5) instead of always resetting to MOVE; leaving it restores the pose
        // captured on entry.
        // Interface.SetMapView is an overlay over the existing camera owner.
        // In particular, entering Map from roaming must not restore the older
        // chase pose or replace the retained roaming controller.
        if(!map)
        {
            if (mode == "Free roaming view")
            {
                if (wasMap93 && !immediateWorldView) EnterFreeCameraFromMap93(_mapCentre, mapReturnPitch);
                else EnterFreeCameraFromMenu();
            }
            else ExitFreeCamera();
        }
        if(mode=="Chase view"&&!authoredMapOverlay&&!_preservePickedChaseOrbit89)ResetDriverChase();
        UpdateDriverCamera();
        // A paused scene does not run the simulation update loop. Selecting
        // a camera must still bind the actual source interior immediately.
        UpdateInteriorCamera();
        PublishCameraOwner();
    }
    private void ResetDriverChase()
    {
        ReleaseCabControlPointer89();
        if(SelectedNativeRouteCameraVehicle() is{} selected&&_network is not null)
        {
            _driverChaseTravel=SelectedNativeRouteTravel();
            _driverCameraOffset=_driverChaseTravel*28+Vector3.UnitY*11;return;
        }
        Train? train=ActiveShellTrain();
        if(train is null || _network is null)return;
        _driverChaseTravel=Vector3.Normalize(_network.DirectionAt(train.FrontPose)*train.FrontPoseTravelSign);
        _driverCameraOffset=_driverChaseTravel*28+Vector3.UnitY*11;
    }
    /// <summary>The one manual DCC path for the dial, W/S keys, Stop and the
    /// widget lab. Refusals keep the applied train state untouched and surface
    /// the real reason; accepted commands update the dial from the applied
    /// state.</summary>
    private void SetDriverDcc(float value)
    {
        if(!PlayerDrivingInputAllowed93)return;
        if(ControlSelectedNativeRoute(Math.Clamp(value,-1,1)))return;
        Train? t=ActiveShellTrain();if(t is null){PlayerMessage("No active train.");return;}
        value=Math.Clamp(value,-1,1);
        string previous=t.ControlOwner!=TrainControlOwner.Manual?t.ControlNotice():"";
        if(!t.TryManualCommand(value,flipDirection:false,out string reason))
        {
            PlayerMessage(reason);
            DebugLog.Add(DebugSeverity.Warning,"train-command",$"{t.Name}: {reason}");
            return;
        }
        if(value!=0)_driverLastDccSign=Math.Sign(value);
        _sessionDirty=true;
        _driverDcc=value;
        _driverOwnerNotice=t.ControlNotice();
        _gslHost?.SendControl(_consistIndex,dcc:value,autopilotMode:NativeTrainControl.Manual,clearTarget:true);
        if(previous.Length>0)
        {
            PlayerMessage($"Manual control resumed ({previous} released).");
            DebugLog.Add(DebugSeverity.Info,"train-command",$"{t.Name}: {_driverNotice}");
        }
    }

    /// <summary>Reverser for the HUD button and the V key: same owner gate and
    /// same dial/sign bookkeeping as the DCC path, so the applied direction and
    /// the displayed dial can never disagree.</summary>
    private void ReverseTrainCommand()
    {
        if(!PlayerDrivingInputAllowed93)return;
        if(ControlSelectedNativeRoute(_driverDcc,turnaround:true))return;
        Train? t=ActiveShellTrain();if(t is null){PlayerMessage("No active train.");return;}
        string blocked=t.ManualBlockReason();
        if(blocked.Length>0){PlayerMessage(blocked);DebugLog.Add(DebugSeverity.Warning,"train-command",blocked);return;}
        // Original reversetrainfacing calls Train.Turnaround(): change the
        // conceptual forward end, retaining signed demand and physical momentum.
        if(!t.TryManualCommand(_driverDcc,flipDirection:true,out string reason))
        {PlayerMessage(reason);DebugLog.Add(DebugSeverity.Warning,"train-command",reason);return;}
        NotifyTrainDirectionMarkers(t);
        _sessionDirty=true;
        _gslHost?.SendControl(_consistIndex,dcc:_driverDcc,autopilotMode:NativeTrainControl.Manual,clearTarget:true);
        PlayerMessage($"{t.Name}: reverser {(t.Direction>0?"forward":"reversed")} (dial {_driverDcc:0.00}).");
    }

    /// <summary>Headlight toggle shared by the HUD, QuickDrive and widget lab.</summary>
    private void ToggleHeadlightCommand()
    {
        if(!PlayerDrivingInputAllowed93)return;
        if(ToggleSelectedNativeRouteHeadlight())return;
        Train? t=ActiveShellTrain();if(t is null){PlayerMessage("No active train.");return;}
        if(_sim is null||t.Vehicles.Count==0)
        {PlayerMessage("The selected native headlight owner is unavailable.");return;}
        var lightResult89=_sim.CycleNativeHeadlightFromHud89(t.Vehicles[0]);
        if(lightResult89!=NativeHeadlightHud89.Result.Success)
        {PlayerMessage(lightResult89==NativeHeadlightHud89.Result.PermissionDenied?"Native headlight control is not authorised.":"The selected native headlight owner is unavailable.");return;}
        _sessionDirty=true;
        _gslHost?.SendControl(_consistIndex,head:t.Headlight,highbeam:t.Highbeam);
        PlayerMessage($"Headlights {NativeHeadlightCycle89.Label(t.Headlight,t.Highbeam)}.");
    }

    /// <summary>Read the applied state back into the HUD when a script/autopilot
    /// owns the selected train: the dial follows VmDccThrottle and the notice
    /// names the owner (never a silent manual-vs-AI fight).</summary>
    private void SyncDriverReadback()
    {
        if(HasSelectedNativeRouteManager)
        {
            var state=((NativeManagerClone)_quickDriveNativeSelection!.Manager).State;
            if(!_driverDccDragging)
            {
                _driverDcc=_sim!.QuickDriveRouteDcc(_quickDriveNativeSelection!);
                if(state.Reverser==0)_driverLastDccSign=-1;
                else if(state.Reverser==2)_driverLastDccSign=1;
            }
            _driverOwnerNotice=state.ControlType is 2 or 4?"Source script/autopilot control":"";return;
        }
        Train? t=ActiveShellTrain();
        if(t is null)return;
        if(!_driverDccDragging)
        {
            float applied=t.VmDccThrottle??0f;
            if(MathF.Abs(applied-_driverDcc)>1e-4f)
            {
                _driverDcc=applied;
                if(applied<0)_driverLastDccSign=-1;else if(applied>0)_driverLastDccSign=1;
            }
        }
        if(t.ControlOwner==TrainControlOwner.Manual){_driverOwnerNotice="";return;}
        string notice=t.ControlNotice();
        if(notice!=_driverOwnerNotice)
        {
            _driverOwnerNotice=notice;
            PlayerMessage(notice);
            Console.WriteLine($"train-control: {t.Name}: {notice}");
            DebugLog.Add(DebugSeverity.Info,"train-command",$"{t.Name}: {notice}");
        }
    }
    private void SetDriverDccFromMouse()
    {
        if(!PlayerDrivingInputAllowed93){_driverDccDragging=false;return;}
        var dial=DriverDialBounds(ShellUiW,ShellUiH);
        Vector2 pointer=UiPointer;
        float x=pointer.X-(dial.X+dial.Size/2),y=pointer.Y-(dial.Y+dial.Size/2);
        // Original IDial68b924 ignores the central third in both axes
        // (half-width/3, half-height/3), retaining the held capture/value.
        if(MathF.Abs(x)<dial.Size/6f&&MathF.Abs(y)<dial.Size/6f)
        {_driverDccDragging=true;return;}
        float angle=MathF.Atan2(x,-y);
        float value=Math.Clamp(angle/(MathF.PI*.8f),-1,1);
        if(!_driverDccDragging || MathF.Abs(value-_driverDcc)>.0001f)SetDriverDcc(value);
        _driverDccDragging=true;
    }
    private bool DriverDccPointerAllowed98=>PlayerDrivingInputAllowed93&&!CabHudActive&&!DriverKeyboardBlocked&&
        !ExceptionModal98&&_shellFocus&&!_pointerRouter.Cancelled&&!_mobileTouch136.SuppressTap;
    private bool HandleDriverDccCapture98(bool pressed,bool down)
    {
        if(!_driverDccDragging||pressed)return false;
        if(!DriverDccPointerAllowed98)
        {
            _driverDccDragging=false;
            return false;
        }
        SetDriverDccFromMouse();
        if(!down)_driverDccDragging=false;
        _shellClickConsumed=true;
        return true;
    }

    private void UpdateNativeDriverControls()
    {
        UpdateFindInput();
        UpdateDriverMapInput();
        if(_driverDccDragging&&(!DriverDccPointerAllowed98||!UiPointerDown))_driverDccDragging=false;
        UpdateCabHud20261104();
        SyncDriverReadback();
        if(!PlayerDrivingInputAllowed93 || DriverKeyboardBlocked || !DriverHudVisible) return;
        if(UpdateCabHudKeys20261104()) return; // fix7: Cab mode W/S move the power lever, not DCC demand
        UpdateDriverDccHandbrakeKeys98();
        if(!FreeCameraActive && (KeyboardState.IsKeyDown(Keys.S)||KeyboardState.IsKeyDown(Keys.Down)))
        { if(_driverDcc!=0)SetDriverDcc(0); }
        else if(!FreeCameraActive && ((KeyboardState.IsKeyDown(Keys.W)||KeyboardState.IsKeyDown(Keys.Up)) && _driverDcc==0))
            SetDriverDcc(_driverLastDccSign);
    }
    private void UpdateDriverDccHandbrakeKeys98()
    {
        // The Driver Controls controlset binds A and apostrophe in driver-dcc.
        // The port's free camera keeps ownership of its existing movement keys.
        if (FreeCameraActive || !_shellFocus || DriverCameraKeyboardBlocked96 ||
            KeyboardState.IsKeyDown(Keys.LeftShift) || KeyboardState.IsKeyDown(Keys.RightShift) ||
            KeyboardState.IsKeyDown(Keys.LeftControl) || KeyboardState.IsKeyDown(Keys.RightControl) ||
            KeyboardState.IsKeyDown(Keys.LeftAlt) || KeyboardState.IsKeyDown(Keys.RightAlt) ||
            KeyboardState.IsKeyDown(Keys.LeftSuper) || KeyboardState.IsKeyDown(Keys.RightSuper) ||
            !(KeyboardState.IsKeyPressed(Keys.A) || KeyboardState.IsKeyPressed(Keys.Apostrophe)))
            return;
        if (ActiveUiMembers().FirstOrDefault() is { } member &&
            _sim?.TryToggleDriverDccHandbrake98(member) == true)
            _sessionDirty = true;
    }

    private void UpdateDriverCamera()
    {
        UpdateContinuousMap93(_driverCameraSeconds89);
        // Direct script/scenario mode publications use the same entry/exit
        // consumer. The overlay keeps the current3-D owner untouched.
        SetDriverMapVisible(DriverMapVisible);
        if(DriverMapVisible||_chaseMapTransition98)return;
        _camera?.ClearSourceTunnelPose98();
        // Any mode-string change that did not go through SelectDriverCamera (a
        // direct assignment in a scenario or an internal caller) still enters or
        // exits the explicit free-camera modes exactly once.
        SyncFreeCameraMode();
        if(FreeCameraActive)return;
        if(UpdateSourceMapObjectCamera89())return;
        if(SelectedNativeRouteCameraVehicle() is{} selected&&_camera is not null&&_network is not null)
        {
            var members=SelectedNativeRouteMembers();
            Vector3 position=AttachedCameraPoint89(selected,members,_driverCameraSeconds89);
            bool lineside=_driverCameraMode=="Lineside view";
            if ((lineside || _driverCameraMode == "Chase view") &&
                UpdateDriverAttachedView98(selected, members, position, lineside)) return;
            Vector3 travel=SelectedNativeRouteTravel();
            if(_driverCameraMode=="Chase view"||lineside)
            {
                if(_driverChaseTravel.LengthSquared>.5f&&!_driverCameraDragging)
                {
                    float turn=MathF.Atan2(travel.Z,travel.X)-MathF.Atan2(_driverChaseTravel.Z,_driverChaseTravel.X);
                    float c=MathF.Cos(turn),s=MathF.Sin(turn);
                    _driverCameraOffset=new(_driverCameraOffset.X*c-_driverCameraOffset.Z*s,_driverCameraOffset.Y,
                        _driverCameraOffset.X*s+_driverCameraOffset.Z*c);
                }
                _driverChaseTravel=travel;
                // Mouse input owns the retained orbit; do not feed render-camera heading back into it.
                _camera.TeleportTo(position,_driverCameraOffset);
            }
            return;
        }
        Train? t=ActiveShellTrain();if(t is null || _camera is null || _network is null)return;
        bool useLineside=_driverCameraMode=="Lineside view";
        if(_driverCameraMode=="Chase view"||useLineside)
        {
            TrainVehicle leading=t.Vehicles.FirstOrDefault(v=>v.SourceKey==_activeSelectedVehicleKey)
                ??t.Vehicles[t.FrontVehicleIndex];
            Vector3 p=AttachedCameraPoint89(leading,t.Vehicles,_driverCameraSeconds89);
            if (UpdateDriverAttachedView98(leading, t.Vehicles, p, useLineside)) return;
            Vector3 travel=Vector3.Normalize(_network.DirectionAt(t.FrontPose)*
                t.FrontPoseTravelSign);
            if(_driverChaseTravel.LengthSquared>.5f && !_driverCameraDragging)
            {
                float turn=MathF.Atan2(travel.Z,travel.X)-MathF.Atan2(_driverChaseTravel.Z,_driverChaseTravel.X);
                float c=MathF.Cos(turn),s=MathF.Sin(turn);
                _driverCameraOffset=new Vector3(_driverCameraOffset.X*c-_driverCameraOffset.Z*s,_driverCameraOffset.Y,_driverCameraOffset.X*s+_driverCameraOffset.Z*c);
            }
            _driverChaseTravel=travel;
            // Mouse input owns the retained orbit; do not feed render-camera heading back into it.
            _camera.TeleportTo(p,_driverCameraOffset);
        }
        // The original interior target owns its pose in UpdateInteriorCamera.
        // In particular, a target with no interior leaves the previous pose alone.
        // Map view has its own persistent orthographic centre and native zoom
        // law. Following the active train every frame made panning impossible.
    }

    /// <summary>HUD-FIX-2 measured HUD plate: an opaque baked vertical gradient
    /// (#335666 -> #2A4A58 at 45% -> #244150 at 80% -> #264452) inside the measured
    /// four-band bevel (#8FA0AA / #C8D0D3 / #9CA9AF / #526C79 dark groove). The bevel is
    /// 8 px left/right of the 3020 viewport width and 12 px top/bottom of the 1440 viewport
    /// height, i.e. a fixed screen-proportional width (4.24 / 7.5 px at 1600x900), not a
    /// panel-proportional one, exactly as the reference plate draws it at every panel size.
    /// No dark/black outline is drawn around the telemetry text.</summary>
    private void DriverPanel(float x,float y,float w,float h,float? nativeScale=null)
    {
        if(_ui is null || w<=0f || h<=0f) return;
        float uiScale=MathF.Max(.1f,_ui.Scale);
        float screenW=MathF.Max(1f,ClientSize.X/uiScale);
        float screenH=MathF.Max(1f,ClientSize.Y/uiScale);
        var bevel=nativeScale is float s ? (Side:8f*s,Top:12f*s) : DriverPanelBevel(screenW,screenH,w,h);
        // Fill: one strip per device row so the ramp is smooth at any panel height.
        int rows=Math.Max(1,(int)MathF.Ceiling(h));
        float stripH=h/rows;
        for(int i=0;i<rows;i++)
        {
            float t=(i+.5f)/rows;
            float stripY=y+stripH*i;
            _ui.Rect(x,stripY,w,stripH,DriverPanelFillAt(t));
        }
        // Four bands per edge; the horizontal bands run the full width so the corners use
        // the horizontal profile, and the vertical bands fill the span between them.
        for(int band=0;band<DriverBevelBandCount;band++)
        {
            Vector4 colour=DriverBevelBandAt(band);
            float n=DriverBevelBandCount;
            float top0=bevel.Top*band/n, top1=bevel.Top*(band+1)/n;
            float side0=bevel.Side*band/n, side1=bevel.Side*(band+1)/n;
            _ui.Rect(x,y+top0,w,MathF.Max(0f,top1-top0),colour);
            _ui.Rect(x,y+h-top1,w,MathF.Max(0f,top1-top0),colour);
            float innerH=h-2f*bevel.Top;
            if(innerH>0f)
            {
                _ui.Rect(x+side0,y+bevel.Top,MathF.Max(0f,side1-side0),innerH,colour);
                _ui.Rect(x+w-side1,y+bevel.Top,MathF.Max(0f,side1-side0),innerH,colour);
            }
        }
    }
    private void DriverImage(string file,float x,float y,float w,float h,Vector4? tint=null)
    { if(Art(file) is UiImage im)_ui!.Image(im,x,y,w,h,tint??Vector4.One); }

    // Original MessageTicker style3 Browser; source warnings and the original
    // fifteen-second rotation own its text/visibility. No history-message
    // fallback or additional pointer/wheel control is created here.
    private void DrawPlayerStatusBanner(float w,float h)
        =>DrawSourceDriverTicker83(w,h);

    /// <summary>MSG-01: the original message window is a green line at the top of
    /// the same steel-blue plate, not a developer modal. It lists player messages
    /// newest first; diagnostics stay in DebugLog/Shift+C.</summary>
    private void DrawPlayerMessageWindow(float w,float h)
        =>DrawSourceMessages78(w,h);
    // Reference-fitted held DCC feedback (diagnostic clip 2026-10-31, 2..12s).
    // Paint only: the existing input owner, angle law and cancellation paths stay unchanged.
    private void DrawDriverDccDragFeedback((float X,float Y,float Size) dial)
    {
        if(!_driverDccDragging || _ui is null || dial.Size<=0f)return;
        if(Art("hud_dial.png") is not UiImage white)return;
        float unit=dial.Size/90f,cx=dial.X+dial.Size*.5f,cy=dial.Y+dial.Size*.5f;
        float radius=93f*unit;
        Vector4 cyan=new(0f,.55f,.75f,.28f);
        const int segments=160,ticks=50;
        Vector2 previous=new(cx,cy-radius);
        for(int i=1;i<=segments;i++)
        {
            float a=i*(MathF.PI*2f/segments);
            Vector2 next=new(cx+MathF.Sin(a)*radius,cy-MathF.Cos(a)*radius);
            SourceUiBatchLine(white,previous,next,1.5f*unit,cyan);
            previous=next;
        }
        for(int i=0;i<ticks;i++)
        {
            float a=i*(MathF.PI*2f/ticks);
            Vector2 direction=new(MathF.Sin(a),-MathF.Cos(a)),centre=new(cx,cy);
            SourceUiBatchLine(white,centre+direction*(radius-8f*unit),
                centre+direction*radius,2f*unit,cyan);
        }
        if(Art("hud_dial_mark.png") is UiImage marker)
        {
            float a=_driverDcc*MathF.PI*.8f,orbit=76f*unit,size=20f*unit;
            float mx=cx+MathF.Sin(a)*orbit,my=cy-MathF.Cos(a)*orbit;
            _ui.ImageRotated(marker,mx-size*.5f,my-size*.5f,size,size,
                a+MathF.PI*(4f/3f),new(0f,1f,0f,1f));
        }
    }

    // The shipped white disc's opaque centre supplies a solid line quad. Sampling
    // only its centre avoids inventing a texture or changing the shared UiBatch API.
    private void SourceUiBatchLine(UiImage white,Vector2 from,Vector2 to,float width,Vector4 colour)
    {
        Vector2 delta=to-from;
        float length=delta.Length;
        if(length<=0f)return;
        Vector2 normal=new(-delta.Y*width/(2f*length),delta.X*width/(2f*length));
        _ui!.ImageQuad(white,from+normal,to+normal,to-normal,from-normal,colour,.49f);
    }
    private void DrawNativeDriverHud(float w,float h,bool tooltips=true)
    {
        var sample = _coldDriverUiDetails97f11;
        sample?.Part("HUD draw entry");
        ReconcileCabAccessPanel89();
        if(_cabAccessOpen89){DrawCabAccessPanel89(w,h);return;}
        CommitDriverOrderScroll(w,h);
        float s=DriverDp;
        float toolbarScale=DriverToolbarScale;
        UpdateDriverHudTopFloor98(w,h); // Claude, 2 Dec 2026: the telemetry boxes stay below the toolbar
        if(!TryDrawRootMapTransitionLayer93(w,h))DrawDriverMap(w,h);
        DrawContinuousMapStatus93(w,h);
        // World-projected labels belong below HUD/dialog surfaces. Keep
        // drawing outside the opaque frames; modal visibility does not
        // suppress the source overlay or alter its interaction policy.
        if(!DriverMapVisible)
        {using var worldLabels93=_ui!.PushOpacity93(1-(_continuousMap93?.Opacity??0));DrawJunctionOverlayHud();DrawUserSessionObjectives93(w,h);}
        sample?.Part("HUD world labels and map");
        // Original lyrMenuBar::Draw re-pins even when the child IGroup is off-screen.
        if (!AuthoredDriverMenuVisible98) SetAuthoredDriverMenu98(true);
        if (AuthoredDriverMenuOnScreen98) NativeDriverMenu98(0,AuthoredDriverMenuOffset98,w,DriverMenuHeight83);
        // MSG-02 draws under the HUD panels exactly as the clip shows the original
        // banner passing behind the DCC panel on the right.
        DrawPlayerStatusBanner(w,h);
        DrawCouplerMarkers();
        // PAUSE-HUD-2: full telemetry/portrait/panel whenever a train/session is active,
        // including free-roam (the original 17:27 frame proves it); no HUD at all without
        // one (11:04/11:05). Pause does not change this.
        if(DriverHudVisible)
        {
            if(CompiledBottomRightVisible83&&CabHudActive)DrawCabHud20261104(w,h);
            else if(CompiledBottomRightVisible83)
            {
            var (x,y,ps)=DriverDccBounds(w,h);
            DriverImage("hud_background_dcc.png",x,y,183*ps,130*ps);
            if(Art("hud_dcc_controller.png") is UiImage dial)
            {
                var db=DriverDialBounds(w,h);
                _ui!.ImageRotated(dial,db.X,db.Y,db.Size,db.Size,_driverDcc*MathF.PI*.8f,Vector4.One);
                DrawDriverDccDragFeedback(db);
            }
            }
            Train? t=ActiveShellTrain();
            // R10-HUD-1: the original two-box driver telemetry block
            // (SPEED/LIMIT/TIME plus Next Limit/Distance/Next Signal/Distance/Gradient)
            // read from the live owners, never a hard-coded placeholder.
            DrawDriverTelemetry(w,h,t);
            DrawDriverAiStrip(w,h);
        DrawDriverCommandMenu(w,h);
        }
        else
        {
            DrawCouplerStrain98(w,h,DriverMenuHeight83);
            if(DriverPortraitVisible98)DrawDriverPortrait98(h);
        }
        sample?.Part("HUD active train and status");
        // Paint base HUD controls first, then menu plates/dialogs, then their
        // controls. Backdrop sprites must never repaint above an open surface.
        // Claude, 2 Dec 2026: layer 2 is the open Main menu, Help or Camera views drop-down. The original's popup
        // menus sit above every window, so the plate and its rows now paint together after the QuickDrive, aux and
        // Find Object dialogs (layer 1) and the HUD windows; the plate used to paint under those dialogs and only the
        // row text above them (DriverHudLayer98). Everything else keeps its order.
        for(int layer92=0;layer92<3;layer92++)
        {
        if(layer92==2)
        {
        sample?.Part("HUD toolbar controls");
        DrawDriverRoster(w,h);
        // Preserve the toolbar's established final opaque plate/text pass.
        DrawToolbarMenuSurface(w,h);
        // The rule-menu entry owns the foreground over every ordinary HUD painter.
        // Keep its single bordered entry; telemetry retains its own plate.
        DrawQuickDriveMenu(w);
        // MSG-01 is a user-invoked overlay; draw it above the HUD but below the
        // modal confirm dialog. Its plate is the original hud_ai_messagebar art.
        DrawPlayerMessageWindow(w,h);
        DrawSourceVehicleDetails78(w,h);
        DrawSourceAchievements78(w,h);
        DrawMinimizedWindows98();
        DrawWaybillWindow98(w,h);
        DrawSourceSessionBrowser83(w,h);
        sample?.Part("HUD roster and browser");
        if(_driverMenuOpen)
        {
            // Claude, 2 Dec 2026: the toolbar's scale, as LayoutDriverMenus places the rows.
            float ms=DriverToolbarScale;NativeDriverMenu98(14*ms,46*ms,202*ms,246*ms);
            _ui!.Rect(15*ms,136*ms,200*ms,ms,new(.08f,.16f,.19f,1));
            _ui.Rect(15*ms,231*ms,200*ms,ms,new(.08f,.16f,.19f,1));
        }
        if(_driverHelpOpen)NativeDriverMenu98(w-253.5f*toolbarScale,48*toolbarScale,241.5f*toolbarScale,(DriverHelpLabels97.Length*CameraMenuRow97+13.2f)*toolbarScale); // build97
        if(_driverCameraOpen)NativeDriverMenu98(w-250*toolbarScale,48*toolbarScale,238*toolbarScale,(5*CameraMenuRow97+13.2f)*toolbarScale); // build97: original position/size
        }
        if(layer92==1)
        {
        // Tools has one owner/drawer: DrawToolbarMenuSurface. Its former fixed
        // panel here remained visible behind the measured responsive menu.
        // User-invoked dialogs (QuickDrive, aux windows, Find Object) are overlays, not the
        // driver HUD. In free roam they must still paint their own frame when the top bar
        // opened them; with no dialog open this draws nothing.
        DrawDriverDialogs(w,h);
        }
        foreach(UiControl c in _driverBackdropControls.Concat(_shellControls))
        {
            if(DriverHudLayer98(c)!=layer92)continue; // Claude, 2 Dec 2026: layer 2 = the open drop-down's rows
            // A modal can take ownership after the backdrop was collected.
            // Never repaint stale maneuver buttons over that modal/dropdown.
            if(c.Id is "hud-free-move" or "hud-free-look" && !DriverCameraPadVisible)continue;
            if(c.Id.StartsWith("hud-find-")||c.Id.StartsWith("hud-found-"))continue;
            if(c.Id is "hud-dcc" or "hud-train" or "hud-orders" or "hud-orders-right" or "hud-queue")continue;
            if(c.Id.StartsWith("coupler-marker-"))continue;
            if(c.Id is "quick-close" or "quick-minimize" or "quick-ok" or "aux-close")continue;
            // These arrows already have a native painter in their list.
            if(c.Id.StartsWith("quick-",StringComparison.Ordinal)&&(c.Id.EndsWith("scrollup",StringComparison.Ordinal)||c.Id.EndsWith("scrolldown",StringComparison.Ordinal)))continue;
            if(c.Id.StartsWith("confirm-"))continue;
            // Hit-only overlay rows (Select-driver roster): the owning surface
            // paints their content; a generic plate here would repaint over it.
            if(c.HitOnly)continue;
            // AVD-7d: while the modal Select-driver dialog is open, the whole
            // QuickDrive page underneath is backdrop art drawn by
            // DrawDriverDialogs; painting its controls here would overdraw the
            // dialog (Consists row labels, selection outline). The dialog's own
            // frame/close controls are drawn there as well.
            if((SelectDriverModalOpen||QuickDriveDeleteConfirmationOpen||QuickDriveNestedOpen111||_quickDriveTipOpen) && c.Id.StartsWith("quick-"))continue;
            if(DrawQuickDriveNativeControlText(c,w,h))continue;
            if(c.Icon is not null)
            {
                DrawUiSprite(c);
                if(c.Id=="hud-tools")DrawDriverMessageIconFeedback(c);
            }
            else
            {
                bool dropdown=c.Id=="quickdrive-menu-entry" || c.Id.StartsWith("hud-help-") || c.Id.StartsWith("hud-view-") || c.Id is "hud-options" or "hud-achievements" or "hud-menu-save" or "hud-menu-load" or "hud-find" or "hud-exit-driver" or "hud-menu-exit" || c.Id.StartsWith("tools-") || c.Id.StartsWith("quick-") || c.Id.StartsWith("aux-");
                if(c.Id=="hud-menu")
                    SkinSlice("hud_elements.png",c.X,c.Y,c.W,c.H,0,0,128,18,5,5,5,5);
                else if(!dropdown)DriverPanel(c.X,c.Y,c.W,c.H);
                DrawUiRowState(c);
                if(c.Id=="hud-menu")
                {
                    // Original matched-aspect ink: 88x12 at x45/y16. The old
                    // 1.2 atlas scale rendered 103x16; size the cap independently
                    // from the wider original letter advances.
                    float fs=.9f*toolbarScale;const float textXScale=1.14f;
                    // The font's capital ink spans y=2..15 within its 24px
                    // cell. Centre the visible letters, including that padding.
                    _ui!.Text(c.X+(c.W-_ui.TextWidth(c.Text,fs)*textXScale)/2,c.Y+c.H/2-8.5f*fs,c.Text,ShellInk,fs,textXScale);
                    continue;
                }
                float textX=c.X+10*c.FontScale;
                string? glyph=null;float glyphX=c.X+9,glyphY=c.Y+7,glyphSize=24;
                if(c.Id.StartsWith("tools-"))
                {
                    string[] ids={"1101","1094","1098","1097","1096","1095"};
                    glyph="hud_source_kuid_447264_"+ids[int.Parse(c.Id[6..])]+"_icon.png";
                    glyphX=c.X+8;glyphY=c.Y+6;glyphSize=30;textX=c.X+55;
                }
                if(c.Id.StartsWith("hud-view-"))
                {
                    string[] ids={"1105","1106","1107","1108","1109"};
                    glyph="hud_source_kuid_447264_"+ids[int.Parse(c.Id[9..])]+"_icon.png";
                    glyphX=c.X+13.6f*c.FontScale;glyphY=c.Y+5*c.FontScale;
                    glyphSize=28*c.FontScale;textX=c.X+48*c.FontScale; // build97: original camera menu proportions
                }
                if(glyph is not null){DriverImage(glyph,glyphX,glyphY,glyphSize,glyphSize);}
                float textScale=(c.Id.StartsWith("hud-view-")?.95f:.9f)*c.FontScale; // build97
                float textY=c.Id.StartsWith("hud-view-")?c.Y+c.H/2-8.5f*textScale:c.Id.StartsWith("hud-help-")?c.Y+c.H/2-8.5f*textScale+2.5f*c.FontScale:c.Y+6*c.FontScale; // build97: help rows as the original
                if(AndroidMenuRow97(c)) // build97: the original drop-downs use the native Android font (as the tools menu)
                {
                    float d97=1.2715f*c.FontScale;
                    float x97=c.Id.StartsWith("hud-view-")?c.X+58.7f*c.FontScale:c.Id.StartsWith("hud-help-")?c.X+10.3f*c.FontScale:c.X+15.6f*c.FontScale;
                    float y97=c.Y+c.H/2-6.5f*d97+(c.Id.StartsWith("hud-view-")||c.Id.StartsWith("hud-help-")?1.7f*c.FontScale:0);
                    _ui!.AndroidText(x97,y97,c.Text,c.Enabled?Vector4.One:new Vector4(.55f,.6f,.6f,1),d97);
                }
                else _ui!.Text(textX,textY,c.Text,c.Enabled?ShellInk:new Vector4(.55f,.6f,.6f,1),textScale);
            }
        }
        }
        // Claude, 2 Dec 2026: the roster, the Tools and QuickDrive menus and the HUD windows now paint at the start of
        // layer 2 above, in the same order, followed by the open toolbar drop-down.
        // The free-roam compass is the original world-space 3-D tool, drawn in the
        // scene pass after the depth buffer exists (DrawFreeRoamCompassWorld), not
        // a HUD bitmap. Nothing heading-shaped is drawn here in this view.
        Vector2 p=MouseState.Position/_ui!.Scale;
        UiControl? hover=_shellControls.LastOrDefault(c=>p.X>=c.X&&p.X<=c.X+c.W&&p.Y>=c.Y&&p.Y<=c.Y+c.H);
        string message=hover is not null?(hover.DisabledReason??hover.Text):
            _shellState==ShellStateKind.Paused && (_shellMessage.StartsWith("Session ")||_shellMessage.StartsWith("Load refused:")||_shellMessage.StartsWith("Save refused:"))?_shellMessage:_driverNotice;
        // R10-HUD-1: this bottom-left notice is port-only and has no original frame.
        // Keep it behind the Shift+C debug overlay and only while the active-train HUD is up.
        if(tooltips && !DriverConfirmOpen && !_driverSaveNameOpen && DriverNoticeBannerAllowed && message.Length>0 && !_driverMenuOpen && !_driverCameraOpen && !DriverFindVisible98 && !_driverHelpOpen && !_driverToolsOpen && !_quickDriveMenuOpen && !_quickDriveOpen && _driverAuxWindow is null)
        { float noticeWidth=MathF.Min(w-28,_ui.TextWidth(message,.8f)+24);DriverPanel(14,h-188,noticeWidth,30);_ui.Text(24,h-184,Fit(message,(w-28)/10),ShellInk,.8f); }
        // Modal last: the quit/save dialog, the save-name dialog and their veil sit
        // above every HUD element.
        DrawSourceCommandDrag78();
        if(DriverConfirmOpen)DrawDriverConfirm(w,h);
        else if(_driverSaveNameOpen)DrawDriverSaveNameDialog(w,h);
        DrawGameplayAward83();
        DrawSourceScenarioOverlay83(w,h);
        DrawCompiledPresentation83(w,h);
        sample?.Part("HUD tutorial, overlays and notices");
    }
    // Pause/play is drawn once by DrawUiSprite from the recovered menubar art.
    // Do not repaint flat discs or replacement triangles over that texture.
    private void DrawDriverPortrait98(float h)
    {
        float s=DriverDp;
        _driverAlertDrawnIdentity=null;
        _driverAlertDrawnRect=null;
        // Actual448ebc selected plate after28c2d4: full UV background
        // (0,h-128)..(64,h), portrait(5,h-71)..(69,h-7), then the
        // full128x64 train preview(2,h-98)..(66,h-66). Source alpha
        // supplies the visible margins; do not crop/refit the silhouettes.
        if(Art("hud_ai_driver_bg_bottom.png") is UiImage frame)
            _ui!.Image(frame,0,h-128*s,64*s,128*s,Vector4.One);
        if(ActiveDriverPortrait() is string portraitFile)
            DriverImage(portraitFile,5*s,h-71*s,64*s,64*s);
        string? icon=DriverTrainPreviewImage83(ActiveUiMembers().FirstOrDefault());
        if(icon is not null && Art(icon) is UiImage trainIcon)
            _ui!.Image(trainIcon,2*s,h-98*s,64*s,32*s,Vector4.One);
        // Source448ebc tests the active driver actor+fc, written by genuine
        // SetAlertIcon584c28. Its TrainzTextureResource+1d4 names driver_alert;
        // it is a script alert, independent of pointer/tap feedback or a blink.
        if(ActiveUiDriver() is {AlertIcon:true} alertDriver&&Art("hud_ai_driver_alert.png") is {} alertImage)
        {
            float alertSize=66*s,alertY=h-82*s;
            _ui!.Image(alertImage,0,alertY,alertSize,alertSize,Vector4.One);
            _driverAlertDrawnIdentity=alertDriver.IdentityKey;
            _driverAlertDrawnRect=(0,alertY,alertSize,alertSize);
        }
    }

    private void DrawDriverAiStrip(float w,float h)
    {
        if(!CompiledHudPanelVisible83("panel-driver-order-bar"))return;
        var(x,y,width,height,s)=DriverAiBounds(w,h);
        // The transparent strip begins at the inner edge of the left handle.
        // Its former64.2-unit start exposed a dark rectangle outside that edge.
        var stripLeft=DriverAiLeftHandle(w,h);
        float stripX=stripLeft.X+stripLeft.W,stripW=MathF.Max(0,x+width-stripX);
        _ui!.Rect(stripX,y,stripW,height,new Vector4(0,0,0,.32f));
        _ui.Rect(stripX,y+height-6*s,stripW,6*s,new Vector4(0,0,0,.30f));
        // U02: arrows move the content inside a clipped viewport. The strip
        // background, portrait and driving panel stay fixed; empty content
        // leaves the green marker at its home position and arrows harmless.
        var lh=DriverAiLeftHandle(w,h);
        float viewX=lh.X+lh.W,viewW=DriverOrdersViewportWidth(w,h);
        _driverOrdersViewportX=viewX;_driverOrdersViewportW=viewW;
        // (queue state and scroll geometry are retained for the arrow/U02 checks.)
        float maxScroll=DriverOrdersMaxScroll(viewW);
        float scroll=Math.Clamp(DriverOrderScrollPixels,0,maxScroll);
        _ui.BeginClip(viewX,y,viewW,height);
        DriverChipsDrawnLastFrame=0;
        _driverOrderDrawnChips.Clear();
        int remaining=0;
        if(ActiveUiDriver() is {} driver)
        {
            remaining=Math.Max(0,driver.Commands.Count-driver.Index);
            for(int i=0;i<remaining;i++)
            {
                var command=driver.Commands[driver.Index+i];
                float cx=viewX+(16+i*DriverOrderStep)*s-scroll;
                if(cx+DriverCommandIconSize*s<=viewX || cx>=viewX+viewW)continue;
                string? file=command.Icon;
                if(string.IsNullOrWhiteSpace(file)&&_commandCatalog.TryGetValue(command.Kuid,out var definition))file=definition.Icon;
                if(file is not null && Art(file) is {} commandIcon)
                {
                    _ui.Image(commandIcon,cx,y+height/2-DriverCommandIconSize*s/2,
                        DriverCommandIconSize*s,DriverCommandIconSize*s,Vector4.One);
                    _driverOrderDrawnChips[driver.Index+i]=(cx,DriverCommandIconSize*s);
                    DriverChipsDrawnLastFrame++;
                }
            }
        }
        if(Art("hud_ai_icons.png") is UiImage icons)
            _ui.ImageRegion(icons,viewX+(16+remaining*DriverOrderStep)*s-scroll,
                y+height/2-8*s,16*s,16*s,34,2,14,16,Vector4.One);
        // The accepted green marker has no hover/click flash overlay.
        _ui.EndClip();
        DrawDriverPortrait98(h);
        // Driver selection has no pointer glow. Script AlertIcon above remains
        // owned by the actual driver alert state, independently of pointer input.
        foreach(string id in new[]{"hud-orders","hud-orders-right"})
        {
            UiControl? c=_driverBackdropControls.Concat(_shellControls).FirstOrDefault(c=>c.Id==id);
            if(c is null || Art("hud_ai_icons.png") is not UiImage arrowIcons)continue;
            int sx=id=="hud-orders"?0:32;
            _ui!.ImageRegion(arrowIcons,c.X,c.Y,c.W,c.H,sx,49,32,79,Vector4.One);
        }
    }
}

