using OpenTK.Mathematics;
namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly PreviewDrag88 _previewDrag88=new();
    private bool HandleRailyardPreviewPointer88(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(_shellState!=ShellStateKind.Railyard||_railyardPreview is null||!_shellFocus||
            !_pointerRouter.IsTouch||_pointerRouter.Cancelled||_shellSettingsOpen||SourceHelpOwnsInput78||
            _mobileTouch136.SuppressTap)
        {_previewDrag88.Cancel();return false;}
        float w=ShellUiW,h=ShellUiH;
        float d=MobileRailyardActive87?MobileRailyardGeometry87(w,h).D:w/3020f*2.4f;
        bool eligible=hit is null&&point.Y>=76*d&&point.Y<h-100*d&&!RailyardWheelOverPanel98(point,w,h);
        bool consumed=_previewDrag88.Accept(_railyardPreview,eligible,pressed,down,
            _pointerRouter.Pixel.X,ClientSize.X,_railyardPreview.Rotate);
        if(consumed){_uiPressedControl=_uiPressActivatedControl=null;_shellClickConsumed=true;}
        return consumed;
    }
}
