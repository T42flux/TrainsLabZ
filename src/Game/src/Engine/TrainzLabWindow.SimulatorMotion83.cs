using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private NativeGameplayMenuMotion83[]? _simulatorMenuMotion83;
    private Action? _simulatorMenuActivate83;
    private int _simulatorMenuSelected83=-1;
    private readonly Dictionary<int,(float X,float Y,float W,float H,float Opacity,float FrameOpacity)> _simulatorMenuPaint83=new();
    private bool SimulatorMenuTransitionPending83=>_simulatorMenuActivate83 is not null||
        _simulatorMenuMotion83?.Any(m=>m.Remaining>0)==true;

    private void PrepareSimulatorMenuGrid83(float w,float h)
    {
        if(!float.IsFinite(w)||!float.IsFinite(h)||w<=0||h<=0)return;
        _simulatorMenuMotion83??=Enumerable.Range(0,6).Select(_=>new NativeGameplayMenuMotion83()).ToArray();
        if(_simulatorMenuActivate83 is not null)return;
        for(int i=0;i<6;i++)
        {
            var b=Build93MenuTile(i,w,h);
            _simulatorMenuMotion83[i].Set(1,1,new(b.X/w,b.Y/h,(b.X+b.W)/w,(b.Y+b.H)/h));
        }
    }
    private (float X,float Y,float W,float H) SimulatorMenuTileRect83(int index,float w,float h)
    {
        // Settled tile geometry belongs to the current viewport. Motion rectangles
        // were normalized at the previous physical size and can have another aspect
        // during resize/reference-FBO paint. Preserve them only for the active zoom.
        if(_simulatorMenuMotion83 is null||_simulatorMenuActivate83 is null)return Build93MenuTile(index,w,h);
        var r=_simulatorMenuMotion83[index].Rectangle;
        return(r.Left*w,r.Top*h,(r.Right-r.Left)*w,(r.Bottom-r.Top)*h);
    }
    private void BeginSimulatorMenuSelection83(int index,Action activate)
    {
        if(_simulatorMenuActivate83 is not null)return;
        PrepareSimulatorMenuGrid83(ShellUiW,ShellUiH);
        _simulatorMenuSelected83=index;_simulatorMenuActivate83=activate;
        for(int i=0;i<6;i++)
        {
            var motion=_simulatorMenuMotion83![i];
            motion.Set(i==index?1:0,0,i==index?new(0,0,1,1):motion.Rectangle);
        }
        _uiPressedControl=_uiPressActivatedControl=null;
    }
    // Called at the next normal update, never from a reference FBO. The actual
    // four GS owners Sleep(.3) after the whoosh before loading their full page.
    private void CommitSimulatorMenuTransition83()
    {
        if(_simulatorMenuActivate83 is not{}activate||_simulatorMenuMotion83!.Any(m=>m.Remaining>0))return;
        _simulatorMenuActivate83=null;activate();
    }
    private void CancelSimulatorMenuTransition83()
    {
        _simulatorMenuActivate83=null;
        if(_shellState==ShellStateKind.MainMenu&&!_browserSaved&&!_browserExtraContent78)
            PrepareSimulatorMenuGrid83(ShellUiW,ShellUiH);
    }
    private void ResetSimulatorMenuTransition83()
    {_simulatorMenuActivate83=null;_simulatorMenuMotion83=null;_simulatorMenuSelected83=-1;_simulatorMenuPaint83.Clear();}
    private void AdvanceSimulatorMenuPaint83(bool controls)
    {
        // The same render-delta input already drives original Map UI effects.
        // Reference captures only observe the last committed normal paint.
        if(_shellReferenceSize is null&&_simulatorMenuMotion83 is{}motion)
            foreach(var item in motion)item.Advance(MathF.Max(0,_mapOptionsUiFrameDelta));
        _simulatorMenuPaint83.Clear();
        if(!controls||_shellReferenceSize is not null)return;
        // A moving icon has no full-page HTML or link yet. The original
        // callback executes only after its source whoosh delay. Consume body
        // input throughout that interval; header/modal owners remain on top.
        if(_simulatorMenuActivate83 is not null)return;
        for(int i=0;i<6;i++)
        {
            string id=new[]{"main-tutorials","main-routes","main-saved","main-railyard","main-content","main-local-player"}[i];
            var control=_shellControls.FirstOrDefault(c=>c.Id==id);if(control is null)continue;
            var r=SimulatorMenuTileRect83(i,ShellUiW,ShellUiH);control.X=r.X;control.Y=r.Y;control.W=r.W;control.H=r.H;
        }
    }
    // Preserve original card geometry; Local Player fills the native vacant slot.
    private static (float X,float Y,float W,float H) Build93MenuTile(int index,float w,float h)
    {
        return MenuTileRect(index,w,h);
    }
}
