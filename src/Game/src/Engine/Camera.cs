using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed class Camera
{
    public Vector3 Position { get; set; }
    public float Yaw { get; set; }
    public float Pitch { get; set; }
    /// <summary>Actual view up; interior cameras inherit source body roll.</summary>
    public Vector3 Up {get;set;}=Vector3.UnitY;
    /// <summary>Transition-only direction-at-origin view. Default false retains
    /// the original ordinary/cab LookAt and authored Up/roll behavior.</summary>
    public bool StableTransitionView93 {get;set;}
    public float FovDegrees { get; set; } = 60f;
    /// <summary>View magnification (decoded camera target +0x1b4). 1 is the configured
    /// field of view; values above 1 zoom in. Kept separate from <see cref="FovDegrees"/>
    /// so the saved Video field-of-view setting is never rewritten by free-look zoom.</summary>
    public float Zoom { get; set; } = 1f;
    public float Near { get; set; } = 0.5f;
    public float Far { get; set; } = 8000f;
    public float MoveSpeed { get; set; } = 40f;
    public float MouseSensitivity { get; set; } = 0.0011f;
    /// <summary>Keep cursor travel controllable at higher view magnification.</summary>
    public float LookSensitivity => MouseSensitivity / Math.Clamp(Zoom, 1f, 8f);

    /// <summary>The field of view actually rendered: the configured FOV narrowed by
    /// <see cref="Zoom"/> through the standard tangent ratio.</summary>
    public float EffectiveFovDegrees =>
        2f * MathHelper.RadiansToDegrees(MathF.Atan(
            MathF.Tan(MathHelper.DegreesToRadians(Math.Clamp(FovDegrees, 1f, 179f)) * .5f) /
            Math.Clamp(Zoom, .25f, 8f)));

    private readonly Vector3 _homePosition;
    private readonly float _homeYaw;
    private readonly float _homePitch;

    public Camera(Vector3 position, float yaw, float pitch)
    {
        Position = position;
        Yaw = yaw;
        Pitch = pitch;
        _homePosition = position;
        _homeYaw = yaw;
        _homePitch = pitch;
    }

    // build97: high free-roam / Surveyor cameras clamp pitch to exactly -90 degrees; a perfectly vertical view made the
    // view frustum degenerate and nothing was drawn (the whole screen became the flat fog colour - the "light-blue patch").
    private float ViewPitch97 => Math.Clamp(Pitch, -1.5620696f, 1.5620696f);
    internal Vector3? SourceTunnelForward98 { get; private set; }

    internal void SetSourceTunnelPose98(Vector3 eye, Vector3 forward, Vector3 up)
    {
        StableTransitionView93 = false;
        Position = eye;
        Yaw = MathF.Atan2(forward.Z, forward.X);
        Pitch = MathF.Atan2(forward.Y, MathF.Sqrt(forward.X * forward.X + forward.Z * forward.Z));
        Up = up;
        SourceTunnelForward98 = forward;
    }

    internal void ClearSourceTunnelPose98()
    {
        if (SourceTunnelForward98 is null) return;
        SourceTunnelForward98 = null;
        Up = Vector3.UnitY;
    }

    public Vector3 Forward => SourceTunnelForward98 ?? new Vector3(
        MathF.Cos(ViewPitch97) * MathF.Cos(Yaw),
        MathF.Sin(ViewPitch97),
        MathF.Cos(ViewPitch97) * MathF.Sin(Yaw));

    public Vector3 Right => Vector3.Normalize(Vector3.Cross(Forward,
        SourceTunnelForward98 is null ? Vector3.UnitY : Up));

    public Matrix4 ViewMatrix => SourceTunnelForward98 is { } sourceForward
        ? Matrix4.CreateTranslation(-Position) * Matrix4.LookAt(Vector3.Zero, sourceForward, Up)
        : StableTransitionView93
        ?MapTransitionMath93.StableView(Position,Yaw,Pitch)
        :Matrix4.LookAt(Position, Position + Forward, Up);

    public Matrix4 ProjectionMatrix(float aspect)
        => Matrix4.CreatePerspectiveFieldOfView(
            MathHelper.DegreesToRadians(EffectiveFovDegrees), aspect, Near, Far);

    /// <summary>A complete camera pose, used by the free-camera modes to restore the
    /// previous view on exit (including the zoom state, which is not saved).</summary>
    public readonly record struct Pose(Vector3 Position, float Yaw, float Pitch,
        float FovDegrees, float Zoom);

    public Pose CapturePose() => new(Position, Yaw, Pitch, FovDegrees, Zoom);

    public void RestorePose(Pose pose)
    {
        ClearSourceTunnelPose98();
        StableTransitionView93=false;
        Position = pose.Position;
        Yaw = pose.Yaw;
        Pitch = pose.Pitch;
        FovDegrees = pose.FovDegrees;
        Zoom = pose.Zoom;
    }

    public void ApplyMouseDelta(float dx, float dy)
    {
        if (!float.IsFinite(dx) || !float.IsFinite(dy)) return;
        Yaw += dx * LookSensitivity;
        Pitch -= dy * LookSensitivity;
        Pitch = Math.Clamp(Pitch, -1.5f, 1.5f);
    }

    public void Move(Vector3 delta) => Position += delta;

    /// <summary>Drag the ground plane without changing heading or pitch.</summary>
    public void PanScreen(float dx,float dy,float metresPerPixel)
        => Position += (-Right*dx + new Vector3(MathF.Cos(Yaw),0,MathF.Sin(Yaw))*dy)*metresPerPixel;

    public void Reset()
    {
        ClearSourceTunnelPose98();
        StableTransitionView93=false;
        Position = _homePosition;
        Yaw = _homeYaw;
        Pitch = _homePitch;
    }

    public void LookAt(Vector3 target)
    {
        ClearSourceTunnelPose98();
        Vector3 dir = Vector3.Normalize(target - Position);
        Yaw = MathF.Atan2(dir.Z, dir.X);
        Pitch = MathF.Asin(Math.Clamp(dir.Y, -1f, 1f));
    }

    public void TeleportTo(Vector3 target, Vector3 offset)
    {
        Position = target + offset;
        LookAt(target);
    }
}
