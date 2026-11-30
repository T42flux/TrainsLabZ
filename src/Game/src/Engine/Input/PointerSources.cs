using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>One platform pointer source. <see cref="Poll"/> appends the samples
/// that happened since the previous frame; the router applies them in order.</summary>
internal interface IPointerSource
{
    string Name { get; }
    void Poll(ICollection<PointerEvent> events, double nowSeconds);
}

/// <summary>Desktop adapter: OpenTK/GLFW mouse state (fed each frame by the window)
/// becomes pointer 0 samples. Left button = primary/tap, right = secondary drag.</summary>
internal sealed class GlfwMousePointerSource : IPointerSource
{
    public string Name => "glfw-mouse";

    private PointerSnapshot _snapshot;
    private readonly Queue<PointerEvent> _primaryEdges = new();
    private bool _primaryEventProducer,_primaryCallbackHeld107;
    public bool FrameHasPrimaryMotion107 {get;private set;}
    public int PendingPrimaryEdges => _primaryEdges.Count;

    // Retain event positions and held motion: MouseState.Position is a separate
    // once-per-frame poll and may already be the end of a batched gesture. Keep
    // Down/Up on separate updates; drain each intervening motion run together.
    // Secondary/right camera input retains its existing snapshot path.
    public void EnqueuePrimary(PointerPhase phase,Vector2 pixel)
    {
        if(phase is not(PointerPhase.Down or PointerPhase.Up))throw new ArgumentOutOfRangeException(nameof(phase));
        _primaryEventProducer=true;
        _primaryCallbackHeld107=phase==PointerPhase.Down;
        _primaryEdges.Enqueue(new(phase,pixel,0,PointerSource.Mouse,PointerButton.Primary,phase==PointerPhase.Down?1f:0f,0));
    }
    public bool EnqueuePrimaryMotion107(Vector2 pixel)
    {
        if(!_primaryCallbackHeld107)return false;
        _primaryEdges.Enqueue(new(PointerPhase.Move,pixel,0,PointerSource.Mouse,PointerButton.Primary,1f,0));
        return true;
    }
    public void ClearPrimaryEdges()
    {_primaryEdges.Clear();_primaryCallbackHeld107=false;FrameHasPrimaryMotion107=false;}

    /// <summary>The window copies MouseState into a platform-neutral snapshot once
    /// per frame; the source never reads OpenTK state itself.</summary>
    public void Update(in PointerSnapshot snapshot) => _snapshot = snapshot;

    public void Poll(ICollection<PointerEvent> events, double nowSeconds)
    {
        FrameHasPrimaryMotion107=false;
        PointerSnapshot s = _snapshot;
        if (!s.Focused){ClearPrimaryEdges();return;}
        bool transition = false;
        if(_primaryEventProducer&&_primaryEdges.TryDequeue(out var edge))
        {
            // The UI now consumes ordered phase samples. Drain the actual
            // callback queue, including paired edges, instead of replaying old
            // physical holds over later frames after the pointer has lifted.
            events.Add(edge with{TimeSeconds=nowSeconds});transition=true;
            FrameHasPrimaryMotion107=edge.Phase==PointerPhase.Move;
            while(_primaryEdges.TryDequeue(out var next))
            {
                events.Add(next with{TimeSeconds=nowSeconds});
                FrameHasPrimaryMotion107|=next.Phase==PointerPhase.Move;
            }
        }
        if (!_primaryEventProducer&&s.PrimaryPressed)
        {
            events.Add(new(PointerPhase.Down, s.Pixel, 0, PointerSource.Mouse,
                PointerButton.Primary, 1f, nowSeconds));
            transition = true;
        }
        if (s.SecondaryPressed)
        {
            events.Add(new(PointerPhase.Down, s.Pixel, 0, PointerSource.Mouse,
                PointerButton.Secondary, 1f, nowSeconds));
            transition = true;
        }
        if (!_primaryEventProducer&&s.PrimaryReleased)
        {
            events.Add(new(PointerPhase.Up, s.Pixel, 0, PointerSource.Mouse,
                PointerButton.Primary, 0f, nowSeconds));
            transition = true;
        }
        if (s.SecondaryReleased)
        {
            events.Add(new(PointerPhase.Up, s.Pixel, 0, PointerSource.Mouse,
                PointerButton.Secondary, 0f, nowSeconds));
            transition = true;
        }
        // A stationary held cursor produces no transition; the router still needs
        // the current pixel for hover, pick and retarget decisions.
        if (!transition)
            events.Add(new(PointerPhase.Move, s.Pixel, 0, PointerSource.Mouse,
                PointerButton.Primary, 1f, nowSeconds));
    }
}

/// <summary>Mobile/pen host adapter (backend only for now).
///
/// <para>A future Android host or Windows WM_POINTER handler has no GLFW mouse
/// state; it enqueues its primary-pointer phase changes here (pixel coordinates in
/// the host window). The router applies them exactly like the desktop stream, so
/// the camera, compass, HUD and junction consumers have one input path. Primary
/// pointer only: a second pointer id is counted and dropped (first pass - pinch /
/// two-finger gestures stay unverified and unimplemented).</para></summary>
internal sealed class TouchPointerSource : IPointerSource
{
    public string Name => "touch";

    private readonly Queue<PointerEvent> _queued = new();

    /// <summary>Id of the pointer the router is currently following; -1 when idle.</summary>
    public int PrimaryPointerId { get; private set; } = -1;
    /// <summary>Samples dropped because they came from a non-primary pointer id.</summary>
    public int IgnoredPointers { get; private set; }
    /// <summary>Presses seen (evidence that the mobile backend is wired).</summary>
    public int DownCount { get; private set; }

    /// <summary>Platform/fixture entry point: enqueue one touch sample.</summary>
    public void Enqueue(PointerPhase phase, Vector2 pixel, int pointerId = 0,
        float pressure = 1f)
        => _queued.Enqueue(new PointerEvent(phase, pixel, pointerId, PointerSource.Touch,
            PointerButton.Primary, pressure, 0));

    public void Poll(ICollection<PointerEvent> events, double nowSeconds)
    {
        while (_queued.Count > 0)
        {
            PointerEvent e = _queued.Dequeue() with { TimeSeconds = nowSeconds };
            if (e.Phase == PointerPhase.Cancel)
            {
                events.Add(e);
                PrimaryPointerId = -1;
                continue;
            }
            if (PrimaryPointerId < 0)
            {
                if (e.Phase != PointerPhase.Down)
                    continue; // orphan move/up without a primary down
                PrimaryPointerId = e.PointerId;
                DownCount++;
            }
            if (e.PointerId != PrimaryPointerId)
            {
                IgnoredPointers++;
                continue;
            }
            events.Add(e);
            if (e.Phase == PointerPhase.Up)
                PrimaryPointerId = -1;
        }
    }

    public void Clear()
    {
        _queued.Clear();
        PrimaryPointerId = -1;
    }
}
