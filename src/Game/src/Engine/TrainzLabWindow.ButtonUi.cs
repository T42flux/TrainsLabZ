using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private string? _uiPressedControl;
    private string? _uiPressActivatedControl;
    private string? _driverToolbarRelease98;
    private Vector2? _uiFixturePointer;
    private bool? _uiFixtureDown;
    // AVD-5: the one pointer path. Fixture overrides stay first (legacy scenarios
    // drive HandleUiPointer directly); otherwise the router's primary pointer is the
    // mouse/touch state in UI units.
    private Vector2 UiPointer => _uiFixturePointer ?? _pointerRouter.UiPixel(_ui!.Scale);
    private bool UiPointerDown => _uiFixtureDown ?? _pointerRouter.Down;
    private UiControl? UiControlAt(Vector2 point) => _shellControls.LastOrDefault(c =>
        point.X>=c.X && point.X<c.X+c.W && point.Y>=c.Y && point.Y<c.Y+c.H&&BrowserControlAllowsPoint78(c,point));
    private uint UiPointerState(UiControl c)=>NativeUiRadioFeedback.PointerState(c.Enabled,
        ReferenceEquals(UiControlAt(UiPointer),c)&&(!_pointerRouter.IsTouch||UiPointerDown),(_uiPressedControl==c.Id
#if TRAINZLAB_SURVEYOR_90S1
        ||_shellState==ShellStateKind.Surveyor&&(_surveyorHostCapture90==c.Id||_surveyorToolFeedback98==c.Id)
#endif
        )&&UiPointerDown);
    private bool UiHover(UiControl c)=>(UiPointerState(c)&1)!=0;
    private bool UiDown(UiControl c)=>(UiPointerState(c)&2)!=0;
    private readonly Dictionary<string,NativeUiRadioFeedback> _uiRadioFeedbackDrawn=new();
    private NativeUiButtonFeedback UiButtonFeedback(UiControl c,bool? selected=null)
        =>new(c.Enabled,UiPointerState(c),selected??c.Selected);
    private sealed record UiButtonPaint(NativeUiButtonFeedback State,string Skin,int Column=0,int Row=0);
    // Recorded only by real paint consumers, so normal input checks can verify
    // the chosen asset/cell after a rendered frame instead of only testing flags.
    private readonly Dictionary<string,UiButtonPaint> _uiButtonPaintDrawn=new();
    private void RecordUiButtonPaint(UiControl? c,NativeUiButtonFeedback state,string skin,int column=0,int row=0)
    {if(c is not null)_uiButtonPaintDrawn[c.Id]=new(state,skin,column,row);}

    private bool DrawNativeToolbarRadio(UiControl c)
    {
        if(c.Id is not ("hud-camera" or "hud-tools" or "hud-quickdrive" or "hud-help" or "browser-help") || c.Icon is null)return false;
        string file=Path.GetFileName(c.Icon.Path);
        // Base.ja texture-group configs1115..1119/1104/1120 use the same
        // icon for0/1/2. QuickDrive1185 alone maps frame1 to user_rules_on;
        // its source frame2 remains user_rules. All groups set additive105.
        uint pointer=UiPointerState(c);
        if (_driverToolbarRelease98 == c.Id)
        {
            // ANG1 IRadio::Input 0x699458 sets the pointer bit on release.
            // Touch has no subsequent hover, so retain it for this paint.
            _driverToolbarRelease98 = null;
            pointer |= 1;
        }
        var paint=NativeUiRadioFeedback.Evaluate(c.Enabled,UiDown(c),pointer,true);
        _uiRadioFeedbackDrawn[c.Id]=paint;
        // Genuine DlgMenuBar::MenuBarHelpButton6261 uses properties_but
        // off/on and a separate64px white buttonglow for authored frame2.
        string selected=c.Id switch{
            "hud-quickdrive"=>"hud_source_kuid2_401543_1185_127_user_rules_on.png",
            "hud-help" or "browser-help"=>"hud_native_help6261_frame1.png",_=>file};
        string overlay=c.Id is "hud-help" or "browser-help"?"hud_native_help6261_frame2.png":file;
        string baseFile=paint.BaseFrame==1?selected:file;
        var tint=new Vector4(paint.Grey,paint.Grey,paint.Grey,1);
        if(paint.BaseAdditive&&Art(baseFile) is {} baseImage)_ui!.ImageAdditive(baseImage,c.X,c.Y,c.W,c.H,tint);
        else DriverImage(baseFile,c.X,c.Y,c.W,c.H,tint);
        // The message deadline shares this source frame2. Its painter below
        // combines hover and blink, avoiding two feedback passes on one icon.
        bool messageBlink=c.Id=="hud-tools"&&_driverMessageBlink.Active(DriverMessageClock);
        if(paint.HoverFrame&&!messageBlink&&(c.Id!="hud-quickdrive"||!UiPointerDown)&&Art(overlay) is {} image)
        {
            if(paint.Additive)_ui!.ImageAdditive(image,c.X,c.Y,c.W,c.H,Vector4.One);
            else _ui!.Image(image,c.X,c.Y,c.W,c.H,Vector4.One);
        }
        return true;
    }

    // The native HTML maps off-over to *_over and off-down-over to *_on.
    // Toolbar pause_on is a different glyph (play), not a hover texture.
    private string? UiSpriteFile(UiControl c)
    {
        if(c.Icon is null)return null;
        string file=Path.GetFileName(c.Icon.Path);
        if(!c.Enabled || !c.SpriteStates)return file;
        string stem=file.EndsWith("_off.png")?file[..^8]:file.EndsWith("_on.png")?file[..^7]:file[..^4];
        string? state=UiDown(c)?(c.Selected?"off":"on"):UiHover(c)?"over":c.Selected?"on":null;
        return state is not null && Art(stem+"_"+state+".png") is not null?stem+"_"+state+".png":file;
    }
    // Captured original pause IRadio has102=1,103=0,104=0,105=1.
    //69b364 previews the opposite base while held; its white additive frame2
    // and persistent pause pulse remain separate passes. No input is changed.
    private bool DrawNativePauseRadio83(UiControl c)
    {
        if(c.Id!="driver-pause" || c.Icon is null)return false;
        bool paused=_shellState==ShellStateKind.Paused;
        uint pointer=UiPointerState(c);
        var paint=NativeUiRadioFeedback.Evaluate(c.Enabled,
            paused^((pointer&2)!=0),pointer,true);
        _uiRadioFeedbackDrawn[c.Id]=paint;
        string file=paint.BaseFrame==1?"hud_pause_on.png":"hud_pause_off.png";
        var tint=new Vector4(paint.Grey,paint.Grey,paint.Grey,1);
        if(paint.BaseAdditive && Art(file) is {} disabled)
            _ui!.ImageAdditive(disabled,c.X,c.Y,c.W,c.H,tint);
        else DriverImage(file,c.X,c.Y,c.W,c.H,tint);
        if(paint.HoverFrame && Art("hud_buttonglow.png") is {} hover)
            _ui!.ImageAdditive(hover,c.X,c.Y,c.W,c.H,Vector4.One);
        if(paused && Art("hud_buttonglow.png") is {} pulse)
            _ui!.ImageAdditive(pulse,c.X,c.Y,c.W,c.H,
                new Vector4(1,1,1,CurrentPauseGlowAlpha()));
        return true;
    }

    private void DrawUiSprite(UiControl c)
    {
        if(DrawNativeToolbarRadio(c) || DrawNativePauseRadio83(c))return;
        // Both original free-camera buttons are cells in the shipped touch-interface-2
        // atlas (kuid 30501 12021): move (0,0), rotate (64,0), selected ring (0,64).
        // Never stretch the whole 128px atlas into a button.
        if(c.Id is "hud-free-move" or "hud-free-look" && Art(FreeCameraButtonAtlasAsset) is {} touch)
        {
            var (sx, sy) = FreeCameraButtonAtlasRegion(c.Id);
            _ui!.ImageRegion(touch, c.X, c.Y, c.W, c.H, sx, sy,
                FreeCameraButtonAtlasCell, FreeCameraButtonAtlasCell,
                UiDown(c) ? new Vector4(.75f, .75f, .75f, 1) : Vector4.One);
            if(c.Selected)
            {
                // Five original mobile frames independently fit one full-size
                // authored ring. A second inset copy widens/brightens the rim;
                // it is not another source state or a press animation.
                _ui!.ImageRegion(touch, c.X, c.Y, c.W, c.H, 0, FreeCameraButtonRingY,
                    FreeCameraButtonAtlasCell, FreeCameraButtonAtlasCell,
                    new Vector4(1f, 1f, 1f, UiDown(c) ? .9f : FreeCameraSelectedRingAlpha));
            }
            else if(UiHover(c))
                _ui!.ImageRegion(touch, c.X, c.Y, c.W, c.H, 0, FreeCameraButtonRingY,
                    FreeCameraButtonAtlasCell, FreeCameraButtonAtlasCell,
                    new Vector4(1f, 1f, 1f, FreeCameraHoverRingAlpha));
            return;
        }
        string? file=UiSpriteFile(c);
        if(file is null)return;
        DriverImage(file,c.X,c.Y,c.W,c.H,c.Enabled?Vector4.One:new Vector4(1f,1f,1f,.4f)); // build97: original faded disabled button
        if(c.Id=="driver-pause" && _shellState==ShellStateKind.Paused)
        {
            // Internal-1:6403 registers pause_off, pause_on, buttonglow and no
            // fourth frame (5a8c80). The actual IRadio painter falls back to
            // frame2 and adds it with white RGB, native alpha and SRC_ALPHA,ONE.
            if(Art("hud_buttonglow.png") is {} glow)
                _ui!.ImageAdditive(glow,c.X,c.Y,c.W,c.H,
                    new Vector4(1,1,1,CurrentPauseGlowAlpha()));
            return;
        }
        // Keep the authored sprite states for QuickDrive without generic glow.
        if(c.Id.StartsWith("quick-",StringComparison.Ordinal))return;
        string original=Path.GetFileName(c.Icon!.Path);
        bool nativeOver=original.EndsWith("_off.png") && Art(original.Replace("_off.png","_over.png")) is not null && c.SpriteStates;
        if(c.Enabled && (UiHover(c)||c.Selected) && (!nativeOver || !c.SpriteStates))
            DriverImage("hud_buttonglow.png",c.X,c.Y,c.W,c.H,new Vector4(1,1,.75f,UiDown(c)?.8f:.55f));
    }
    private void DrawUiRowState(UiControl c)
    {
        var state=UiButtonFeedback(c);
        RecordUiButtonPaint(c,state,"hud_elements.png");
        if(!state.Highlighted&&!(c.Enabled&&FlashMenuRow98(c.Id)))return;
        SkinSlice("hud_elements.png",c.X,c.Y,c.W,c.H,0,0,128,18,5,5,5,5);
        if(state.Pressed)_ui!.Rect(c.X+2,c.Y+2,c.W-4,c.H-4,new Vector4(0,0,0,.3f));
    }
    private void DrawUiDialogSprite(string id,string file,float x,float y,float size)
    {
        UiControl? c=_shellControls.FirstOrDefault(c=>c.Id==id);
        string on=file.Replace("_off.png","_on.png");
        DriverImage(c is not null && UiHover(c) && Art(on) is not null?on:file,x,y,size,size);
        if(c is not null && UiDown(c))_ui!.Rect(x,y,size,size,new Vector4(0,0,0,.16f));
    }
    private void DrawUiAtlasButton(string id,float x,float y,float size,int sy)
    {
        if(Art("hud_standard-dialog.png") is not UiImage atlas)return;
        UiControl? c=_shellControls.FirstOrDefault(c=>c.Id==id);
        var state=c is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(c);
        int sx=state.StandardColumn;
        _ui!.ImageRegion(atlas,x,y,size,size,sx,sy,25,25,Vector4.One);
        RecordUiButtonPaint(c,state,"hud_standard-dialog.png",sx,sy);
    }
    private bool DismissToolbarOutside(string? id)
    {
        if(_shellSettingsOpen||_browserDeleteConfirm||DriverConfirmOpen||_driverSaveNameOpen||
            SourceHelpOwnsInput78||AchievementsOwnsInput98||IsRestoreControl98(id))return false;

        if(_shellState==ShellStateKind.Loading)
        {
            if(id is "loading-menu" or "loading-help")return false;
            if(_browserPopup&&id!="loading-exit"){_browserPopup=false;return true;}
            if(_driverHelpOpen&&id?.StartsWith("hud-help-",StringComparison.Ordinal)!=true)
            {_driverHelpOpen=false;return true;}
            return false;
        }
        if(BrowserPage)
        {
            if(id is "browser-menu" or "browser-help")return false;
            if(_browserPopup && id is not ("main-settings" or "main-achievements" or "main-exit" or "main-port-settings"))
            {
                _browserPopup=false;
                return true;
            }
            if(_driverHelpOpen && id?.StartsWith("hud-help-",StringComparison.Ordinal)!=true)
            {
                _driverHelpOpen=false;
                return true;
            }
            return false;
        }

        if(_shellState is not (ShellStateKind.Driver or ShellStateKind.Paused)||
            (!_driverMenuOpen&&!_driverCameraOpen&&!_quickDriveMenuOpen&&!_driverToolsOpen&&!_driverHelpOpen))
            return false;
        if(id is "hud-menu" or "hud-camera" or "hud-quickdrive" or "hud-tools" or "hud-help")return false;
        if(_driverMenuOpen&&id is ("overlay-main-block92" or "hud-options" or "hud-achievements" or
            "hud-menu-save" or "hud-find" or "hud-exit-driver"))return false;
        if(_driverCameraOpen&&id?.StartsWith("hud-view-",StringComparison.Ordinal)==true)return false;
        if(_quickDriveMenuOpen&&id is ("quickdrive-menu-entry" or "quickdrive-restore"))return false;
        if(_driverToolsOpen&&id?.StartsWith("tools-",StringComparison.Ordinal)==true)return false;
        if(_driverHelpOpen&&id?.StartsWith("hud-help-",StringComparison.Ordinal)==true)return false;
        CloseDriverToolbarMenus();
        return true;
    }

    private void CancelUiPointerCaptures98()
    {
        _driverTrainPick=null;
        _quickDriveRoutePick=null;
        _junctionTap.Cancel();
        _turntableTapSide=0;
        _driverDccDragging=false;
        CancelDriverMapPointer98();
        _driverToolbarRelease98=null;
        _uiPressedControl=_uiPressActivatedControl=null;
        ResetUiArrowRepeat93();
        _browserListGesture78=null;
        _railyardListCapture87=_railyardThumbCapture88=false;
        _railyardThumbPointer88=-1;
        CancelQuickDriveTrackPointer88();
        CancelQuickDriveWindowGesture83();
        _previewDrag88.Cancel();
        _environmentSlider921=null;
        CancelSettingsSliderCapture98();
        _settingsEditorPointer=null;
        CancelSessionBrowserGesture98();
        CancelCommodityVehiclePress98();
        CancelSourceCommandPointer98();
        _achievementsDragPane78=null;
        _sourceHelpPointer78=false;
        _browserDescriptionGesture78=false;
    }

    // UI pointer points are in canvas units; the router's threshold is in drawable pixels.
    private bool UiMovementExceedsTapSlop98(Vector2 point,Vector2 anchor)
        => (point-anchor).Length * MathF.Max(.1f,_ui?.Scale??1f) > PointerRouter.JunctionTapSlopPixels;

    private void HandleUiPointer(Vector2 point,bool pressed,bool down)
    {
        if(pressed||_pointerRouter.Cancelled||!_shellFocus)
            _driverToolbarRelease98 = null;
        if(_pointerRouter.Cancelled||!_shellFocus)
        {
            if(_cabAccessOpen89||_cabAccessCapture89)ReleaseCabControlPointer89();
            CancelUiPointerCaptures98();
            CancelMobileTouchCapture136();
            return;
        }
        if(HandleDriverDccCapture98(pressed,down))return;
        if(pressed){_uiPressActivatedControl=null;ResetUiArrowRepeat93();}
        else ValidateUiArrowLease93();
        UiControl? hit=UiControlAt(point);
        if(pressed && hit is { Id: "hud-train" or "hud-driver" } &&
            ((hit.Id=="hud-train" && point.Y<=hit.Y) || !CanToggleDriverRoster98()))
            hit=null;
        // An overlay can consume the release before the Map handler sees it.
        if (_mapDragging && !down && (hit is not null ||
            _mapDragTouch98 && DriverWorldPointerBlockedAt96(point)))
            CancelDriverMapPointer98();
        if(SurveyorShellOverlay98&&hit is null)
        {
            if(SettingsSliderCaptured98&&HandleSettingsSliderPointer(point,null,pressed,down))return;
            _uiPressedControl=_uiPressActivatedControl=null;
            _shellClickConsumed=true;
            return;
        }
        if(pressed&&DismissToolbarOutside(hit?.Id))
        {
            _uiPressedControl=null;
            _driverTrainPick=null;
            _quickDriveRoutePick=null;
            _junctionTap.Cancel();
            _turntableTapSide=0;
            CancelFreeCameraGesture();
            _shellClickConsumed=true;
            return;
        }
        if(HandleQuickDriveDatePointer98(point,hit,pressed))return;
        if(ContinuousMapUsesPlanarInput93&&hit is null)
        {HandleDriverMapPointer(point,null,pressed,down);_shellClickConsumed=true;return;}
        if(HandleEnvironmentPointer921(point,hit,pressed,down))return;
        bool cabAccessUi89=_cabAccessOpen89;
        if(HandleCabAccessPointer89(point,hit,pressed,down))return;
        if(!cabAccessUi89)
        {
        if(HandleRailyardPreviewPointer88(point,hit,pressed,down))return;
        // Higher windows retire an in-progress QuickDrive title capture before
        // an early-returning handler consumes the new pointer sample.
        bool quickDriveCovered83=DriverConfirmOpen||_driverSaveNameOpen||_shellSettingsOpen||SourceHelpOwnsInput78||
            SessionBrowserOwnsInput83||AchievementsOwnsInput98||_vehicleDetails78 is not null||
            _commandDragDriver78 is not null||_driverCommandMenuOpen||_driverRosterOpen||
            _driverMenuOpen||_driverCameraOpen||_driverToolsOpen||_driverHelpOpen;
        if(quickDriveCovered83){CancelQuickDriveTrackPointer88();CancelQuickDriveWindowGesture83();CancelQuickDriveListGesture96();}
        else if(QuickDriveWindowPointerCaptured83&&HandleQuickDriveWindowPointer83(point,hit,pressed,down))return;
        if(!quickDriveCovered83&&HandleQuickDriveListPointer96(point,hit,pressed,down))return;
        if(HandleSourceCommandDragPointer78(point,hit,pressed,down))return;
        if(HandleSettingsSliderPointer(point,hit,pressed,down))return;
        if(HandleSourceHelpPointer78(point,hit,pressed,down))return;
        if(HandleSourceSessionBrowserPointer83(point,hit,pressed,down))return;
        if(HandleSourceAchievementsPointer78(point,hit,pressed,down))return;
        if(HandleSourceVehicleDetailsPointer78(point,hit,pressed,down))return;
        if(HandleBrowserDescriptionPointer78(point,hit,pressed,down))return;
        if(HandleFindScrollbarPointer93(point,hit,pressed,down))return;
        if(HandleBrowserListPointer78(point,hit,pressed,down))return;
        if (HandleImportedContentPointer98(point, hit, pressed, down)) return;
        if(HandleRailyardListPointer87(point,hit,pressed,down))return;
        if(HandleSourceCommandPointer78(point,hit,pressed,down))return;
        if(HandleSourceResourceWorldPointer83(point,hit,pressed,down))return;
        if(HandleCommodityPickerPointer78(point,hit,pressed,down))return;
        if(HandleSourceMessagesPointer78(point,hit,pressed,down))return;
        if(!quickDriveCovered83&&HandleQuickDriveWindowPointer83(point,hit,pressed,down))return;
        if(HandleDriverMapPointer(point,hit,pressed,down))return;
        if(HandleQuickDrivePlacementPointer(point,hit is not null,pressed,down))return;
        if(HandleCabControlPointer(point,hit,pressed,down))return;
        PointerRevealJunction97f9(point,hit,pressed,down); // build97-fix9: a finger on a hidden junction shows it
        if(HandleMobileFreePointer87(point,hit,pressed,down))return;
        }
        if(pressed && _driverRosterOpen &&
            (hit is null || !(hit.Id.StartsWith("driver-roster-",StringComparison.Ordinal) ||
                              hit.Id is "hud-driver" or "hud-train")))
        {
            _driverRosterOpen=false;_uiPressedControl=null;_junctionTap.Cancel();
            _shellClickConsumed=true;
            return;
        }
        if(pressed && _driverCommandMenuOpen &&
            (hit is null || !(hit.Id.StartsWith("cmd-menu-",StringComparison.Ordinal) ||
                              hit.Id.StartsWith("cmd-sub-",StringComparison.Ordinal))))
        {
            CloseDriverCommandMenu();_uiPressedControl=null;_junctionTap.Cancel();
            _shellClickConsumed=true;
            return; // dismissing a popup cannot also throw a point or operate the train
        }
        if(pressed)
        {
            _driverTrainPick=null;
            _quickDriveRoutePick=null;
            _junctionTap.Cancel();_turntableTapSide=0;
            _uiPressedControl=hit?.Id;
            if(hit is not null)
            {
                _shellClickConsumed=true;
                if(hit.Id=="hud-dcc"){ShellDispatchClick(hit,point);_uiPressedControl=null;}
                // Original portrait 0x44aaf4 and calendar 0x6c9ba0 act on press.
                else if(hit.Enabled&&(hit.Id is "hud-orders" or "hud-orders-right" or "hud-train" or "hud-driver"||
                    hit.Id.StartsWith("env-date-d",StringComparison.Ordinal)))
                {
                    // Genuine665b28 flags1 requests on press. Retain the
                    // normal held feedback owner, but never activate twice
                    // when this same press is released.
                    _uiPressActivatedControl=hit.Id;ShellDispatchClick(hit,point);
                }
            }
            else if(TurntableArrowAt(point)!=0)
            {
                // fix4: tap a turntable arrow to turn the deck.
                _turntableTapSide=TurntableArrowAt(point);_turntableTapStart=point;
                _uiPressedControl=null;CancelFreeCameraGesture();_shellClickConsumed=true;
            }
            else if(JunctionArrowAt(point) is {} arrow)
            {
                _junctionTap.Begin(arrow,point);
                _uiPressedControl=null;
            }
            else if(!DriverWorldPointerBlocked96&&TryPickNativeRouteTarget(point*(_ui?.Scale??1f),out var routeTarget,out var routeCar))
            {
                _quickDriveRoutePick=routeTarget;_quickDriveRoutePickKey=routeCar;_driverTrainPickPress=point;
                CancelFreeCameraGesture();_shellClickConsumed=true;
            }
            else if(!DriverWorldPointerBlocked96 && TryPickDriverTrain(point*(_ui?.Scale??1f),out Train? train))
            {
                _driverTrainPick=train;_driverTrainPickVehicleKey=_driverTrainPickedVehicleKey;_driverTrainPickPress=point;
                CancelFreeCameraGesture();_shellClickConsumed=true;
            }
            else _junctionTap.Cancel();
        }
        if(_quickDriveRoutePick is{} routePicked)
        {
            _shellClickConsumed=true;
            if(UiMovementExceedsTapSlop98(point,_driverTrainPickPress))_quickDriveRoutePick=null;
            else if(!down)
            {
                _quickDriveRoutePick=null;
                if(TryPickNativeRouteTarget(point*(_ui?.Scale??1f),out var released,out _)&&released is not null&&
                    ReferenceEquals(routePicked.World,released.World)&&ReferenceEquals(routePicked.Manager,released.Manager))
                {
                    SelectPickedCarCamera89(()=>SelectQuickDriveRouteTarget(routePicked),_quickDriveRoutePickKey);
                }
            }
            return;
        }
        if(_driverTrainPick is {} picked)
        {
            _shellClickConsumed=true;
            if(UiMovementExceedsTapSlop98(point,_driverTrainPickPress))_driverTrainPick=null;
            else if(!down)
            {
                _driverTrainPick=null;
                if(TryPickDriverTrain(point*(_ui?.Scale??1f),out Train? released) && ReferenceEquals(picked,released))
                {
                    // The actual picked physical key is the desired camera car.
                    // Preserve the existing exterior orbit while current slides.
                    SelectPickedCarCamera89(()=>SelectActiveTrain(_sim!.Trains.IndexOf(picked),_driverTrainPickVehicleKey),_driverTrainPickVehicleKey);
                }
            }
            return;
        }
        _junctionTap.Move(point);
        if(!down && _junctionTap.HasPending98 &&
            _junctionTap.Release(hit is null ? JunctionArrowAt(point) : null,point) is {} tapped)
        { ActivateJunctionArrow(tapped);_shellClickConsumed=true; }
        if(_turntableTapSide!=0)
        {
            _shellClickConsumed=true;
            if(UiMovementExceedsTapSlop98(point,_turntableTapStart))_turntableTapSide=0;
            else if(!down)
            {
                int side=_turntableTapSide;_turntableTapSide=0;
                if(TurntableArrowAt(point)==side)ActivateTurntableArrow(side);
            }
        }
        if(_uiPressedControl is null)return;
        _shellClickConsumed=true;
        if(down){RepeatUiArrow93(hit,point);return;}
        ResetUiArrowRepeat93();
        string id=_uiPressedControl;_uiPressedControl=null;
        bool pressActivated=_uiPressActivatedControl==id;_uiPressActivatedControl=null;
        if(!pressActivated&&hit?.Id==id)
        {
            if (_pointerRouter.IsTouch && hit.Enabled && hit.OnClick is not null && id is "hud-camera" or "hud-tools")
                _driverToolbarRelease98 = id;
            ShellDispatchClick(hit,point);
        }
    }
}
