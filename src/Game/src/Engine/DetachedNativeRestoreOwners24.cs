namespace TrainzLab.Engine;

/// <summary>Read-only native owners from the ACTUAL validated saved candidate.
/// No live MapObject handles, identity allocation, timeline advancement or fallback
/// to the old world's ledger occurs before outer native composition/commit.</summary>
internal sealed class DetachedNativeRestoreOwners24
{
    private readonly Dictionary<uint,string> sourceByIdentity=[];
    private readonly (string Key,uint Identity,int? Direction)[] junctions;
    private readonly bool hasGraph;
    internal uint NativeFrame {get;}
    internal double NativeClock {get;}

    internal DetachedNativeRestoreOwners24(SnapshotNativeWorld saved,uint ceiling)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if(ceiling==0||!double.IsFinite(saved.FrameTimeSeconds)||saved.FrameTimeSeconds<0)
            throw new InvalidDataException("Detached restore has no valid saved native timeline/pool.");
        foreach(var pair in saved.ObjectIdentities)
            if(string.IsNullOrEmpty(pair.Key)||pair.Value is 0 or uint.MaxValue||pair.Value>=ceiling||
                !sourceByIdentity.TryAdd(pair.Value,pair.Key))
                throw new InvalidDataException("Detached saved native map identity ledger is invalid or aliased.");
        NativeFrame=saved.FrameCount;NativeClock=saved.FrameTimeSeconds;
        hasGraph=saved.TrackGraph is not null;
        junctions=(saved.TrackGraph?.Junctions??[])
            .Select(j=>(j.Source.CanonicalKey,j.Identity,j.Direction)).ToArray();
    }
    internal bool TryFromNativeId(uint actor,out string key)=>sourceByIdentity.TryGetValue(actor,out key!);
    internal int? JunctionDirection(IEnumerable<string> sourceKeys)
    {
        if(!hasGraph)throw new InvalidDataException("Detached junction restore has no actual saved graph owner.");
        var keys=sourceKeys.ToHashSet(StringComparer.Ordinal);
        var matches=junctions.Where(j=>keys.Contains(j.Key)).DistinctBy(j=>j.Identity).ToArray();
        return matches.Length==1?matches[0].Direction:null;
    }
}
