#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.IO;

namespace TrainzLab.Engine;

/// <summary>Explicit original SoundScript RNG services. Driver binds its existing
/// session owner; Surveyor binds the application environment owner, never a
/// fabricated Driver World. These callbacks must share ONE actual RNG stream.</summary>
public sealed class ScenerySoundRandom27
{
    public object Identity {get;}
    private readonly Func<int,int,int> _integer;
    private readonly Func<float,float,float> _range;
    public ScenerySoundRandom27(object actualIdentity,Func<int,int,int> integer,Func<float,float,float> range)
    {Identity=actualIdentity??throw new ArgumentNullException(nameof(actualIdentity));_integer=integer??throw new ArgumentNullException(nameof(integer));_range=range??throw new ArgumentNullException(nameof(range));}
    public int Integer(int minimum,int maximum)=>_integer(minimum,maximum);
    public float Range(float minimum,float maximum)=>_range(minimum,maximum);
}

/// <summary>Application-lifetime editor environment, with borrowed original RNG
/// and actual global clock. Layer hiding never stops or offsets this clock.
/// Construct once at host startup, not on each editor/route entry.</summary>
public sealed class ScenerySoundEnvironment27
{
    private readonly NativeOriginalRandom _random;
    private readonly Func<double> _actualSeconds;
    private readonly int _thread=Environment.CurrentManagedThreadId;
    public ScenerySoundRandom27 Random {get;}
    private ScenerySoundEnvironment27(NativeOriginalRandom random,Func<double> actualGlobalSeconds)
    {
        _random=random;_actualSeconds=actualGlobalSeconds??throw new ArgumentNullException(nameof(actualGlobalSeconds));
        Random=new(random,(a,b)=>{Owner();return _random.Range(a,b);},(a,b)=>{Owner();return _random.Range(a,b);});
    }
    private void Owner(){if(Environment.CurrentManagedThreadId!=_thread)throw new InvalidOperationException("Environment RNG requires original owning thread/order.");}
    // Original8665e8: initialized host clock microseconds*.001 (or ad0f64
    // milliseconds fallback), saturating VCVT.U32 then uint32 +10, ad3228.
    public static uint StartupSeed(double actualHostMilliseconds)
    {
        if(!double.IsFinite(actualHostMilliseconds)||actualHostMilliseconds<0)throw new ArgumentOutOfRangeException(nameof(actualHostMilliseconds));
        uint clock=actualHostMilliseconds>=uint.MaxValue?uint.MaxValue:(uint)actualHostMilliseconds;
        return unchecked(clock+10u);
    }
    public static ScenerySoundEnvironment27 AtApplicationStartup(double actualHostMilliseconds,Func<double> actualGlobalSeconds)
        =>new(new NativeOriginalRandom(StartupSeed(actualHostMilliseconds)),actualGlobalSeconds);
    /// <summary>Borrow an already seeded/advanced application stream instead of
    /// resetting it when entering Surveyor from an existing host.</summary>
    public static ScenerySoundEnvironment27 Borrow(NativeOriginalRandom actualApplicationRandom,Func<double> actualGlobalSeconds)
        =>new(actualApplicationRandom??throw new ArgumentNullException(nameof(actualApplicationRandom)),actualGlobalSeconds);
    public NativeOriginalRandom.Snapshot CaptureRandom(){Owner();return _random.Capture();}
    public NativeOriginalRandom BorrowSharedRandom(){Owner();return _random;}
    public static double NativeDayPhase(double actualEnvironmentHours)
    {
        if(!double.IsFinite(actualEnvironmentHours))throw new ArgumentOutOfRangeException(nameof(actualEnvironmentHours));
        double hours=actualEnvironmentHours%24;if(hours<0)hours+=24;
        return (hours<12?hours+12:hours-12)/24; // Existing environment clock is phase0 at noon.
    }
    public float Clock
    {
        get{Owner();double seconds=_actualSeconds();if(!double.IsFinite(seconds)||seconds<0||seconds>float.MaxValue)throw new InvalidDataException("Invalid actual editor environment clock.");return (float)seconds;}
    }
}
#endif
