namespace TrainzLab.Engine;

/// <summary>Retained trackside object consumer 0x36f4a0. Script-query refresh,
/// reset and random-word production are explicit owners. Dirty words are not
/// route generations. 0x866268's range arithmetic is reproduced separately.</summary>
public static class NativeTracksideQueryScheduler
{
    public sealed class State
    {
        private uint _flags;
        public NativeListenerLifecycle.Observer? Observer { get; init; }
        public uint Flags
        {
            get=>Observer?.Flags??_flags;
            set{if(Observer is { } observer)observer.Flags=value;else _flags=value;}
        }
        public int Pending { get; set; }=-1;
        public uint PendingKind { get; set; }
        public float Elapsed { get; set; }
        public uint OwnerState { get; set; }
        public uint OwnerKind { get; set; }
        public uint Cache { get; set; }
        public uint CachedKind { get; set; }=uint.MaxValue;
    }
    /// <summary>Registered Signal::ForceUpdate receiver 0x367dc0 calls the
    /// shared observer OR owner 0x4b8860 with mask four. It does not reset the
    /// retained interval or execute the query synchronously.</summary>
    public static void ForceUpdate(State state)=>state.Flags|=4u;
    /// <summary>0x367720, used by pending -2 and changed query results.</summary>
    public static void ResetOwner(State state)
    {
        uint kind=state.PendingKind;
        state.OwnerState=kind is 1 or 2 or 3 or 4 or 7 or 11 or 12 or 13 or 14 or 15 or 16 or
            17 or 18 or 19 or 20 or 31 or 32 or 33 ? 1u : kind is >=1 and <=39 ? 2u : 0u;
    }
    public static float Range(uint randomWord,float minimum,float maximum)
    {
        if(randomWord==0)return 0f;
        float difference=maximum-minimum;
        double scale=(double)difference/4294967295d;
        double product=scale*(double)randomWord;
        return (float)((double)minimum+product);
    }
    public static void Tick(State state,float elapsed,Action reset,Action refresh,
        Func<uint> randomWord,Action<string>? trace=null)
    {
        if(state.Pending!=-1)
        {
            if(state.Pending!=-2)state.OwnerState=unchecked((uint)state.Pending);
            state.OwnerKind=state.PendingKind;state.Elapsed=1f;
            if(state.Pending==-2){trace?.Invoke("reset");reset();}
            state.Cache=0;state.CachedKind=uint.MaxValue;return;
        }
        state.Elapsed+=elapsed;
        // Original LE includes unordered. A NaN interval stays in this branch.
        if(!(state.Elapsed>.5f))return;
        trace?.Invoke("dirty-query");
        if(state.Flags==0)return;
        trace?.Invoke("clear");state.Flags=0;
        trace?.Invoke("refresh");refresh();
        trace?.Invoke("random-word");
        // VNEG is a sign-bit operation, preserving negative zero/payloads.
        float jitter=Range(randomWord(),0f,BitConverter.UInt32BitsToSingle(0x3dcccccd));
        state.Elapsed=BitConverter.UInt32BitsToSingle(BitConverter.SingleToUInt32Bits(jitter)^0x80000000);
    }
}
