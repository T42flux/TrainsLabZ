using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Claude, 2 Dec 2026 (user: the sound "jumps from high to low when zooming in and out of things with sounds
/// and trains too"). The original listener setter 0x18cb2c takes two positions: the listener position used for
/// spatialisation (stored at +0x19cbbc) and, separately, the point whose movement the 0x18c698 filter turns into the
/// listener's Doppler velocity (its history at +0x19cbc8). The camera's listener update 0x5512d8 (vtable slot 64 of
/// oCamera, oCameraExternal, oCameraInterior, oCameraAbove, oCameraRoaming and oCarCameraRoaming) passes the eye as the
/// first and its camera target's position (+0x1d8, target virtual +8) as the second, or (0,0,0) when it has no target;
/// oCameraStatic 0x553dbc and oCameraTracking 0x55b5d8 pass the eye for both. In the original Outback capture the Chase
/// camera's target is TrainControls, the Cab camera's a VehicleInteriorCameraTarget, and both roaming cameras have none.
/// Zooming, orbiting, head turns and the free camera therefore never gave the listener a Doppler speed; the port
/// differentiated the eye. Callers now name the point the listener's velocity follows. The 0x18c698 law (cap 27.77 m/s,
/// 0.7/0.3 blend) is unchanged and the sources keep their own motion. A change of followed point (camera mode, followed
/// vehicle, or a jump no movement can make in one update) records the new point without a velocity sample, as the
/// original's zero-time path does, so a camera cut does not swing the pitch either. Without a call the eye is followed,
/// as before.</summary>
public sealed partial class AudioEngine
{
    public enum ListenerMotionAnchor98 { Eye, Target, Fixed }

    /// <summary>One update that moves the followed point further than this is a cut, not movement (100 m/s for 0.1 s).</summary>
    internal const float ListenerCutDistance98 = 10f;
    private ListenerMotionAnchor98 _listenerAnchor98 = ListenerMotionAnchor98.Eye;
    private object? _listenerAnchorIdentity98;
    private Vector3 _listenerAnchorPoint98;
    private bool _listenerAnchorSeeded98;
    /// <summary>Cuts recorded without a velocity sample (diagnostics).</summary>
    public int ListenerAnchorCuts98 { get; private set; }

    public ListenerMotionAnchor98 ListenerAnchor98 => _listenerAnchor98;

    /// <summary>Name the point whose movement gives the listener's Doppler velocity. Call after
    /// <see cref="SetListener"/> and before <see cref="Tick"/>.</summary>
    public void SetListenerMotionAnchor98(ListenerMotionAnchor98 anchor, Vector3 target = default, object? identity = null)
    {
        Vector3 point = anchor switch
        {
            ListenerMotionAnchor98.Target => target,
            ListenerMotionAnchor98.Fixed => Vector3.Zero,
            _ => _listenerPosition,
        };
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z))
        {
            anchor = ListenerMotionAnchor98.Eye;
            point = _listenerPosition;
            identity = null;
        }
        if (anchor != ListenerMotionAnchor98.Target) identity = null;
        bool cut = !_listenerAnchorSeeded98 || anchor != _listenerAnchor98 ||
            !ReferenceEquals(identity, _listenerAnchorIdentity98) ||
            (point - _listenerAnchorPoint98).LengthSquared > ListenerCutDistance98 * ListenerCutDistance98;
        _listenerAnchor98 = anchor;
        _listenerAnchorIdentity98 = identity;
        _listenerAnchorPoint98 = point;
        _listenerAnchorSeeded98 = true;
        if (cut)
        {
            // Original zero-time path: record the new point, keep the current velocity.
            _listenerMotion93.Advance(point, 0f);
            ListenerAnchorCuts98++;
        }
    }

    private Vector3 ListenerMotionPoint98() =>
        _listenerAnchor98 == ListenerMotionAnchor98.Eye ? _listenerPosition : _listenerAnchorPoint98;

    /// <summary>A fixed point has no movement to time. Frame time lets a velocity carried over a cut decay while the
    /// world is paused, instead of being held.</summary>
    private float ListenerMotionSeconds98(float listenerSeconds, float frameSeconds) =>
        _listenerAnchor98 == ListenerMotionAnchor98.Fixed && float.IsFinite(frameSeconds) && frameSeconds > 0f
            ? frameSeconds : listenerSeconds;
}
