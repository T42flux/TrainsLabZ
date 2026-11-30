using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>The single pointer-event path for the window.
///
/// <para>Platform adapters append <see cref="PointerEvent"/> samples; the router
/// applies them in order and publishes the primary pointer state the camera,
/// compass, HUD and junction consumers read. That replaces the scattered
/// <c>MouseState</c> polling for camera/HUD input, so the desktop mouse and a
/// future mobile touch host drive identical consumers.</para>
///
/// <para>Coordinates stay in window pixels here. UI hit testing converts with the
/// current UI scale (<see cref="UiPixel"/>); the terrain picker converts to NDC
/// itself (FreeCameraCompass.TryPickCompassGround). Thresholds are the measured
/// originals: 3 px compass tap, 5 px junction tap, 2 px camera gesture, 300 ms
/// touch hold.</para>
///
/// <para>Primary pointer only. A second pointer id is dropped by the touch source
/// (pinch/two-finger gestures are unverified original behaviour, not modelled).</para>
/// </summary>
internal sealed class PointerRouter
{
    /// <summary>Compass placement tap slop (pixels), same as the original compass tool.</summary>
    public const float CompassTapSlopPixels = 3f;
    /// <summary>Junction arrow tap slop (pixels), owned by <see cref="JunctionTap"/>.</summary>
    public const float JunctionTapSlopPixels = 5f;
    /// <summary>Camera gesture start slop (pixels).</summary>
    public const float CameraGestureSlopPixels = 2f;
    /// <summary>Touch tap-and-hold delay; mouse right button has no delay.</summary>
    public const double TouchHoldSeconds = .3;

    private readonly List<PointerEvent> _frame = new(8);
    private readonly List<PointerEvent> _nativePrimaryMotion107 = new(8);
    private readonly Queue<PointerEvent> _fixture = new();
    private readonly GlfwMousePointerSource _mouse = new();
    private readonly TouchPointerSource _touch = new();
    private readonly PlatformPointerBridge _platform = new();
    public TrainzLab.Platform.QueuedPointerInput PlatformInput => _platform.Input;

    private Vector2 _pixel;
    private Vector2 _previousPixel;
    private bool _down;
    private bool _primaryDownAtFrameStart87;
    private bool _pressed;
    private bool _released;
    private bool _secondaryDown;
    private bool _secondaryPressed;
    private bool _secondaryReleased;
    private bool _cancelled;
    private string _cancelReason = "";
    private PointerSource _source = PointerSource.Mouse;
    private double _downSeconds;
    private double _nowSeconds;
    private bool _provided;

    /// <summary>Scenario fixture: suppress the real GLFW mouse stream so the script
    /// can inject a deterministic press/release sequence through the same path.</summary>
    public bool FixtureMode { get; set; }
    // Native hosts supply real platform events even while the queue is idle.
    // Their compatibility MouseState is not a second physical mouse source.
    public bool PollDesktopMouse { get; set; } = true;

    public IReadOnlyList<TrainzLab.Platform.PlatformPointerSample> TouchFrame136=>_platform.TouchFrame136;
    public GlfwMousePointerSource Mouse => _mouse;
    public TouchPointerSource Touch => _touch;

    // UI replays event-position motion before restoring the final frame point.
    // Camera flags, previous pixel and accumulated right-look delta stay intact.
    public IReadOnlyList<PointerEvent> NativePrimaryMotion107=>_nativePrimaryMotion107;
    // UI must see phase order, not final-frame down applied to every move.
    public IReadOnlyList<PointerEvent> PrimaryFrame87=>_frame;
    private int? _replayPrimaryPointerId87;
    public void ReplayUiPrimary87(Vector2 pixel,bool down,int? pointerId=null)
    {_pixel=pixel;_down=down;_replayPrimaryPointerId87=pointerId;}
    public void ReplayPrimaryMotion107(Vector2 pixel)=>_pixel=pixel;
    public Vector2 Pixel => _pixel;
    public Vector2 UiPixel(float uiScale) => _pixel / MathF.Max(.1f, uiScale);
    public Vector2 Delta => _pixel - _previousPixel;
    public bool Down => _down;
    public bool PrimaryDownAtFrameStart87 => _primaryDownAtFrameStart87;
    public bool Pressed => _pressed;
    public bool Released => _released;
    public bool SecondaryDown => _secondaryDown;
    public bool SecondaryPressed => _secondaryPressed;
    public bool SecondaryReleased => _secondaryReleased;
    public bool Cancelled => _cancelled;
    public string CancelReason => _cancelReason;
    public PointerSource Source => _source;
    public bool IsTouch => _source is PointerSource.Touch or PointerSource.Pen;
    public bool ProvidedPointer => _provided;
    public int PrimaryPointerId => _replayPrimaryPointerId87 ??
        (_platform.PrimaryPointerId >= 0 ? _platform.PrimaryPointerId : _touch.PrimaryPointerId);
    public double HeldSeconds => _down && _nowSeconds >= _downSeconds ? _nowSeconds - _downSeconds : 0;

    /// <summary>Platform snapshot entry point, called once per frame with the
    /// desktop mouse state and then <see cref="Poll"/>.</summary>
    public void Update(in PointerSnapshot snapshot) => _mouse.Update(snapshot);

    /// <summary>Suppress all real mouse samples for deterministic fixtures.</summary>
    public void Clear()
    {
        _fixture.Clear();
        _platform.Clear();
        _mouse.ClearPrimaryEdges();
        _nativePrimaryMotion107.Clear();
        _touch.Clear();
        _down = false;
        _pressed = false;
        _released = false;
        _secondaryDown = false;
        _secondaryPressed = false;
        _secondaryReleased = false;
        _cancelled = false;
        _cancelReason = "";
    }

    /// <summary>Scenario/back-end injection into the same apply path as a platform
    /// source. Pixel must be window pixels (UI units * ui scale).</summary>
    public void EnqueueFixture(PointerPhase phase, Vector2 pixel,
        PointerSource source = PointerSource.Mouse, int pointerId = 0,
        PointerButton button = PointerButton.Primary, float pressure = 1f)
        => _fixture.Enqueue(new PointerEvent(phase, pixel, pointerId, source, button,
            pressure, _nowSeconds));

    /// <summary>Apply this frame's samples. Frame flags (pressed/released/cancelled)
    /// are recomputed from scratch; held state persists across frames.</summary>
    public void Poll(double nowSeconds)
    {
        _primaryDownAtFrameStart87 = _down;
        _nowSeconds = nowSeconds;
        _previousPixel = _pixel;
        _pressed = false;
        _released = false;
        _secondaryPressed = false;
        _secondaryReleased = false;
        _cancelled = false;
        _provided = false;
        _frame.Clear();
        _nativePrimaryMotion107.Clear();
        if (!FixtureMode && PollDesktopMouse && !_platform.HasInput)
        {
            _mouse.Poll(_frame, nowSeconds);
            if(_mouse.FrameHasPrimaryMotion107)
                foreach(var sample in _frame)
                    if(sample.Phase==PointerPhase.Move&&sample.Button==PointerButton.Primary)
                        _nativePrimaryMotion107.Add(sample);
        }
        _touch.Poll(_frame, nowSeconds);
        int platformStart = _frame.Count;
        _platform.Poll(_frame, nowSeconds);
        for (int i = platformStart; i < _frame.Count; i++)
            if (_frame[i].Phase == PointerPhase.Move && _frame[i].Button == PointerButton.Primary)
                _nativePrimaryMotion107.Add(_frame[i]);
        while (_fixture.Count > 0)
            _frame.Add(_fixture.Dequeue());
        foreach (PointerEvent e in _frame)
            Apply(e);
    }

    /// <summary>Abort the current interaction (focus loss, menu takeover, source
    /// cancel). Held/down state clears so no consumer can keep a stale gesture.</summary>
    public void Cancel(string reason)
    {
        _down = false;
        _secondaryDown = false;
        _pressed = false;
        _released = false;
        _secondaryPressed = false;
        _secondaryReleased = false;
        _cancelled = true;
        _cancelReason = reason;
        _mouse.ClearPrimaryEdges();
        _nativePrimaryMotion107.Clear();
        _touch.Clear();
        _platform.Clear();
    }

    private void Apply(in PointerEvent e)
    {
        _pixel = e.Pixel;
        _source = e.Source;
        _provided = true;
        switch (e.Phase)
        {
            case PointerPhase.Down:
                if (e.Button == PointerButton.Secondary)
                {
                    _secondaryDown = true;
                    _secondaryPressed = true;
                }
                else
                {
                    _down = true;
                    _pressed = true;
                    _downSeconds = e.TimeSeconds;
                }
                break;
            case PointerPhase.Up:
                if (e.Button == PointerButton.Secondary)
                {
                    _secondaryDown = false;
                    _secondaryReleased = true;
                }
                else
                {
                    _down = false;
                    _released = true;
                }
                break;
            case PointerPhase.Cancel:
                Cancel("source-cancel");
                break;
        }
    }
}
