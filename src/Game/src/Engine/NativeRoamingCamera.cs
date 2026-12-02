using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>
/// Navigation state of the ang1gs roaming view, embedded at camera+0x224.
/// Current pivot +0x44 approaches desired pivot +0x74; distance +0x18 follows
/// requested distance +0x38. The eye is an orbit offset, not the pivot itself.
///
/// Native: 0x559410 (pivot/steering), 0x5571b0 (dolly), 0x5580e0
/// (distance smoothing), 0x558008/0x55033c/0x5503b4 (limits), 0x557c98
/// (eye/terrain). Original compass draw 0x3e5f74 uses the DESIRED pivot.
/// See artifacts/bugfix-20261022/freecamera-native-review for source/literals
/// and original ARM fixtures. Actual GUI dispatch/held repicking, release and
/// radius-20 terrain service were executed in logic-continuation-20261023/roaming-input.
/// </summary>
public sealed class NativeRoamingCamera
{
    public const string SnapshotSchema = "native-roaming-camera/1";
    public const int SnapshotVersion = 1;

    public sealed class Snapshot
    {
        // Zero/empty defaults make absent schema/version fail validation.
        public string Schema { get; set; } = "";
        public int Version { get; set; }
        public float[] CurrentGroundPivot { get; set; } = [];
        public float[] DesiredGroundPivot { get; set; } = [];
        public float CurrentDollyDistance { get; set; }
        public float DesiredDollyDistance { get; set; }
        public float Yaw { get; set; }
        public float Pitch { get; set; }
        public float[] Eye { get; set; } = [];
        public bool IsAdopted { get; set; }
        public bool TravelEnabled { get; set; }
        public bool AutoSteer { get; set; }
        public bool AllowLargeDollyRange { get; set; }
        public float PreviousRawEyeHeight { get; set; }
        public float SmoothedEyeHeight { get; set; }
    }

    public const float MinimumDollyDistance = 10f;
    public const float NormalMaximumDollyDistance = 350f;
    public const float LargeMaximumDollyDistance = 50000f;
    public const float ClearanceRadius = 20f;
    /// <summary>0x559bd8 commits the picked point at press time, then only
    /// after elapsed time is strictly greater than this original float.</summary>
    public const float PointerRetargetDelay = .15f;

    public Vector3 CurrentGroundPivot { get; private set; }
    public Vector3 DesiredGroundPivot { get; private set; }
    public float CurrentDollyDistance { get; private set; } = 40f;
    public float DesiredDollyDistance { get; private set; } = 40f;
    /// <summary>Renderer yaw: 0 points +X; positive turns toward +Z.</summary>
    public float Yaw { get; private set; }
    /// <summary>Renderer elevation: -pi/2 looks down, 0 looks level.
    /// Native polar pitch +0x28 is Pitch + pi/2.</summary>
    public float Pitch { get; private set; } = -.6f;
    public Vector3 Eye { get; private set; }
    public bool IsAdopted { get; private set; }
    public bool TravelEnabled { get; private set; }
    public bool AutoSteer { get; set; } = true;

    /// <summary>Native capability byte +0x0c selects 350 or 50000 m.
    /// Original 0x55084c queries feature11; 0x1572dc returns0 in this ELF,
    /// matching the initialized owner. Normal play therefore uses350m.</summary>
    public bool AllowLargeDollyRange { get; set; }

    /// <summary>Optional native-equivalent terrain service: return terrain
    /// clearance height around the eye within the supplied radius. Without
    /// this service Tick uses the point-height delegate, an explicit reduced
    /// producer rather than a claim of native terrain-obstacle parity.</summary>
    public Func<Vector3, float, float?>? TerrainClearanceHeight { get; set; }

    // The Surveyor Camera Move flag (+0x6c) bypasses eye clearance blending.
    internal bool ImmediateEyeClearance { get; set; }

    private float _previousRawEyeHeight;
    private float _smoothedEyeHeight;
    private Vector3 _lastTravelVelocity921,_coastTarget921;
    public bool CoastingToStop921 {get;private set;}

    private static bool Finite(Vector3 p) =>
        float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z);

    private static Vector3 Forward(float yaw, float pitch) => new(
        MathF.Cos(pitch)*MathF.Cos(yaw), MathF.Sin(pitch),
        MathF.Cos(pitch)*MathF.Sin(yaw));

    private static float Wrap(float angle) => MathF.Atan2(MathF.Sin(angle),MathF.Cos(angle));

    private static float NativeLength(Vector3 v)
    {
        // Native VFP normalisation uses squared length times inverse square root, including its
        // float-rounding behaviour near a cardinal heading.
        float square=v.Y*v.Y+v.X*v.X+v.Z*v.Z;
        return square>0f ? square*(1f/MathF.Sqrt(square)) : 0f;
    }

    private static float NativeAimYaw(Vector3 aim)
    {
        // 0x559410 normalises in 3-D, then 0x5f7928 projects onto native XY,
        // normalises again, and uses signed acos against native north. An
        // atan2 shortcut removes the original's small cardinal-angle rounding.
        float first=NativeLength(aim);
        if(first<=0f)return 0f;
        // Native helper 0x115f34 divides each component directly. Multiplying
        // by one reciprocal changes the signed-acos rounding at cardinal axes.
        Vector3 unit=new(aim.X/first,aim.Y/first,aim.Z/first);
        Vector3 planar=new(unit.X,-unit.Z,0f);
        float second=NativeLength(planar);
        if(second<=0f)return 0f;
        planar=new(planar.X/second,planar.Y/second,0f);
        float cosine=Math.Clamp(planar.Y,-1f,1f);
        float nativeYaw=cosine>=1f?0f:cosine<=-1f?MathF.PI:MathF.Acos(cosine);
        if(planar.X>0f)nativeYaw=-nativeYaw;
        return Wrap(-nativeYaw-MathF.PI*.5f);
    }

    /// <summary>Preserve the entering eye exactly. For a valid ground pivot,
    /// derive radius and angles from eye→pivot; supplied angles are only the
    /// degenerate-vector fallback. A centre-ray ground pick therefore preserves
    /// the entering heading too. Do not re-adopt when changing Move/Rotate.
    /// Native limits are applied on the following Tick, not as an entry snap.</summary>
    public bool Adopt(Vector3 eye, float yaw, float pitch, Vector3 pivotGround)
    {
        if (!Finite(eye) || !Finite(pivotGround) ||
            !float.IsFinite(yaw) || !float.IsFinite(pitch)) return false;
        Vector3 to = pivotGround-eye;
        float distance = to.Length;
        if (!(distance > .0001f) || !float.IsFinite(distance))
        {
            distance = 40f;
            to = Forward(yaw,pitch)*distance;
            pivotGround = eye+to;
        }
        Vector3 direction = to/distance;
        CurrentGroundPivot = DesiredGroundPivot = pivotGround;
        CurrentDollyDistance = DesiredDollyDistance = distance;
        // At nadir the horizontal direction is undefined; retain the entering
        // heading so a top-down view does not acquire an arbitrary rotation.
        Yaw = direction.X*direction.X+direction.Z*direction.Z > 1e-10f
            ? MathF.Atan2(direction.Z,direction.X) : Wrap(yaw);
        Pitch = MathF.Asin(Math.Clamp(direction.Y,-1f,1f));
        Eye = eye;
        _previousRawEyeHeight = _smoothedEyeHeight = eye.Y;
        TravelEnabled = false;
        CoastingToStop921=false;_lastTravelVelocity921=Vector3.Zero;
        IsAdopted = true;
        return true;
    }

    /// <summary>The caller supplies a picked/resolved world destination.
    /// The original compass is drawn at this desired pivot while the current
    /// pivot approaches it. The input owner repicks on every held dispatch,
    /// including stationary pixels, and applies the initial .15s gate.</summary>
    public bool SetTarget(Vector3 world)
    {
        if (!IsAdopted || !Finite(world)) return false;
        DesiredGroundPivot = world;
        TravelEnabled = true;
        CoastingToStop921=false;
        return true;
    }

    /// <summary>Application input cancellation: stop travel but retain the
    /// clicked compass destination. Ordinary pointer release does not call
    /// this: original 0x698bf8 clears held input and retains desired-pivot travel.</summary>
    public void StopTravel()
    {TravelEnabled=false;CoastingToStop921=false;_lastTravelVelocity921=Vector3.Zero;}

    /// <summary>Port touch/UI interruption policy. End capture immediately but
    /// keep the last translation velocity continuous, then use the existing3/s
    /// approach law to decelerate toward a nearby private stop point. The
    /// compass's requested destination and the save schema remain unchanged.</summary>
    public void CoastToStop921()
    {
        if(CoastingToStop921)return;
        if(!TravelEnabled||!Finite(_lastTravelVelocity921)||_lastTravelVelocity921.LengthSquared<.000001f)
        {StopTravel();return;}
        _coastTarget921=CurrentGroundPivot+_lastTravelVelocity921/3f;
        CoastingToStop921=true;
    }

    /// <summary>Caller-normalised angular deltas in RADIANS, not raw pixels.
    /// Turning keeps the pivot/radius and changes the eye's orbit position.
    /// Native raw-pointer velocity gains require a separately decoded input
    /// normalisation contract and are deliberately not guessed here.</summary>
    public void Turn(float yawDeltaRadians, float pitchDeltaRadians)
    {
        if (!IsAdopted || !float.IsFinite(yawDeltaRadians) ||
            !float.IsFinite(pitchDeltaRadians)) return;
        Yaw = Wrap(Yaw+yawDeltaRadians);
        Pitch = Math.Clamp(Pitch+pitchDeltaRadians,-MathF.PI*.5f,0f);
        // Keep the API state coherent even when captured between Turn and Tick.
        // Tick applies the terrain producer; this retains its existing correction.
        Vector3 raw = CurrentGroundPivot-Forward(Yaw,Pitch)*CurrentDollyDistance;
        _smoothedEyeHeight += raw.Y-_previousRawEyeHeight;
        _previousRawEyeHeight = raw.Y;
        Eye = new(raw.X,_smoothedEyeHeight,raw.Z);
    }

    /// <summary>Native 0x5571b0. Positive input reduces requested distance;
    /// no FOV change. Wheel/touch normalisation is the caller's contract.</summary>
    public void Zoom(float input)
    {
        if (!IsAdopted || !float.IsFinite(input) || input == 0f) return;
        float gain = Math.Clamp(MathF.Abs(DesiredDollyDistance*input*.1f),5f,2500f);
        float next = DesiredDollyDistance-input*gain;
        if (float.IsFinite(next)) DesiredDollyDistance = next;
    }

    /// <summary>Original3cf908/3cf870/3cf7f8 Move-mode multi-touch operators.
    /// The regular camera Tick retains its existing normal-capability limits.
    /// A pinch scales CURRENT dolly and writes both stores, not a wheel event.</summary>
    public void ApplyMobileMulti91(float normalizedDy,float nativeTwist,float previousToCurrentSpan)
    {
        if(!IsAdopted||!float.IsFinite(normalizedDy)||!float.IsFinite(nativeTwist)||
            !float.IsFinite(previousToCurrentSpan)||previousToCurrentSpan<=0)return;
        Turn(-nativeTwist,-5f*normalizedDy);
        if(previousToCurrentSpan!=1)
        {
            float distance=CurrentDollyDistance*previousToCurrentSpan;
            if(float.IsFinite(distance))CurrentDollyDistance=DesiredDollyDistance=Math.Clamp(distance,5f,2500f);
            Turn(0,0);
        }
    }

    /// <summary>Advance the recovered target/dolly/eye law. The point-height
    /// fallback is used only for eye clearance; targets are not flattened to
    /// an invented horizontal plane. Preference is the native compass-speed
    /// scale, default 50. Caller may leave the exact radius service unbound,
    /// but must report that clearance boundary.</summary>
    public void Tick(float seconds, Func<float,float,float?>? height, float preference = 50f, float dollySpeed = 1f)
    {
        if (!IsAdopted || !float.IsFinite(seconds) || seconds <= 0f) return;
        // Native view update caps dt at .1 in its normal branch (.15 exists
        // for the distant branch). Keep the normal decoded branch here.
        float dt = Math.Min(seconds,.1f);
        float pref = float.IsFinite(preference) ? preference : 50f;
        float cap = AllowLargeDollyRange ? LargeMaximumDollyDistance : NormalMaximumDollyDistance;
        DesiredDollyDistance = Math.Clamp(DesiredDollyDistance,MinimumDollyDistance,cap);
        CurrentDollyDistance += (DesiredDollyDistance-CurrentDollyDistance)*Math.Clamp(dt*7f*dollySpeed,0f,1f);

        if (TravelEnabled)
        {
            Vector3 pivotBefore921=CurrentGroundPivot;
            Vector3 target921=CoastingToStop921?_coastTarget921:DesiredGroundPivot;
            Vector3 delta = target921-CurrentGroundPivot;
            float distance = NativeLength(delta);
            if (distance > .001f)
            {
                float step = Math.Min(dt*3f*distance,Math.Max(0f,pref+18f)*dt*7f);
                CurrentGroundPivot += delta*(step/distance);
                Vector3 aim = target921-Eye;
                if (AutoSteer && aim.LengthSquared > .000001f && step > .001f)
                {
                    float desiredYaw = NativeAimYaw(aim);
                    // Native sin(polarPitch) = cos(renderer elevation).
                    float weight = Math.Clamp(MathF.Cos(Pitch)*MathF.Sqrt(step)*.05f /
                        MathF.Pow(.5f,dt*5f),0f,1f);
                    Yaw = Wrap(Yaw+Wrap(desiredYaw-Yaw)*weight);
                }
            }
            _lastTravelVelocity921=(CurrentGroundPivot-pivotBefore921)/dt;
            if(CoastingToStop921&&distance<=.001f)StopTravel();
        }

        Pitch = Math.Clamp(Pitch,-MathF.PI*.5f,0f);
        if (AllowLargeDollyRange && CurrentDollyDistance > 300f)
        {
            // 0x5503b4 transitions the allowed native polar pitch to zero
            // over 300..500 m, producing a downward overview at long range.
            float polarLimit = MathF.PI*.5f*Math.Clamp((500f-CurrentDollyDistance)/200f,0f,1f);
            Pitch = Math.Min(Pitch,polarLimit-MathF.PI*.5f);
        }

        Vector3 raw = CurrentGroundPivot-Forward(Yaw,Pitch)*CurrentDollyDistance;
        _smoothedEyeHeight += raw.Y-_previousRawEyeHeight;
        _previousRawEyeHeight = raw.Y;
        float? terrain = TerrainClearanceHeight?.Invoke(raw,ClearanceRadius) ?? height?.Invoke(raw.X,raw.Z);
        // Original0x103d48 returns desired-pivot height when no loaded sample
        // exists. 0x557c98 still applies that height+1 and the normal blend.
        float floor=terrain is float sample && float.IsFinite(sample)?sample:DesiredGroundPivot.Y;
        float minimum = Math.Max(floor,DesiredGroundPivot.Y)+1f;
        float wanted = Math.Max(raw.Y,minimum);
        if (ImmediateEyeClearance) _smoothedEyeHeight = wanted;
        else
        {
            float blend = _smoothedEyeHeight < minimum ? .3f : .1f;
            _smoothedEyeHeight += (wanted-_smoothedEyeHeight)*blend;
        }
        raw.Y = _smoothedEyeHeight;
        Eye = raw;
    }

    public Snapshot Capture() => new()
    {
        Schema=SnapshotSchema, Version=SnapshotVersion,
        CurrentGroundPivot=[CurrentGroundPivot.X,CurrentGroundPivot.Y,CurrentGroundPivot.Z],
        DesiredGroundPivot=[DesiredGroundPivot.X,DesiredGroundPivot.Y,DesiredGroundPivot.Z],
        CurrentDollyDistance=CurrentDollyDistance,DesiredDollyDistance=DesiredDollyDistance,
        Yaw=Yaw,Pitch=Pitch,Eye=[Eye.X,Eye.Y,Eye.Z],IsAdopted=IsAdopted,
        TravelEnabled=TravelEnabled,AutoSteer=AutoSteer,AllowLargeDollyRange=AllowLargeDollyRange,
        PreviousRawEyeHeight=_previousRawEyeHeight,SmoothedEyeHeight=_smoothedEyeHeight,
    };

    private readonly record struct DecodedSnapshot(Vector3 Current,Vector3 Desired,
        float Distance,float Requested,float Heading,float Elevation,Vector3 Eye,
        bool Adopted,bool Travel,bool Steer,bool Large,float PreviousHeight,float Height);

    public static bool Validate(Snapshot? state,out string reason) =>
        TryDecode(state,out _,out reason);

    private static bool TryDecode(Snapshot? state,out DecodedSnapshot decoded,out string reason)
    {
        decoded=default;
        reason="";
        if(state is null || state.Schema!=SnapshotSchema || state.Version!=SnapshotVersion)
        { reason="Unsupported roaming-camera schema/version";return false; }
        static bool Vector(float[]? a,out Vector3 p)
        {
            p=default;
            if(a is not {Length:3})return false;
            p=new(a[0],a[1],a[2]);return Finite(p);
        }
        if(!Vector(state.CurrentGroundPivot,out var current) ||
            !Vector(state.DesiredGroundPivot,out var desired) || !Vector(state.Eye,out var eye))
        { reason="Roaming-camera vectors must contain three finite coordinates";return false; }
        decoded=new(current,desired,state.CurrentDollyDistance,state.DesiredDollyDistance,
            state.Yaw,state.Pitch,eye,state.IsAdopted,state.TravelEnabled,state.AutoSteer,
            state.AllowLargeDollyRange,state.PreviousRawEyeHeight,state.SmoothedEyeHeight);
        var d=decoded;
        if(!float.IsFinite(d.Distance) || !float.IsFinite(d.Requested) ||
            !float.IsFinite(d.Heading) || !float.IsFinite(d.Elevation) ||
            !float.IsFinite(d.PreviousHeight) || !float.IsFinite(d.Height) ||
            d.Distance<=.0001f || MathF.Abs(d.Heading)>MathF.PI+.00001f ||
            MathF.Abs(d.Elevation)>MathF.PI*.5f+.00001f || (d.Travel && !d.Adopted))
        { reason="Roaming-camera radius, angles, height state or adoption flag is invalid";return false; }
        // Requested distance may be outside the native clamp between Zoom and
        // Tick, and an adopted eye may start outside that clamp. Preserve those
        // legitimate transient values; Tick applies the decoded native limits.
        if(d.Adopted)
        {
            Vector3 raw=d.Current-Forward(d.Heading,d.Elevation)*d.Distance;
            // Component magnitudes avoid overflow from Vector3.Length on an
            // otherwise finite, malformed very-large serialized coordinate.
            float magnitude=new[]{1f,MathF.Abs(d.Current.X),MathF.Abs(d.Current.Y),
                MathF.Abs(d.Current.Z),MathF.Abs(eye.X),MathF.Abs(eye.Y),MathF.Abs(eye.Z),d.Distance}.Max();
            float tolerance=.0001f+magnitude*.000002f;
            if(!Finite(raw) || MathF.Abs(raw.X-eye.X)>tolerance ||
                MathF.Abs(raw.Z-eye.Z)>tolerance || MathF.Abs(raw.Y-d.PreviousHeight)>tolerance ||
                MathF.Abs(eye.Y-d.Height)>tolerance)
            { reason="Roaming-camera eye/orbit/height state is inconsistent";return false; }
        }
        return true;
    }

    /// <summary>Validate everything before committing any state. Restoring a
    /// pointer press is deliberately outside this DTO; the caller can StopTravel
    /// immediately after restore while keeping the saved destination compass.</summary>
    public bool Restore(Snapshot? state,out string reason)
    {
        if(!TryDecode(state,out var d,out reason))return false;
        CurrentGroundPivot=d.Current;DesiredGroundPivot=d.Desired;
        CurrentDollyDistance=d.Distance;DesiredDollyDistance=d.Requested;
        Yaw=d.Heading;Pitch=d.Elevation;Eye=d.Eye;
        IsAdopted=d.Adopted;TravelEnabled=d.Travel;AutoSteer=d.Steer;AllowLargeDollyRange=d.Large;
        _previousRawEyeHeight=d.PreviousHeight;_smoothedEyeHeight=d.Height;
        CoastingToStop921=false;_lastTravelVelocity921=Vector3.Zero;
        return true;
    }
}
