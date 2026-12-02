namespace TrainzLab.Engine;

/// <summary>The decoded steam-locomotive exhaust/chuff updater (native 0x524a30) and its
/// trigger (0x525f90).
///
/// Trigger 0x525f90 walks the member+0x434 Bogey list and calls 0x524a30 once for the first
/// bogie whose +0x290 direct-drive byte is nonzero, passing phase=(p+p)*pi with p = the
/// animation phase (+0x37c+0x4c, 0 when the animation pointer is null). Native 0x534f14
/// advances this field from wheel travel/animdist; it is not a radius.
///
/// 0x524a30: kmh = |speed*3.6|; f15 = f1fc*f1f8 - f200 (steam-engine ints at +0x244); the beat
/// test is (int)(Phase/(2pi/f15)) == (int)(phase/(2pi/f15)). On equality the piston slot
/// (+0xc18) is cleared without a vtable release, Phase=phase and the smoke hiss is updated; on
/// inequality with a piston present the piston is cleared and the call returns before any phase
/// or smoke store. Otherwise the branch map of the executed sweep is followed: states 0 (steam
/// loop, rate /50), 1 (steam_loop_med, rate /15, recreate to 0 at >=35 km/h), 2 (piston mode),
/// cold-create into +0xc14 before the med probe with the fallback piston copy at <=30 km/h,
/// state-0 creation above 30 km/h, and the lazily created smoke hiss with
/// pitch = clamp(4 - (kmh - 10), 0, 0.5) on every smoke visit.
/// </summary>
public sealed class NativeMemberSteamSound
{
    public const uint SampleRate = 22050;
    public const float Pi = MathF.PI;

    public int State { get; private set; }              // +0x484: 0 loop, 1 med loop, 2 piston
    public float Phase { get; private set; }            // +0xc04 previous phase
    public int Variant { get; private set; }            // +0xc08 piston variant
    public float RateBase { get; private set; }         // +0xba4 (22050.0 only by loop creates)
    public string? SteamKey { get; private set; }        // +0xc14
    public string? PistonKey { get; private set; }       // +0xc18
    public string? SmokeKey { get; private set; }        // +0xbac
    public float SpeedKmh { get; private set; }
    public int Updates { get; private set; }

    public List<(string Kind,string Clip,float ReferenceDistance,bool Loop,uint Rate)> Created { get; }=[];
    public List<(string Kind,uint Rate)> Rates { get; }=[];
    public List<(string Kind,float Pitch)> Pitches { get; }=[];
    public List<(string Kind,float Fade)> Released { get; }=[];
    public List<float> SmokePitches { get; }=[];
    public List<int> Variants { get; }=[];
    public List<int> States { get; }=[];
    public int BeatTests { get; private set; }
    public int MissingMediumAliasRepairs { get; private set; }

    public readonly record struct Engine(int F1f8,int F1fc,int F200);

    private NativeNumberedSteamSound98? _numbered;

    internal bool TriggerNumbered98(byte soundActive, double fuel, float speed,
        Engine? engine, IReadOnlyList<NativeMemberBogeyList.Item> bogeys, NativeAudioSeam? seam,
        TrainVehicle car, NativeSteamControlOwner? controls)
    {
        if (car.Spec.NumberedSteamAudio98 is not { } bank) return false;
        if (soundActive == 0 || !(fuel > 0d)) return true;
        var bogie = bogeys.FirstOrDefault(item => item.SteamChuff != 0) ??
            bogeys.FirstOrDefault(item => item.Animation is not null);
        if (bogie is null) return true;
        if (engine is not { } spec || controls is null || seam is null)
            throw new InvalidDataException("Numbered steam sound is missing its native steam control owner.");
        int strokes = checked(spec.F1f8 * spec.F1fc - spec.F200);
        float rpm = NativeNumberedSteamSound98.WheelRpm(speed, bogie.AnimationDistance, controls.Wheels.State[2]);
        float strength = NativeNumberedSteamSound98.ExhaustStrength(controls.Mechanical.Cutoff,
            controls.Thermal.ChestPressure(), controls.Specification[0x288]);
        (_numbered ??= new(bank)).Update(rpm, bogie.AnimationPhase, strokes, strength, seam, car);
        return true;
    }

    /// <summary>Decoded 0x525f90 trigger: first steam-chuff bogie drives the updater once.</summary>
    public bool Trigger(byte soundActive,double fuel,float speedMps,float dt,int managerMode,
        bool hasManagerDemand,double managerDemand,Engine? engine,
        IReadOnlyList<NativeMemberBogeyList.Item> bogeys,NativeAudioSeam? seam,TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(bogeys);
        if(soundActive==0)return false;
        if(!(fuel>0d))return false;
        foreach(var bogie in bogeys)
        {
            if(bogie.SteamChuff==0)continue;
            float animationPhase=bogie.AnimationPhase;
            float phase=(animationPhase+animationPhase)*Pi;
            Update(soundActive,fuel,speedMps,dt,phase,managerMode,hasManagerDemand,
                managerDemand,engine,seam,car);
            if(seam?.RepairMissingSteamMediumFallback==true)RepairMissingMediumAlias(seam,car);
            return true;
        }
        return false;
    }

    /// <summary>Explicit desktop content repair, separate from the unchanged
    /// decoded updater below. The shipped PB15 set has no medium loop. Its
    /// fallback puts one non-looping piston in both native slots; retaining the
    /// loop alias traps all later calls in state2 RATE with a zero rate base.
    /// Clear only that redundant alias. The piston keeps playing its tail and
    /// the original beat/variant and >30km/h loop branches continue normally.
    /// No recording, gain, threshold, native clock or saved state is invented.</summary>
    private void RepairMissingMediumAlias(NativeAudioSeam seam,TrainVehicle car)
    {
        if(State!=2||SteamKey is null||SteamKey!=PistonKey||
            seam.SteamClipExists?.Invoke(car,"steam_loop_med.wav")!=false)return;
        seam.ReleaseSteamVoice!(car,"steam",-1f);
        Released.Add(("steam",-1f));SteamKey=null;MissingMediumAliasRepairs++;
    }

    /// <summary>The decoded 0x524a30 body for a resolved phase.</summary>
    public void Update(byte soundActive,double fuel,float speedMps,float dt,float phase,
        int managerMode,bool hasManagerDemand,double managerDemand,Engine? engine,
        NativeAudioSeam? seam,TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        Updates++;
        if(!float.IsFinite(speedMps)||!float.IsFinite(dt)||dt<0||!float.IsFinite(phase))
            throw new ArgumentOutOfRangeException(nameof(speedMps));
        if(seam?.ResolveSteamClip is null||seam.StartSteamVoice is null||
            seam.SetSteamRate is null||seam.SetSteamPitch is null||seam.ReleaseSteamVoice is null)
            throw new NotSupportedException(
                "No producer bound for the steam exhaust/chuff seam (0x524a30): the "+
                "EngineSoundSpec steam folder join and voice host are missing.");
        // Frame-null gate: the native returns before the kmh conversion; the seam's clip
        // resolver is the frame owner in the port.
        SpeedKmh=MathF.Abs(speedMps*3.6f);
        float kmh=SpeedKmh;
        // The +0x8c4 external steam context (dormant in the capture) is a named producer.
        // Delegate selection: manager mode 2 with a real demand gives (1.0,1000), else
        // (0.35,350); non-mode-2 gives (1.0,1000).
        float s17,u;
        if(managerMode==2)
        {
            bool hot=hasManagerDemand&&managerDemand!=0d;
            s17=hot?1f:0.35f;u=hot?1000f:350f;
        }
        else{s17=1f;u=1000f;}
        bool loop=SteamKey is not null;
        // RATE runs when a loop exists and (kmh>25 or a non-zero state). One decoded edge
        // falls through to the beat test: state 1 at kmh<=10 (section 4.3).
        if(loop&&(kmh>25f||State!=0)&&!(kmh<=10f&&State==1))
        {
            Rate(kmh,phase,s17,u,seam,car);
            return;
        }
        // Beat test.
        if(engine is not { } e)
            throw new NotSupportedException(
                "No producer bound for the member steam-engine ints (+0x244: +0x1f8/+0x1fc/"+
                "+0x200) used by the steam exhaust/chuff updater; a steam-chuff bogie is present "+
                "on car '"+car.SourceKey+"'.");
        float f15=(float)(e.F1fc*e.F1f8-e.F200);
        float spacing=6.2831855f/f15;
        int beatPhase=(int)(Phase/spacing);
        int beatNow=(int)(phase/spacing);
        BeatTests++;
        if(beatPhase==beatNow)
        {
            if(PistonKey is not null)
            {
                seam.ReleaseSteamVoice(car,"piston",-1f);
                Released.Add(("piston",-1f));
                PistonKey=null;
            }
            else
            {
                Phase=phase;
                States.Add(State);
            }
            Smoke(kmh,seam,car);
            return;
        }
        if(PistonKey is not null)
        {
            seam.ReleaseSteamVoice(car,"piston",-1f);
            Released.Add(("piston",-1f));
            PistonKey=null;
            return;
        }
        // NE without a piston.
        if((kmh<=15f&&!loop)||kmh<10f)
        {
            if(loop)
            {
                seam.ReleaseSteamVoice(car,"steam",1000f);
                Released.Add(("steam",1000f));
                SteamKey=null;
            }
            State=2;States.Add(2);
            PistonKey=CreatePiston(kmh,phase,s17,u,seam,car);
            Smoke(kmh,seam,car);
            return;
        }
        if(loop)
        {
            Phase=phase;States.Add(State);
            Smoke(kmh,seam,car);
            return;
        }
        // Cold create: the loop slot is created before the med probe.
        bool med=seam.SteamClipExists?.Invoke(car,"steam_loop_med.wav")??false;
        if(med)
        {
            CreateLoop("steam_loop_med.wav",50f,true,seam,car);
            State=1;States.Add(1);
        }
        else if(kmh<=30f)
        {
            // FALLBACK one-shot placed into +0xc14 first, then copied into +0xc18.
            State=2;States.Add(2);
            string key=CreatePiston(kmh,phase,s17,u,seam,car);
            PistonKey=key;
            SteamKey=key; // both slots share the voice reference
        }
        else
        {
            CreateLoop("steam_loop.wav",400f,true,seam,car);
            State=0;States.Add(0);
        }
        Phase=phase;
        Smoke(kmh,seam,car);
    }

    /// <summary>The decoded +0xc14 release (vtable+0x3c(1000) then slot clear).</summary>
    public void ReleaseLoop(NativeAudioSeam? seam,TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        if (_numbered is not null && seam is not null) _numbered.ReleaseLoop(seam, car, 1000f);
        if(SteamKey is null)return;
        if(seam?.ReleaseSteamVoice is null)
            throw new NotSupportedException(
                "No producer bound for the steam loop release (+0xc14, vtable+0x3c(1000)).");
        seam.ReleaseSteamVoice(car,"steam",1000f);
        Released.Add(("steam",1000f));
        SteamKey=null;
    }

    private void Rate(float kmh,float phase,float s17,float u,NativeAudioSeam seam,TrainVehicle car)
    {
        if(kmh>10f)
        {
            if(State==1)
            {
                uint rate=(uint)(kmh*RateBase/15f);
                seam.SetSteamRate!(car,"steam",rate);Rates.Add(("steam",rate));
                if(kmh<35f){Phase=phase;States.Add(State);Smoke(kmh,seam,car);return;}
                // state 1 -> 0 RECREATE.
                seam.ReleaseSteamVoice!(car,"steam",1000f);Released.Add(("steam",1000f));
                SteamKey=null;
                CreateLoop("steam_loop.wav",400f,true,seam,car);
                State=0;States.Add(0);
                Phase=phase;Smoke(kmh,seam,car);
                return;
            }
            uint rate50=(uint)(kmh*RateBase/50f);
            seam.SetSteamRate!(car,"steam",rate50);Rates.Add(("steam",rate50));
            if(kmh<30f){MedCreateRate(kmh,phase,seam,car);return;}
            Phase=phase;States.Add(State);Smoke(kmh,seam,car);
            return;
        }
        uint rateLow=(uint)(kmh*RateBase/50f);
        seam.SetSteamRate!(car,"steam",rateLow);Rates.Add(("steam",rateLow));
        MedCreateRate(kmh,phase,seam,car);
    }

    private void MedCreateRate(float kmh,float phase,NativeAudioSeam seam,TrainVehicle car)
    {
        bool med=seam.SteamClipExists?.Invoke(car,"steam_loop_med.wav")??false;
        if(!med){Phase=phase;States.Add(State);Smoke(kmh,seam,car);return;}
        seam.ReleaseSteamVoice!(car,"steam",1000f);Released.Add(("steam",1000f));
        SteamKey=null;
        CreateLoop("steam_loop_med.wav",400f,true,seam,car);
        State=1;States.Add(1);
        Phase=phase;Smoke(kmh,seam,car);
    }

    private void CreateLoop(string key,float referenceDistance,bool looping,
        NativeAudioSeam seam,TrainVehicle car)
    {
        string clip=seam.ResolveSteamClip!(car,key)
            ??throw new NotSupportedException(
                "No producer bound for the steam clip '"+key+"' for car '"+car.SourceKey+"'.");
        seam.StartSteamVoice!(car,"steam",clip,referenceDistance,looping,SampleRate);
        Created.Add(("steam",clip,referenceDistance,looping,SampleRate));
        SteamKey=clip;RateBase=SampleRate;
    }

    private string CreatePiston(float kmh,float phase,float s17,float u,
        NativeAudioSeam seam,TrainVehicle car)
    {
        string key="piston_stroke"+((Variant&3)+1)+".wav";
        string clip=seam.ResolveSteamClip!(car,key)
            ??throw new NotSupportedException(
                "No producer bound for the piston clip '"+key+"' for car '"+car.SourceKey+"'.");
        float pitch=kmh<5f?(kmh/5f)*s17*1000f:kmh<30f?u:kmh<50f?(1f-(kmh-30f)/20f)*s17*1000f:u;
        seam.StartSteamVoice!(car,"piston",clip,100f,false,SampleRate);
        Created.Add(("piston",clip,100f,false,SampleRate));
        Variant=(Variant+1)&3;Variants.Add(Variant);
        Phase=phase;
        // The decoded order is SetPitch after Attach; the port records it after creation.
        seam.SetSteamPitch!(car,"piston",Math.Clamp(pitch/1000f,0f,1f));
        Pitches.Add(("piston",Math.Clamp(pitch/1000f,0f,1f)));
        return clip;
    }

    private void Smoke(float kmh,NativeAudioSeam seam,TrainVehicle car)
    {
        if(SmokeKey is null)
        {
            string clip=seam.ResolveSteamClip!(car,"smoke_stack_hiss.wav")
                ??throw new NotSupportedException(
                    "No producer bound for the smoke clip 'smoke_stack_hiss.wav' for car '"+
                    car.SourceKey+"'.");
            seam.StartSteamVoice!(car,"smoke",clip,5f,true,SampleRate);
            Created.Add(("smoke",clip,5f,true,SampleRate));
            SmokeKey=clip;
        }
        float pitch=Math.Clamp(4f-(kmh-10f),0f,0.5f);
        seam.SetSteamPitch!(car,"smoke",pitch);
        SmokePitches.Add(pitch);
        Pitches.Add(("smoke",pitch));
    }
}
