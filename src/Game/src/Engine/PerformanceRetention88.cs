using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace TrainzLab.Engine;

/// <summary>Opt-in once-per-existing-performance-sample state, not a new timer.
/// Counts only; no queue capture, mutation, acknowledgement, GC or permission cache.</summary>
public sealed class PerformanceRetention88
{
    private sealed record Identity(long Number);
    private readonly ConditionalWeakTable<object,Identity> _identities=new();
    private readonly Queue<(long Number,WeakReference Reference)> _retired=new();
    private WeakReference? _current;
    private long _number;
    private long _previousAllocated;

    public object Capture(object? scene,object? world,object? session,object? host,object? audio,
        string? map,string? sourceSession,string? sessionId,string? phase)
    {
        long? sceneId=null;
        if(scene is not null)
        {
            sceneId=_identities.GetValue(scene,_=>new(++_number)).Number;
            if(_current?.Target is {} previous&&!ReferenceEquals(previous,scene))
            {
                _retired.Enqueue((_identities.GetValue(previous,_=>new(++_number)).Number,new(previous)));
                while(_retired.Count>16)_retired.Dequeue();
            }
            _current=new(scene);
        }
        var counts=new SortedDictionary<string,long>(StringComparer.Ordinal);
        CountFields("scene",scene,counts);
        CountFields("world",world,counts);
        CountFields("session",session,counts);
        CountFields("host",host,counts);
        CountFields("audio",audio,counts);
        object? native=Get(world,"NativeWorld"), router=Get(world,"SourcePostedRouter"),
            publication=Get(world,"PublicationBatch"),geometry=Get(world,"AuthoredGeometry");
        CountFields("native",native,counts);
        CountFields("router",router,counts);
        CountFields("posted",Get(router,"Posted"),counts);
        CountFields("publication",publication,counts);
        CountFields("geometry",Get(geometry,"Geometry"),counts);
        CountFields("mapObjects",Get(session,"MapObjectIdentities"),counts);
        CountFields("objectIdentities",Get(session,"ObjectIdentities"),counts);
        CountFields("contactNodes",Get(session,"ContactNodes"),counts);
        CountFields("nativeAudio",Get(session,"Audio"),counts);
        // Only explicitly named scalar public/field readers: do not call Capture,
        // Pending, ReadyMessages, DelayedHeap or arbitrary property getters.
        foreach(var pair in new[]{("router",router), ("posted",Get(router,"Posted")),
            ("native",native),("publication",publication),("session",session)})
            foreach(string name in new[]{"Sequence","Acknowledged","ReadyCount","DelayedCount",
                "CompletedFrames","Runs","RegistryTrackObjects","MapObjectLedgerEntries",
                "SignalScheduleCount","VehicleCount","RouteLinksAcquired","RouteLinks","SectorBoards"})
                if(Get(pair.Item2,name) is IConvertible scalar)
                    counts[pair.Item1+"."+name]=scalar.ToInt64(System.Globalization.CultureInfo.InvariantCulture);
        int trains=0,liveTrains=0,vehicles=0;
        if(Get(world,"Trains") is IEnumerable roster)
            foreach(object train in roster)
            {
                trains++;if(Get(train,"Consumed") is true)continue;
                liveTrains++;if(Get(train,"Vehicles") is ICollection members)vehicles+=members.Count;
            }
        var gc=GC.GetGCMemoryInfo();long allocated=GC.GetTotalAllocatedBytes(false);
        long allocationDelta=_previousAllocated==0?0:allocated-_previousAllocated;_previousAllocated=allocated;
        return new {schema="performance-retention88/1",map,sourceSession,sessionId,phase,sceneId,
            applicationTrains=trains,liveApplicationTrains=liveTrains,liveApplicationVehicles=vehicles,
            nativeManagers=(Get(native,"Managers") as ICollection)?.Count,
            counts,allocatedBytes=allocated,allocatedSinceSample=allocationDelta,
            gen0=GC.CollectionCount(0),gen1=GC.CollectionCount(1),gen2=GC.CollectionCount(2),
            lastGcHeapBytes=gc.HeapSizeBytes,lastGcFragmentedBytes=gc.FragmentedBytes,
            lastGcCommittedBytes=gc.TotalCommittedBytes,lastGcPinnedObjects=gc.PinnedObjectsCount,
            retiredScenes=_retired.Select(x=>new {id=x.Number,alive=x.Reference.IsAlive}).ToArray(),
            qualification="Opt-in counts at the real one-second performance boundary. Heap/weak survivors without a natural collection are not proof of retention; route/session workloads are not normalized."};
    }

    private static object? Get(object? owner,string name)
    {
        if(owner is null)return null;
        const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
        return owner.GetType().GetProperty(name,flags)?.GetValue(owner)??owner.GetType().GetField(name,flags)?.GetValue(owner);
    }
    private static void CountFields(string prefix,object? owner,IDictionary<string,long> result)
    {
        if(owner is null)return;
        const BindingFlags flags=BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.Instance;
        foreach(var field in owner.GetType().GetFields(flags))
        {
            var value=field.GetValue(owner);
            string name=field.Name;
            if(value is ICollection collection)result[prefix+"."+name]=collection.Count;
            else if(value is ulong watermark&&watermark<=long.MaxValue)result[prefix+"."+name]=(long)watermark;
            else if(value is long counter)result[prefix+"."+name]=counter;
        }
    }
}
