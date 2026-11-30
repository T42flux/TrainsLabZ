namespace TrainzLab.Engine;

/// <summary>Security-audio selection owners (decoded main block 0x5804e0..0x580888).
///
/// The nearest-member pass skips derailed members (+0x9b0) and the sound gate (+0xb5f), then
/// writes the selection OUTPUT to member+0x8d0 through 0x521074 and applies it to the member's
/// +0x434 sound-item list. When the nearest member is within 160 m the manager requests track
/// audio (0x57e894(manager, member, dt): accumulator manager+0x27c += |speed| * dt, bands
/// 5.0/7.5/15.0, requires member+0xabc and +0xb5f == 0); otherwise both manager audio
/// resource handles (+0x24c, +0x268) are released with vtable+0x3c(0xfa) and cleared.</summary>
public sealed class NativeManagerAudioResources
{
    public object? FrontHandle { get; set; }   // +0x24c
    public object? RearHandle { get; set; }    // +0x268
    public int Cancels { get; private set; }
    public int Releases { get; private set; }
    public Action<object>? Release { get; init; }

    /// <summary>Release both handles (vtable+0x3c(0xfa)) and clear the slots.</summary>
    public void Cancel()
    {
        Cancels++;
        if(FrontHandle is not null)
        {
            Release?.Invoke(FrontHandle);
            Releases++;
            FrontHandle=null;
        }
        if(RearHandle is not null)
        {
            Release?.Invoke(RearHandle);
            Releases++;
            RearHandle=null;
        }
    }
}

/// <summary>The decoded track-audio band mapping: |speed| * dt is accumulated in
/// manager+0x27c, mapped to four distance buckets with thresholds 5 / 7.5 / 15 / 17.5 m.
/// At 17.5 m it wraps to bucket zero. Historical *Seconds property names are retained
/// for source compatibility; their values are distances, not playback timers.</summary>
public readonly record struct NativeTrackAudioRequest(uint MemberIdentity,int Band,
    double AccumulatedSeconds,float Speed)
{
    public const double FirstBandSeconds = 5d;
    public const double SecondBandSeconds = 7.5d;
    public const double TopBandSeconds = 15d;
    public const double CycleMeters = 17.5d;

    public static NativeTrackAudioRequest Build(uint memberIdentity,double accumulator,
        float speedMetresPerSecond,float dt,out double updatedAccumulator)
    {
        if(!float.IsFinite(dt)||dt<0)throw new ArgumentOutOfRangeException(nameof(dt));
        if(!float.IsFinite(speedMetresPerSecond))
            throw new ArgumentOutOfRangeException(nameof(speedMetresPerSecond));
        accumulator+=Math.Abs((double)speedMetresPerSecond)*dt;
        int band;
        if(accumulator<FirstBandSeconds)band=0;
        else if(accumulator<SecondBandSeconds)band=1;
        else if(accumulator<TopBandSeconds)band=2;
        else if(accumulator<CycleMeters)band=3;
        else
        {
            band=0;
            accumulator-=CycleMeters;
        }
        updatedAccumulator=accumulator;
        return new(memberIdentity,band,accumulator,speedMetresPerSecond);
    }
}

/// <summary>The member+0x434 circular Bogey-chunk list (Verified by the steam-branch decode;
/// the earlier "sound-item list" model was wrong). 0x521074 walks it applying the nearest-member
/// selection to each bogie through its virtual; 0x525f90 walks it looking for the first bogie
/// whose +0x290 steam-chuff byte is nonzero. The port populates the list from the real authored
/// SourceParts bogies (the axle-study order). NativeSteamRuntimeCatalog binds
/// original direct-drive/+0x290 and animdist data for steam models; the live
/// +0x37c animation phase currently comes from an explicitly labelled travel
/// adapter. Native Animation.Update scheduling remains unproven.</summary>
public sealed class NativeMemberBogeyList
{
    public sealed class Item
    {
        public required string Name { get; init; }
        /// <summary>Original a.bog attachment ordinal, shared by all of this
        /// physical bogie's rendered chunks. Legacy fixtures omit it.</summary>
        public int Ordinal {get;init;}=-1;
        public IReadOnlyList<string> PartNames {get;init;}=Array.Empty<string>();
        public NativeAnimationState? Animation {get;init;}
        /// <summary>+0x290: steam driving-bogie / chuff-source flag (captured 0).</summary>
        public byte SteamChuff { get; set; }
        /// <summary>+0x37c animation object +0x4c normalized phase. Native
        /// 0x534f14 writes phase and advances its rate using animdist; it is not a radius.</summary>
        private float animationPhase;
        public float AnimationPhase { get=>Animation?.Phase??animationPhase; set{if(Animation is {} a)a.Phase=value;else animationPhase=value;} }
        /// <summary>Original BogeySpec.animdist, copied by0x54f568 to+0x294.</summary>
        public float AnimationDistance {get;set;}
        /// <summary>Historical source compatibility alias; stored value is animation phase.</summary>
        public float WheelRadius { get=>AnimationPhase; set=>AnimationPhase=value; }
        public byte Admitted { get; private set; }
        public void ApplySelection(byte selected) => Admitted=selected;
    }
    public List<Item> Items { get; }=[];
    public int Applies { get; private set; }
    public void ApplySelection(byte selected)
    {
        Applies++;
        foreach(var item in Items)item.ApplySelection(selected);
    }
}
