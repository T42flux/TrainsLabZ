using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using System.Text.Json;
namespace TrainzLab.Engine;
public sealed partial class TrainzLabWindow
{
    private string? _primaryInputTracePath98=Environment.GetEnvironmentVariable("TRAINZLAB_PRIMARY_INPUT_TRACE98");
    private long _primaryInputTraceSerial98;
    private bool _primaryMotionSubscribed107;
    private void ObservePrimaryMotion107(MouseMoveEventArgs e)
    {
        if(ShellActive&&_pointerRouter.Mouse.EnqueuePrimaryMotion107(e.Position)&&_primaryInputTracePath98 is not null)
            TracePrimaryInput98("received-move",e.Position);
    }
    protected override void OnMouseDown(MouseButtonEventArgs e)
    {
        base.OnMouseDown(e);
        if(!ShellActive||e.Button!=MouseButton.Left)return;
        if(!_primaryMotionSubscribed107){MouseMove+=ObservePrimaryMotion107;_primaryMotionSubscribed107=true;}
        Vector2 pixel=MousePosition;
        _pointerRouter.Mouse.EnqueuePrimary(PointerPhase.Down,pixel);
        if(_primaryInputTracePath98 is not null)TracePrimaryInput98("received-down",pixel);
    }
    protected override void OnMouseUp(MouseButtonEventArgs e)
    {
        base.OnMouseUp(e);
        if(!ShellActive||e.Button!=MouseButton.Left)return;
        Vector2 pixel=MousePosition;
        _pointerRouter.Mouse.EnqueuePrimary(PointerPhase.Up,pixel);
        if(_primaryInputTracePath98 is not null)TracePrimaryInput98("received-up",pixel);
    }
    // Explicit opt-in, event-only diagnostics. No frames are logged, and an
    // optional file failure disables tracing without interrupting game input.
    private void TracePrimaryInput98(string phase,Vector2 pixel)
    {
        if(_primaryInputTracePath98 is not{}path||_ui is null)return;
        try
        {
            var point=pixel/MathF.Max(.1f,_ui.Scale);var hit=UiControlAt(point);var queue=SourceQueuePoint78(point);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.AppendAllText(path,JsonSerializer.Serialize(new{
                serial=++_primaryInputTraceSerial98,phase,frame=_shellFrame,raw=new[]{pixel.X,pixel.Y},ui=new[]{point.X,point.Y},scale=_ui.Scale,
                hit=hit?.Id,queueKind=queue.Kind,queueIndex=queue.Index,driver=ActiveUiDriver()?.IdentityKey,
                pressed=_pointerRouter.Pressed,down=_pointerRouter.Down,released=_pointerRouter.Released,pending=_pointerRouter.Mouse.PendingPrimaryEdges,
                blocking=new{settings=_shellSettingsOpen,confirm=DriverConfirmOpen,save=_driverSaveNameOpen,help=SourceHelpOwnsInput78,
                    sessionBrowser=SessionBrowserOwnsInput83,otherUi=DriverOtherUiOwnsInput,roster=_driverRosterOpen,
                    focused=_shellFocus,fixture=_pointerRouter.FixtureMode,fixturePoint=_uiFixturePointer.HasValue,scenario=_shellScenario},
                menuOpen=_driverCommandMenuOpen})+"\n");
        }
        catch(Exception failure)when(failure is IOException or UnauthorizedAccessException or ArgumentException)
        {_primaryInputTracePath98=null;}
    }
}
