using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>ONE camera service for the normal window: the decoded camera-target state that
/// both the render camera and the world+0x20 camera owner read.
///
/// The original game keeps a camera service with one current target and one mode
/// (<c>CAMERA_INTERNAL/EXTERNAL/TRACKING/ROAMING</c>, plus the separate Map-View flag), and
/// the target stores its position plus the orientation floats at +0x1ac (yaw radians),
/// +0x1b0 (pitch radians) and +0x1b4 (zoom). Scripts switch it through
/// <c>World.UserSetCameraMode</c>/<c>SetCameraMode</c>, set orientation through
/// <c>World.SetCameraAngle(yaw, pitch, zoom)</c> and read it back through
/// <c>GetCameraMode/Flags/PositionX/Y/Z</c>. This class is the port's single owner of that
/// state. The window's free-roam modes write here (never directly to a second pose store),
/// every other camera mode publishes its resulting pose here once per frame, and the
/// decoded world+0x20 producer (<see cref="WorldSnapshot"/>) reads only this service.
///
/// The two free-camera controls share the target state:
/// <list type="bullet">
/// <item>moving free-roam = <see cref="CAMERA_ROAMING"/>; translation and orientation change.</item>
/// <item>locked-position look-around = an <see cref="CAMERA_EXTERNAL"/> target with
/// <see cref="PositionLocked"/> set by <see cref="LockPosition"/>; only orientation changes.</item>
/// </list></summary>
public sealed class NativeCameraService
{
    // Original world.gs44..75. These are bit flags, not the port's former
    // sequential1/2/3/4 enum. Native dispatcher0x4123f8 maps tracking4->3
    // and roaming128->6. Map is a separate UI surface, not a fifth public mode.
    public const int CAMERA_INTERNAL = 1;
    public const int CAMERA_EXTERNAL = 2;
    public const int CAMERA_TRACKING = 4;
    public const int CAMERA_ROAMING = 0x80;

    // World.CAMERA_NORMAL / CAMERA_SWITCH_VIEWS flag bits (World.GetCameraFlags gate).
    public const int CAMERA_NORMAL = 191;
    public const int CAMERA_SWITCH_VIEWS = 8;
    public const int CAMERA_VEHICLES = 16;
    public const int CAMERA_TRAINS = 32;
    public const int CAMERA_LOCKED = 64;
    public const int CAMERA_EXTERNAL_AVOID = 256;

    public const float MinZoom = .25f;
    public const float MaxZoom = 8f;
    /// <summary>Camera pitch clamp, matching the port's existing free-look limit (1.5 rad).</summary>
    public const float MaxPitch = 1.5f;

    /// <summary>Camera position in the authored GL domain (the renderer's domain).</summary>
    public Vector3 Position { get; private set; }
    /// <summary>Decoded target +0x1ac: yaw in radians, wrapped to (-pi, pi].</summary>
    public float Yaw { get; private set; }
    /// <summary>Decoded target +0x1b0: pitch in radians, clamped to +/-1.5.</summary>
    public float Pitch { get; private set; }
    /// <summary>Decoded target +0x1b4: zoom float (1 = the configured field of view).</summary>
    public float Zoom { get; private set; } = 1f;
    /// <summary>Current decoded camera mode (one of the CAMERA_* constants).</summary>
    public int Mode { get; private set; } = CAMERA_EXTERNAL;
    /// <summary>Identity readback from the canonical current source MapObject target.
    /// Source target selection/teardown publishes null for non-MapObject targets;
    /// hover, point state and camera position never manufacture this identity.</summary>
    public NativeMapObjectCameraTarget89? MapObjectTarget89 {get;private set;}
    public void PublishMapObjectCameraTarget89(NativeMapObjectCameraTarget89? target)
        =>MapObjectTarget89=target;
    /// <summary>World.GetCameraFlags() equivalent; the camera menu may switch views.</summary>
    public int Flags { get; private set; } = CAMERA_NORMAL | CAMERA_SWITCH_VIEWS;
    // Original410798 writes the complete script int unchanged to IDriver+290.
    public void SetCameraFlags89(int flags) => Flags=flags;
    /// <summary>Locked-position look-around: the target position cannot travel.</summary>
    public bool PositionLocked { get; private set; }
    /// <summary>The frozen position while <see cref="PositionLocked"/> is set.</summary>
    public Vector3 LockedPosition { get; private set; }
    /// <summary>Heading used by the compass HUD: the camera yaw in degrees, wrapped
    /// modulo 360 exactly like the decoded driver readout 0x3d0710.</summary>
    public float HeadingDegrees => WrapDegrees(RadiansToDegrees(Yaw));

    public static bool IsCameraMode(int mode) => mode is CAMERA_INTERNAL or CAMERA_EXTERNAL
        or CAMERA_TRACKING or CAMERA_ROAMING;

    public static float WrapDegrees(float degrees)
    {
        float wrapped = degrees % 360f;
        return wrapped < 0f ? wrapped + 360f : wrapped;
    }

    /// <summary>Wrap to (-180, 180]. Used for the compass rose's signed rotation so a
    /// heading of 270 degrees is drawn as the equivalent -90 degrees.</summary>
    public static float WrapDegreesSigned(float degrees)
    {
        if (!float.IsFinite(degrees)) return 0f;
        float wrapped = WrapDegrees(degrees + 180f) - 180f;
        return wrapped == -180f ? 180f : wrapped;
    }

    /// <summary>Camera-yaw degrees to compass bearing. The original native basis is
    /// east/north/up and maps to the renderer as east/up/minus-north, so renderer north
    /// is -Z. The port's camera yaw 0 faces +X (east) and yaw increases toward +Z
    /// (south); a camera facing north therefore reads bearing 0 and one facing east
    /// reads 90. The decoded driver readout 0x3d0710 is the same yaw angle, so the
    /// bearing is that readout plus 90 degrees, wrapped modulo 360.</summary>
    public static float HeadingToBearingDegrees(float headingDegrees)
        => float.IsFinite(headingDegrees) ? WrapDegrees(headingDegrees + 90f) : 0f;

    public static float NormaliseYaw(float radians)
    {
        if (!float.IsFinite(radians)) return 0f;
        float wrapped = radians % MathF.Tau;
        if (wrapped <= -MathF.PI) wrapped += MathF.Tau;
        else if (wrapped > MathF.PI) wrapped -= MathF.Tau;
        return wrapped;
    }

    public static float ClampPitch(float radians)
        => float.IsFinite(radians) ? Math.Clamp(radians, -MaxPitch, MaxPitch) : 0f;

    public static float ClampZoom(float zoom)
        => float.IsFinite(zoom) ? Math.Clamp(zoom, MinZoom, MaxZoom) : 1f;

    public static float RadiansToDegrees(float radians) => radians * (180f / MathF.PI);

    /// <summary>Adopt the live render camera's whole pose. Entry to a free-camera mode uses
    /// this so the new mode starts from the view the player was already looking at.</summary>
    public void Adopt(Camera camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (float.IsFinite(camera.Position.X) && float.IsFinite(camera.Position.Y) &&
            float.IsFinite(camera.Position.Z))
            Position = camera.Position;
        if (PositionLocked) LockedPosition = Position;
        Yaw = NormaliseYaw(camera.Yaw);
        Pitch = ClampPitch(camera.Pitch);
        Zoom = ClampZoom(camera.Zoom);
    }

    /// <summary>Push the owned pose into the render camera.</summary>
    public void ApplyTo(Camera camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        if (PositionLocked) Position = LockedPosition;
        camera.Position = Position;
        camera.Yaw = Yaw;
        camera.Pitch = Pitch;
        camera.Zoom = Zoom;
    }

    /// <summary>Publish a non-free camera mode's pose (chase/lineside/map/internal) into the
    /// one camera service. The mode is the decoded CAMERA_* value the window selected.</summary>
    public void PublishMode(Camera camera, int mode)
    {
        Adopt(camera);
        Mode = IsCameraMode(mode) ? mode : CAMERA_EXTERNAL;
        PositionLocked = false;
    }

    /// <summary>World.SetCameraAngle(float,float,float): yaw/pitch radians and zoom. Returns
    /// false (and changes nothing) for a non-finite request.</summary>
    public bool SetCameraAngle(float yaw, float pitch, float zoom)
    {
        if (!float.IsFinite(yaw) || !float.IsFinite(pitch) || !float.IsFinite(zoom))
            return false;
        Yaw = NormaliseYaw(yaw);
        Pitch = ClampPitch(pitch);
        Zoom = ClampZoom(zoom);
        return true;
    }

    /// <summary>World.GetCameraPositionX/Y/Z producer replacement.</summary>
    public bool SetPosition(Vector3 position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) ||
            !float.IsFinite(position.Z))
            return false;
        Position = position;
        if (PositionLocked) LockedPosition = position;
        return true;
    }

    /// <summary>The roaming controller publishes an orbit eye with native
    /// elevation[-pi/2,0]. This is not a script SetCameraAngle request: applying
    /// that API's +/-1.5 clamp changes a vertical native view's projection.</summary>
    internal bool PublishRoamingPose(Vector3 position,float yaw,float pitch)
    {
        if(!float.IsFinite(position.X)||!float.IsFinite(position.Y)||!float.IsFinite(position.Z)||
            !float.IsFinite(yaw)||!float.IsFinite(pitch))return false;
        UnlockPosition();Position=position;Yaw=NormaliseYaw(yaw);
        Pitch=Math.Clamp(pitch,-MathF.PI*.5f,0f);
        return true;
    }

    /// <summary>Translate the target. A locked target never travels; the caller gets false
    /// instead of a silently ignored move so the mode contract stays observable.</summary>
    public bool Translate(Vector3 delta)
    {
        if (PositionLocked) return false;
        if (!float.IsFinite(delta.X) || !float.IsFinite(delta.Y) || !float.IsFinite(delta.Z))
            return false;
        Position += delta;
        return true;
    }

    /// <summary>Apply a yaw/pitch look delta (radians). Position never changes.</summary>
    public void Look(float yawDelta, float pitchDelta)
    {
        Yaw = NormaliseYaw(Yaw + yawDelta);
        Pitch = ClampPitch(Pitch + pitchDelta);
    }

    /// <summary>World.UserSetCameraMode: the script/UI path validates the public mode set
    /// and refuses anything else (the decoded dispatcher's "Unknown camera mode").</summary>
    public bool UserSetCameraMode(int mode)
    {
        if (!IsCameraMode(mode)) return false;
        Mode = mode;
        return true;
    }

    /// <summary>World.SetCameraMode: the unrestricted script path (same public set in the
    /// decoded dispatcher).</summary>
    public void SetCameraMode(int mode)
    {
        if (!IsCameraMode(mode))
            throw new NotSupportedException("Unknown camera mode " + mode);
        Mode = mode;
    }

    /// <summary>Freeze the target at its current position (locked-position look-around).</summary>
    public void LockPosition()
    {
        LockedPosition = Position;
        PositionLocked = true;
    }

    /// <summary>Release the frozen position (back to moving roam / another view).</summary>
    public void UnlockPosition()
    {
        PositionLocked = false;
        LockedPosition = Position;
    }

    /// <summary>Force the frozen position back after another writer touched the render
    /// camera; the locked mode contract is that the target never travels.</summary>
    public void EnforceLock()
    {
        if (PositionLocked) Position = LockedPosition;
    }

    /// <summary>The decoded world+0x20 camera owner snapshot: native (x,y,z) =
    /// authored GL (x,-z,y) (D3 section 1) folded into the 720 m driver sector grid, plus
    /// the camera-target yaw/pitch/zoom fields. Null when the state is not finite (the
    /// decoded null-camera path).</summary>
    public NativeManagerProductionServices<TrainVehicle>.Camera? WorldSnapshot()
    {
        Vector3 p = Position;
        if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z))
            return null;
        float nx = p.X, ny = -p.Z, nz = p.Y;
        int sx = (int)MathF.Floor(nx / 720f), sy = (int)MathF.Floor(ny / 720f);
        return new(new NativeSpatialPosition((short)sx, (short)sy,
            nx - sx * 720f, ny - sy * 720f, nz), (short)sx, (short)sy)
        {
            Yaw = Yaw,
            Pitch = Pitch,
            Zoom = Zoom,
        };
    }
}
