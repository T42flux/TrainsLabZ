namespace TrainzLab.Engine;

/// <summary>The decoded announcement state machine (native 0x53dbe4).
///
/// Gates: EngineSoundSpec frame non-null, member+0x420 != 0, EngineControls+0x200 fuel > 0.
/// With |member+0xb10| &gt;= 1.0 the old voice (+0xb94) is released with a 3000 ms fade, the
/// timer (+0x8cc) clears and the state (+0xb90) becomes -1. Otherwise the timer accumulates
/// dt and classifies: &gt;150 -&gt; 2, &gt;90 -&gt; 1, &gt;30 -&gt; 0, else keep. On a state
/// change (or a missing voice with a valid state) the old voice is released (2000 ms), the
/// clip for the state is created as a looping voice (pitch 0.5, 22050 Hz, fade-in 2000) and
/// the state is stored. Keys: -1 piston_stroke4, 0 loco_stationary_fast, 1 loco_stationary_med,
/// 2 loco_stationary_slow. Captured: +0x420=0, state -1, timer 0 on all 81 cars (not taken).
/// </summary>
public sealed class NativeAnnouncementSound
{
    public const double FastSeconds = 30d;
    public const double MedSeconds = 90d;
    public const double SlowSeconds = 150d;
    public const float SpeedingAwaySpeed = 1f;

    /// <summary>member+0xb90.</summary>
    public int State { get; private set; } = -1;
    /// <summary>member+0x8cc.</summary>
    public double Timer { get; private set; }
    /// <summary>member+0xb94 % 0: a voice exists.</summary>
    public bool VoiceActive { get; private set; }

    public static string Key(int state) => state switch
    {
        -1=>"piston_stroke4",
        0=>"loco_stationary_fast",
        1=>"loco_stationary_med",
        2=>"loco_stationary_slow",
        _=>throw new ArgumentOutOfRangeException(nameof(state)),
    };

    /// <summary>One decoded update. Returns the action label for verification.</summary>
    public string Update(float speedAbs,float dt,NativeAudioSeam? seam,TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        if(!float.IsFinite(speedAbs)||!float.IsFinite(dt)||dt<0)
            throw new ArgumentOutOfRangeException(nameof(speedAbs));
        if(seam?.StopAnnouncement is null||seam.StartAnnouncement is null||
            seam.ResolveAnnouncement is null)
            throw new NotSupportedException(
                "No producer bound for the announcement audio seam (0x53dbe4): the "+
                "EngineSoundSpec clip join and the looping voice host are missing.");
        if(speedAbs>=SpeedingAwaySpeed)
        {
            if(VoiceActive)
            {
                seam.StopAnnouncement(car,3000f);
                VoiceActive=false;
            }
            Timer=0;State=-1;
            return "release";
        }
        Timer+=dt;
        int next=State;
        if(Timer>SlowSeconds)next=2;
        else if(Timer>MedSeconds)next=1;
        else if(Timer>FastSeconds)next=0;
        if(next!=State||(!VoiceActive&&next!=-1))
        {
            if(VoiceActive)seam.StopAnnouncement(car,2000f);
            string clip=seam.ResolveAnnouncement(car,next)
                ?? throw new NotSupportedException(
                    "No producer bound for the announcement clip of state "+next+" for car '"+
                    car.SourceKey+"' (EngineSoundSpec folder key join).");
            seam.StartAnnouncement(clip,car);
            State=next;VoiceActive=true;
            return "create";
        }
        return "none";
    }
}
