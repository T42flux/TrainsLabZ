using OpenTK.Mathematics;



namespace TrainzLab.Engine;



/// <summary>Report 76 S02: one train's driving-audio readback. The physics

/// round (P01-P07) owns TrainSim; this record is the audio system's only view

/// of it, so rebinding after the physics change means editing

/// <see cref="TrainAudioAdapter.FromTrain"/> alone.</summary>

public readonly record struct TrainAudioState(

    int Index,

    string Name,

    bool Consumed,

    float SpeedMetresPerSecond,

    int Direction,

    float EngineLoad,

    bool BrakeFlag,

    bool AutopilotBraking,

    bool WheelSlip,

    bool EngineRunning,

    int VehicleCount,

    Vector3 Position)

{

    public bool IsMoving => SpeedMetresPerSecond > 0.25f;

    public bool SilentRail { get; init; }

    public bool DisableExtraTrackSounds { get; init; }

}



/// <summary>Single rebinding point: reads only public <see cref="Train"/>

/// state (speed, throttle/brake flags, DCC value, control owner).</summary>

public static class TrainAudioAdapter

{

    public static TrainAudioState FromTrain(Train train, int index)

    {

        float load = 0f;

        TrainPhysicsState physics = train.Physics;

        if (train.VmDccThrottle is not null || physics.TargetSpeed > 0)

        {

            bool anyPowered=false;

            foreach(var vehicle in physics.Vehicles)

            {

                if(!vehicle.Spec.Powered)continue;

                float value=vehicle.Air?.DccHandle??0f;

                // Preserve Enumerable.Max's empty and NaN behavior without

                // constructing four iterator objects on each audio readback.

                if(!anyPowered || value>load || float.IsNaN(load))load=value;

                anyPowered=true;

            }

        }

        else if (train.ControlOwner == TrainControlOwner.Manual &&

                 train.Throttle && !train.Brake)

            load = 1f;

        else if (physics.ThrottleNotch > 0 && !train.Brake)

            load = Math.Clamp(physics.ThrottleNotch / 8f, 0f, 1f);

        // fix8: in Cab (realistic, manager model 2) mode the engine follows the cab throttle, the manager's

        // shared Input (0..1 of the authored notches) that the Cab panel and the 3-D throttle lever write. The DCC

        // handle above stays 0 in Cab mode, so before this the engine bed idled whatever the throttle was.

        var shared = physics.EngineControls.Controls;

        if (shared.Mode == 2 && float.IsFinite(shared.Input))

            load = Math.Clamp(shared.Input, 0f, 1f);

        // Exhaust is airflow, not held cylinder pressure. A stopped train can

        // retain pressure without continuously playing an air discharge.

        bool brakeApplied=false;

        foreach(var vehicle in physics.Vehicles)

            if(vehicle.Air?.VentActivity>1e-7f){brakeApplied=true;break;}

        Vector3 position = physics.SoundOwnerIndex >= 0 &&

            physics.SoundOwnerIndex < train.Vehicles.Count

            ? train.Network.PositionAt(train.Vehicles[physics.SoundOwnerIndex].Pose)

            : train.FrontPosition;

        // fix11: in the native world the application WheelSlip flag stays false; the slip lives in the manager's

        // +0xc8 (the cab "wheelslip" param, wheelslip_light and Cab reminder source): realistic physics adds 1 per

        // step while a wheel slips and it decays x0.9 per tick. The original DriverModule treats > 0.005 as slipping,

        // so the original fx_wheelslip_start/idle/stop clips now follow it.

        float nativeSlip = physics.EngineControls.Graph.State.Damping;

        bool wheelSlip = physics.WheelSlip || (float.IsFinite(nativeSlip) && nativeSlip > 0.005f);

        return new TrainAudioState(

            index, train.Name, train.Consumed, train.Speed, train.Direction,

            load, brakeApplied,

            false, // DCC/controller or dynamic braking is not pneumatic exhaust.

            wheelSlip,

            !train.Consumed, train.Vehicles.Count, position)

        { SilentRail = train.Vehicles.Count>0 && train.Network.IsSilentRail(

            train.Vehicles[Math.Clamp(physics.SoundOwnerIndex,0,train.Vehicles.Count-1)].Pose),

          DisableExtraTrackSounds = train.Vehicles.Count>0 &&

            train.Vehicles[Math.Clamp(physics.SoundOwnerIndex,0,train.Vehicles.Count-1)].Spec.DisableExtraTrackSounds };

    }

}



/// <summary>One driving-audio event for acceptance renders and logs.</summary>

public readonly record struct TrainAudioEvent(double Time, int Train,

    string TrainName, string Kind, string Clip, float Gain, float Pitch,

    float X, float Y, float Z, string Detail);



/// <summary>

/// Report 76 S02: drives the original enginesound/rolling/brake/points/slack

/// clips from real simulation state. Engine load and vehicle speed are

/// separate inputs: engine loops follow load/notch while rolling, points and

/// flange sounds follow distance, curvature and speed. Voices are bounded per

/// train (never per wagon) and marked Driving so horns, crossings and script

/// events can always pre-empt them via the AudioEngine classes.

/// </summary>

public sealed class TrainAudioSystem : IDisposable

{

    private readonly AudioEngine _audio;

    private readonly VehicleWheelAudio _wheelAudio;

    private readonly List<Voice> _voices = new();

    private readonly List<TrainAudioEvent> _events = new();

    private readonly List<TrainAudioState> _states = new();

    private readonly Dictionary<(int Train,string Effect),string> _tags = new();

    private float[] _distances = new float[64];

    private double _time;

    private int _pointsRotate;

    private int _slackRotate;

    private int _nextAudioIndex;
    private readonly List<NativeAudioRoster93.Row> _nativeRows93=new();


    public const int MaxAudibleEngines = 3;

    public const int MaxAudibleRolling = 4;

    public const float AudibleRange = 900f;

    public const float EventRange = 500f;

    public const float CrossfadeSeconds = 0.25f;

    public const float FlangeRadiusMetres = 260f;



    /// <summary>AUDIO-FIX-1A: the recovered wheel/rail rolling loop is level-scaled

    /// by speed. The old law saturated at 8 m/s (28.8 kph), which made the mixed

    /// level slope 0.00 dB/kph over the oracle's 0-93 kph notch run. The level now

    /// keeps rising to <see cref="RollingFullGainSpeed"/> (20 m/s = 72 kph), inside

    /// the reference clips' 57 kph comparison band, and only then reaches the

    /// authored 0.45 ceiling.

    /// <para>The gain is the loop's OpenAL gain, not a normalised fraction: at

    /// 57 kph (15.83 m/s) it is min(1, 15.83/20) * 0.45 = 0.356. It is still below

    /// the old 0.45 at 57 kph, but it is monotonic instead of flat and the mix

    /// slope measured from the trace is positive. No claim is made that this alone

    /// reproduces the reference's total +10.3 dB idle-to-57 kph level step: the

    /// engine load law and un-decoded RPM law remain port mix decisions.</para>

    /// </summary>

    public const float RollingFullGainSpeed = 20f;

    public const float RollingMaxGain = 0.45f;

    /// <summary>The recovered rolling pitch law is unchanged: 0.75 at rest,

    /// +1/25 per m/s, clamped to 1.8 (reached at 26.25 m/s = 94.5 kph). At 57 kph

    /// it evaluates to 0.75 + (57/3.6)/25 = 1.3833.</summary>

    public const float RollingPitchBase = 0.75f;

    public const float RollingPitchPerMetrePerSecond = 1f / 25f;

    public const float RollingPitchMax = 1.8f;



    /// <summary>Level target for the rolling loop at <paramref name="speedMetresPerSecond"/>

    /// (absolute value; reverse motion sounds the same).</summary>

    public static float RollingGainForSpeed(float speedMetresPerSecond) =>

        MathF.Min(1f, MathF.Abs(speedMetresPerSecond) / RollingFullGainSpeed) *

        RollingMaxGain;



    /// <summary>Pitch for the rolling loop at <paramref name="speedMetresPerSecond"/>.</summary>

    public static float RollingPitchForSpeed(float speedMetresPerSecond) =>

        Math.Clamp(RollingPitchBase + MathF.Abs(speedMetresPerSecond) *

            RollingPitchPerMetrePerSecond, RollingPitchBase, RollingPitchMax);



    public IReadOnlyList<TrainAudioEvent> Events => _events;

    public event Action<TrainAudioEvent>? EventRaised;

    public int VoiceCount => _voices.Count;

    public int ActiveEngineLoops { get; private set; }

    public int ActiveRollingLoops { get; private set; }

    public string LastFailure { get; private set; } = "";



    /// <summary>The native audio seam's single-owner mask (I5 / D4 sec. 2): while the

    /// installed native world owns an event class, this legacy scheduler must not also run

    /// it. Engine transitions, brake/slip, flange and between-wheel stay legacy-owned; the

    /// window sets the mask from <see cref="NativeAudioOwnership.LegacySuppressed"/>.</summary>

    public NativeAudioClasses Suppressed { get; set; }



    /// <summary>Legacy <c>fx_slack0..2</c> plays from the vehicle-count heuristic

    /// (<see cref="UpdateCoupling"/> and the rebuild path in <see cref="EnsureBound"/>).

    /// In a native session this must stay zero: SecondPost step 16 is the sole coupler-slack

    /// owner and the legacy 0,1,2 rotation is only the legacy fallback for sessions without

    /// a native world.</summary>

    public int CouplingStarts { get; private set; }

    /// <summary>Vehicle-count changes observed while the native seam owned

    /// <see cref="NativeAudioClasses.CouplingSlack"/>; each would have played the legacy

    /// rotation and was refused instead (evidence that the mask is doing the suppression).</summary>

    public int CouplingSuppressedByNative { get; private set; }



    public TrainAudioSystem(AudioEngine audio)

    {

        _audio=audio;

        _wheelAudio=new(audio,(index,name,kind,gain,pos)=>

            Log(index,name,kind,"fx_in_between_wheel",gain,1,pos,"native vehicle loop"));

    }

    public IReadOnlyList<(string Id,string Tag,float Gain)> WheelSources=>_wheelAudio.ReadSources();



    /// <summary>Stop every driving loop (route change, unload, shutdown).</summary>

    public void Reset()

    {

        _wheelAudio.Reset();

        ResetTrainVoices();

    }



    /// <summary>Desktop adapter for native DiscreetRampingSound reset.

    /// Only engine start/stop/transition and the two steady ramp slots are

    /// stopped. Track, wheel, flange, brake and horn owners are untouched.</summary>

    public void ResetEngine(Train train)

    {

        foreach(var voice in _voices.Where(v=>ReferenceEquals(v.Bound,train)))

        {

            foreach(string effect in new[]{"trans","start","stop"})_audio.Stop(Tag(voice.AudioIndex,effect));

            if(voice.LiveTag is {} live)_audio.Stop(live);

            if(voice.FadeTag is {} fade)_audio.Stop(fade);

            voice.LiveTag=voice.FadeTag=voice.LiveClip=voice.FadeClip=voice.TransitionClip=null;

            voice.EngineState=0;voice.EngineStartPlayed=false;voice.Step=1;voice.EngineInput=0;

            voice.LiveGain=voice.LiveTarget=voice.FadeGain=voice.FadeTarget=0;

            voice.TransitionEnd=voice.TransitionStarted=voice.TransitionDeadline=voice.SteadyReleaseAt=0;

        }

    }

    private void ResetTrainVoices()

    {

        foreach (Voice voice in _voices)

            StopVoice(voice);

        _voices.Clear();

        _states.Clear();

        _tags.Clear();

        _nextAudioIndex=0;
        _nativeRows93.Clear();
        ActiveEngineLoops = 0;

        ActiveRollingLoops = 0;

    }



    public void ClearEvents() => _events.Clear();



    /// <summary>Decode every engine/effect clip this sim may need, outside the

    /// frame-critical loop (call after the scene/sim is built).</summary>

    public void Prewarm(TrainSim sim)

    {

        var ids = new List<string>();

        foreach (Train train in sim.Trains)

        {

            string? tag = _audio.ResolveEngineTag(

                train.Vehicles.Select(v => v.Name).ToArray());

            if (tag is null)

                continue;

            for (int i = 1; i <= 8; i++)

                ids.Add($"eng_{tag}_idle_{i}");

            for (int i = 1; i < 8; i++)

            {

                ids.Add($"eng_{tag}_up_{i}_{i + 1}");

                ids.Add($"eng_{tag}_down_{i + 1}_{i}");

            }

            ids.Add($"eng_{tag}_start_1_1");

            ids.Add($"eng_{tag}_start");

            ids.Add($"eng_{tag}_stop_1_1");

            ids.Add($"eng_{tag}_stop");

        }

        ids.Add("fx_tracksound_idle");

        ids.Add("fx_in_between_wheel");

        ids.Add("fx_airbrakes_start");

        ids.Add("fx_airbrakes_idle");

        ids.Add("fx_airbrakes_stop");

        ids.Add("fx_flange_squeal");

        ids.Add("fx_wheelslip_start");

        ids.Add("fx_wheelslip_idle");

        ids.Add("fx_wheelslip_stop");

        ids.Add("fx_slack0");

        ids.Add("fx_slack1");

        ids.Add("fx_slack2");

        for (int i = 1; i <= 4; i++)

            ids.Add($"fx_wheel_clang{i}");

        // Report 76 integration: one-shots that may first fire deep into a run

        // (points at the first switch, junction bump, slow clangs) must be

        // decoded here too, otherwise the first play stalls the frame.

        for (int i = 1; i <= 6; i++)

            ids.Add($"fx_points{i}");

        ids.Add("fx_junction_bump");

        ids.Add("fx_wheel_clang_slow");

        ids.Add("fx_wheel_clang_slow_med");

        _audio.Prewarm(ids);

        // Measure each engine set's idle-loop PCM once, before the frame-critical loop: the

        // per-set loudness trim (measured spread ~12 dB) must never decode inside Update.

        foreach (Train train in sim.Trains)

        {

            string? tag = _audio.ResolveEngineTag(

                train.Vehicles.Select(v => v.Name).ToArray());

            if (tag is not null)

                _audio.EngineTrimDb(tag);

        }

    }



    private string Tag(int train, string what)

    {

        var key=(train,what);

        if(!_tags.TryGetValue(key,out string? tag))

            _tags.Add(key,tag=$"drive:{train}:{what}");

        return tag;

    }



    /// <summary>Clip ids follow the recovered manifest naming; candidates are

    /// probed so stock without a given effect stays silent instead of playing

    /// another train's clip.</summary>

    private string? Pick(params string[] ids)

    {

        foreach (string id in ids)

            if (_audio.HasSound(id))

                return id;

        return null;

    }



    private void Log(int train, string name, string kind, string clip,

        float gain, float pitch, Vector3 pos, string detail)

    {

        var entry=new TrainAudioEvent(_time, train, name, kind, clip, gain,

            pitch, pos.X, pos.Y, pos.Z, detail);

        _events.Add(entry);

        EventRaised?.Invoke(entry);

        if (_events.Count > 256)

            _events.RemoveRange(0, _events.Count - 256);

    }



    private sealed class Voice

    {

        public required int Index;

        // Audio tags survive roster changes; Index remains the current roster row.

        public required int AudioIndex;

        public TrainVehicle? EngineOwner;

        public required string Name;

        public Train? Bound;
        public object? NativeVoiceOwner93;
        public TrainVehicle? NativeAnchor93;
        public bool EngineOnly93;
        public string? EngineTag;

        /// <summary>Per-engine-SET loudness trim from the measured idle PCM (see

        /// <see cref="NativeEngineLoudness"/>). It multiplies every voice of the set once;

        /// the relative idle/ramp/notch character of the set is preserved.</summary>

        public float EngineTrim = 1f;

        public bool EngineStartPlayed;

        public int Step = 1;

        public float EngineInput;

        public string? TransitionClip;

        public double TransitionEnd;

        public double TransitionStarted;

        public double TransitionDeadline;

        public double SteadyReleaseAt;

        public int EngineState;

        public int TransitionFadeMs;

        public int TransitionTo;

        public float LastSpeed;

        public bool HasLastSpeed;

        public bool BrakeOn;

        // engine crossfade slots

        public string? LiveClip;

        public string? LiveTag;

        public float LiveGain;

        public float LiveTarget;

        public string? FadeClip;

        public string? FadeTag;

        public float FadeGain;

        public float FadeTarget;

        // effect loops

        public string? RollingClip;

        public bool RollingOn;

        public float RollingGain;

        public bool WheelLoopOn;

        public float WheelLoopGain;

        public bool BrakeLoopOn;

        public string? SlipClip;

        public bool SlipOn;

        public string? FlangeClip;

        public bool FlangeOn;

        public float JointAccum;

        public int JointBucket;

        public int ClangRotate;

        public bool SlowClangOn;

        public bool MediumClangOn;

        public float SlowClangGain;

        public float MediumClangGain;

        public float? LastJunctionDistance;

        public int LastVehicleCount = -1;

        public Vector3 LastPosition;

        public bool HadPosition;

    }



    /// <summary>Frame update. Bounded work: one pass per train, at most one

    /// gain/position write per live voice, no decodes (clips are prewarmed).</summary>

    public void Update(float dt, TrainSim sim, Vector3 listener)

    {

        if (!(dt > 0f))

            return;

        if (dt > 0.5f)

            dt = 0.1f;

        if (_audio.HornPaused)

            return;

        _time += dt;

        bool native93=sim.NativeWorld is not null;
        if(native93)
        {
            NativeAudioRoster93.Fill(sim.NativeWorld!.Managers,_nativeRows93);
            EnsureNativeBound93();
        }
        else{_nativeRows93.Clear();EnsureBound(sim.Trains);}
        // The native rolling owner already consumes the selected member's wheel

        // loop. Do not layer the legacy per-car scheduler over the same sample.

        if((Suppressed & NativeAudioClasses.Rolling)!=0)_wheelAudio.Reset();

        else _wheelAudio.Update(sim,listener);

        _states.Clear();

        if(native93)
            foreach(var row in _nativeRows93)_states.Add(NativeAudioRoster93.State(row,_states.Count,sim.Network));
        else foreach (Train train in sim.Trains)
            _states.Add(TrainAudioAdapter.FromTrain(train, _states.Count));
        if (_distances.Length < _states.Count)

            Array.Resize(ref _distances, Math.Max(64, _states.Count * 2));

        for (int i = 0; i < _states.Count; i++)

            _distances[i] = (_states[i].Position - listener).Length;



        // Native audio is per physical powercar. The old three-train shortlist
        // can mute a rear engine merely because other trains are closer. Keep
        // the existing range and actual mixer/channel admission, not that extra
        // legacy-only cap; no new OpenAL channels or duplicate effects are added.
        int engineCount = Math.Min(native93?AudioEngine.MaxChannels:MaxAudibleEngines, _states.Count);
        int rollingCount = Math.Min(MaxAudibleRolling, _states.Count);

        Span<int> engineOrder = stackalloc int[engineCount];
        Span<int> rollingOrder = stackalloc int[MaxAudibleRolling];

        engineOrder.Fill(-1);

        rollingOrder.Fill(-1);

        for (int i = 0; i < _states.Count; i++)

        {

            if (_states[i].Consumed || _distances[i] > AudibleRange)

                continue;

            if (_voices[i].EngineTag is not null)

                InsertNearest(engineOrder, _distances, i);

            if (_states[i].IsMoving&&!_voices[i].EngineOnly93)
                InsertNearest(rollingOrder, _distances, i);

        }



        for (int v = 0; v < _voices.Count; v++)

        {

            Voice voice = _voices[v];

            if (v >= _states.Count || (!native93&&voice.Bound != sim.Trains[v]))
            {

                StopVoice(voice);

                continue;

            }

            VoiceUpdate(dt, sim, voice, _states[v], listener, engineOrder,

                rollingOrder);

        }

        ActiveEngineLoops = 0;

        ActiveRollingLoops = 0;

        foreach (Voice v in _voices)

        {

            if (v.LiveTag is not null || v.FadeTag is not null)

                ActiveEngineLoops++;

            if (v.RollingOn)

                ActiveRollingLoops++;

        }

    }



    private void InsertNearest(Span<int> order, float[] distances, int index)

    {

        for (int k = 0; k < order.Length; k++)

        {

            if (order[k] < 0)

            {

                order[k] = index;

                return;

            }

            if (distances[index] < distances[order[k]])

            {

                for (int j = order.Length - 1; j > k; j--)

                    order[j] = order[j - 1];

                order[k] = index;

                return;

            }

        }

    }



    private static TrainVehicle? EngineOwner(Train train)

    {

        if (train.Consumed) return null;

        int index=train.Physics.SoundOwnerIndex;

        if ((uint)index<(uint)train.Vehicles.Count && train.Vehicles[index].Spec?.Powered==true)

            return train.Vehicles[index];

        return train.Vehicles.FirstOrDefault(car=>car.Spec?.Powered==true);

    }



    private string? EngineTag(TrainVehicle? owner) => owner is null || owner.Spec.VerifiedNoEngineSoundSpec98 ? null :
        _audio.ResolveEngineTagForTraincar(owner.Spec.Traincar) ??
        _audio.ResolveEngineTag([owner.Name]);

    private void EnsureNativeBound93()
    {
        bool changed=_voices.Count!=_nativeRows93.Count;
        if(!changed)
            for(int i=0;i<_nativeRows93.Count;i++)
            {
                var row=_nativeRows93[i];var voice=_voices[i];
                if(!ReferenceEquals(voice.NativeVoiceOwner93,row.VoiceOwner)||
                    !ReferenceEquals(voice.EngineOwner,row.Engine)||voice.EngineTag!=EngineTag(row.Engine)||
                    voice.EngineOnly93!=row.EngineOnly){changed=true;break;}
            }
        if(!changed)
        {
            for(int i=0;i<_nativeRows93.Count;i++)
            {var row=_nativeRows93[i];var voice=_voices[i];voice.Bound=row.Manager.Train;
                voice.NativeAnchor93=row.Anchor;voice.Name=row.Manager.Name;}
            return;
        }
        var previous=_voices.ToArray();var retained=new HashSet<Voice>();_voices.Clear();
        for(int i=0;i<_nativeRows93.Count;i++)
        {
            var row=_nativeRows93[i];string? tag=EngineTag(row.Engine);
            var voice=previous.FirstOrDefault(v=>!retained.Contains(v)&&v.EngineTag==tag&&
                (row.Engine is not null?ReferenceEquals(v.EngineOwner,row.Engine):
                    ReferenceEquals(v.NativeVoiceOwner93,row.VoiceOwner)));
            if(voice is null)
                voice=new Voice{Index=i,AudioIndex=_nextAudioIndex++,Name=row.Manager.Name,
                    EngineOwner=row.Engine,EngineTag=tag,EngineTrim=tag is null?1f:_audio.EngineTrimLinear(tag),
                    LastVehicleCount=row.Manager.Members.Count};
            else if(!voice.EngineOnly93&&row.EngineOnly)
            {StopRolling(voice);StopBrakeLoop(voice);StopFlange(voice);StopSlip(voice);}
            retained.Add(voice);voice.Index=i;voice.Bound=row.Manager.Train;
            voice.NativeVoiceOwner93=row.VoiceOwner;voice.NativeAnchor93=row.Anchor;
            voice.EngineOnly93=row.EngineOnly;voice.Name=row.Manager.Name;_voices.Add(voice);
        }
        foreach(var old in previous)if(!retained.Contains(old))
        {
            StopVoice(old);
            foreach(var key in _tags.Keys.Where(k=>k.Train==old.AudioIndex).ToArray())_tags.Remove(key);
        }
    }


    private void EnsureBound(List<Train> trains)

    {

        if (_voices.Count==trains.Count)

        {

            bool same=true;

            for (int i=0;i<trains.Count;i++)

            {

                Voice voice=_voices[i]; Train train=trains[i];

                var owner=EngineOwner(train);

                if (voice.NativeVoiceOwner93 is not null||voice.Bound!=train || voice.EngineOwner!=owner ||
                    voice.EngineTag!=EngineTag(owner))

                { same=false; break; }

            }

            if (same) return;

        }

        // A roster mutation is not an audio reset. In the original runtime the

        // DiscreetRampingSound lives in each physical TrainCar (+0x708), rather

        // than in a world-list row. Retain the desktop train adapter's live owner

        // while that Train survives. Only departed owners are stopped here.

        var previous=_voices.ToArray();

        var retainedOwners=new HashSet<Voice>();

        _voices.Clear();

        for (int i=0;i<trains.Count;i++)

        {

            Train train=trains[i];

            var owner=EngineOwner(train); string? tag=EngineTag(owner);

            Voice? retained=previous.FirstOrDefault(voice=>!retainedOwners.Contains(voice) &&

                voice.Bound==train && voice.EngineOwner==owner && voice.EngineTag==tag);

            // A physical engine may move into a newly created split/merge Train.

            // Match its exact object, never a name, family or old source Train.

            if (retained is null && owner is not null)

                retained=previous.FirstOrDefault(voice=>!retainedOwners.Contains(voice) &&

                    voice.EngineOwner==owner && voice.EngineTag==tag);

            if (retained is not null)

            {

                retainedOwners.Add(retained);

                retained.Index=i;

                retained.Name=train.Name;

                if (retained.Bound!=train) retained.LastJunctionDistance=null;

                retained.Bound=train;
                retained.NativeVoiceOwner93=null;retained.NativeAnchor93=null;retained.EngineOnly93=false;
                _voices.Add(retained);

                continue;

            }

            _voices.Add(new Voice { Index=i, AudioIndex=_nextAudioIndex++,

                Name=train.Name, Bound=train, EngineOwner=owner, EngineTag=tag,

                EngineTrim=tag is null?1f:_audio.EngineTrimLinear(tag),

                LastVehicleCount=train.Vehicles.Count });

        }

        foreach (Voice departed in previous)

            if (!retainedOwners.Contains(departed))

            {

                StopVoice(departed);

                foreach (var key in _tags.Keys.Where(key=>key.Train==departed.AudioIndex).ToArray())

                    _tags.Remove(key);

            }

    }



    private void VoiceUpdate(float dt, TrainSim sim, Voice voice,

        TrainAudioState state, Vector3 listener, Span<int> engineOrder,

        Span<int> rollingOrder)

    {

        bool audible = !state.Consumed &&

            (state.Position - listener).Length <= AudibleRange;

        bool engineAllowed = audible && Contains(engineOrder, voice.Index);

        bool rollingAllowed = audible && Contains(rollingOrder, voice.Index);



        if (state.Consumed)

        {

            // Removal by a portal is not a real engine shutdown.

            _audio.Stop(Tag(voice.AudioIndex, "trans"));

            voice.TransitionClip = null;

            voice.EngineState=0;

            FadeEngine(voice, dt, 0f);

            StopRolling(voice);

            StopBrakeLoop(voice);

            StopFlange(voice);

            StopSlip(voice);

            return;

        }

        if (!audible)

        {

            _audio.Stop(Tag(voice.AudioIndex, "trans"));

            if (voice.TransitionClip is not null)

                voice.Step = voice.TransitionTo;

            voice.TransitionClip = null;

            voice.EngineState=0;

            FadeEngine(voice, dt, 0f);

            StopRolling(voice);

            StopBrakeLoop(voice);

            StopFlange(voice);

            StopSlip(voice);

            return;

        }

        voice.LastPosition = state.Position;

        voice.HadPosition = true;



        // A merge/split can change a bound train's vehicle list without the

        // Train object changing; refresh the enginesound tag so a rake that

        // regained (or lost) its locomotive adopts the right engine audio.

        if (voice.Bound is not null && voice.LastVehicleCount >= 0 &&

            state.VehicleCount != voice.LastVehicleCount)

        {

            voice.EngineTag = EngineTag(voice.EngineOwner);

            voice.EngineTrim = voice.EngineTag is null

                ? 1f : _audio.EngineTrimLinear(voice.EngineTag);

            if ((Suppressed & NativeAudioClasses.CouplingSlack) != 0)

            {

                CouplingSuppressedByNative++;

                voice.LastVehicleCount=state.VehicleCount;

            }

        }



        if (engineAllowed && voice.EngineTag is not null)

            UpdateEngine(dt, voice, state);

        else

        {

            _audio.ReleaseVoice(Tag(voice.AudioIndex,"trans"),500);

            voice.TransitionClip=null;voice.EngineState=0;

            FadeEngine(voice, dt, 0f);

        }



        if(voice.EngineOnly93)return;
        if (rollingAllowed && !state.SilentRail && !state.DisableExtraTrackSounds)
        {

            if ((Suppressed & NativeAudioClasses.Rolling) == 0)

                UpdateRolling(dt, voice, state);

            if ((Suppressed & NativeAudioClasses.Clatter) == 0)

                UpdateClatterBands(voice, state);

        }

        else if ((Suppressed & (NativeAudioClasses.Rolling | NativeAudioClasses.Clatter)) == 0)

            StopRolling(voice,state.SilentRail || state.DisableExtraTrackSounds);



        UpdateBrake(dt, voice, state);

        UpdateFlange(dt, sim, voice, state);

        if ((Suppressed & NativeAudioClasses.Joints) == 0)

            UpdateJoints(dt, voice, state);

        if ((Suppressed & NativeAudioClasses.Points) == 0)

            UpdatePoints(voice, state);

        UpdateSlip(voice, state);

        if ((Suppressed & NativeAudioClasses.CouplingSlack) == 0)

            UpdateCoupling(voice, state);

    }



    private static bool Contains(Span<int> order, int index)

    {

        foreach (int value in order)

            if (value == index)

                return true;

        return false;

    }



    // ------------------------------------------------------------ engine

    // The original ramp, fall and steady factories all read the same
    // emitter reference distance set by the traincar at 0x53cb54.
    private const float RampingEngineReference98 = 25f;

    private void UpdateEngine(float dt, Voice voice, TrainAudioState state)

    {
        _audio.UpdateReleasedEnginePositions98(Tag(voice.AudioIndex,"eng"),
            Tag(voice.AudioIndex,"trans"),state.Position);

        voice.EngineInput = NativeEngineSchedule.Input(state.EngineRunning ? state.EngineLoad : 0f);

        int desired = NativeEngineSchedule.Target(voice.EngineInput);

        voice.EngineStartPlayed=state.EngineRunning;

        if(!state.EngineRunning){FadeEngine(voice,dt,0);return;}

        var action=NativeEngineSchedule.Next(voice.EngineState,voice.Step,desired,_time,voice.TransitionDeadline);

        string engine=voice.EngineTag!;

        if(action is {} next)

        {

            if(next.State==0)

            {

                // Native steady state releases the outgoing transition over

                // its authored duration. The clip's natural end is preserved.

                if(voice.TransitionClip is {} old)

                    _audio.ReleaseVoice(Tag(voice.AudioIndex,"trans"),(int)(_audio.SoundSeconds(old)*1000));

                voice.TransitionClip=null;

                voice.EngineState=0;voice.Step=next.Notch;

            }

            else

            {

                var span=NativeEngineSchedule.Clip(next.State,next.Notch);

                string? clip=span.To>span.From?Pick($"eng_{engine}_up_{span.From}_{span.To}"):

                    Pick($"eng_{engine}_down_{span.From}_{span.To}");

                if(clip is null)

                {

                    // Assets without ramp recordings take the native steady

                    // path; do not substitute another locomotive's recording.

                    _audio.ReleaseVoice(Tag(voice.AudioIndex,"trans"),500);

                    voice.TransitionClip=null;voice.EngineState=0;voice.Step=span.To;

                }

                else

                {

                    if(voice.TransitionClip is not null)_audio.ReleaseVoice(Tag(voice.AudioIndex,"trans"),500);

                    voice.EngineState=next.State;voice.Step=next.Notch;

                    voice.TransitionClip=clip;voice.TransitionTo=span.To;

                    voice.TransitionStarted=_time;

                    voice.TransitionEnd=_time+_audio.SoundSeconds(clip);

                    voice.TransitionDeadline=voice.TransitionEnd-.5;

                    voice.TransitionFadeMs=NativeEngineSchedule.FadeInMs(next.State);

                    // Original transition setter stores a distinct steady-voice hold

                    // deadline: 700 ms falling, 500 ms rising/reversed. The source

                    // factory releases that outgoing voice over another 500 ms.

                    voice.SteadyReleaseAt=_time+NativeEngineSchedule.SteadyHoldSeconds(next.State);

                    _audio.PlayDrivingLoop(clip,Tag(voice.AudioIndex,"trans"),state.Position,0,
                        referenceDistance:RampingEngineReference98,maxDistance:AudibleRange,
                        voiceClass:AudioEngine.VoiceClass.Engine,loop:false);

                    Log(voice.Index,voice.Name,"engine-step",clip,1,1,state.Position,$"{span.From}->{span.To}; native state {next.State}");

                }

            }

        }

        if(voice.TransitionClip is {} transition)

        {

            // Original factory 0x1dd8f4 polls the state-specific +4c deadline,

            // then releases steady +1c over 500 ms. Incoming fades are separate.

            if(_time>=voice.SteadyReleaseAt)

            {

                if(voice.LiveTag is {} steady)_audio.ReleaseVoice(steady,500);

                if(voice.FadeTag is {} fade)_audio.ReleaseVoice(fade,500);

                voice.LiveTag=voice.FadeTag=voice.LiveClip=voice.FadeClip=null;

                voice.LiveGain=voice.FadeGain=0;

                voice.SteadyReleaseAt=double.PositiveInfinity;

            }

            float envelope=Math.Clamp((float)((_time-voice.TransitionStarted)*1000/voice.TransitionFadeMs),0,1);

            _audio.UpdateVoice(Tag(voice.AudioIndex,"trans"),envelope*_audio.SoundGain(transition)*voice.EngineTrim,1,state.Position);

            if(voice.LiveTag is {} live)_audio.UpdateVoice(live,voice.LiveGain*_audio.SoundGain(voice.LiveClip!)*voice.EngineTrim,1,state.Position);

            return;

        }

        string? idle=Pick($"eng_{engine}_idle_{voice.Step}");

        if(idle is null){FadeEngine(voice,dt,0);return;}

        if(voice.LiveClip!=idle || voice.LiveTag is null || !_audio.IsPlaying(voice.LiveTag))

            SwapEngine(voice,idle,state.Position);

        if(voice.LiveTag is {} tag)_audio.UpdateVoice(tag,_audio.SoundGain(idle)*voice.EngineTrim,1,state.Position);

    }



    private void SwapEngine(Voice voice,string clip,Vector3 position)

    {

        if(voice.LiveTag is {} old)_audio.ReleaseVoice(old,250);

        if(voice.FadeTag is {} fade)_audio.ReleaseVoice(fade,250);

        voice.LiveTag=voice.FadeTag=voice.LiveClip=voice.FadeClip=null;

        voice.LiveGain=voice.FadeGain=0;

        string tag=Tag(voice.AudioIndex,"eng");

        // build97-fix13: the engine loop fades to silence at the 900 m audible range where this owner stops it.
        if(_audio.PlayDrivingLoop(clip,tag,position,voice.EngineTrim,referenceDistance:RampingEngineReference98,
            maxDistance:AudibleRange,voiceClass:AudioEngine.VoiceClass.Engine))

        {

            voice.LiveTag=tag;voice.LiveClip=clip;voice.LiveGain=voice.LiveTarget=1;

            Log(voice.Index,voice.Name,"engine-loop",clip,voice.EngineTrim,1,position,

                (voice.EngineTag??"")+"; measured set trim "+

                (20*MathF.Log10(MathF.Max(voice.EngineTrim,1e-4f))).ToString("F2")+" dB");

        }

        else LastFailure="engine voice unavailable";

    }



    private void RampEngine(float dt, Voice voice, Vector3 pos, float pitch)

    {

        float delta = dt / CrossfadeSeconds * 0.9f;

        if (voice.LiveTag is not null)

        {

            voice.LiveGain = MoveTowards(voice.LiveGain, voice.LiveTarget,

                delta);

            if (voice.LiveGain <= 0.001f && voice.LiveTarget <= 0f)

            {

                _audio.Stop(voice.LiveTag);

                voice.LiveTag = null;

                voice.LiveClip = null;

                voice.LiveGain = 0f;

            }

            else if (!_audio.UpdateVoice(voice.LiveTag,

                         voice.LiveGain * _audio.SoundGain(voice.LiveClip!) * voice.EngineTrim,

                         pitch, pos))

            {

                // An Event voice may pre-empt a driving loop; drop the

                // logical slot so the next tick re-creates it.

                voice.LiveTag = null;

                voice.LiveClip = null;

                voice.LiveGain = 0f;

            }

        }

        if (voice.FadeTag is not null)

        {

            voice.FadeGain = MoveTowards(voice.FadeGain, voice.FadeTarget,

                delta);

            if (voice.FadeGain <= 0.001f && voice.FadeTarget <= 0f)

            {

                _audio.Stop(voice.FadeTag);

                voice.FadeTag = null;

                voice.FadeClip = null;

                voice.FadeGain = 0f;

            }

            else if (!_audio.UpdateVoice(voice.FadeTag,

                         voice.FadeGain * _audio.SoundGain(voice.FadeClip!) * voice.EngineTrim,

                         pitch, pos))

            {

                voice.FadeTag = null;

                voice.FadeClip = null;

                voice.FadeGain = 0f;

            }

            else

            {

                // A completed fade-in becomes the live loop.

                if (voice.LiveTag is null && voice.FadeTarget > 0f)

                {

                    voice.LiveTag = voice.FadeTag;

                    voice.LiveClip = voice.FadeClip;

                    voice.LiveGain = voice.FadeGain;

                    voice.LiveTarget = voice.FadeTarget;

                    voice.FadeTag = null;

                    voice.FadeClip = null;

                    voice.FadeGain = 0f;

                    voice.FadeTarget = 0f;

                }

            }

        }

    }



    private void FadeEngine(Voice voice, float dt, float target)

    {

        voice.LiveTarget = target;

        voice.FadeTarget = target;

        RampEngine(dt, voice, voice.LastPosition, 1f);

    }



    private void EngineMaybeStop(Voice voice, TrainAudioState state)

    {

        if (voice.EngineTag is null || !voice.EngineStartPlayed)

            return;

        string? stop = Pick("eng_" + voice.EngineTag + "_stop_1_1",

            "eng_" + voice.EngineTag + "_stop");

        if (stop is not null)

        {

            _audio.Stop(Tag(voice.AudioIndex, "stop"));

            float stopGain=0.8f*voice.EngineTrim;

            _audio.Play(stop, state.Position, stopGain, loop: false,

                instanceKey: Tag(voice.AudioIndex, "stop"));

            Log(voice.Index, voice.Name, "engine-stop", stop, stopGain, 1f,

                state.Position, voice.EngineTag);

        }

        voice.EngineStartPlayed = false;

    }



    // ------------------------------------------------------------ rolling

    private void UpdateRolling(float dt, Voice voice, TrainAudioState state)

    {

        voice.RollingClip ??= Pick("fx_tracksound_idle",

            "fx_in_between_wheel");

        if (voice.RollingClip is null)

            return;

        float speed = MathF.Abs(state.SpeedMetresPerSecond);

        // Between-wheel noise is owned independently by each vehicle; its

        // original policy runs in VehicleWheelAudio, not a train-centre blend.

        if (speed < 0.4f)

        {

            voice.RollingGain = MoveTowards(voice.RollingGain, 0f, dt / CrossfadeSeconds);

            _audio.UpdateVoice(Tag(voice.AudioIndex, "roll"), voice.RollingGain, null, state.Position);

            if (voice.RollingGain <= 0)

                StopRolling(voice);

            return;

        }

        // Wheel/rail contact continues while coasting; engine load must not

        // change the rail sound at an unchanged vehicle speed. AUDIO-FIX-1A: the

        // gain law is shared with the receipt probe so the measured curve cannot

        // drift from the scheduler's.

        float gain = RollingGainForSpeed(speed);

        float pitch = RollingPitchForSpeed(speed);

        if (!voice.RollingOn)

        {

            if (_audio.PlayDrivingLoop(voice.RollingClip,

                Tag(voice.AudioIndex, "roll"), state.Position, 0f, pitch,

                40f, 900f, 1.1f))

            {

                voice.RollingOn = true;

                voice.RollingGain = 0f;

                Log(voice.Index, voice.Name, "rolling", voice.RollingClip,

                    gain, pitch, state.Position,

                    $"{speed * 3.6f:F0} km/h");

            }

            return;

        }

        voice.RollingGain = MoveTowards(voice.RollingGain, gain,

            dt / CrossfadeSeconds);

        if (!_audio.UpdateVoice(Tag(voice.AudioIndex, "roll"), voice.RollingGain,

                pitch, state.Position))

            voice.RollingOn = false;

    }



    private void StopRolling(Voice voice,bool release=false)

    {

        void Stop(string key,bool active)

        {

            if(!active)return;

            if(release)_audio.ReleaseVoice(Tag(voice.AudioIndex,key),250);

            else _audio.Stop(Tag(voice.AudioIndex,key));

        }

        Stop("clang-slow",voice.SlowClangOn);

        Stop("clang-medium",voice.MediumClangOn);

        voice.SlowClangOn=voice.MediumClangOn=false;

        Stop("wheel",voice.WheelLoopOn);

        voice.WheelLoopOn = false;

        voice.WheelLoopGain = 0f;

        if (!voice.RollingOn)

            return;

        Stop("roll",voice.RollingOn);

        voice.RollingOn = false;

        voice.RollingGain = 0f;

    }



    // ------------------------------------------------------------- brake

    private void UpdateBrake(float dt, Voice voice, TrainAudioState state)

    {

        voice.LastSpeed = state.SpeedMetresPerSecond;

        voice.HasLastSpeed = true;

        bool flags = state.BrakeFlag || state.AutopilotBraking;

        // Gravity, friction and an occupancy hold are not an air-brake event.

        bool applied = flags;

        if (!voice.BrakeOn && applied)

        {

            _audio.Stop(Tag(voice.AudioIndex, "air"));

            _audio.Play("fx_airbrakes_start", state.Position, 0.9f,

                loop: false, instanceKey: Tag(voice.AudioIndex, "air"),

                voiceClass: AudioEngine.VoiceClass.Event);

            Log(voice.Index, voice.Name, "brake-apply", "fx_airbrakes_start",

                0.9f, 1f, state.Position, flags ? "brake flag"

                    : "decel");

            if (_audio.PlayDrivingLoop("fx_airbrakes_idle",

                Tag(voice.AudioIndex, "brakeloop"), state.Position, 0.3f, 1f,

                25f, 400f, 1.3f))

                voice.BrakeLoopOn = true;

        }

        else if (voice.BrakeOn && !applied)

        {

            StopBrakeLoop(voice);

            _audio.Stop(Tag(voice.AudioIndex, "air"));

            _audio.Play("fx_airbrakes_stop", state.Position, 0.9f,

                loop: false, instanceKey: Tag(voice.AudioIndex, "air"),

                voiceClass: AudioEngine.VoiceClass.Event);

            Log(voice.Index, voice.Name, "brake-release", "fx_airbrakes_stop",

                0.9f, 1f, state.Position, "");

        }

        voice.BrakeOn = applied;

        if (voice.BrakeLoopOn &&

            !_audio.UpdateVoice(Tag(voice.AudioIndex, "brakeloop"), 0.3f, null,

                state.Position))

            voice.BrakeLoopOn = false;

        // Re-create the applied-air loop if a pre-empting event voice took it.

        if (voice.BrakeOn && !voice.BrakeLoopOn &&

            _audio.PlayDrivingLoop("fx_airbrakes_idle",

                Tag(voice.AudioIndex, "brakeloop"), state.Position, 0.3f, 1f,

                25f, 400f, 1.3f))

            voice.BrakeLoopOn = true;

    }



    private void StopBrakeLoop(Voice voice)

    {

        if (voice.BrakeLoopOn)

            _audio.Stop(Tag(voice.AudioIndex, "brakeloop"));

        voice.BrakeLoopOn = false;

    }



    // ------------------------------------------------------------ flange

    private void UpdateFlange(float dt, TrainSim sim, Voice voice,

        TrainAudioState state)

    {

        float speed = MathF.Abs(state.SpeedMetresPerSecond);

        float radius = float.MaxValue;

        if (speed > 3f && voice.Bound is not null)

        {

            TrackPose a = voice.NativeAnchor93 is{} nativeA?sim.Network.Advance(nativeA.Pose,-3f):voice.Bound.WalkFromFront(-3f);
            TrackPose b = voice.NativeAnchor93 is{} nativeB?sim.Network.Advance(nativeB.Pose,3f):voice.Bound.WalkFromFront(3f);
            float delta = MathF.Abs(NormalizeDeg(

                sim.Network.YawDegAt(b) - sim.Network.YawDegAt(a)));

            if (delta > 0.05f)

                radius = 6f / (delta * MathF.PI / 180f);

        }

        bool squeal = speed > 4f && radius < FlangeRadiusMetres;

        if (squeal)

        {

            float severity = Math.Clamp(

                (FlangeRadiusMetres - radius) / FlangeRadiusMetres, 0f, 1f);

            float gain = MathF.Max(0.08f,

                Math.Clamp(speed / 15f, 0f, 1f) * severity * 0.6f);

            if (!voice.FlangeOn)

            {

                voice.FlangeClip ??= Pick("fx_flange_squeal");

                if (voice.FlangeClip is not null &&

                    _audio.PlayDrivingLoop(voice.FlangeClip,

                        Tag(voice.AudioIndex, "flange"), state.Position, gain,

                        1f, 30f, 500f, 1.2f))

                {

                    voice.FlangeOn = true;

                    Log(voice.Index, voice.Name, "flange", voice.FlangeClip,

                        gain, 1f, state.Position,

                        $"radius {radius:F0} m, {speed * 3.6f:F0} km/h");

                }

            }

            else if (!_audio.UpdateVoice(Tag(voice.AudioIndex, "flange"), gain,

                         null, state.Position))

                voice.FlangeOn = false;

        }

        else

            StopFlange(voice);

    }



    private void StopFlange(Voice voice)

    {

        if (!voice.FlangeOn)

            return;

        _audio.Stop(Tag(voice.AudioIndex, "flange"));

        voice.FlangeOn = false;

    }



    private static float NormalizeDeg(float deg)

    {

        while (deg > 180f) deg -= 360f;

        while (deg < -180f) deg += 360f;

        return deg;

    }



    // ------------------------------------------------------------- joints

    private void UpdateJoints(float dt, Voice voice, TrainAudioState state)

    {

        var joint=NativeTrackAudio.TickJoint(ref voice.JointAccum,ref voice.JointBucket,

            ref voice.ClangRotate,state.SpeedMetresPerSecond,dt,!state.SilentRail && !state.DisableExtraTrackSounds);

        if(!joint.Play)return;

        // The recovered distance buckets rotate through all four rail-joint samples.

        // Junction bump belongs to points passage and is not a substitute for this family.

        string clip="fx_wheel_clang"+joint.Variant;

        string jointTag=Tag(voice.AudioIndex,"joint"+(joint.Bucket&1));

        _audio.Stop(jointTag);

        _audio.Play(clip, state.Position, joint.Gain, loop: false,

            instanceKey: jointTag,

            voiceClass: AudioEngine.VoiceClass.Event, referenceDistance:30f, maxDistance:10000f,

            absoluteGain:true, rolloff:1f);

        Log(voice.Index, voice.Name, "joint", clip, joint.Gain, 1f, state.Position,

            $"bucket {joint.Bucket}, {NativeTrackAudio.Kmh(state.SpeedMetresPerSecond):F0} km/h; "+

            "recovered four-variant rail-joint sequence");

    }



    private void UpdateClatterBands(Voice voice,TrainAudioState state)

    {

        UpdateClatterBand(voice,state,NativeTrackAudio.Slow,"fx_wheel_clang_slow","clang-slow",

            ref voice.SlowClangOn,ref voice.SlowClangGain);

        UpdateClatterBand(voice,state,NativeTrackAudio.Medium,"fx_wheel_clang_slow_med","clang-medium",

            ref voice.MediumClangOn,ref voice.MediumClangGain);

    }

    private void UpdateClatterBand(Voice voice,TrainAudioState state,NativeTrackAudio.Band band,

        string clip,string key,ref bool on,ref float gain)

    {

        string tag=Tag(voice.AudioIndex,key);

        on=on&&_audio.IsPlaying(tag);

        var next=NativeTrackAudio.UpdateBand(state.SpeedMetresPerSecond,band,on);

        if(!next.Active)

        {

            if(on)_audio.ReleaseVoice(tag,250);

            on=false;return;

        }

        if(next.Gain is float commanded)gain=commanded;

        float pitch=NativeTrackAudio.Pitch(next.FrequencyHz);

        if(!on)

        {

            on=_audio.PlayDrivingLoop(clip,tag,state.Position,gain,pitch,30,10000,1,absoluteGain:true);

            if(on)Log(voice.Index,voice.Name,"clatter-loop",clip,gain,pitch,state.Position,

                $"native {band.Min}..{band.Max} km/h");

        }

        else on=_audio.UpdateVoice(tag,gain,pitch,state.Position);

    }



    // --------------------------------------------------------- junctions

    /// <summary>Wheels-over-points: the original clip set is triggered when the

    /// front passes a switch. The next-junction distance jumping forward is

    /// the public-state traversal edge (distance shrinks, then resets to the

    /// following switch).</summary>

    private void UpdatePoints(Voice voice, TrainAudioState state)

    {

        if (voice.Bound is null)

            return;

        float distance = voice.Bound.NextJunctionDistance(out _, out _);

        float? last = voice.LastJunctionDistance;

        voice.LastJunctionDistance = distance;

        if (last is not float previous || float.IsInfinity(distance))

            return;

        bool passed = previous <= 2.5f && distance > previous + 5f;

        if (!passed || MathF.Abs(state.SpeedMetresPerSecond) < 1f)

            return;

        _pointsRotate = (_pointsRotate + 1) % 6;

        string clip = "fx_points" + (_pointsRotate + 1);

        float gain = Math.Clamp(MathF.Abs(state.SpeedMetresPerSecond) / 20f,

            0.2f, 0.7f);

        _audio.Stop(Tag(voice.AudioIndex, "points"));

        _audio.Play(clip, state.Position, gain, loop: false,

            instanceKey: Tag(voice.AudioIndex, "points"),

            voiceClass: AudioEngine.VoiceClass.Event);

        Log(voice.Index, voice.Name, "points", clip, gain, 1f,

            state.Position, $"{state.SpeedMetresPerSecond * 3.6f:F0} km/h");

    }



    // --------------------------------------------------------- wheel slip

    private void UpdateSlip(Voice voice, TrainAudioState state)

    {

        if (!state.WheelSlip)

        {

            StopSlip(voice);

            return;

        }

        if (voice.SlipOn)

        {

            if (!_audio.UpdateVoice(Tag(voice.AudioIndex, "slip"), 0.7f, null,

                    state.Position))

                voice.SlipOn = false;

            return;

        }

        voice.SlipClip ??= Pick("fx_wheelslip_idle");

        string? start = Pick("fx_wheelslip_start");

        if (start is not null)

        {

            _audio.Stop(Tag(voice.AudioIndex, "slipstart"));

            _audio.Play(start, state.Position, 0.9f, loop: false,

                instanceKey: Tag(voice.AudioIndex, "slipstart"));

            Log(voice.Index, voice.Name, "slip-start", start, 0.9f, 1f,

                state.Position, "");

        }

        if (voice.SlipClip is not null &&

            _audio.PlayDrivingLoop(voice.SlipClip, Tag(voice.AudioIndex, "slip"),

                state.Position, 0.7f, 1f, 30f, 600f, 1.2f))

        {

            voice.SlipOn = true;

            Log(voice.Index, voice.Name, "slip", voice.SlipClip, 0.7f, 1f,

                state.Position, "");

        }

    }



    private void StopSlip(Voice voice)

    {

        if (!voice.SlipOn)

            return;

        _audio.Stop(Tag(voice.AudioIndex, "slip"));

        voice.SlipOn = false;

        string? stop = Pick("fx_wheelslip_stop");

        if (stop is not null)

        {

            _audio.Play(stop, voice.LastPosition, 0.9f, loop: false,

                instanceKey: Tag(voice.AudioIndex, "slipstop"));

            Log(voice.Index, voice.Name, "slip-stop", stop, 0.9f, 1f,

                voice.LastPosition, "");

        }

    }



    // ------------------------------------------------------------ coupling

    private void UpdateCoupling(Voice voice, TrainAudioState state)

    {

        if (voice.LastVehicleCount < 0)

        {

            voice.LastVehicleCount = state.VehicleCount;

            return;

        }

        if (state.VehicleCount != voice.LastVehicleCount)

        {

            // Defence in depth: the call site already skips this owner under the mask, but

            // the deterministic rotation must never be the source of a coupling sound in a

            // native session even if a future caller forgets the mask.

            if ((Suppressed & NativeAudioClasses.CouplingSlack) != 0)

            {

                CouplingSuppressedByNative++;

                voice.LastVehicleCount = state.VehicleCount;

                return;

            }

            _slackRotate = (_slackRotate + 1) % 3;

            string clip = "fx_slack" + _slackRotate;

            float gain = Math.Clamp(0.4f +

                MathF.Abs(state.SpeedMetresPerSecond) / 12f, 0.4f, 1f);

            _audio.Stop(Tag(voice.AudioIndex, "slack"));

            _audio.Play(clip, state.Position, gain, loop: false,

                instanceKey: Tag(voice.AudioIndex, "slack"));

            CouplingStarts++;

            Log(voice.Index, voice.Name, "coupling", clip, gain, 1f,

                state.Position, state.VehicleCount > voice.LastVehicleCount

                    ? $"coupled {voice.LastVehicleCount}->{state.VehicleCount}"

                    : $"uncoupled {voice.LastVehicleCount}->{state.VehicleCount}");

            voice.LastVehicleCount = state.VehicleCount;

        }

    }



    private static float MoveTowards(float value, float target, float maxDelta)

    {

        if (value < target)

            return MathF.Min(target, value + maxDelta);

        return MathF.Max(target, value - maxDelta);

    }



    private void StopVoice(Voice voice)

    {

        foreach (string effect in new[] { "trans", "start", "stop", "air", "points",

            "joint0", "joint1", "slack", "slipstart", "slipstop" })

            _audio.Stop(Tag(voice.AudioIndex, effect));

        voice.TransitionClip = null;

        voice.EngineState=0;

        if (voice.LiveTag is not null)

            _audio.Stop(voice.LiveTag);

        if (voice.FadeTag is not null)

            _audio.Stop(voice.FadeTag);

        StopRolling(voice);

        StopBrakeLoop(voice);

        StopFlange(voice);

        StopSlip(voice);

        voice.LiveTag = null;

        voice.FadeTag = null;

        voice.LiveClip = null;

        voice.FadeClip = null;

    }



    public readonly record struct VoiceTrace(int Index, string Name,

        string? EngineTag, int Step, float Load, string? LiveClip,

        float LiveGain, string? FadeClip, float FadeGain, bool Rolling,

        float RollingGain, bool BrakeLoop, bool Flange, bool Slip)

    {

        public string? TransitionClip { get; init; }

        public double TransitionRemainingSeconds { get; init; }

        /// <summary>The per-set loudness trim applied to this engine voice (1 = untrimmed).</summary>

        public float EngineTrim { get; init; }

        /// <summary>Set trim in dB (linear voice gain is <see cref="EngineTrim"/>).</summary>

        public float EngineTrimDb =>

            20f*(float)Math.Log10(Math.Max(EngineTrim,1e-4f));

    }



    /// <summary>Per-frame readback for acceptance sampling/diagnostics.</summary>

    public VoiceTrace? Trace(int index)

    {

        foreach (Voice v in _voices)

            if (v.Index == index)

                return new VoiceTrace(v.Index, v.Name, v.EngineTag, v.Step,

                    v.EngineInput, v.LiveClip, v.LiveGain, v.FadeClip,

                    v.FadeGain, v.RollingOn, v.RollingGain, v.BrakeLoopOn,

                    v.FlangeOn, v.SlipOn)

                { TransitionClip = v.TransitionClip,

                  TransitionRemainingSeconds = Math.Max(0, v.TransitionEnd - _time),

                  EngineTrim = v.EngineTrim };

        return null;

    }



    public string StatsLine()

    {

        var parts = new List<string>();

        foreach (Voice v in _voices)

            parts.Add($"{v.Name}:{(v.EngineTag is null ? "wagon" : v.EngineTag)}" +

                $"/step{v.Step}" +

                (v.RollingOn ? "/roll" : "") + (v.BrakeLoopOn ? "/brk" : "") +

                (v.FlangeOn ? "/flange" : "") + (v.SlipOn ? "/slip" : ""));

        return $"{_voices.Count} trains, {ActiveEngineLoops} engine slots, " +

            $"{ActiveRollingLoops} rolling, " +

            $"{_audio.CountVoices(AudioEngine.VoiceClass.Driving)} driving / " +

            $"{_audio.CountVoices(AudioEngine.VoiceClass.Event)} event / " +

            $"{_audio.CountVoices(AudioEngine.VoiceClass.Critical)} critical voices" +

            (parts.Count > 0 ? " | " + string.Join(", ", parts) : "") +

            (LastFailure.Length > 0 ? " | last: " + LastFailure : "");

    }



    public void Dispose() => Reset();

}

