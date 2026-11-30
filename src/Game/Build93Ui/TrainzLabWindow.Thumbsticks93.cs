#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Platform;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly DualThumbstick93 _uiThumbsticks93=new();
    private (int W,int H)? _uiThumbstickViewport93;
    private (Vector2 Move,Vector2 Look,float Radius)? _uiThumbstickLeaseBounds93;
    private ThumbstickRect93[] _uiThumbstickObstacles93=[];
    private void BindUiThumbstickProducer93()
    {
        _surveyorThumbstickProducer93=ReadUiThumbsticks93;
        _cancelSurveyorThumbsticks93=()=>{_uiThumbsticks93.Cancel();_svSticks98.Reset();};
    }
    private bool UiThumbsticksAllowed93=>EditorCompassOwner93&&(SurveyorOriginalActive93||ReadAppliedSurveyorThumbsticks93())&&_shellFocus&&
        !_pointerRouter.Cancelled&&!_shellSettingsOpen&&!_driverSettingsOpen&&!_surveyorDiscard90&&
        !_svMenuOpen93&&!AchievementsOwnsInput98&&
        !_surveyorNavigationHelp93&&!SourceHelpOwnsInput78&&!_surveyorPointer90&&_surveyorHostCapture90 is null&&
        _surveyorDesktop90 is{ModalOpen:false,TextEntryActive90:false,KeywordPane98:false}; // Build 98: not under the search pane
    private (Vector2 Move,Vector2 Look) ReadUiThumbsticks93()
    {
        if(!UiThumbsticksAllowed93){_uiThumbsticks93.Cancel();return default;}
        return(_uiThumbsticks93.Move,_uiThumbsticks93.Look);
    }
    private (Vector2 Move,Vector2 Look,float Radius) UiThumbstickBounds93()
    {
        if(_ui is null||_surveyorDesktop90 is null)return default;
        if(SurveyorOriginalActive93)return SurveyorOriginalPadBounds93();
        float width=ShellUiW,height=ShellUiH;
        var scene=_surveyorDesktop90.NavigationSceneBounds93(width,height);
        float radius=Math.Clamp(MathF.Min(width,height)*.09f,32,90);
        if(_uiThumbstickObstacles93.Length<_shellControls.Count)Array.Resize(ref _uiThumbstickObstacles93,Math.Max(32,_shellControls.Count));
        for(int i=0;i<_shellControls.Count;i++){var c=_shellControls[i];_uiThumbstickObstacles93[i]=new(c.X,c.Y,c.W,c.H);}
        var layout=ThumbstickPlacement93.Place(new(scene.X,scene.Y,scene.W,scene.H),_uiThumbstickObstacles93.AsSpan(0,_shellControls.Count),radius);
        return(layout.Move,layout.Look,layout.Radius);
    }
    // Root calls before Surveyor host pointer dispatch, once after router frame
    // publication. Return true prevents editor placement/selection with that drag.
    private bool ProcessUiThumbsticks93()
    {
        if(ProcessSurveyorAnalog98()){_uiThumbsticks93.Cancel();return true;}
        if(!UiThumbsticksAllowed93){_uiThumbsticks93.Cancel();return false;}
        var viewport=(ClientSize.X,ClientSize.Y);
        var bounds=UiThumbstickBounds93();bool held=_uiThumbsticks93.Held;
        bool changed=_uiThumbstickViewport93 is{}old&&old!=viewport||
            _uiThumbstickLeaseBounds93 is{}previous&&previous!=bounds;
        _uiThumbstickViewport93=viewport;_uiThumbstickLeaseBounds93=bounds;
        if(changed||bounds.Radius<=0)_uiThumbsticks93.Cancel();
        if(bounds.Radius<=0||changed&&held)return held;
        bool consumed=_uiThumbsticks93.Held;
        foreach(var sample in _pointerRouter.TouchFrame136)
        {
            if(sample.Phase==PlatformPointerPhase.Cancel){consumed|=_uiThumbsticks93.Held;_uiThumbsticks93.Cancel();continue;}
            Vector2 point=new Vector2(sample.X,sample.Y)/MathF.Max(.1f,_ui!.Scale);
            bool starts=sample.Phase==PlatformPointerPhase.Down&&UiControlAt(point)is null;
            consumed|=_uiThumbsticks93.Accept(sample.PointerId,point,starts,sample.Phase==PlatformPointerPhase.Up,bounds.Move,bounds.Look,bounds.Radius);
        }
        if(!_pointerRouter.IsTouch)
        {
            Vector2 point=UiPointer;
            consumed|=_uiThumbsticks93.Accept(int.MinValue,point,_pointerRouter.Pressed&&UiControlAt(point)is null,!_pointerRouter.Down,bounds.Move,bounds.Look,bounds.Radius);
        }
        if(consumed){_shellClickConsumed=true;_uiPressedControl=_uiPressActivatedControl=null;}
        return consumed;
    }
    private void DrawUiThumbsticks93()
    {
        if(SurveyorOriginalActive93)
        {
            // Dialogs already composite camera controls underneath their frame.
            if(_svDialog96 is null){DrawSurveyorOriginalPads93();DrawSurveyorAnalog98();}
            return;
        }
        if(!UiThumbsticksAllowed93)return;var b=UiThumbstickBounds93();if(b.Radius<=0)return;var axes=ReadUiThumbsticks93();
        // Existing original camera-pad atlas; geometry is explicitly a port
        // thumbstick adapter until actual original viewport comparison is made.
        Pad(b.Move,new(axes.Move.X,-axes.Move.Y),0);Pad(b.Look,axes.Look,64);
        void Pad(Vector2 centre,Vector2 axis,int cell)
        {
            if(Art(FreeCameraButtonAtlasAsset)is not{}atlas)return;
            float r=b.Radius;_ui!.ImageRegion(atlas,centre.X-r,centre.Y-r,r*2,r*2,cell,0,64,64,new Vector4(1,1,1,.65f));
            Vector2 knob=centre+axis*r*.55f;float size=r*.7f;
            _ui.ImageRegion(atlas,knob.X-size/2,knob.Y-size/2,size,size,0,64,64,64,Vector4.One);
        }
    }
}
#endif
