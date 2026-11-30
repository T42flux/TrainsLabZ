using OpenTK.Mathematics;
namespace TrainzLab.Engine;
public sealed partial class TrainzLabWindow
{
    // Scroll state stays with each existing source widget. This helper only joins
    // its real laid-out arrow controls to the fixed painted knob's logical rect.
    private (float X,float Y,float W,float H,float Top,float Travel) ScrollKnobGeometry88(string prefix,float value,float maximum)
    {
        var up=_shellControls.FirstOrDefault(c=>c.Id==prefix+"-scrollup");
        var down=_shellControls.FirstOrDefault(c=>c.Id==prefix+"-scrolldown");
        if(up is null||down is null)return(0,0,0,0,0,0);
        float top=up.Y+up.H,travel=MathF.Max(0,down.Y-top-up.H);
        return(up.X,top+travel*(maximum>0?Math.Clamp(value/maximum,0,1):0),up.W,up.H,top,travel);
    }
    private string QuickDriveListPrefix88=>_quickDriveTab switch
    {1=>"quick-consist",2=>"quick-newtrain",3=>"quick-driver",_=>"quick-command"};
    private int _quickDriveListPointer88=-1;
    private int PrimaryCaptureId88=>_pointerRouter.PrimaryPointerId>=0?_pointerRouter.PrimaryPointerId:
        _pointerRouter.PrimaryFrame87.FirstOrDefault(e=>e.Phase==PointerPhase.Down).PointerId;
    private bool WrongCapturePointer88(int captured)=>_pointerRouter.PrimaryPointerId>=0&&_pointerRouter.PrimaryPointerId!=captured;

    private bool _quickDriveNestedGesture88,_quickDriveNestedMoved88,_quickDriveNestedThumb88,_quickDriveNestedNames88;
    private int _quickDriveNestedPointer88=-1;
    private Vector2 _quickDriveNestedPress88;
    private float _quickDriveNestedScrollAt88,_quickDriveNestedGrab88,_quickDriveConsistListScroll88;
    private float QuickDriveNestedScroll88=>_quickDriveConsistListOpen111?_quickDriveConsistListScroll88:_quickDriveVehicleScroll111;
    private float QuickDriveNestedMaximum88
    {
        get
        {
            var r=QuickDriveNestedBounds111(ShellUiW,ShellUiH);
            float total=_quickDriveConsistListOpen111?QuickDriveConsistListNames111().Length*48f:QuickDriveVehicleRows111().Sum(row=>row.First?125f:86.4f);
            return MathF.Max(0,total-(r.H/r.S-265));
        }
    }
    private void SetQuickDriveNestedScroll88(float value)
    {
        value=Math.Clamp(value,0,QuickDriveNestedMaximum88);
        if(_quickDriveConsistListOpen111)_quickDriveConsistListScroll88=value;else _quickDriveVehicleScroll111=value;
        _uiPressedControl=_uiPressActivatedControl=null;
    }
    private bool HandleQuickDriveNestedListPointer88(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(_userConsistEditorOpen89){_quickDriveNestedGesture88=false;_quickDriveNestedPointer88=-1;return false;}
        if(!QuickDriveNestedOpen111||!_shellFocus||_pointerRouter.Cancelled||_shellSettingsOpen||SourceHelpOwnsInput78||
            _mobileTouch136.SuppressTap||(_quickDriveNestedGesture88&&_quickDriveNestedNames88!=_quickDriveConsistListOpen111))
        {_quickDriveNestedGesture88=false;_quickDriveNestedPointer88=-1;return false;}
        var b=QuickDriveNestedBounds111(ShellUiW,ShellUiH);float maximum=QuickDriveNestedMaximum88;
        var g=ScrollKnobGeometry88("quick-popup",QuickDriveNestedScroll88,maximum);
        bool body=point.X>=b.X+90*b.S&&point.X<b.X+b.W-90*b.S&&point.Y>=b.Y+185*b.S&&point.Y<b.Y+b.H-80*b.S;
        bool thumb=g.W>0&&point.X>=g.X&&point.X<g.X+g.W&&point.Y>=g.Y&&point.Y<g.Y+g.H;
        bool track=g.W>0&&point.X>=g.X&&point.X<g.X+g.W&&point.Y>=g.Top&&point.Y<g.Top+g.Travel+g.H;
        float wheel=MouseState.ScrollDelta.Y;
        if(!_shellClickConsumed&&maximum>0&&(body||track)&&wheel!=0&&float.IsFinite(wheel))
        {
            float step=_quickDriveConsistListOpen111?48f:86.4f;
            SetQuickDriveNestedScroll88(QuickDriveNestedScroll88-wheel*step);
            _shellClickConsumed=true;
        }
        if(pressed&&maximum>0&&(body||thumb||track))
        {
            if(hit?.Id is "quick-popup-scrollup" or "quick-popup-scrolldown")return false;
            _quickDriveNestedGesture88=true;_quickDriveNestedMoved88=false;_quickDriveNestedThumb88=thumb||track;
            _quickDriveNestedNames88=_quickDriveConsistListOpen111;_quickDriveNestedPointer88=PrimaryCaptureId88;
            _quickDriveNestedPress88=point;_quickDriveNestedScrollAt88=QuickDriveNestedScroll88;_quickDriveNestedGrab88=thumb?point.Y-g.Y:g.H*.5f;
            if(thumb||track)
            {
                if(!thumb)SetQuickDriveNestedScroll88((point.Y-_quickDriveNestedGrab88-g.Top)/MathF.Max(1,g.Travel)*maximum);
                _uiPressedControl=_uiPressActivatedControl=null;_shellClickConsumed=true;return true;
            }
        }
        if(!_quickDriveNestedGesture88)return false;
        if(WrongCapturePointer88(_quickDriveNestedPointer88))
        {_quickDriveNestedGesture88=false;_quickDriveNestedPointer88=-1;_uiPressedControl=_uiPressActivatedControl=null;return true;}
        _quickDriveNestedMoved88|=UiMovementExceedsTapSlop98(point,_quickDriveNestedPress88);
        bool consumed=_quickDriveNestedMoved88||_quickDriveNestedThumb88;
        if(consumed)
        {
            float value=_quickDriveNestedThumb88?(point.Y-_quickDriveNestedGrab88-g.Top)/MathF.Max(1,g.Travel)*maximum:
                _quickDriveNestedScrollAt88-(point.Y-_quickDriveNestedPress88.Y)/b.S;
            SetQuickDriveNestedScroll88(value);_shellClickConsumed=true;
        }
        if(!down){_quickDriveNestedGesture88=false;_quickDriveNestedPointer88=-1;}
        return consumed;
    }
    private void CancelListCaptures88()
    {
        ResetUiArrowRepeat93();
        CancelQuickDriveListGesture96();_quickDriveListPointer88=-1;
        _quickDriveNestedGesture88=false;_quickDriveNestedPointer88=-1;
        _browserListGesture78=null;_sessionBrowserGesture83=null;
        _achievementsDragPane78=null;_vehicleDetailsGesture78=false;
        _sourceMessagesCaptured78=false;_sourceMessagesPart78=-3;
        _railyardListCapture87=_railyardThumbCapture88=false;_railyardThumbPointer88=-1;
        _findScrollCapture93=false;_findScrollPointer93=-1;
        _uiPressedControl=_uiPressActivatedControl=null;
    }

    // Camera routing is separate from train/control keyboard ownership. Only
    // real modal/text editors capture the entire world; floating panels consume
    // their own rectangles and captured gestures.
    private bool DriverCameraKeyboardBlocked96 => ExceptionModal98 || DebugTyping || _shellSettingsOpen || _driverSettingsOpen ||
        DriverConfirmOpen || _driverSaveNameOpen || SourceHelpOwnsInput78 || GameplayAwardOwnsInput83 || QuickDriveDateOwnsText98 ||
        (DriverFindVisible98 && (_driverFindTyping||_driverFindTypeOpen93)) ||
        (_quickDriveOpen && !_quickDriveMinimized && (_quickDriveTipOpen || SelectDriverModalOpen)) ||
        _quickDriveTipOpen || QuickDriveNestedOpen111 || QuickDriveDeleteConfirmationOpen || QuickDrivePlacementOpen || _commandDragDriver78 is not null;
    private bool DriverWorldPointerBlocked96 => DriverWorldPointerBlockedAt96(null);
    private bool DriverWorldPointerBlockedAt96(Vector2? logicalPoint)
    {
        if(DriverCameraKeyboardBlocked96 || _findScrollCapture93 || QuickDriveWindowPointerCaptured83 || _quickDriveListGesture96 ||
            _driverRosterOpen || _driverCommandMenuOpen || AchievementsOwnsInput98)return true;
        var p=logicalPoint??UiPointer;
        if(UiControlAt(p) is not null)return true;
        bool Contains(float x,float y,float w,float h)=>p.X>=x&&p.X<x+w&&p.Y>=y&&p.Y<y+h;
        if(_quickDriveOpen&&!_quickDriveMinimized)
        {var r=CurrentQuickDriveDialogRect83(ShellUiW,ShellUiH);if(Contains(r.X,r.Y,r.W,r.H))return true;}
        if(DriverFindVisible98)
        {var r=FindBounds(ShellUiW,ShellUiH);if(Contains(r.X,r.Y,530.33f*r.S,364*r.S))return true;}
        if(_driverAuxWindow is not null)
        {float w=MathF.Min(620,ShellUiW-28),h=MathF.Min(420,ShellUiH-60);if(Contains((ShellUiW-w)/2,(ShellUiH-h)/2,w,h))return true;}
        // Source browser/detail body controls already include their complete
        // outer frame, so their ordinary hit owner blocks camera passthrough.
        return _sessionBrowserGesture83 is not null || _vehicleDetailsGesture78;
    }
    private bool _quickDriveListGesture96,_quickDriveListMoved96,_quickDriveListThumb96;
    private int _quickDriveListTab96;
    private Vector2 _quickDriveListPress96;
    private float _quickDriveListPressScroll96,_quickDriveListThumbOffset96;
    private bool QuickDriveListAvailable96=>_shellFocus&&_quickDriveOpen&&!_quickDriveMinimized&&!DriverCameraKeyboardBlocked96&&
        _shellState is ShellStateKind.Driver or ShellStateKind.Paused&&_quickDriveTab is >=1 and <=4;
    private float QuickDriveListScroll96=>_quickDriveTab switch
    {1=>_quickDriveConsistsScroll,2=>_quickDriveNewTrainScroll,3=>_quickDriveDriversScroll,_=>_quickDriveCommandsScroll};
    private float QuickDriveListMax96=>_quickDriveTab switch
    {
        1=>MathF.Max(0,BuildConsistPageRows().Sum(r=>r.H)-(QdCsListBottom-QdCsListTop)),
        2=>QuickDriveNewTrainMaxScroll(BuildQuickDriveNewTrainRows().Count),
        3=>MathF.Max(0,BuildDriverPageRows().Sum(r=>r.H)-(QdDrvListBottom-QdDrvListTop)),
        _=>MathF.Max(0,BuildCommandPageRows().Count*QdCmdRowPitch+QdCmdRowOffset-(QdCmdListBottom-QdCmdListTop)),
    };
    private void SetQuickDriveListScroll96(float scroll)
    {
        scroll=Math.Clamp(scroll,0,QuickDriveListMax96);
        switch(_quickDriveTab){case 1:_quickDriveConsistsScroll=scroll;break;case 2:_quickDriveNewTrainScroll=scroll;break;
            case 3:_quickDriveDriversScroll=scroll;break;case 4:_quickDriveCommandsScroll=scroll;break;}
        _uiPressedControl=_uiPressActivatedControl=null;
    }
    private void CancelQuickDriveListGesture96()
    {
        static bool ListControl(string? id)=>id is not null&&
            (id.StartsWith("quick-consist-",StringComparison.Ordinal)||id.StartsWith("quick-newtrain-",StringComparison.Ordinal)||
             id.StartsWith("quick-driver-",StringComparison.Ordinal)||id.StartsWith("quick-command-",StringComparison.Ordinal));
        bool pending=_quickDriveListGesture96||ListControl(_uiPressedControl)||ListControl(_uiPressActivatedControl);
        _quickDriveListGesture96=_quickDriveListMoved96=_quickDriveListThumb96=false;_quickDriveListPointer88=-1;
        if(pending)_uiPressedControl=_uiPressActivatedControl=null;
    }
    private bool HandleQuickDriveListPointer96(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(HandleQuickDriveNestedListPointer88(point,hit,pressed,down))return true;
        if(_pointerRouter.Cancelled||_mobileTouch136.SuppressTap||!QuickDriveListAvailable96||(_quickDriveListGesture96&&(_quickDriveListTab96!=_quickDriveTab||WrongCapturePointer88(_quickDriveListPointer88))))
        {CancelQuickDriveListGesture96();return false;}
        if(!_quickDriveListGesture96&&hit is not null&&!hit.Id.StartsWith("quick-",StringComparison.Ordinal))return false;
        var(x,y,s)=QuickDriveBounds(ShellUiW,ShellUiH);
        var geometry=ScrollKnobGeometry88(QuickDriveListPrefix88,QuickDriveListScroll96,QuickDriveListMax96);
        float top=geometry.Top-geometry.H,bottom=geometry.Top+geometry.Travel+2*geometry.H,size=geometry.H;
        float left=x+QdPageWellRect.X*s,right=geometry.X+geometry.W;
        bool inside=point.X>=left&&point.X<right&&point.Y>=top&&point.Y<bottom;
        float max=QuickDriveListMax96;
        if(!_shellClickConsumed&&MouseState.ScrollDelta.Y!=0&&inside&&max>0)
        {SetQuickDriveListScroll96(QuickDriveListScroll96-MouseState.ScrollDelta.Y*96);_shellClickConsumed=true;}
        if(pressed&&inside&&max>0)
        {
            // Arrow callbacks remain normal taps; defer row activation until
            // release, cancelling it only once a genuine list drag has begun.
            if(hit?.Id.EndsWith("scrollup",StringComparison.Ordinal)==true||hit?.Id.EndsWith("scrolldown",StringComparison.Ordinal)==true)return false;
            float knob=geometry.Y;_quickDriveListPointer88=PrimaryCaptureId88;
            _quickDriveListGesture96=true;_quickDriveListTab96=_quickDriveTab;_quickDriveListMoved96=false;
            _quickDriveListPress96=point;_quickDriveListPressScroll96=QuickDriveListScroll96;
            bool thumb=point.X>=geometry.X&&point.X<geometry.X+geometry.W&&point.Y>=knob&&point.Y<knob+size;
            bool track=point.X>=geometry.X&&point.X<geometry.X+geometry.W&&point.Y>=geometry.Top&&point.Y<geometry.Top+geometry.Travel+geometry.H;
            _quickDriveListThumb96=thumb||track;
            _quickDriveListThumbOffset96=thumb?point.Y-knob:size*.5f;
            if(_quickDriveListThumb96)
            {
                if(!thumb)SetQuickDriveListScroll96((point.Y-_quickDriveListThumbOffset96-geometry.Top)/MathF.Max(1,geometry.Travel)*max);
                _uiPressedControl=_uiPressActivatedControl=null;_shellClickConsumed=true;return true;
            }
        }
        if(!_quickDriveListGesture96)return false;
        _quickDriveListMoved96|=UiMovementExceedsTapSlop98(point,_quickDriveListPress96);
        bool consumed=_quickDriveListThumb96||_quickDriveListMoved96;
        if(consumed)
        {
            float scroll=_quickDriveListThumb96?(point.Y-_quickDriveListThumbOffset96-geometry.Top)/MathF.Max(1,geometry.Travel)*max:
                _quickDriveListPressScroll96-(point.Y-_quickDriveListPress96.Y)/s;
            SetQuickDriveListScroll96(scroll);_shellClickConsumed=true;
        }
        if(!down){_quickDriveListGesture96=false;_quickDriveListPointer88=-1;}
        return consumed;
    }
}
