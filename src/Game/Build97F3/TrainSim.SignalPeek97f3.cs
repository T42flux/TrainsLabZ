using System;
using System.Collections.Generic;

namespace TrainzLab.Engine;

/// <summary>build97-fix3 (user: "laggy when the train moves"): the compiled signal body's facing test
/// (GetFacingRelativeToSearchDirection) classified every walked object with <see cref="PeekSignalQueryPeer83"/>, which scans
/// every car (SingleOrDefault), every auxiliary source and every placed object of the route for each object. With a train
/// moving, signals re-decide every frame and this was ~45% of the Rosworth main thread. The facing test now uses the same
/// per-roster index and classification cache as the search's own Next (SignalQuerySession83.Classify): same sources, same
/// order (car, junction, auxiliary, placement), and the facing rule reads only the flags, which are identical.</summary>
public sealed partial class TrainSim
{
    private Func<string, QueryPeer83?>? peekPeerCached97f3;
    private Func<string, QueryPeer83?> PeekPeerCached97f3 => peekPeerCached97f3 ??= PeekSignalQueryPeerCached97f3;

    internal QueryPeer83? PeekSignalQueryPeerCached97f3(string key)
    {
        if (NativeWorld is null || SourceTrackGraph is null) return null;
        EnsurePeekIndex83();
        int version = SourceMapTargetRegistryVersion83;
        if (queryPeerCache83 is not { } cache || queryPeerCacheVersion83 != version)
        {
            cache = new(StringComparer.Ordinal);
            queryPeerCache83 = cache;
            queryPeerCacheVersion83 = version;
        }
        if (cache.TryGetValue(key, out QueryPeer83? cached)) return cached;
        QueryPeer83? classified;
        if (peekIndexCars83!.TryGetValue(key, out var car))
            classified = new(key, car.NativeIdentity, "vehicle", null, NativeAuthoredClassification.VehicleWord);
        else if (SourceTrackGraph.TryJunction("route:" + key, out _))
            classified = new(key, 0, "junction", "Junction", 0x0000000982024b05UL);
        else if (peekIndexAux83!.TryGetValue(key, out var auxiliary))
            classified = new(key, 0, "auxiliary", auxiliary.Class, auxiliary.Flags);
        else if (peekIndexPlacements83!.TryGetValue(key, out var placement))
        {
            ulong flags = placement.Classification;
            classified = new(key, 0, key.StartsWith("speedboard:", StringComparison.Ordinal) ? "board" : "route",
                SignalQueryGsClass92(key, flags), flags);
        }
        else classified = null;
        cache[key] = classified;
        return classified;
    }
}
