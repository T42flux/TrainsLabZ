namespace TrainzLab.Engine;

/// <summary>build96 (user): the camera, QuickDrive and tools buttons appear only once the last bit of the route has
/// loaded in (the selected view's streamed track/road chunks are resident); Main menu, pause and the question-mark
/// button are there from the start, like the original loading. A view that keeps streaming (a moving camera) shows
/// them at the latest 15 s after the Driver started, so they can never stay hidden.</summary>
public sealed partial class TrainzLabWindow
{
    private Scene? _hudReadyScene96, _hudWaitScene96;
    private long _hudWaitStart96;
    private bool DriverHudIconsReady96
    {
        get
        {
            if (_scene is null || ReferenceEquals(_hudReadyScene96, _scene)) return true;
            if (!ReferenceEquals(_hudWaitScene96, _scene)) { _hudWaitScene96 = _scene; _hudWaitStart96 = System.Diagnostics.Stopwatch.GetTimestamp(); }
            bool fixtures = _options.ShellScenario is not null || _options.SmokeFrames > 0 || _options.ShotPath is not null || _shotList.Count > 0;
            bool streamed = ReferenceEquals(_viewAdmissionScene93, _scene) && !_viewStreaming94f1;
            bool late = System.Diagnostics.Stopwatch.GetElapsedTime(_hudWaitStart96).TotalSeconds >= 15;
            if (fixtures || streamed || late) { _hudReadyScene96 = _scene; return true; }
            return false;
        }
    }
}
