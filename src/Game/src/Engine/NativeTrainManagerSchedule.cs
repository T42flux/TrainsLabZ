namespace TrainzLab.Engine;

/// <summary>Admission and member callback order in manager 0x57fb54 and
/// 0x57ee00. These retain raw byte gates and the pending post-update request.
/// Controller/driver services, vehicle callbacks and allocator timing have
/// separate owners. This component does not enable the authoritative mover.</summary>
public sealed class NativeTrainManagerSchedule<T>(NativeManagerState? sharedState=null)
{
    private readonly NativeManagerState state=sharedState??new();
    public sealed class WorldState
    {
        public byte PausedPhase { get; set; } // world +0x499
    }

    public required WorldState World { get; init; }
    public byte Frozen { get=>state.Frozen; set=>state.Frozen=value; } // manager +0x1f4
    public byte PostPending { get=>state.PostPending; set=>state.PostPending=value; } // manager +0x1f5
    public byte InitializationEnabled { get=>state.InitializationEnabled; set=>state.InitializationEnabled=value; } // manager +0x1c
    public float Timer { get=>state.Timer; set=>state.Timer=value; } // manager +0x15c
    public List<T> Members { get; } = [];

    /// <summary>0x57fb54..0x57fc0c. The actual 0x534d98 publisher does not
    /// mutate membership. The continuation owns the remaining manager control,
    /// query, force and notification branches; none is synthesized here.</summary>
    public bool Update(float dt, Action<T, float> publishChannels, Action<float> continuation)
    {
        if (World.PausedPhase != 0 || Frozen != 0) return false;
        Timer -= dt;
        PostPending = 1;
        foreach (T member in Members) publishChannels(member, dt);
        continuation(dt);
        return true;
    }

    /// <summary>0x57ee00: initialization runs before admission. Consume the
    /// request before copying membership, then run all first callbacks followed
    /// by all second callbacks on that same copy. Changes to the live list,
    /// freeze byte or pending request during callbacks do not restart admission.
    /// The deferred readiness query runs after both passes, including an empty
    /// list, and observes current service state.</summary>
    public bool PostUpdate(float dt, Action<float> initialize,
        Action<T, float> first, Action<T, float> second,
        Func<bool> deferredReady, Action deferred)
    {
        if (InitializationEnabled != 0) initialize(dt);
        if (World.PausedPhase != 0 || Frozen != 0 || PostPending == 0) return false;
        PostPending = 0;
        T[] snapshot = Members.ToArray();
        foreach (T member in snapshot) first(member, dt);
        foreach (T member in snapshot) second(member, dt);
        if (deferredReady()) deferred();
        return true;
    }

    /// <summary>Connect the recovered recurring position owner directly.
    /// Graph identities, membership, vehicle callbacks and deferred driver
    /// services are still supplied by the production manager owner.</summary>
    public bool PostUpdate(float dt, NativeConsistFollowup followup,
        Func<float,float,float> power, Action<T,float> first,
        Action<T,float> second, Func<bool> deferredReady, Action deferred)
        => PostUpdate(dt,step=>followup.Update(step,power),first,second,deferredReady,deferred);
}
