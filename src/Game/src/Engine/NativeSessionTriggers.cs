using TrainzLab.Assets;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Source MOTrackside windows, fed by the original route
/// scanner and ticked by world+c24. Pending delivery is a PC VM transport queue;
/// it preserves source event order across skipped asynchronous feeds and saves.</summary>
public sealed class NativeSessionTriggers
{
    public sealed record WindowState(string RouteId,uint Identity,NativeTrackTriggerWindow.Snapshot State);
    public sealed record Delivery(ulong Sequence,uint Source,uint Destination,string Minor);
    public sealed record Snapshot(ulong Sequence,ulong Acknowledged,WindowState[] Windows,Delivery[] Pending);
    private sealed record Binding(uint Identity,NativeTrackTriggerWindow Window);
    private readonly Dictionary<string,Binding> windows=new(StringComparer.Ordinal);
    private readonly Dictionary<uint,string> primaryMajors83=[];
    private HashSet<string> navigationContacts98 = new(StringComparer.Ordinal);
    private readonly HashSet<(uint Mark,uint Train)> navigationFrameContacts98 = [];
    private float navigationContactClock98 = float.NaN;

    internal void SetNavigationContacts98(IEnumerable<string> routeIds)
    {
        var keys = routeIds.Select(id => id.StartsWith("route:", StringComparison.Ordinal) ? id[6..] : id)
            .ToHashSet(StringComparer.Ordinal);
        System.Threading.Volatile.Write(ref navigationContacts98, keys);
    }
    private readonly Dictionary<string,string> supplementalTriggerNames98=new(StringComparer.Ordinal);
    internal IEnumerable<string> SupplementalTriggerIds98(string name) =>
        supplementalTriggerNames98.Where(row=>row.Value==name).Select(row=>row.Key);
    private readonly Queue<Delivery> pending=new();
    private readonly Func<uint,NativeTrackTriggerWindow.Actor> resolve;
    private Func<NativeTrackTriggerWindow.Event,bool>? sourcePost83;
    private ulong sequence,acknowledged;
    private VerifiedMapInputs98? verifiedMapInputs98;
    public int Count=>windows.Count;

    internal int FindWindowIdentities07(string key, out uint first)
    {
        bool exact = windows.TryGetValue(key, out var direct);
        Binding? unqualified = null;
        bool route = key.StartsWith("route:", StringComparison.Ordinal) &&
            windows.TryGetValue(key[6..], out unqualified);
        if (exact && route)
        {
            foreach (var pair in windows)
                if (ReferenceEquals(pair.Value, direct) || ReferenceEquals(pair.Value, unqualified))
                { first = pair.Value.Identity; return 2; }
        }
        first = (direct ?? unqualified)?.Identity ?? 0;
        return exact || route ? 1 : 0;
    }
    public IReadOnlyList<Delivery> Pending=>pending.ToArray();
    public long Observations {get;private set;}
    public NativeSessionTriggers(SceneAssets assets,NativeTrackObjectIdentities identities,
        Func<uint,NativeTrackTriggerWindow.Actor> resolve,bool includeProfileObjects=true,bool includeBaseMapObjects=false,bool includeMissingTriggers118=false)
    {
        this.resolve=resolve;
        foreach(var source in includeProfileObjects?assets.AuthoredObjects:[])
        {
            ulong flags=NativeProfileObjects.Classification(source);
            if((flags&0x4000)==0)continue;
            if(source.LegacyRanges.Length!=2)throw new InvalidDataException("Source trackside window has no decoded ranges: "+source.RouteObjectId);
            uint identity=identities.For(source.RouteObjectId);
            windows.Add(source.RouteObjectId,new(identity,NativeTrackTriggerWindow.FromTrackside(identity,
                source.LegacyRanges[1],source.LegacyRanges[0],(flags&0x20000)!=0)));
            if((flags&0x10000)!=0)primaryMajors83.Add(identity,"TrackMark");
        }
        if(includeBaseMapObjects)
        {
            foreach(var source in ReadMapRanges98(assets, out verifiedMapInputs98))
            {
                uint identity=identities.For(source.Id);
                windows.Add(source.Id,new(identity,NativeTrackTriggerWindow.FromTrackside(identity,
                    source.Outer,source.Inner,false)));
                if(source.IsTrackmark)primaryMajors83.Add(identity,"TrackMark");
            }
        }
        if(includeMissingTriggers118)
            foreach(var source in NativeMissingMapTriggers118.Load(Path.Combine(assets.AssetsDir,"maps",assets.MapId),assets.AuthoredRoute??throw new InvalidDataException("Missing source route for original Trigger admission."),
                assets.NativeRemainingPlan93?.Scenery))
            {
                supplementalTriggerNames98.Add(source.Object.Id,source.Name);
                uint identity=identities.For(source.Object.Id);
                windows.Add(source.Object.Id,new(identity,NativeTrackTriggerWindow.FromTrackside(identity,source.Outer,source.Inner,false)));
            }
    }
    internal void AddJunctions83(SceneAssets assets,NativeTrackGraphContext graph)
    {
        var prepared = verifiedMapInputs98;
        verifiedMapInputs98 = null;
        var rows = prepared is not null && ReferenceEquals(prepared.Owner, assets)
            ? NativeJunctionContactSources83.PrimaryWindowsWithTriggerPins98(assets, graph, prepared.Digests)
            : NativeJunctionContactSources83.PrimaryWindows83(assets, graph);
        foreach(var row in rows)
        {
            windows.Add(row.Key,new(row.ScriptIdentity,NativeTrackTriggerWindow.FromTrackside(row.ScriptIdentity,row.Outer,row.Inner,true)));
            primaryMajors83.Add(row.ScriptIdentity,"Junction");
        }
    }
    internal void AddSignalWindows98(IEnumerable<TracksideObject> placed, NativeTrackObjectIdentities identities)
    {
        foreach (var actor in placed)
        {
            if (actor.SignalTriggerWindow98 is not { } range) continue;
            uint identity = identities.For(actor.Id);
            windows.Add(actor.Id, new(identity, NativeTrackTriggerWindow.FromTrackside(
                identity, range.Outer, range.Inner, false)));
            primaryMajors83.Add(identity, "Trigger");
        }
    }

    internal string MessageMajor83(NativeTrackTriggerWindow.Event message)
        =>primaryMajors83.GetValueOrDefault(message.Source,"Object");
    private sealed record VerifiedMapInputs98(SceneAssets Owner, IReadOnlyDictionary<string, string> Digests);
    private sealed record PreparedMapRangesResult98(
        IReadOnlyList<(string Id,float Outer,float Inner,bool IsTrackmark)> Rows, VerifiedMapInputs98? Inputs);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets,
        Task<PreparedMapRangesResult98>> PreparedMapRanges98 = new();

    internal static void PrepareMapRanges98(SceneAssets assets,CancellationToken cancellation)
    {
        var work = PreparedMapRanges98.GetValue(assets, owner => Task.Run(() =>
        {
            if (!OperatingSystem.IsWindows() || owner.MapId != NativeRouteContent111.Rosworth ||
                !PreparedGeometry97f11.IsImmutableDriver(owner) || owner.RouteQuickDrive115 is null ||
                owner.NativeRemainingPlan93 is not null || owner.NativeCompletion93 is not null)
                return new PreparedMapRangesResult98(MapRanges83(owner), null);

            var digests = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var rows = MapRanges83(owner, digests);
            return new PreparedMapRangesResult98(rows, new VerifiedMapInputs98(owner,
                new System.Collections.ObjectModel.ReadOnlyDictionary<string, string>(digests)));
        }, cancellation));
        _ = work.ContinueWith(static failed=>{ _ = failed.Exception; },CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
    }

    private static IReadOnlyList<(string Id,float Outer,float Inner,bool IsTrackmark)> ReadMapRanges98(
        SceneAssets assets, out VerifiedMapInputs98? inputs)
    {
        inputs = null;
        if (!PreparedMapRanges98.TryGetValue(assets,out var work)) return MapRanges83(assets);
        PreparedMapRanges98.Remove(assets);
        var result = work.GetAwaiter().GetResult();
        inputs = result.Inputs;
        return result.Rows;
    }

    private static IReadOnlyList<(string Id,float Outer,float Inner,bool IsTrackmark)> MapRanges83(
        SceneAssets assets, Dictionary<string, string>? verifiedInputs = null)
    {
        string directory=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        if (assets.MapId == NorthbayFreeDrive98.MapId && assets.NativeRemainingPlan93 is null &&
            assets.NativeCompletion93 is null)
            return NorthbayTrackTargets98.RangeRows(assets, directory);
        if (HighlandTrackTargets98.IsMap(directory) && assets.NativeRemainingPlan93 is null && assets.NativeCompletion93 is null)
            return HighlandTrackTargets98.RangeRows(assets, directory);
        using var document=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"backend",NativeRouteContent111.TrackTriggerFile(assets.MapId))));
        if(document.RootElement.GetProperty("schema").GetString()!="original-map-track-trigger-ranges/1")
            throw new InvalidDataException("Unknown original map trigger-range catalogue.");
        var map=document.RootElement.GetProperty("maps").GetProperty(assets.MapId);
        const string attachmentName = "source_attachments.json";
        byte[] attachmentSource = ReadPinnedInput(attachmentName);
        _ = ReadPinnedInput("trackside_scripts.json");
        _ = ReadPinnedInput("authored_route.trk");

        byte[] ReadPinnedInput(string name)
        {
            string path = Path.Combine(directory, name);
            byte[] input = File.ReadAllBytes(path);
            string digest = Convert.ToHexString(SHA256.HashData(input));
            if (!string.Equals(digest,
                map.GetProperty("inputs").GetProperty(name).GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Original map trigger catalogue belongs to another source input.");
            if (verifiedInputs is not null) verifiedInputs.Add(Path.GetFullPath(path), digest);
            return input;
        }
        var route=assets.AuthoredRoute??throw new InvalidDataException("Map trigger ranges require their original route.");
        if(assets.NativeRemainingPlan93 is { } edited)
        {
            var windows=new List<(string,float,float,bool)>();
            foreach(var source in TracksideObjectSource.Load(assets,route).Objects)
            {
                if(source.Kind is not ("trackmark" or "trigger") || source.AssetKuid is not ("-1:6131" or "-1:6132"))
                    continue;
                if(!edited.Scenery.ActorAliases.TryGetValue("route:"+source.Id,out var key)||
                    !edited.Scenery.Actors.TryGetValue(key,out var projected)||!projected.Actor.HasPrimaryWindow)
                    throw new InvalidDataException("Edited map trigger has no native window: "+source.Id);
                float inner=BitConverter.UInt32BitsToSingle(projected.Actor.InnerBits);
                float outer=BitConverter.UInt32BitsToSingle(projected.Actor.OuterBits);
                if(!float.IsFinite(inner)||!float.IsFinite(outer)||inner<0||outer<0)
                    throw new InvalidDataException("Edited map trigger window is invalid: "+source.Id);
                windows.Add((source.Id,outer,inner,source.Kind=="trackmark"));
            }
            return windows;
        }
        var actors=TracksideObjectSource.Load(directory,route).Objects
            .Where(o=>o.Kind is "trackmark" or "trigger").Where(o=>o.AssetKuid is "-1:6131" or "-1:6132")
            .ToDictionary(o=>o.Id,StringComparer.Ordinal);
        using var attachments = JsonDocument.Parse(attachmentSource);
        var records=attachments.RootElement.GetProperty("instances").EnumerateArray().ToDictionary(r=>r.GetProperty("recordOffset").GetInt32());
        var result=new List<(string,float,float,bool)>();var used=new HashSet<int>();
        foreach(var row in map.GetProperty("rows").EnumerateArray())
        {
            string id=row.GetProperty("routeId").GetString()??"";
            if(!actors.Remove(id,out var actor)||row.GetProperty("kuid").GetString()!=actor.AssetKuid||
                row.GetProperty("sourceHandle").GetUInt32()!=actor.Coordinate.Edge||
                row.GetProperty("sourceDistanceBits").GetUInt32()!=BitConverter.SingleToUInt32Bits(actor.Coordinate.Distance)||
                row.GetProperty("facing").GetInt32()!=actor.Facing)
                throw new InvalidDataException("Map trigger ranges differ from their original actor/coordinate.");
            int offset=row.GetProperty("recordOffset").GetInt32();
            if(!used.Add(offset)||!records.TryGetValue(offset,out var record)||record.GetProperty("tag").GetString()!="2Ost"||
                record.GetProperty("kuid").GetString()!=actor.AssetKuid||
                record.GetProperty("resolvedHandle").GetUInt32()!=actor.Coordinate.Edge||
                BitConverter.SingleToUInt32Bits(record.GetProperty("resolvedDistance").GetSingle())!=BitConverter.SingleToUInt32Bits(actor.Coordinate.Distance))
                throw new InvalidDataException("Map trigger range record has no exact original attachment.");
            var words=row.GetProperty("rangeWords");
            if(words.GetArrayLength()!=2)throw new InvalidDataException("Map trigger range word layout is invalid.");
            float inner=BitConverter.UInt32BitsToSingle(words[0].GetUInt32()),outer=BitConverter.UInt32BitsToSingle(words[1].GetUInt32());
            if(!float.IsFinite(inner)||!float.IsFinite(outer)||inner<0||outer<0)
                throw new InvalidDataException("Map trigger source ranges are not finite nonnegative binary32 values.");
            result.Add((id,outer,inner,actor.Kind=="trackmark"));
        }
        if(actors.Count!=0)throw new InvalidDataException("Original map trigger catalogue omitted registered source actors.");
        return result;
    }
    public void Observe(uint actor,string routeId,float distance,byte stopped,float clock)
    {
        if(!windows.TryGetValue(routeId,out var binding))
            throw new NotSupportedException("No original trackside event window owns scanner object "+routeId);
        binding.Window.Observe(actor,distance,stopped,clock);Observations++;
        if (sourcePost83 is null || distance > binding.Window.RegisteredOuterRadius98 ||
            !System.Threading.Volatile.Read(ref navigationContacts98).Contains(routeId)) return;
        if (navigationContactClock98 != clock)
        {
            navigationContactClock98 = clock;
            navigationFrameContacts98.Clear();
        }
        if (navigationFrameContacts98.Add((binding.Identity, actor)))
            sourcePost83(new(binding.Identity, actor, "port-navpoint-contact"));
    }
    public void Register(NativeWorldPublicationBatch batch,Func<int> frame,
        Func<NativeTrackTriggerWindow.Event,bool>? sourcePost=null)
    {
        sourcePost83=sourcePost;
        foreach(var binding in windows.Values)
            batch.EventPublishers.Add(new(){Identity=binding.Identity,Tick=dt=>
            {
                foreach(var e in binding.Window.Tick(dt,frame(),resolve))
                {
                    Publish83(e);
                }
            }});
    }
    private void Publish83(NativeTrackTriggerWindow.Event e)
    {
        if(sourcePost83?.Invoke(e)==true)return;
        pending.Enqueue(new(checked(++sequence),e.Source,e.Destination,e.Minor));
    }
    internal bool ReenterJunction83(uint junction,uint actor)
    {
        if(primaryMajors83.GetValueOrDefault(junction)!="Junction")throw new InvalidDataException("ReEnter has no original Junction window.");
        var binding=windows.Values.Single(w=>w.Identity==junction);
        return binding.Window.Reenter(actor,resolve,Publish83);
    }
    internal bool ReenterTrackmark83(string routeId,uint actor)
    {
        string key=routeId.StartsWith("route:",StringComparison.Ordinal)?routeId[6..]:routeId;
        if(!windows.TryGetValue(key,out var binding)||primaryMajors83.GetValueOrDefault(binding.Identity)!="TrackMark")
            throw new InvalidDataException("ReEnter has no original TrackMark window: "+routeId);
        // Original360468 replays an EXISTING row only. It neither observes nor
        // inserts occupancy, nor changes its flags, elapsed clock or frame.
        return binding.Window.Reenter(actor,resolve,Publish83);
    }
    public void Acknowledge(ulong through)
    {
        if(through<acknowledged||through>sequence)throw new InvalidDataException("Invalid native trigger acknowledgement.");
        while(pending.TryPeek(out var item)&&item.Sequence<=through)pending.Dequeue();
        acknowledged=through;
    }
    public Snapshot Capture()=>new(sequence,acknowledged,windows.Select(p=>new WindowState(p.Key,p.Value.Identity,p.Value.Window.Capture())).ToArray(),pending.ToArray());
    public static void Validate(Snapshot saved)
    {
        if(saved is null||saved.Windows is null||saved.Pending is null||saved.Acknowledged>saved.Sequence||
            saved.Windows.Any(w=>w is null)||
            saved.Windows.Select(w=>w.RouteId).Distinct(StringComparer.Ordinal).Count()!=saved.Windows.Length||
            saved.Windows.Select(w=>w.Identity).Distinct().Count()!=saved.Windows.Length)
            throw new InvalidDataException("Invalid saved source trigger registry.");
        foreach(var window in saved.Windows)
        {
            if(string.IsNullOrEmpty(window.RouteId))throw new InvalidDataException("Saved trigger has no source identity.");
            new NativeTrackTriggerWindow(window.Identity).Restore(window.State);
        }
        var windowIds=saved.Windows.Select(window=>window.Identity).ToHashSet();
        ulong previous=saved.Acknowledged;
        foreach(var e in saved.Pending)
        {
            if(e is null||previous==ulong.MaxValue||e.Sequence!=previous+1||e.Sequence>saved.Sequence||
                (!windowIds.Contains(e.Source)&&!windowIds.Contains(e.Destination))||
                e.Minor is not ("Enter" or "Leave" or "Stopped" or "InnerEnter" or "InnerLeave"))
                throw new InvalidDataException("Invalid ordered source trigger delivery.");
            previous=e.Sequence;
        }
        if(previous!=saved.Sequence)throw new InvalidDataException("Saved source trigger deliveries have a gap.");
    }
    public void Restore(Snapshot saved)
    {
        Validate(saved);
        if(saved.Windows.Length!=windows.Count||saved.Windows.Any(w=>!windows.TryGetValue(w.RouteId,out var binding)||binding.Identity!=w.Identity))
            throw new InvalidDataException("Saved source trigger windows differ from the registered world.");
        foreach(var row in saved.Windows)
        {
            var current=windows[row.RouteId].Window;
            if(primaryMajors83.GetValueOrDefault(row.Identity)=="Junction"&&
                (current.OuterSquared!=row.State.OuterSquared||current.InnerSquared!=row.State.InnerSquared||current.InnerEnabled!=row.State.InnerEnabled))
                throw new InvalidDataException("Saved Junction primary ranges differ from original source configuration.");
        }
        foreach(var row in saved.Windows)windows[row.RouteId].Window.Restore(row.State);
        sequence=saved.Sequence;acknowledged=saved.Acknowledged;
        pending.Clear();foreach(var row in saved.Pending)pending.Enqueue(row);
    }
}
