namespace TrainzLab.Engine;

/// <summary>The bridge from the GSL host's decided signal aspects into the native
/// world's per-object aspect stores.
///
/// Why this exists: the port had two ends of the signal-policy chain and no join. The
/// host side runs the route's own signal script (`signal.gs` `PerformLogic` ->
/// `Signal.SetSignalState`) and reports a decided state per physical signal; the
/// native side has the verified store (<see cref="NativeSignalAspect"/>) and the
/// verified policy map (<see cref="NativeSignalPolicy"/>). What was missing was the
/// identity join, and the sidecar already publishes it: each init reply signal
/// carries `records` - the authored route-object ids that physical signal stands for
/// (`signal:scenery:37`), because the route export groups two or three mesh records
/// per signal. <see cref="GslSignalInfo.RecordIds"/> now carries that list.
///
/// This class deliberately does not invent an aspect. A signal the host has not
/// decided contributes nothing: its objects simply have no store yet, and
/// <see cref="TryPolicy"/> reports that instead of returning a default that would
/// read as a real decision downstream. A decided aspect is applied through the
/// measured store, so a repeat is free and a changed state or reason re-stores.
///
/// Reasons: the script passes a label string (`$signal_nextblockbusy_lbl`) and the
/// original compares the interned token, not the text. The feed models that by
/// interning each distinct reason string to a token; token 0 means "no reason".
/// The interning number is a port-side model of the engine's id, not a decoded
/// value, which is why it is only used for the store's equality test.</summary>
public sealed class NativeSignalAspectFeed
{
    private readonly Dictionary<int, IReadOnlyList<string>> recordsBySignal = new();
    private readonly Dictionary<string, NativeSignalAspect> aspects = new(StringComparer.Ordinal);
    private readonly Dictionary<string, uint> reasonTokens = new(StringComparer.Ordinal);
    private uint nextReasonToken = 1;
    private int unboundSignals;

    /// <summary>Join the feed to the sidecar's signal list. A signal with no authored
    /// record cannot be reached from the native registry and is counted, not guessed
    /// at.</summary>
    public NativeSignalAspectFeed(IReadOnlyList<GslSignalInfo> signals)
    {
        ArgumentNullException.ThrowIfNull(signals);
        foreach (GslSignalInfo signal in signals)
        {
            if (signal.RecordIds.Count == 0)
            {
                unboundSignals++;
                continue;
            }
            recordsBySignal[signal.Index] = signal.RecordIds;
        }
    }

    /// <summary>Authored route-object ids the feed can address.</summary>
    public IEnumerable<string> Keys => aspects.Keys;
    /// <summary>Signals that carry no authored record and are therefore not feedable.</summary>
    public int UnboundSignals => unboundSignals;
    /// <summary>Objects that have a stored aspect (i.e. the host decided one).</summary>
    public int DecidedObjects => aspects.Count;
    /// <summary>Objects whose stored aspect changed on the last <see cref="ApplyFrame"/>.</summary>
    public int LastFrameChanges { get; private set; }

    /// <summary>Intern a reason label to the token the store compares. An absent
    /// reason is token 0.</summary>
    public uint TokenOf(string? reason)
    {
        if (string.IsNullOrEmpty(reason))
            return 0;
        if (reasonTokens.TryGetValue(reason, out uint token))
            return token;
        token = nextReasonToken++;
        reasonTokens[reason] = token;
        return token;
    }

    /// <summary>Apply one frame of decided aspects, joined through the record ids.
    /// Returns the number of objects whose aspect actually changed; an undecided
    /// signal and a repeated aspect both contribute zero.</summary>
    public int ApplyFrame(IReadOnlyList<GslSignalState> states)
    {
        ArgumentNullException.ThrowIfNull(states);
        int changed = 0;
        foreach (GslSignalState state in states)
        {
            if (!state.Decided)
                continue;
            if (!recordsBySignal.TryGetValue(state.Index, out var ids))
                continue;
            uint reason = TokenOf(state.Reason);
            foreach (string id in ids)
            {
                if (!aspects.TryGetValue(id, out NativeSignalAspect? store))
                {
                    store = new NativeSignalAspect();
                    aspects[id] = store;
                }
                if (store.Apply(unchecked((uint)state.State), reason))
                    changed++;
            }
        }
        LastFrameChanges = changed;
        return changed;
    }

    /// <summary>Aspect and derived policy for one authored object id. False when the
    /// host has not decided that object, which is the honest answer: no aspect exists,
    /// so no policy does either.</summary>
    public bool TryPolicy(string routeId, out uint policy)
    {
        if (aspects.TryGetValue(routeId, out NativeSignalAspect? store))
        {
            policy = store.Policy;
            return true;
        }
        policy = 0;
        return false;
    }

    /// <summary>Like <see cref="TryPolicy"/> but names the missing object when it has
    /// no decided aspect, so a caller cannot mistake "not decided" for "policy 0".</summary>
    public uint Policy(string routeId)
        => aspects.TryGetValue(routeId, out NativeSignalAspect? store)
            ? store.Policy
            : throw new KeyNotFoundException(
                "No decided signal aspect for route object '" + routeId +
                "': the GSL host has not reported a decision for it, so no policy exists.");

    /// <summary>The applied aspect store for one authored object id, or false when the host
    /// has not decided it. The native speed-demand consumer reads the aspect and policy from
    /// the object's own fields, so this exposes the store rather than a derived default.</summary>
    public bool TryAspect(string routeId, out NativeSignalAspect aspect)
    {
        ArgumentNullException.ThrowIfNull(routeId);
        return aspects.TryGetValue(routeId, out aspect!);
    }

    /// <summary>True when the object's decided aspect stops traffic (policy 0).</summary>
    public bool IsBlocking(string routeId)
        => aspects.TryGetValue(routeId, out NativeSignalAspect? store) &&
           store.IsBlocking;
}
