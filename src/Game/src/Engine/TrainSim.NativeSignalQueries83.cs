using System.Buffers.Binary;
using OpenTK.Mathematics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original2Ost GS peers admitted by their actual source record and
/// existing physical identity. No identity, fitted position or script body is
/// manufactured by this catalogue. Detached save validation uses the same
/// source join as live queries, with the saved candidate's identity table.</summary>
public static class NativeSignalQueryObjects83
{
    public sealed record Coordinate(int edge,uint distanceWord,bool flipped);
    public sealed record Peer(string key,uint identity,int recordOffset,string kuid,
        string gsClass,ulong flags,Coordinate coordinate);
    public sealed record Data(string map,string sourceContent,int registryVersion,IReadOnlyList<Peer> boards,
        IReadOnlyList<NativeSignalQueryAuxiliaryOwner83.Peer> auxiliaries,IReadOnlyDictionary<string,string> aliases);

    public static Data Catalogue(SceneAssets assets,int registryVersion,
        IReadOnlyDictionary<string,uint> objectIdentities,bool requireCompleteAuxiliaries=false)
    {
        if(registryVersion is not(1 or 2 or 3 or 4 or 5))
            throw new InvalidDataException("Unknown source query registry population.");
        string directory=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        var records=NativeSpeedboards.Load(directory).ToDictionary(row=>row.Id,StringComparer.Ordinal);
        var placements=NativeNormalSession.LoadContactRegistryPlacements(assets,true,registryVersion>=2,registryVersion>=3,registryVersion<4,registryVersion>=5)
            .Where(row=>records.ContainsKey(row.Id)).ToArray();
        var result=new List<Peer>();var identities=new HashSet<uint>();var offsets=new HashSet<int>();
        foreach(var placement in placements.OrderBy(row=>row.Id,StringComparer.Ordinal))
        {
            var source=records[placement.Id];
            if(source.SpeedMps is not{} speed||speed<=0f||source.Id!="speedboard:"+source.RecordOffset||
                placement.Classification!=NativeAuthoredClassification.SpeedboardWord||
                !objectIdentities.TryGetValue(source.Id,out uint identity)||identity is 0 or uint.MaxValue||
                !identities.Add(identity)||!offsets.Add(source.RecordOffset))
                throw new InvalidDataException("A query Trackside peer has no unique original2Ost restriction owner.");
            // Original retained speedboard objects use native MOTrackside and
            // real GS class Trackside (46/46 original owner/header joins).
            result.Add(new(source.Id,identity,source.RecordOffset,source.AssetKuid,"Trackside",
                placement.Classification,new(placement.Coordinate.Edge,
                    BitConverter.SingleToUInt32Bits(placement.Coordinate.Distance),placement.Coordinate.Flipped)));
        }
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Encoding.UTF8.GetBytes("source-signal-query-objects83/1\n"+assets.MapId+"\n"));
        Span<byte> length=stackalloc byte[8];
        foreach(string name in new[]{"source_attachments.json","speedboards.json","source_scenery.json","trackside_scripts.json","crossing_data.json","special_records.json"})
        {
            byte[] bytes=File.ReadAllBytes(Path.Combine(directory,name));
            hash.AppendData(Encoding.UTF8.GetBytes(name+"\n"));
            BinaryPrimitives.WriteUInt64LittleEndian(length,checked((ulong)bytes.Length));
            hash.AppendData(length);hash.AppendData(bytes);
        }
        return new(assets.MapId,Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant(),registryVersion,result,NativeSignalQueryAuxiliaryOwner83.Detached(assets,objectIdentities,requireCompleteAuxiliaries),NativeSignalQuerySources83.Aliases(assets,registryVersion));
    }
}

/// <summary>Exact source4b981c/121484 initializer. Traversal itself stays in
/// the original native iterator and the caller's live registry/branch owners.</summary>
public static class NativeSignalQueryCursor83
{
    public static NativeTrackObjectIterator.State Begin(INativeTrackRoute route,
        NativeTrackObjectRegistry registry,string origin,bool forward)
    {
        if(!registry.Entries.TryGetValue(origin,out var entry)||!entry.HasRegistry||entry.Registered is null)
            throw new InvalidDataException("TrackSearch origin has no live source registry entry.");
        var coordinate=entry.Coordinate;
        if(!route.TryLength(coordinate.Edge,out float length))
            throw new InvalidDataException("TrackSearch origin is outside its original source route.");
        if(!forward)
        {
            float distance=coordinate.Distance;
            // Native VFP HI also takes subtraction when either input is NaN.
            bool hi=float.IsNaN(length)||float.IsNaN(distance)||length>distance;
            coordinate=coordinate with{Distance=hi?length-distance:0f,Flipped=!coordinate.Flipped};
        }
        return new(){Coordinate=coordinate,Direction=coordinate.Flipped,Current=origin,
            Maximum=BitConverter.UInt32BitsToSingle(0x46c35000),HasRegistry=true,Initial=true};
    }
}




public static class NativeSignalQuerySources83


{
    public sealed record Auxiliary(string Key,int Offset,uint RecordId,string Kuid,
        string Class,string NativeClass,ulong Flags,string[] Aliases,uint[] Knots,NativeSpatialPosition Pose);
    public static Dictionary<string,string> Aliases(SceneAssets assets,int version)
    {
        var names=NativeMapNameSource.Load(Path.Combine(assets.AssetsDir,"maps",assets.MapId));
        return Aliases(names, ContactPlacements(assets, version));
    }

    private static IReadOnlyList<NativeAuthoredPlacement> ContactPlacements(SceneAssets assets, int version)
        => NativeNormalSession.LoadContactRegistryPlacements(assets, true, version >= 2,
            version >= 3 || assets.NativeRemainingPlan93 is not null, version < 4);

    private static Dictionary<string,string> Aliases(NativeMapNameSource names,
        IReadOnlyList<NativeAuthoredPlacement> placements)
    {
        var first=new Dictionary<uint,string>();var result=new Dictionary<string,string>(StringComparer.Ordinal);
        foreach(var row in placements)
        {
            string canonical=row.Id;
            if(names.TryActor("route:"+row.Id,out var source)&&source.Identity!=0)
            {
                if(!first.TryGetValue(source.Identity,out canonical!))first.Add(source.Identity,canonical=row.Id);
            }
            result.Add(row.Id,canonical);
        }
        foreach(var group in names.Actors.Where(p=>p.Value.Family==NativeMapNameFamily.Junction).GroupBy(p=>p.Value.Identity))
        {
            string canonical=group.Select(p=>p.Key[6..]).Order(StringComparer.Ordinal).First();
            foreach(var alias in group)
                if(!result.TryAdd(alias.Key[6..],canonical)&&result[alias.Key[6..]]!=canonical)
                    throw new InvalidDataException("Junction source alias belongs to another original object.");
        }
        return result;
    }
    public static IReadOnlyList<NativeAuthoredPlacement> Placements(SceneAssets assets,int version)
        => Placements(assets, version, Aliases(assets, version));

    internal static IReadOnlyList<NativeAuthoredPlacement> Placements(SceneAssets assets,int version,
        IReadOnlyDictionary<string,string> aliases)
    {
        string dir = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        var contacts = ContactPlacements(assets, version);
        // Edited contacts already read their real, bank-qualified placements.
        // The stock overlay would restore retired junctions or rewind a moved
        // actor's coordinate to a span that may no longer exist.
        return assets.NativeRemainingPlan93 is not null
            ? contacts.Where(row => aliases[row.Id] == row.Id).ToArray()
            : Placements(dir, NativeMapNameSource.Load(dir), aliases, contacts);
    }

    internal static (Dictionary<string,string> Aliases, IReadOnlyList<NativeAuthoredPlacement> Placements)
        PrepareInputs97f11(SceneAssets assets, int version)
    {
        string directory = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        var names = NativeMapNameSource.Load(directory);
        var contacts = ContactPlacements(assets, version);
        var aliases = Aliases(names, contacts);
        return (aliases, Placements(directory, names, aliases, contacts));
    }

    private static IReadOnlyList<NativeAuthoredPlacement> Placements(string dir, NativeMapNameSource names,
        IReadOnlyDictionary<string,string> aliases, IReadOnlyList<NativeAuthoredPlacement> contacts)
    {
        using var scenery=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"source_scenery.json")));
        using var attached=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"source_attachments.json")));
        var records=scenery.RootElement.GetProperty("records").EnumerateArray().ToDictionary(r=>r.GetProperty("recordOffset").GetInt32());
        var coordinates=new Dictionary<uint,NativeTrackCoordinate>();
        foreach(var row in attached.RootElement.GetProperty("instances").EnumerateArray())
        {
            if(!row.TryGetProperty("resolvedHandle",out var handle))continue;
            int offset=row.GetProperty("recordOffset").GetInt32();
            if(!records.TryGetValue(offset,out var original)||original.GetProperty("tag").GetString()!=row.GetProperty("tag").GetString()||original.GetProperty("kuid").GetString()!=row.GetProperty("kuid").GetString())
                throw new InvalidDataException("Query coordinate does not join its original serialized record.");
            coordinates.Add(original.GetProperty("recordId").GetUInt32(),new(checked((int)handle.GetUInt32()),row.GetProperty("resolvedDistance").GetSingle(),row.GetProperty("resolvedForward").GetBoolean()));
        }
        var result=new List<NativeAuthoredPlacement>();
        foreach(var row in contacts)
        {
            if(aliases[row.Id]!=row.Id)continue;
            var coordinate=row.Coordinate;
            if(names.TryActor("route:"+row.Id,out var original)&&original.Identity!=0)
                coordinate=coordinates.GetValueOrDefault(original.Identity,coordinate);
            result.Add(row with{Coordinate=coordinate,Direction=coordinate.Flipped?(byte)1:(byte)0});
        }
        foreach(var group in names.Actors.Where(p=>p.Value.Family==NativeMapNameFamily.Junction).GroupBy(p=>p.Value.Identity))
        {
            if(!coordinates.TryGetValue(group.Key,out var coordinate))
                throw new InvalidDataException("Query Junction primary has no exact original bOnj coordinate.");
            string key=group.Select(p=>p.Key[6..]).Order(StringComparer.Ordinal).First();
            if(result.Any(p=>p.Id==key))continue;
            result.Add(new(key,coordinate,0x0000000982024b05UL,coordinate.Flipped?(byte)1:(byte)0,null));
        }
        return result;
    }
    /// <summary>Read-only source-coordinate projection. Vehicle coordinates and
    /// registry admission come from the current actual physical entry. Static
    /// records use their original saved direction, which the historical mesh
    /// export's host.facing convention inverted. No live membership or physics
    /// field is written and no native publication is emitted.</summary>
    public static NativeTrackObjectRegistry Registry(NativeAuthoredRouteBinding route,NativeTrackObjectRegistry current,
        IReadOnlyList<TrainVehicle> cars,IReadOnlyList<NativeAuthoredPlacement> placements)
    {
        var nodes=current.Nodes.Keys.ToDictionary(k=>k,_=>new NativeTrackObjectRegistry.Node());
        var entries=new Dictionary<string,NativeTrackObjectRegistry.Entry>(StringComparer.Ordinal);
        foreach(var car in cars)
        {
            if(!current.Entries.TryGetValue(car.SourceKey,out var source))throw new InvalidDataException("Query vehicle has no current source registry entry.");
            entries.Add(car.SourceKey,new(){Coordinate=source.Coordinate,HasRegistry=source.HasRegistry,Registered=source.Registered});
        }
        foreach(var placement in placements)
        {
            if(!current.Entries.ContainsKey(placement.Id)&&(placement.Classification&0x20000)==0)
                throw new InvalidDataException("Query source record has no original live registry population.");
            entries.Add(placement.Id,new(){Coordinate=placement.Coordinate,HasRegistry=true,Registered=placement.Coordinate.Edge});
        }
        var view=new NativeTrackObjectRegistry(route.Route,nodes,entries);
        foreach(var row in entries)if(row.Value.HasRegistry&&row.Value.Registered is{}edge)
            view.Insert(edge,row.Key,(_,_)=>{}); // Local ordering only; no physical event receiver.
        return view;
    }
    public static IReadOnlyList<Auxiliary> AuxiliarySources(SceneAssets assets)
    {
        string dir=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        using var scenery=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"source_scenery.json")));
        using var attached=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"source_attachments.json")));
        using var crossing=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"crossing_data.json")));
        using var scripts=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(dir,"trackside_scripts.json")));
        byte[] specialBytes = File.ReadAllBytes(Path.Combine(dir, "special_records.json"));
        HighlandCompoundDriver98.ValidateTableBank(assets, specialBytes);
        using var special=JsonDocument.Parse(specialBytes);
        if(scenery.RootElement.GetProperty("schema").GetString()!="source-scenery/1"||
            attached.RootElement.GetProperty("schema").GetString()!="native-source-attachments/1"||
            crossing.RootElement.GetProperty("schema").GetString()!="trainzlab-crossing-data/1")
            throw new InvalidDataException("Unknown original query auxiliary source schema.");
        var records=scenery.RootElement.GetProperty("records").EnumerateArray().ToDictionary(r=>r.GetProperty("recordOffset").GetInt32());
        var crossings=attached.RootElement.GetProperty("instances").EnumerateArray().Where(r=>r.GetProperty("tag").GetString()=="rCbo").ToArray();
        var rows=crossing.RootElement.GetProperty("instances").EnumerateArray().ToArray();
        if(rows.Length!=crossings.Length)throw new InvalidDataException("Crossing source producer order/count differs.");
        var placementOrder=crossings.SelectMany((r,i)=>r.GetProperty("placementIndices").EnumerateArray().Select(v=>(Index:v.GetInt32(),Owner:i))).OrderBy(v=>v.Index).ToArray();
        var views=scripts.RootElement.GetProperty("objects").EnumerateArray().Where(r=>r.GetProperty("kind").GetString()=="crossing").ToArray();
        if(placementOrder.Length!=views.Length)throw new InvalidDataException("Crossing script views differ from source placement producer.");
        var aliases=Enumerable.Range(0,rows.Length).Select(_=>new List<string>()).ToArray();
        for(int i=0;i<views.Length;i++)
        {
            var original=crossings[placementOrder[i].Owner];var view=views[i];var position=original.GetProperty("resolvedPosition");var wire=view.GetProperty("world_pos");
            if(original.GetProperty("kuid").GetString()!=view.GetProperty("asset").GetProperty("kuid").GetString())
                throw new InvalidDataException("Crossing source/script KUID order differs.");
            for(int a=0;a<3;a++)if(Math.Round(position[a].GetSingle(),3,MidpointRounding.ToEven)!=wire[a].GetDouble())
                throw new InvalidDataException("Crossing source/script serialized placement order differs.");
            aliases[placementOrder[i].Owner].Add("route:"+view.GetProperty("id").GetString());
        }
        var result=new List<Auxiliary>();var route=assets.AuthoredRoute??throw new InvalidDataException("Query sources need the actual authored route.");
        NativeSpatialPosition Pose(JsonElement value)
        {
            if(value.GetArrayLength()!=3)throw new InvalidDataException("Auxiliary has no original own position.");
            double x=value[0].GetDouble(),y=-value[2].GetDouble(),z=value[1].GetDouble();
            if(!double.IsFinite(x)||!double.IsFinite(y)||!double.IsFinite(z))throw new InvalidDataException("Invalid original auxiliary position.");
            short sx=checked((short)Math.Floor(x/720)),sy=checked((short)Math.Floor(y/720));
            return new(sx,sy,(float)(x-sx*720d),(float)(y-sy*720d),(float)z);
        }
        void Source(JsonElement row,string tag,int offset,string kuid)
        {
            if(!records.TryGetValue(offset,out var original)||original.GetProperty("tag").GetString()!=tag||original.GetProperty("kuid").GetString()!=kuid)
                throw new InvalidDataException("Auxiliary does not join its original record offset/KUID.");
        }
        for(int i=0;i<rows.Length;i++)
        {
            var row=rows[i];var original=crossings[i];int offset=original.GetProperty("recordOffset").GetInt32();string kuid=original.GetProperty("kuid").GetString()!;
            Source(original,"rCbo",offset,kuid);
            if(row.GetProperty("kuid").GetString()!=kuid)throw new InvalidDataException("Crossing trigger source KUID order differs.");
            var knots=new List<uint>();foreach(var pair in row.GetProperty("trigger_pairs").EnumerateArray())
            {
                if(pair.GetArrayLength()!=2||pair[1].GetInt32()!=1)throw new InvalidDataException("Malformed original crossing knot reference.");
                uint knot=pair[0].GetUInt32();
                // Original4c8aa8/4c8aac skips a genuinely null615128 lookup.
                // Seven BM road-domain knot references are retained in input.
                if(route.Knots.ContainsKey(knot)&&!knots.Contains(knot))knots.Add(knot);
            }
            result.Add(new("source-crossing:"+offset,offset,records[offset].GetProperty("recordId").GetUInt32(),kuid,
                "Crossing","MOCrossing",0x0000000182b00044UL,aliases[i].ToArray(),knots.ToArray(),Pose(original.GetProperty("position"))));
        }
        foreach(var row in special.RootElement.EnumerateArray())
        {
            if(row.GetProperty("classification").GetString()!="turntable")continue;
            int offset=row.GetProperty("offset").GetInt32();string kuid=row.GetProperty("kuid").GetString()!;Source(row,"bOtt",offset,kuid);
            if(row.GetProperty("recordId").GetUInt32()!=records[offset].GetProperty("recordId").GetUInt32())throw new InvalidDataException("Turntable record identity differs.");
            var knots=new List<uint>();foreach(var pair in row.GetProperty("knotStates").EnumerateArray())
            {
                uint knot=pair[0].GetUInt32();
                if(pair.GetArrayLength()!=2||pair[1].GetInt32()is not(1 or 2)||!route.Knots.ContainsKey(knot)||knots.Contains(knot))
                    throw new InvalidDataException("Malformed original turntable knot reference.");
                knots.Add(knot);
            }
            var endpoints = HighlandCompoundDriver98.TurntableOutletKnots(assets, route, row);
            if(!endpoints.SetEquals(knots))throw new InvalidDataException("Turntable auxiliary differs from original outlet endpoints.");
            result.Add(new("turntable:"+offset,offset,row.GetProperty("recordId").GetUInt32(),kuid,"Turntable","MOTurntable",0x0000000182700ac4UL,
                ["route:turntable:"+offset],knots.ToArray(),Pose(row.GetProperty("position"))));
        }
        return result.OrderBy(v=>v.Offset).ToArray();
    }
    public static NativeTrackObjectLookup Project(INativeTrackRoute route,NativeTrackObjectRegistry registry,IReadOnlyDictionary<string,string> aliases)
    {
        bool Keep(string key)=>!aliases.TryGetValue(key,out string? canonical)||canonical==key;
        string? Skip(string? key,bool forward)
        {
            int count=0;while(key is not null&&!Keep(key))
            {
                if(++count>registry.Entries.Count)throw new InvalidDataException("Source alias registry links are cyclic.");
                var row=registry.Entries[key];key=forward?row.Next:row.Previous;
            }
            return key;
        }
        return new(route,id=>new(Skip(registry.Nodes[id].First,true),Skip(registry.Nodes[id].Last,false)),id=>
        {
            if(!Keep(id))throw new InvalidDataException("Query cursor references a noncanonical source mesh alias.");
            var row=registry.Entries[id];return new(row.Coordinate,row.HasRegistry,Skip(row.Next,true),Skip(row.Previous,false));
        });
    }
    public static Dictionary<uint,string[]> Members(IEnumerable<Auxiliary> sources)
    {
        var result=new Dictionary<uint,List<string>>();
        foreach(var row in sources)foreach(uint knot in row.Knots)
        {
            if(!result.TryGetValue(knot,out var members))result.Add(knot,members=[]);
            if(members.Contains(row.Key))continue;
            if(members.Count>=4)throw new InvalidDataException("Original auxiliary member capacity exceeded.");
            members.Add(row.Key);
        }
        return result.ToDictionary(p=>p.Key,p=>p.Value.ToArray());
    }
}


public sealed class NativeSignalQueryAuxiliaryOwner83
{
    public sealed record Peer(string key,uint identity,uint recordId,int recordOffset,string kuid,
        string gsClass,ulong flags,string[] aliases,uint[] knots);
    private readonly NativeTrackObjectIdentities identities;
    private readonly NativeMapObjectIdentityMap map;
    public IReadOnlyList<NativeSignalQuerySources83.Auxiliary> Sources {get;}
    public NativeSignalQueryAuxiliaryOwner83(SceneAssets assets,NativeTrackObjectIdentities identities,NativeMapObjectIdentityMap map)
    {
        this.identities=identities;this.map=map;Sources=RouteAuxiliarySources97f11.Read(assets);
        var known=Sources.Select(s=>s.Key).ToHashSet(StringComparer.Ordinal);
        if(identities.Identities.Keys.Any(k=>(k.StartsWith("source-crossing:",StringComparison.Ordinal)||k.StartsWith("turntable:",StringComparison.Ordinal))&&!known.Contains(k)))
            throw new InvalidDataException("Saved query auxiliary identity has no original source record.");
        // No absent legacy owner is silently introduced while reconstructing.
        foreach(var source in Sources)if(identities.TryFor(source.Key,out _))Bind(source);
    }
    private NativeMapObjectIdentityMap.Entry Bind(NativeSignalQuerySources83.Auxiliary source)
    {
        uint id=identities.For(source.Key);
        if(id is 0 or uint.MaxValue)throw new InvalidDataException("Auxiliary has no actual physical identity.");
        if(map.TryEntry(source.Key,out var current))
        {
            if(current.NativeId!=id||current.NativeClass!=source.NativeClass||current.Pose!=source.Pose)
                throw new InvalidDataException("Auxiliary primary differs from its saved source record.");
            return current;
        }
        map.BindNew(source.Key,id,source.Pose,source.NativeClass);return map.Resolve(source.Key);
    }
    public void Activate()
    {
        identities.Bind(Sources.Select(s=>s.Key));foreach(var source in Sources)Bind(source);
    }
    public Peer[] Catalogue(bool requireComplete)
    {
        var rows=new List<Peer>();foreach(var source in Sources)
        {
            if(!identities.TryFor(source.Key,out uint id))
            {
                if(requireComplete)throw new InvalidDataException("Active query lacks an original auxiliary primary.");
                continue;
            }
            var bound=Bind(source);
            rows.Add(new(source.Key,id,source.RecordId,source.Offset,source.Kuid,source.Class,source.Flags,source.Aliases,source.Knots));
        }
        return rows.ToArray();
    }
    public static Peer[] Detached(SceneAssets assets,IReadOnlyDictionary<string,uint> ids,bool requireComplete)
    {
        var sources=NativeSignalQuerySources83.AuxiliarySources(assets);var keys=sources.Select(s=>s.Key).ToHashSet(StringComparer.Ordinal);
        if(ids.Keys.Any(k=>(k.StartsWith("source-crossing:",StringComparison.Ordinal)||k.StartsWith("turntable:",StringComparison.Ordinal))&&!keys.Contains(k)))
            throw new InvalidDataException("Detached auxiliary identity has no exact source record.");
        var rows=new List<Peer>();var seen=new HashSet<uint>();
        foreach(var source in sources)
        {
            if(!ids.TryGetValue(source.Key,out uint id))
            {
                if(requireComplete)throw new InvalidDataException("Detached active query has a partial auxiliary population.");
                continue;
            }
            if(id is 0 or uint.MaxValue||!seen.Add(id)||ids.Count(p=>p.Value==id)!=1)
                throw new InvalidDataException("Detached auxiliary identity is duplicate or reserved.");
            rows.Add(new(source.Key,id,source.RecordId,source.Offset,source.Kuid,source.Class,source.Flags,source.Aliases,source.Knots));
        }
        return rows.ToArray();
    }
}


/// <summary>All original iterator words cross the desktop callback as integers.
/// No float is rounded through JSON and no pointer is persisted as an ordinal.</summary>
public static class NativeSignalQueryState83
{
    public sealed record Data(bool done,bool initial,bool registered,bool direction,bool flipped,int edge,uint coordinateWord,
        uint distanceWord,uint maximumWord,string? current,string? selected,int? node,uint visits,uint repeats,string[] queue);
    public static Data Encode(NativeTrackObjectIterator.State s)=>new(s.Done,s.Initial,s.HasRegistry,s.Direction,s.Coordinate.Flipped,s.Coordinate.Edge,
        BitConverter.SingleToUInt32Bits(s.Coordinate.Distance),BitConverter.SingleToUInt32Bits(s.Distance),BitConverter.SingleToUInt32Bits(s.Maximum),
        s.Current,s.Selected,s.NodeId,s.Visits,s.Repeats,s.Queue.ToArray());
    public static NativeTrackObjectIterator.State Decode(Data value,AuthoredRouteData source,IReadOnlySet<string> objects)
    {
        if(value is null||value.edge<0||!source.Links.ContainsKey((uint)value.edge)||value.node is{}node&&(node<0||!source.Links.ContainsKey((uint)node))||
            value.current is{}current&&!objects.Contains(current)||value.queue is null||value.queue.Length>4||value.queue.Any(k=>k is null||!objects.Contains(k)))
            throw new InvalidDataException("Query cursor does not belong to its current exact source owners.");
        if(value.selected is{}selected&&(!selected.StartsWith("knot:",StringComparison.Ordinal)||!uint.TryParse(selected.AsSpan(5),out uint knot)||!source.Knots.ContainsKey(knot)||selected!="knot:"+knot))
            throw new InvalidDataException("Query cursor boundary is not an original knot.");
        var state=new NativeTrackObjectIterator.State{Done=value.done,Initial=value.initial,HasRegistry=value.registered,Direction=value.direction,
            Coordinate=new(value.edge,BitConverter.UInt32BitsToSingle(value.coordinateWord),value.flipped),Distance=BitConverter.UInt32BitsToSingle(value.distanceWord),
            Maximum=BitConverter.UInt32BitsToSingle(value.maximumWord),Current=value.current,Selected=value.selected,NodeId=value.node,Visits=value.visits,Repeats=value.repeats};
        state.Queue.AddRange(value.queue);return state;
    }
}

/// <summary>Retained read-only query projection. The underlying physical
/// registration publisher supplies every later mutation; querying never moves
/// a car or refreshes another registry. Intrusive tie order is durable.</summary>
public sealed class NativeSignalQueryRegistry83
{
    public sealed record Snapshot(string Schema,string Map,string SourceContent,int PopulationVersion,NativeTrackObjectRegistryCheckpoint Registry);
    public NativeTrackObjectRegistry Registry {get;}
    private readonly INativeTrackRoute route;
    public NativeSignalQueryRegistry83(NativeAuthoredRouteBinding route,NativeTrackObjectRegistry seed,
        IReadOnlyList<TrainVehicle> cars,IReadOnlyList<NativeAuthoredPlacement> placements,
        Func<TrainVehicle,NativeTrackObjectRegistry.Entry> current,IReadOnlyDictionary<string,ulong> publicationOrder)
    {
        this.route=route.Route;
        var nodes=seed.Nodes.Keys.ToDictionary(id=>id,_=>new NativeTrackObjectRegistry.Node());
        var entries=new Dictionary<string,NativeTrackObjectRegistry.Entry>(StringComparer.Ordinal);
        foreach(var car in cars)
        {
            var value=current(car);entries.Add(car.SourceKey,new(){Coordinate=value.Coordinate,HasRegistry=value.HasRegistry,Registered=value.Registered});
        }
        foreach(var row in placements)entries.Add(row.Id,new(){Coordinate=row.Coordinate,HasRegistry=true,Registered=row.Coordinate.Edge});
        Registry=new(this.route,nodes,entries);
        var retained=new List<string>();var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var node in seed.Nodes.Values)
        {
            string? key=node.First;int count=0;
            while(key is not null)
            {
                if(++count>seed.Entries.Count)throw new InvalidDataException("Source seed registry is cyclic.");
                if(entries.ContainsKey(key)&&seen.Add(key))retained.Add(key);
                key=seed.Entries[key].Next;
            }
        }
        foreach(string key in entries.Keys)if(seen.Add(key))retained.Add(key);
        // Insert<= places a later equal entry first. Reversing the retained
        // native source list preserves its existing equal-position order.
        foreach(string key in retained.AsEnumerable().Reverse())
            if(entries[key].HasRegistry&&entries[key].Registered is{}node)Registry.Insert(node,key,(_,_)=>{});
        // Actual movements before the first query already established a newer
        // insertion order. Replay ONLY their last genuine publication ranks.
        foreach(var row in publicationOrder.OrderBy(p=>p.Value))
            if(entries.ContainsKey(row.Key))Registry.Publish(row.Key,false,_=>{},(_,_)=>{},_=>{});
    }
    public void Publish(string key,NativeTrackObjectRegistry.Entry source)
    {
        if(!Registry.Entries.TryGetValue(key,out var entry))
            throw new InvalidDataException("Query publication requires committed canonical vehicle admission.");
        entry.Coordinate=source.Coordinate;entry.HasRegistry=source.HasRegistry;
        Registry.Publish(key,false,_=>{},(_,_)=>{},_=>{});
        if(entry.Registered!=source.Registered)throw new InvalidDataException("Query publication differs from the source normalized registration.");
    }
    public void Append(string key,NativeTrackObjectRegistry.Entry source)
    {
        if(Registry.Entries is not IDictionary<string,NativeTrackObjectRegistry.Entry> entries||entries.ContainsKey(key))
            throw new InvalidDataException("Query admission duplicates an existing source row.");
        // Publication, not append, owns intrusive insertion. This row is
        // committed only after its canonical physical registration exists.
        entries.Add(key,new(){Coordinate=source.Coordinate,HasRegistry=source.HasRegistry});
    }
    public void RollbackAppend(NativeTrackObjectRegistryCheckpoint before,IReadOnlySet<string> admitted)
    {
        if(Registry.Entries is not IDictionary<string,NativeTrackObjectRegistry.Entry> entries)
            throw new InvalidOperationException("Query registry lost its mutation owner.");
        var original=before.Entries.Select(e=>e.Id).ToHashSet(StringComparer.Ordinal);
        var added=entries.Keys.Except(original,StringComparer.Ordinal).ToArray();
        if(added.Any(k=>!admitted.Contains(k))||original.Any(k=>!entries.ContainsKey(k)))
            throw new InvalidDataException("Query rollback would remove a foreign or pre-existing row.");
        foreach(string key in added)entries.Remove(key);
        before.Restore(Registry);
    }
    public Snapshot Capture(NativeSignalQueryObjects83.Data source)
    {
        var snapshot=NativeTrackObjectRegistryCheckpoint.Capture(Registry);snapshot.Version=source.registryVersion;
        return new("source-signal-query-registry83/1",source.map,source.sourceContent,source.registryVersion,snapshot);
    }
    public static void Validate(Snapshot saved,NativeSignalQueryObjects83.Data source,
        IReadOnlyList<NativeAuthoredPlacement> placements,IEnumerable<(string Key,NativeTrackCoordinate Coordinate,bool Registered)> cars,AuthoredRouteData route)
    {
        if(saved is null||saved.Schema!="source-signal-query-registry83/1"||saved.Map!=source.map||saved.SourceContent!=source.sourceContent||
            saved.PopulationVersion!=source.registryVersion||saved.Registry is null||saved.Registry.Version!=source.registryVersion)
            throw new InvalidDataException("Query registry carrier differs from its actual source catalogue/population.");
        var expected=placements.ToDictionary(p=>p.Id,p=>(Coordinate:p.Coordinate,Registered:true),StringComparer.Ordinal);
        foreach(var row in cars)expected.Add(row.Key,(row.Coordinate,row.Registered));
        if(saved.Registry.Nodes is null||saved.Registry.Entries is null||saved.Registry.Nodes.Count!=route.Links.Count||
            saved.Registry.Nodes.Any(n=>n.Id<0||!route.Links.ContainsKey((uint)n.Id))||saved.Registry.Entries.Count!=expected.Count)
            throw new InvalidDataException("Query registry carrier has a partial/foreign source population.");
        foreach(var row in saved.Registry.Entries)
        {
            if(row is null||!expected.TryGetValue(row.Id,out var value)||row.Edge!=value.Coordinate.Edge||
                row.DistanceBits!=BitConverter.SingleToUInt32Bits(value.Coordinate.Distance)||row.Flipped!=value.Coordinate.Flipped||
                row.HasRegistry!=value.Registered||row.Registered!=(value.Registered?row.Edge:null)||row.Owner!=row.Registered)
                throw new InvalidDataException("Query registry carrier contains stale/foreign source coordinate or admission words.");
        }
        var nodes=route.Links.Keys.ToDictionary(id=>checked((int)id),_=>new NativeTrackObjectRegistry.Node());
        var entries=expected.ToDictionary(p=>p.Key,p=>new NativeTrackObjectRegistry.Entry{Coordinate=p.Value.Coordinate,HasRegistry=p.Value.Registered},StringComparer.Ordinal);
        saved.Registry.Restore(new(null!,nodes,entries)); // Strict detached link validation; no receiver mutation.
    }
    public void Restore(Snapshot saved)=>saved.Registry.Restore(Registry);
}

public sealed partial class TrainSim
{
    private SceneAssets? sourceQueryAssets83;
    private NativeTrackObjectIdentities? sourceQueryIdentities83;
    private NativeSignalQueryAuxiliaryOwner83? sourceQueryAuxiliary83;
    internal void BindSignalQueryPhysicalOwners83(SceneAssets assets,NativeTrackObjectIdentities identities,NativeMapObjectIdentityMap map)
    {
        InitializeSignalQueries83(assets);
        if(sourceQueryAuxiliary83 is not null)throw new InvalidOperationException("Query physical owners already bound.");
        sourceQueryIdentities83=identities;sourceQueryAuxiliary83=new(assets,identities,map);
    }
    internal void InitializeSignalQueries83(SceneAssets assets)
    {
        if(sourceQueryAssets83 is not null&&!ReferenceEquals(sourceQueryAssets83,assets))
            throw new InvalidDataException("Source query assets changed without world replacement.");
        sourceQueryAssets83=assets;
    }
    private IReadOnlyList<NativeAuthoredPlacement>? sourceQueryPlacements83;
    private Dictionary<string,string>? sourceQueryAliases83;
    private Dictionary<uint,string[]>? sourceQueryMembers83;
    private NativeSignalQueryObjects83.Data? sourceQueryCatalogue83;
    private NativeSignalQueryRegistry83? sourceQueryRegistry83;
    private NativeSignalQueryRegistry83? peekRegistry931;
    private NativeTrackObjectRegistry? peekSeed931;
    private int peekGeneration931=-1,peekVersion931=-1;
    private NativeSignalQueryMetadata83? sourceQueryMetadata83;
    private NativeSignalQueryMetadata83? sourceQueryDescriptors83;
    private readonly Dictionary<string,ulong> sourceQueryPublicationOrder83=new(StringComparer.Ordinal);
    private ulong sourceQueryPublicationSerial83;
    private NativeTrackObjectRegistry.Entry SignalQueryRegistration83(TrainVehicle car)
    {
        if(_carRegistries.TryGetValue(car,out var owner)&&owner.Entries.TryGetValue(car.SourceKey,out var current))
            return current;
        // A retired QuickDrive row has no live manager after cold assembly.
        // Its real contact-registry tombstone is separately restored; never
        // create a registration or substitute the car's raw moving position.
        if(car.SourceGeometry is{} source&&source.Motion.MotionBlockerWord>=1&&
            LiveVehicleContacts is{} contacts&&contacts.TrySourceQueryRegistration83(car,out var retired)&&
            !retired.HasRegistry&&retired.Registered is null&&retired.Owner is null&&
            retired.Next is null&&retired.Previous is null&&retired.Coordinate.Edge==source.Coordinate.Edge&&
            retired.Coordinate.Flipped==source.Coordinate.Flipped&&
            BitConverter.SingleToUInt32Bits(retired.Coordinate.Distance)==BitConverter.SingleToUInt32Bits(source.Coordinate.Distance))
            return retired;
        throw new InvalidDataException("Query car has no actual source registration publisher: "+car.SourceKey);
    }
    internal void PublishSignalQueryCoordinate83(TrainVehicle car,NativeTrackObjectRegistry.Entry source)
    {
        if(sourceQueryPublicationSerial83==ulong.MaxValue)throw new InvalidDataException("Query registration order exhausted.");
        sourceQueryPublicationOrder83[car.SourceKey]=++sourceQueryPublicationSerial83;
        sourceQueryRegistry83?.Publish(car.SourceKey,source);
        if(peekRegistry931 is{} peek&&!ReferenceEquals(peek,sourceQueryRegistry83))
        {
            if(peek.Registry.Entries.ContainsKey(car.SourceKey))peek.Publish(car.SourceKey,source);
            else{peekRegistry931=null;peekEnvironmentCache83=null;peekIteratorCache83=null;}
        }
    }
    internal NativeSignalQueryRegistry83.Snapshot? CaptureSignalQueryRegistry83()
        =>sourceQueryRegistry83?.Capture(SignalQueryCatalogue83());
    internal NativeSignalQueryObjects83.Data SignalQueryCatalogue83()
    {
        var assets=sourceQueryAssets83??throw new InvalidOperationException("Query has no current source assets.");
        var ids=sourceQueryIdentities83??throw new InvalidOperationException("Query has no actual source physical identities.");
        return sourceQueryCatalogue83??=NativeSignalQueryObjects83.Catalogue(assets,SourceMapTargetRegistryVersion83,ids.Identities,true);
    }
    internal sealed record QueryEnvironment83(NativeAuthoredRouteBinding Route,NativeSignalQueryRegistry83 View,NativeTrackObjectRegistry Registry,
        IReadOnlyList<TrainVehicle> Cars,IReadOnlyList<NativeAuthoredPlacement> Placements,
        IReadOnlyDictionary<string,ulong> Boundaries,IReadOnlyDictionary<uint,NativeTrackObjectIterator.Boundary> Queue,
        IReadOnlySet<string> Objects,NativeSignalQueryMetadata83 Metadata);
    private QueryEnvironment83 QueryEnvironment(bool retain=true)
    {
        if(!retain)return PeekQueryEnvironment83();
        return BuildQueryEnvironment83(true);
    }

    /// <summary>Peek environments are cached for the current world frame: every compiled
    /// body in one signal batch sees the same world state, so one environment is exact.
    /// A live/retained request always rebuilds and keeps its activation semantics.</summary>
    private QueryEnvironment83 PeekQueryEnvironment83()
    {
        int version=SourceMapTargetRegistryVersion83;
        long frame=NativeWorld?.CompletedFrames??-1L;
        var token=(version,frame,MembershipGeneration);
        if(peekEnvironmentCache83 is{} cached&&peekEnvironmentToken83==token)return cached;
        var environment=BuildQueryEnvironment83(false);
        peekEnvironmentCache83=environment;
        peekEnvironmentToken83=token;
        return environment;
    }

    /// <summary>The iterator holds no per-search state (each session owns its State), so
    /// one iterator per environment identity is shared by every session in the frame.</summary>
    internal NativeTrackObjectIterator SessionIteratorForFrame83(QueryEnvironment83 environment)
    {
        int version=SourceMapTargetRegistryVersion83;
        long frame=NativeWorld?.CompletedFrames??-1L;
        var token=(version,frame,MembershipGeneration);
        if(peekIteratorCache83 is{} cached&&peekIteratorToken83==token)return cached;
        if(ReuseSessionIterator97f5(environment,version) is{} reused97f5){peekIteratorToken83=token;return reused97f5;} // build97-fix5
        var iterator=NativeSourceRegistryFactory.BuildIterator(environment.Route,
            environment.Registry,environment.Cars,environment.Placements,null,null,
            environment.Queue,environment.Boundaries,environment.Metadata);
        peekIteratorCache83=iterator;
        peekIteratorToken83=token;
        RememberSessionIterator97f5(environment,version); // build97-fix5
        return iterator;
    }

    private QueryEnvironment83 BuildQueryEnvironment83(bool retain)
    {
        if(NativeWorld is null||AuthoredGeometry is null||LiveVehicleContacts is null||SourceTrackGraph is null||sourceQueryAuxiliary83 is null||sourceQueryAssets83 is null)
            throw new InvalidOperationException("A live query requires all current native registry/graph/source owners.");
        BindQuerySource97f11(sourceQueryAssets83);
        sourceQueryMembers83??=NativeSignalQuerySources83.Members(sourceQueryAuxiliary83.Sources);
        var cars=NativeWorld.MovementWorldOrder.ToArray();
        var seed=cars.Length!=0&&_carRegistries.TryGetValue(cars[0],out var canonicalSeed)?canonicalSeed:LiveVehicleContacts.SourceQueryRegistry83;
        if(peekGeneration931!=MembershipGeneration||peekVersion931!=SourceMapTargetRegistryVersion83||!ReferenceEquals(peekSeed931,seed))
        {peekRegistry931=null;peekGeneration931=MembershipGeneration;peekVersion931=SourceMapTargetRegistryVersion83;peekSeed931=seed;}
        // This private projection remains non-activating, but follows the same
        // real coordinate publications. Do not rebuild every static node/car
        // record each frame, or promote a peek into a saved query owner.
        var view=sourceQueryRegistry83??(peekRegistry931??=new NativeSignalQueryRegistry83(AuthoredGeometry.Route,seed,cars,sourceQueryPlacements83,SignalQueryRegistration83,sourceQueryPublicationOrder83));
        if(retain)sourceQueryRegistry83??=view;
        var registry=view.Registry;
        var metadata=sourceQueryMetadata83??sourceQueryDescriptors83;
        if(metadata is null||!metadata.MatchesDescriptors(AuthoredGeometry.Route,sourceQueryAuxiliary83.Sources,sourceQueryMembers83,SourceTrackGraph,SourceMapTargetRegistryVersion83))
            metadata=new(AuthoredGeometry.Route,sourceQueryAuxiliary83.Sources,sourceQueryMembers83,SourceTrackGraph,registry,SourceMapTargetRegistryVersion83);
        else metadata=metadata.ForRegistry(registry);
        sourceQueryDescriptors83=metadata;
        metadata.ValidateRegistry();
        if(retain)sourceQueryMetadata83=metadata;
        var words=metadata.Words;var queue=metadata.Queue;
        var objects=metadata.Objects;
        return new(AuthoredGeometry.Route,view,registry,cars,sourceQueryPlacements83,words,queue,objects,metadata);
    }
    internal NativeSignalQueryState83.Data BeginSignalQuery83(string sourceKey,bool forward)
    {
        var environment=QueryEnvironment(false);
        string key=sourceKey.StartsWith("route:",StringComparison.Ordinal)?sourceKey[6..]:sourceKey;
        if(sourceQueryAliases83!.TryGetValue(key,out string? alias))key=alias;
        // Source Begin validates its origin before activating any new desktop
        // owner. Current coordinates for this source record are exact words.
        var state=NativeSignalQueryCursor83.Begin(environment.Route.Route,environment.Registry,key,forward);
        sourceQueryAuxiliary83!.Activate();
        _=SignalQueryCatalogue83();
        ActivateSignalQueryPublications83();
        sourceQueryRegistry83??=environment.View;
        sourceQueryMetadata83=environment.Metadata;
        return NativeSignalQueryState83.Encode(state);
    }
    internal sealed record QueryPeer83(string key,uint identity,string kind,string? gsClass,ulong flags);
    internal sealed record QueryObservation83(string kind,uint identity,string? sourceKey,ulong? flags);
    internal QueryPeer83 SignalQueryPeer83(string key)
    {
        if(NativeWorld is null||sourceQueryIdentities83 is null||SourceTrackGraph is null)
            throw new InvalidOperationException("Query peer has no current physical world.");
        var car=NativeWorld.MovementWorldOrder.SingleOrDefault(c=>c.SourceKey==key);
        if(car is not null)
        {
            if(car.NativeIdentity is 0 or uint.MaxValue)throw new InvalidDataException("Query car has no actual identity.");
            return new(key,car.NativeIdentity,"vehicle",null,NativeAuthoredClassification.VehicleWord);
        }
        if(SourceTrackGraph.TryJunction("route:"+key,out var junction))
        {
            if(!TryResolveSourceJunctionTarget83(key,out var primary))throw new InvalidDataException("Query junction has no actual primary.");
            return new(key,primary.NativeId,"junction","Junction",0x0000000982024b05UL);
        }
        var auxiliary=sourceQueryAuxiliary83?.Catalogue(true).SingleOrDefault(p=>p.key==key);
        if(auxiliary is not null)return new(key,auxiliary.identity,"auxiliary",auxiliary.gsClass,auxiliary.flags);
        var placement=sourceQueryPlacements83?.SingleOrDefault(p=>p.Id==key)
            ??throw new InvalidDataException("Query selected object has no canonical current source record.");
        if(!sourceQueryIdentities83.TryFor(key,out uint identity))throw new InvalidDataException("Query source object has no original physical identity.");
        ulong flags=placement.Classification;
        string cls=SignalQueryGsClass92(key,flags);
        return new(key,identity,key.StartsWith("speedboard:",StringComparison.Ordinal)?"board":"route",cls,flags);
    }
    /// <summary>Read-only peer classification for the compiled signal body's
    /// verification path. It returns the same kind/gsClass/flags dispatch fields
    /// the live peer carries, but it resolves no physical identity through the
    /// live identity map, activates no auxiliary identity and touches no query
    /// publication, so the reference backend's envelope stays untouched.</summary>
    internal QueryPeer83? PeekSignalQueryPeer83(string key)
    {
        if(NativeWorld is null||SourceTrackGraph is null)return null;
        var car=NativeWorld.MovementWorldOrder.SingleOrDefault(c=>c.SourceKey==key);
        if(car is not null)return new(key,car.NativeIdentity,"vehicle",null,NativeAuthoredClassification.VehicleWord);
        if(SourceTrackGraph.TryJunction("route:"+key,out var junction))
            return new(key,junction.Identity,"junction","Junction",0x0000000982024b05UL);
        // Auxiliary source records (source-crossing:/turntable:) carry their own
        // recovered gsClass/flags. Reading the immutable Sources list classifies
        // them without Catalogue(true)/Activate(), so no auxiliary identity is
        // bound into the live map and the reference envelope stays untouched.
        var auxiliary=sourceQueryAuxiliary83?.Sources.FirstOrDefault(s=>s.Key==key);
        if(auxiliary is not null)
            return new(key,0,"auxiliary",auxiliary.Class,auxiliary.Flags);
        var placement=sourceQueryPlacements83?.SingleOrDefault(p=>p.Id==key);
        if(placement is null)return null;
        ulong flags=placement.Classification;
        string cls=SignalQueryGsClass92(key,flags);
        return new(key,0,key.StartsWith("speedboard:",StringComparison.Ordinal)?"board":"route",cls,flags);
    }
    internal sealed record QueryResult83(NativeSignalQueryState83.Data state,bool found,QueryPeer83? peer,
        IReadOnlyList<QueryObservation83> observations);
    internal QueryResult83 AdvanceSignalQuery83(NativeSignalQueryState83.Data input,bool observe)
    {
        if(SignalQueryPublications83 is null)throw new InvalidDataException("Cursor has no activated query publication owner.");
        return AdvanceSignalQueryCore83(input,observe,true);
    }
    /// <summary>Read-only peek for the compiled signal runtime's verification mode.
    /// It takes the same cursor step as <see cref="AdvanceSignalQuery83"/> but:
    /// no query publication owner is required or created, no auxiliary identity is
    /// activated, no peer is resolved (so no identity-map entry can be written),
    /// and no observation callback runs (so no graph line is looked up lazily).
    /// The world and the reference backend's envelope therefore stay untouched; a
    /// peek that would need any of those is a counted refusal instead.</summary>
    internal QueryResult83 PeekSignalQueryNext83(NativeSignalQueryState83.Data input,bool observe)
        =>AdvanceSignalQueryCore83(input,observe,false);
    /// <summary>Read-only Begin for the same verification mode. The source cursor
    /// initializer is the same one the live callback uses; the live activation
    /// steps (auxiliary identities, catalogue, publication owner, registry adopt)
    /// are deliberately not run.</summary>
    internal NativeSignalQueryState83.Data PeekSignalQueryBegin83(string sourceKey,bool forward)
    {
        var environment=QueryEnvironment(false);
        string key=sourceKey.StartsWith("route:",StringComparison.Ordinal)?sourceKey[6..]:sourceKey;
        if(sourceQueryAliases83!.TryGetValue(key,out string? alias))key=alias;
        var state=NativeSignalQueryCursor83.Begin(environment.Route.Route,environment.Registry,key,forward);
        return NativeSignalQueryState83.Encode(state);
    }
    private QueryResult83 AdvanceSignalQueryCore83(NativeSignalQueryState83.Data input,bool observe,bool live)
    {
        var environment=QueryEnvironment(live);var state=NativeSignalQueryState83.Decode(input,environment.Route.Source,environment.Objects);
        var events=new List<QueryObservation83>();
        void Observe(string kind,string key)
        {
            if(kind=="context")
            {
                if(!uint.TryParse(key,out uint identity)||SourceTrackGraph!.TryLine(identity,out _)==false)
                    throw new InvalidDataException("Observed context has no actual GraphLine owner.");
                events.Add(new("context",identity,null,null));return;
            }
            var peer=SignalQueryPeer83(key);
            events.Add(new(kind=="vehicle"?"object":kind,peer.identity,key,peer.flags));
        }
        var iterator=NativeSourceRegistryFactory.BuildIterator(environment.Route,environment.Registry,environment.Cars,environment.Placements,
            observe&&live?edge=>SourceTrackGraph!.Lookup(checked((uint)edge)).Identity.ToString(System.Globalization.CultureInfo.InvariantCulture):null,
            observe&&live?Observe:null,environment.Queue,environment.Boundaries,environment.Metadata);
        string? selected=iterator.Next(state);
        var peer=selected is null?null:(live?SignalQueryPeer83(selected):PeekSignalQueryPeer83(selected));
        return new(NativeSignalQueryState83.Encode(state),selected is not null,peer,events);
    }
    internal bool ReadSignalQueryFacing83(NativeSignalQueryState83.Data input)
    {
        var environment=QueryEnvironment();var state=NativeSignalQueryState83.Decode(input,environment.Route.Source,environment.Objects);
        return SignalQueryFacing83(state,environment,SignalQueryPeer83);
    }
    /// <summary>Session fast path: the same facing owner the reference consumes,
    /// evaluated directly on the live cursor state and its retained environment. No
    /// Encode/Decode and no QueryEnvironment rebuild per observation.</summary>
    internal bool PeekSignalQueryFacingForState83(NativeTrackObjectIterator.State state,
        QueryEnvironment83 environment)
        =>SignalQueryFacing83(state,environment,PeekPeerCached97f3) /* build97-fix3: indexed + cached classification */;

    /// <summary>Read-only facing for the compiled signal body: same source rule as
    /// <see cref="ReadSignalQueryFacing83"/>, but the peer classification is the
    /// non-mutating <see cref="PeekSignalQueryPeer83"/> (no auxiliary bind, no
    /// identity-map write, no publication-owner requirement).</summary>
    internal bool PeekSignalQueryFacing83(NativeSignalQueryState83.Data input)
    {
        var environment=QueryEnvironment(false);var state=NativeSignalQueryState83.Decode(input,environment.Route.Source,environment.Objects);
        return SignalQueryFacing83(state,environment,PeekPeerCached97f3) /* build97-fix3: indexed + cached classification */;
    }
    private bool SignalQueryFacing83(NativeTrackObjectIterator.State state,QueryEnvironment83 environment,
        Func<string,QueryPeer83?>? peerOf=null)
    {
        if(state.Current is null)return false;
        QueryPeer83? resolved=(peerOf??SignalQueryPeer83)(state.Current);
        if(resolved is not{} peer)throw new InvalidDataException("Query facing object has no current source classification.");
        ulong flags=peer.flags;
        // Original326d58 gates before12128c; aux/no-bit1 and
        // Junction0x20000 objects never dereference their coordinate.
        if((flags&1)==0||(flags&0x20000)!=0)return false;
        NativeTrackCoordinate? coordinate=environment.Registry.Entries.TryGetValue(state.Current,out var current)?current.Coordinate:null;
        if(coordinate is null&&SourceTrackGraph!.TryJunction("route:"+state.Current,out var junction)&&junction.Source.Lever is{} lever)
            coordinate=new(checked((int)lever.Handle),BitConverter.UInt32BitsToSingle(lever.DistanceWord),lever.Forward);
        if(coordinate is null&&sourceQueryAuxiliary83!.Sources.Any(s=>s.Key==state.Current))
            throw new NotSupportedException("Auxiliary Facing requires its original current coordinate constructor owner.");
        if(coordinate is not{} objectCoordinate||objectCoordinate.Edge<0)return false;
        if(state.Coordinate.Edge==objectCoordinate.Edge)return state.Direction==objectCoordinate.Flipped;
        var source=environment.Route.Source;
        if(!source.Links.TryGetValue((uint)state.Coordinate.Edge,out var a)||!source.Links.TryGetValue((uint)objectCoordinate.Edge,out var b))return false;
        uint knot=a.Start==b.Start||a.Start==b.End?a.Start:a.End==b.Start||a.End==b.End?a.End:uint.MaxValue;
        return knot!=uint.MaxValue&&sourceQueryMembers83!.GetValueOrDefault(knot,[]).Contains(state.Current);
    }

    internal (SceneAssets Assets,IReadOnlyDictionary<string,uint> Identities,int Version,uint[] Contexts,
        (string Key,uint Id)[] Cars,ulong Acknowledged,ulong Sequence) ReadSignalQueryValidation83()
    {
        if(sourceQueryAssets83 is null||sourceQueryIdentities83 is null||SourceTrackGraph is null||NativeWorld is null||SignalQueryPublications83 is not{} transport)
            throw new InvalidOperationException("VM-only query restore needs the same active physical timeline.");
        return(sourceQueryAssets83,sourceQueryIdentities83.Identities,SourceMapTargetRegistryVersion83,
            SourceTrackGraph.Lines.Select(l=>l.Identity).ToArray(),NativeWorld.MovementWorldOrder.Select(c=>(c.SourceKey,c.NativeIdentity)).ToArray(),
            transport.Acknowledged,transport.Sequence);
    }

    // The same canonical placed owner can also occur in the source Junction
    // registry. Count that source key once. Vehicle entries stay uncollapsed:
    // duplicate physical cars or distinct canonical owners must still refuse.
    private static string[] SignalQueryPublicationOwnerKeys83(IEnumerable<string> sourceKeys,
        IEnumerable<string> vehicleKeys)
        =>sourceKeys.Distinct(StringComparer.Ordinal).Concat(vehicleKeys).ToArray();

    internal QueryObservation83 ResolveSignalQueryPublication83(string kind,uint identity)
    {
        if(identity is 0 or uint.MaxValue||SignalQueryPublications83 is null||SourceTrackGraph is null||NativeWorld is null||sourceQueryIdentities83 is null)
            throw new InvalidDataException("Publication has no active native query owner.");
        if(kind=="context")
        {
            if(!SourceTrackGraph.TryLine(identity,out _))throw new InvalidDataException("Publication context is not a current GraphLine.");
            return new(kind,identity,null,null);
        }
        var keys=SignalQueryPublicationOwnerKeys83(
            (sourceQueryPlacements83??[]).Select(p=>p.Id)
                .Concat(sourceQueryAuxiliary83!.Sources.Select(s=>s.Key))
                .Concat(SourceTrackGraph.Junctions.Select(j=>j.Source.CanonicalKey[6..]))
                .Where(k=>sourceQueryIdentities83.TryFor(k,out uint id)&&id==identity),
            NativeWorld.MovementWorldOrder.Where(c=>c.NativeIdentity==identity).Select(c=>c.SourceKey));
        if(keys.Length!=1)throw new InvalidDataException("Publication object has no unique current source physical owner.");
        var peer=SignalQueryPeer83(keys[0]);
        if(kind!=((peer.flags&1)!=0?"object":(peer.flags&0x100000)!=0?"classified":""))
            throw new InvalidDataException("Publication channel differs from its original source classification.");
        return new(kind,identity,peer.key,peer.flags);
    }

    private NativeSignalQueryRegistry83.Snapshot? pendingSourceQueryRegistry83;
    internal void PrepareSignalQueryRegistryRestore83(NativeSignalQueryRegistry83.Snapshot? saved)
    {
        if(sourceQueryRegistry83 is not null||pendingSourceQueryRegistry83 is not null)
            throw new InvalidOperationException("Query registry restore was already prepared.");
        pendingSourceQueryRegistry83=saved;
    }
    internal void CompleteSignalQueryRegistryRestore83()
    {
        if(pendingSourceQueryRegistry83 is not{}saved)return;
        if(SignalQueryPublications83 is null)throw new InvalidDataException("Query registry restore has no actual active publication owner.");
        var environment=QueryEnvironment(false);var source=SignalQueryCatalogue83();
        var cars=environment.Cars.Select(car=>
        {
            var entry=SignalQueryRegistration83(car);
            return(car.SourceKey,entry.Coordinate,entry.HasRegistry);
        });
        NativeSignalQueryRegistry83.Validate(saved,source,environment.Placements,cars,environment.Route.Source);
        environment.View.Restore(saved);sourceQueryRegistry83=environment.View;pendingSourceQueryRegistry83=null;
    }

    internal NativeQuickDriveAdmissionStep PrepareSignalQueryAdmission83(NativeQuickDrivePlacementPlan plan)
    {
        var view=sourceQueryRegistry83;
        var before=view is null?null:NativeTrackObjectRegistryCheckpoint.Capture(view.Registry);
        var order=sourceQueryPublicationOrder83.ToArray();ulong serial=sourceQueryPublicationSerial83;
        var rollbackJournal=SignalQueryPublications83?.PrepareUnobservedMutation83();
        var cars=plan.Train.Vehicles.ToArray();var keys=cars.Select(c=>c.SourceKey).ToHashSet(StringComparer.Ordinal);
        if(keys.Count!=cars.Length)throw new InvalidDataException("Query admission contains duplicate source identities.");
        return new(()=>
        {
            foreach(var car in cars)
            {
                if(!_carRegistries.TryGetValue(car,out var owner)||!owner.Entries.TryGetValue(car.SourceKey,out var entry))
                    throw new InvalidDataException("New query vehicle has no committed canonical registration.");
                view?.Append(car.SourceKey,entry);
                PublishSignalQueryCoordinate83(car,entry);
                // This is the new object's actual initial registration, not
                // shadow-registry reconstruction or first query activation.
                PublishRegistryCoordinateNotifications83(car,null,entry.Registered);
            }
        },()=>
        {
            if(!ReferenceEquals(sourceQueryRegistry83,view))throw new InvalidDataException("A query owner was replaced during an unobserved roster transaction.");
            rollbackJournal?.Invoke();
            if(view is not null)view.RollbackAppend(before!,keys);
            sourceQueryPublicationOrder83.Clear();foreach(var row in order)sourceQueryPublicationOrder83.Add(row.Key,row.Value);
            sourceQueryPublicationSerial83=serial;
            peekRegistry931=null;peekEnvironmentCache83=null;peekIteratorCache83=null;
        });
    }

    internal void RetireSignalQueryCoordinates83(IReadOnlyList<TrainVehicle> cars)
    {
        if(cars.Distinct().Count()!=cars.Count||cars.Select(c=>c.SourceKey).Distinct(StringComparer.Ordinal).Count()!=cars.Count)
            throw new InvalidDataException("Query retirement contains duplicate source owners.");
        // The caller has already reached canonical RetireVehicle/Publish.
        // Detaching a coordinate is a change notification, not destruction of
        // the owning event tree; the original retirement flag2 is separate.
        var rows=cars.Select(car=>
        {
            if(!_carRegistries.TryGetValue(car,out var owner)||!owner.Entries.TryGetValue(car.SourceKey,out var entry)||
                entry.HasRegistry||entry.Registered is not null)
                throw new InvalidDataException("Query detach requires the actual retired source registry entry.");
            int? previous=null;
            if(sourceQueryRegistry83 is{}view)
            {
                if(!view.Registry.Entries.TryGetValue(car.SourceKey,out var queryEntry))
                    throw new InvalidDataException("Query detach has no admitted source row.");
                previous=queryEntry.Registered;
            }
            return(Car:car,Entry:entry,Previous:previous);
        }).ToArray();
        foreach(var row in rows)
        {
            PublishSignalQueryCoordinate83(row.Car,row.Entry);
            PublishRegistryCoordinateNotifications83(row.Car,row.Previous,null);
        }
    }

}

/// <summary>Stateful read-only query session for the compiled signal bodies.
///
/// The per-step diagnostic path (<see cref="TrainSim.PeekSignalQueryNext83"/>)
/// rebuilds the query environment and scans the whole placement table for every
/// step. A compiled body walks hundreds of steps per refresh, so this session
/// captures the typed environment and the source-classification indexes once per
/// search, then steps the same native iterator directly. It reads exactly the same
/// owners as the peek path (no identity-map write, no auxiliary activation, no
/// publication owner, no JSON, no Python).</summary>
public sealed partial class TrainSim
{
    private int peekIndexVersion83=-1;
    private int peekIndexMembershipGeneration83=-1;
    private NativeTrackGraphContext? peekIndexGraph83;
    private Dictionary<string,NativeAuthoredPlacement>? peekIndexPlacements83;
    private Dictionary<string,NativeSignalQuerySources83.Auxiliary>? peekIndexAux83;
    private Dictionary<string,TrainVehicle>? peekIndexCars83;

    private void BindQuerySource97f11(SceneAssets assets)
    {
        if (sourceQueryPlacements83 is not null && sourceQueryAliases83 is not null) return;
        var prepared = DriverQuerySource97f11.TryGet(assets, SourceMapTargetRegistryVersion83);
        sourceQueryAliases83 ??= prepared?.Aliases ?? NativeSignalQuerySources83.Aliases(assets, SourceMapTargetRegistryVersion83);
        sourceQueryPlacements83 ??= prepared?.Placements ??
            NativeSignalQuerySources83.Placements(assets, SourceMapTargetRegistryVersion83, sourceQueryAliases83);
    }

    private void EnsurePeekIndex83()
    {
        var graph=SourceTrackGraph??throw new InvalidOperationException("No source track graph.");
        if(peekIndexVersion83==SourceMapTargetRegistryVersion83&&peekIndexMembershipGeneration83==MembershipGeneration&&ReferenceEquals(peekIndexGraph83,graph)&&
            peekIndexPlacements83 is not null&&peekIndexAux83 is not null&&peekIndexCars83 is not null)return;
        var assets=sourceQueryAssets83??throw new InvalidOperationException("Query has no current source assets.");
        BindQuerySource97f11(assets);
        var aux=sourceQueryAuxiliary83?.Sources??throw new InvalidOperationException("Query has no current auxiliary source owner.");
        var placements=sourceQueryPlacements83;
        peekIndexPlacements83=new Dictionary<string,NativeAuthoredPlacement>(placements.Count,StringComparer.Ordinal);
        foreach(var placement in placements)peekIndexPlacements83[placement.Id]=placement;
        peekIndexAux83=new Dictionary<string,NativeSignalQuerySources83.Auxiliary>(aux.Count,StringComparer.Ordinal);
        foreach(var row in aux)peekIndexAux83[row.Key]=row;
        peekIndexCars83=new Dictionary<string,TrainVehicle>(StringComparer.Ordinal);
        if(NativeWorld is{} world)
            foreach(var car in world.MovementWorldOrder)peekIndexCars83[car.SourceKey]=car;
        peekIndexGraph83=graph;peekIndexVersion83=SourceMapTargetRegistryVersion83;
        peekIndexMembershipGeneration83=MembershipGeneration;
        // Both positive and negative peer classifications belong to this exact
        // roster. New objects can be admitted while paused at the same frame.
        queryPeerCache83=null;queryPeerCacheVersion83=-1;
    }

    /// <summary>Open one read-only compiled-body search. The typed environment is
    /// captured once; <see cref="SignalQuerySession83.Next"/> advances the same
    /// native iterator without per-step environment reconstruction.</summary>
    internal SignalQuerySession83 JoinSignalQuerySession83(string sourceKey,int directionSign,int mode)
    {
        EnsurePeekIndex83();
        var environment=QueryEnvironment(false);
        var session=new SignalQuerySession83(this,environment);
        session.BeginDirected(sourceKey,directionSign,mode);
        return session;
    }

    /// <summary>Open the runtime transport walk exactly as the reference VM's
    /// TrackSearch natives do: origin = the signal's first record id, forward = the
    /// source call-site boolean (main <c>true</c> in DetermineUpdatedState, <c>false</c>
    /// in findApproachingTrain). No direction derivation: the native initializer is
    /// the transport (task-32).</summary>
    internal long AllocBytesQueryEnvironment83;
    internal long AllocBytesSessionIterator83;
    internal long SessionOpenCount83;

    internal SignalQuerySession83 JoinNativeSignalQuery83(string sourceKey,bool forward,
        int directionSign)
    {
        EnsurePeekIndex83();
        long envStart=GC.GetAllocatedBytesForCurrentThread();
        var environment=QueryEnvironment(false);
        AllocBytesQueryEnvironment83+=GC.GetAllocatedBytesForCurrentThread()-envStart;
        long sessionStart=GC.GetAllocatedBytesForCurrentThread();
        var session=new SignalQuerySession83(this,environment){DirectionSign=directionSign};
        AllocBytesSessionIterator83+=GC.GetAllocatedBytesForCurrentThread()-sessionStart;
        SessionOpenCount83++;
        session.Begin(sourceKey,forward);
        return session;
    }

    internal sealed class SignalQuerySession83
    {
        private readonly TrainSim world;
        private readonly QueryEnvironment83 environment;
        private readonly NativeTrackObjectIterator iterator;
        private NativeTrackObjectIterator.State state=null!;
        private int steps;

        internal SignalQuerySession83(TrainSim world,QueryEnvironment83 environment)
        {
            this.world=world;this.environment=environment;
            iterator=world.SessionIteratorForFrame83(environment);
        }

        public string? Error {get;private set;}
        public bool Found {get;private set;}
        public bool Exhausted {get;private set;}
        public string? Selected {get;private set;}
        public QueryPeer83? Peer {get;private set;}
        /// <summary>Signed search direction for the reference velocity sign; the
        /// runtime transport's GetVelocity reads a stamped 0 under the transport, so
        /// this only signs the fallback speed.</summary>
        public int DirectionSign {get;set;}=1;
        /// <summary>Exact transport begin result: origin edge, coordinate word, flip
        /// and native direction boolean (task-32 §5 instrumentation).</summary>
        public string OriginDescription {get;private set;}="";
        /// <summary>Hard per-search step cap: a wrong traversal law becomes a counted
        /// refusal instead of an unbounded frame.</summary>
        public int StepLimit {get;set;}=8192;

        public void Begin(string sourceKey,bool forward)
        {
            string key=Resolve(sourceKey);
            state=NativeSignalQueryCursor83.Begin(environment.Route.Route,environment.Registry,key,forward);
            OriginDescription=$"edge={state.Coordinate.Edge} "+
                $"word={BitConverter.SingleToUInt32Bits(state.Coordinate.Distance):X8} "+
                $"flip={(state.Coordinate.Flipped?1:0)} dir={(state.Direction?1:0)}";
            steps=0;Error=null;Found=false;Exhausted=false;Selected=null;Peer=null;
        }

        /// <summary>The signal walk direction is the reference host's placed facing
        /// (trackhost.py:439-440); the BeginTrackSearch forward/reverse bool is
        /// recorded but never inverts a signal walk (trackhost.py:429-435). The native
        /// initializer only offers forward/reverse, and its physical direction is
        /// selected by the source coordinate's own flip; mode 0 uses the plain native
        /// forward begin, modes 1/2 force the physical direction from the reference
        /// facing with the two possible flip conventions (TRAINZLAB_COMPILED_SIGNAL_DIRMODE).</summary>
        public void BeginDirected(string sourceKey,int directionSign,int mode)
        {
            string key=Resolve(sourceKey);
            if(!environment.Registry.Entries.TryGetValue(key,out var entry)||!entry.HasRegistry||
                entry.Registered is null)
                throw new InvalidDataException("TrackSearch origin has no live source registry entry.");
            bool flipped=entry.Coordinate.Flipped;
            bool forward=mode switch
            {
                1=>(directionSign<0)==flipped,
                2=>(directionSign>0)==flipped,
                _=>true,
            };
            Begin(key,forward);
        }

        private string Resolve(string sourceKey)
        {
            string key=sourceKey.StartsWith("route:",StringComparison.Ordinal)?sourceKey[6..]:sourceKey;
            if(world.sourceQueryAliases83!.TryGetValue(key,out string? alias))key=alias;
            return key;
        }

        /// <summary>One iterator step. Returns false when the step itself refused
        /// (<see cref="Error"/> names it); <see cref="Found"/> reports whether an
        /// object was selected and is the SearchNextObject() result.</summary>
        private static readonly bool TransportPeekWalk83=string.Equals(
            Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_WALK"),
            "transport-peek",StringComparison.OrdinalIgnoreCase);
        private static readonly bool FacingLive83=string.Equals(
            Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_FACING"),
            "live",StringComparison.OrdinalIgnoreCase);

        public bool Next()
        {
            if(++steps>StepLimit){Error="search:step-limit";Found=false;Peer=null;Selected=null;return false;}
            if(TransportPeekWalk83)
            {
                var result=world.PeekSignalQueryNext83(NativeSignalQueryState83.Encode(state),false);
                state=NativeSignalQueryState83.Decode(result.state,environment.Route.Source,
                    environment.Objects);
                if(!result.found){Found=false;Exhausted=true;Peer=null;Selected=null;return true;}
                Found=true;
                if(result.peer is{} transportPeer)
                {
                    Selected=transportPeer.key;
                    Peer=transportPeer;
                    return true;
                }
                Error="transport:no-peer";
                return false;
            }
            string? selected=iterator.Next(state);
            if(selected is null)
            {
                // The native iterator signals end-of-search with a null selection.
                Found=false;Exhausted=true;Peer=null;Selected=null;
                return true;
            }
            Found=true;Selected=selected;
            Peer=Classify(selected);
            if(Peer is null){Error="peer:unresolved";return false;}
            return true;
        }

        public float Distance => state.Distance;
        public int SearchDirection => DirectionSign;
        

        /// <summary>The transport's own facing owner (<see cref="TrainSim.PeekSignalQueryFacing83"/>,
        /// the non-mutating twin of the live <see cref="TrainSim.ReadSignalQueryFacing83"/>
        /// the reference GetFacingRelativeToSearchDirection calls). Reusing it keeps the
        /// compiled facing byte-identical to the reference instead of re-deriving the rule.</summary>
        public bool Facing()
        {
            if(Error is not null)return false;
            try
            {
                if(FacingLive83)
                    return world.ReadSignalQueryFacing83(NativeSignalQueryState83.Encode(state));
                return world.PeekSignalQueryFacingForState83(state,environment);
            }
            catch(Exception e)when(e is not OutOfMemoryException)
            {
                Error="facing:"+e.GetType().Name+":"+e.Message;
                return false;
            }
        }

        private QueryPeer83? Classify(string key)
        {
            world.EnsurePeekIndex83();
            int version=world.SourceMapTargetRegistryVersion83;
            if(world.queryPeerCache83 is not{} cache||world.queryPeerCacheVersion83!=version)
            {
                cache=new(StringComparer.Ordinal);
                world.queryPeerCache83=cache;
                world.queryPeerCacheVersion83=version;
            }
            if(cache.TryGetValue(key,out QueryPeer83? cached))return cached;
            QueryPeer83? classified=ClassifyUncached(key);
            cache[key]=classified;
            return classified;
        }

        private QueryPeer83? ClassifyUncached(string key)
        {
            if(world.peekIndexCars83!.TryGetValue(key,out var car))
                return new(key,car.NativeIdentity,"vehicle",null,NativeAuthoredClassification.VehicleWord);
            if(world.SourceTrackGraph!.TryJunction("route:"+key,out var junction))
                return new(key,0,"junction","Junction",0x0000000982024b05UL);
            if(world.peekIndexAux83!.TryGetValue(key,out var auxiliary))
                return new(key,0,"auxiliary",auxiliary.Class,auxiliary.Flags);
            if(world.peekIndexPlacements83!.TryGetValue(key,out var placement))
            {
                ulong flags=placement.Classification;
                string cls=world.SignalQueryGsClass92(key,flags);
                return new(key,0,key.StartsWith("speedboard:",StringComparison.Ordinal)?"board":"route",cls,flags);
            }
            return null;
        }
    }
}




/// <summary>Live junction direction by the reference host's junction object key
/// ("junction:&lt;TLTR node&gt;") or by a canonical source key.</summary>
public sealed partial class TrainSim
{
    private Dictionary<int,NativeTrackGraphContext.Junction>? walkJunctionNodes83;
    private Dictionary<string,QueryPeer83?>? queryPeerCache83;
    private int queryPeerCacheVersion83=-1;
    private QueryEnvironment83? peekEnvironmentCache83;
    private (int Version,long Frame,int Membership)? peekEnvironmentToken83;
    private NativeTrackObjectIterator? peekIteratorCache83;
    private (int Version,long Frame,int Membership)? peekIteratorToken83;

    internal int PeekSignalJunctionDirectionByKey83(string key)
    {
        if(walkJunctionNodes83 is{} nodes&&key.StartsWith("junction:",StringComparison.Ordinal)&&
            int.TryParse(key.AsSpan(9),out int node)&&nodes.TryGetValue(node,out var walkJunction))
            return walkJunction.Control.Direction;
        var graph=SourceTrackGraph;
        if(graph is null)return -1;
        if(graph.TryJunction(key,out var junction))return junction.Control.Direction;
        if(graph.TryJunction("route:"+key,out junction))return junction.Control.Direction;
        if(key.StartsWith("route:",StringComparison.Ordinal)&&
            graph.TryJunction(key[6..],out junction))return junction.Control.Direction;
        return -1;
    }

    /// <summary>Reference-equivalent signal walk (task-26 traversal spec #4-#6).
    ///
    /// The Python reference owns the search sequence (`trackhost.py:342-393`): the
    /// host walks the dense TLTR `track.bin` graph (edges are the ~1 m tessellation
    /// segments; `trackhost._len` is the 3D vertex distance) up to 400 edges /
    /// 4,000 m, crosses every node by the straightest continuation
    /// (`trackhost._next_edge`: max dot of outbound direction, no reciprocity), and
    /// per leg emits every placed object strictly ahead sorted by within-edge
    /// distance, followed by the junction object at the leg end when the end node is
    /// a TLTR junction knot. Distances are cumulative metres with a single add per
    /// leg.
    ///
    /// The compiled owner reads the same live engine graph (<see cref="TrackNetwork"/>,
    /// the TLTR rail class the feed's `e`/`t` index) and the same source placements
    /// (`trackside_scripts.json` host edge/t, which is what the reference host
    /// places), so the compiled sequence and the reference sequence share one domain.
    /// Read-only: no registry write, no publication, no JSON output, no Python.</summary>
    internal sealed class WalkGeometry83
    {
        internal sealed record WalkEdge(int A,int B,float Length,Vector3 APosition,Vector3 BPosition);
        internal sealed record WalkPlacement(string Id,string Kind,string? GsClass,float T);
        public required TrackNetwork Network {get;init;}
        public required QueryEnvironment83 Environment {get;init;}
        public WalkEdge[] Edges {get;set;}=null!;
        public Dictionary<int,List<WalkPlacement>> PlacementsByEdge {get;}=new();
        public Dictionary<int,List<TrainVehicle>> VehiclesByEdge {get;}=new();
        public Dictionary<int,NativeTrackGraphContext.Junction> JunctionNodes {get;}=new();
    }

    private WalkGeometry83? walkGeometry83;
    private int walkGeometryVersion83=-1;

    private WalkGeometry83 EnsureWalkGeometry83()
    {
        var network=Network??throw new InvalidOperationException("No live TLTR track network.");
        if(walkGeometry83 is{} cached&&walkGeometryVersion83==SourceMapTargetRegistryVersion83)return cached;
        EnsurePeekIndex83();
        var environment=QueryEnvironment(false);
        var geometry=new WalkGeometry83{Network=network,Environment=environment};
        var edges=new WalkGeometry83.WalkEdge[network.EdgeCount];
        for(int edge=0;edge<edges.Length;edge++)
        {
            var info=network.Edge(edge);
            edges[edge]=new(info.A,info.B,info.Length,network.Vertex(info.A),network.Vertex(info.B));
        }
        geometry.Edges=edges;
        var assets=sourceQueryAssets83??throw new InvalidOperationException("Walk has no current source assets.");
        string directory=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        string scripts=Path.Combine(directory,"trackside_scripts.json");
        if(File.Exists(scripts))
        {
            using var document=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(scripts));
            if(document.RootElement.TryGetProperty("objects",out var objects))
            {
                // The reference host groups per-mesh signal records (2-3 objects at
                // one world position) into a single physical signal and places only
                // the first record (gsl_host.py:895-905). Non-signal objects are
                // placed individually.
                var seenSignals=new HashSet<string>(StringComparer.Ordinal);
                foreach(var row in objects.EnumerateArray())
                {
                    if(!row.TryGetProperty("id",out var id)||
                        !row.TryGetProperty("host",out var host)||host.ValueKind!=System.Text.Json.JsonValueKind.Object||
                        !host.TryGetProperty("edge",out var edgeValue)||
                        edgeValue.ValueKind!=System.Text.Json.JsonValueKind.Number||
                        !host.TryGetProperty("t",out var tValue)||
                        tValue.ValueKind!=System.Text.Json.JsonValueKind.Number)continue;
                    string kind=row.TryGetProperty("kind",out var kindValue)
                        ?kindValue.GetString()??"trackside":"trackside";
                    if(kind=="signal")
                    {
                        string kuid=row.TryGetProperty("asset",out var asset)&&
                            asset.TryGetProperty("kuid",out var kuidValue)?kuidValue.GetString()??"":"";
                        double x=0d,z=0d;
                        if(row.TryGetProperty("world_pos",out var position)&&
                            position.ValueKind==System.Text.Json.JsonValueKind.Array&&
                            position.GetArrayLength()>=3)
                        {
                            x=position[0].GetDouble();
                            z=position[2].GetDouble();
                        }
                        string identity=kuid+"|"+Math.Round(x,1).ToString("F1",
                            System.Globalization.CultureInfo.InvariantCulture)+"|"+
                            Math.Round(z,1).ToString("F1",
                                System.Globalization.CultureInfo.InvariantCulture);
                        if(!seenSignals.Add(identity))continue;
                    }
                    int edge=edgeValue.GetInt32();
                    if(edge<0||edge>=edges.Length)continue;
                    if(!geometry.PlacementsByEdge.TryGetValue(edge,out var list))
                        geometry.PlacementsByEdge[edge]=list=new();
                    string? gsClass=row.TryGetProperty("class",out var classValue)
                        ?classValue.GetString():null;
                    list.Add(new(id.GetString()??"",kind,gsClass,(float)tValue.GetDouble()));
                }
            }
        }
        var graph=SourceTrackGraph??throw new InvalidOperationException("No source track graph.");
        foreach(var junction in graph.Junctions)
        {
            int vertex=junction.Source.Vertex;
            int canonical=vertex>=0&&vertex<network.VertexCount?network.CanonicalTrackVertex(vertex):vertex;
            geometry.JunctionNodes.TryAdd(canonical,junction);
            geometry.JunctionNodes.TryAdd(vertex,junction);
        }
        walkJunctionNodes83=geometry.JunctionNodes;
        // The reference feed places every live consist vehicle (gsl_host.py:1470-1495
        // uses the feed's own e/t), so the walk reads the same consist membership the
        // sidecar receives: all non-consumed trains plus active split clones.
        foreach(Train train in Trains)
        {
            if(train.Consumed)continue;
            foreach(TrainVehicle vehicle in train.Vehicles)AddWalkVehicle83(geometry,edges,vehicle);
        }
        foreach(var clone in ActiveCloneManagers)
        {
            if(!IsSplitCloneActive(clone))continue;
            foreach(TrainVehicle vehicle in clone.Members)AddWalkVehicle83(geometry,edges,vehicle);
        }
        WalkVehicleCount83=geometry.VehiclesByEdge.Values.Sum(list=>list.Count);
        walkGeometry83=geometry;walkGeometryVersion83=SourceMapTargetRegistryVersion83;
        return geometry;
    }

    /// <summary>Diagnostic: live vehicles the reference walk can place this frame.</summary>
    internal int WalkVehicleCount83 {get;private set;}


    private static void AddWalkVehicle83(WalkGeometry83 geometry,WalkGeometry83.WalkEdge[] edges,
        TrainVehicle vehicle)
    {
        int edge=vehicle.Pose.Edge;
        if(edge<0||edge>=edges.Length)return;
        if(!geometry.VehiclesByEdge.TryGetValue(edge,out var list))
            geometry.VehiclesByEdge[edge]=list=new();
        list.Add(vehicle);
    }

    /// <summary>Open the reference-law walk from the signal's own placed pose
    /// (`es.edge`/`es.t`/`es.facing` in the reference host; the same values the init
    /// reply carries as <see cref="GslSignalInfo.Edge"/> and T/Facing).</summary>
    internal ReferenceWalkSession83 JoinReferenceWalk83(int edge,float t,int facing)
        =>new(this,EnsureWalkGeometry83(),edge,t,facing);

    internal sealed class ReferenceWalkSession83
    {
        private const float MaximumDistance83=4000f;
        private const int MaximumEdges83=400;
        private readonly TrainSim world;
        private readonly WalkGeometry83 geometry;
        private readonly int originEdge;
        private readonly float originT;
        private readonly int facing;
        private readonly List<WalkEvent> events=new();
        private int cursor=-1;

        internal readonly record struct WalkEvent(float Distance,QueryPeer83 Peer);

        private static QueryPeer83 ClassifyWalkPlacement83(
            WalkGeometry83.WalkPlacement placement)
            =>new(placement.Id,0,placement.GsClass=="JunctionBase"?"junction-lever":"route",
                placement.GsClass??"Trackside",0);

        internal ReferenceWalkSession83(TrainSim world,WalkGeometry83 geometry,
            int edge,float t,int facing)
        {
            this.world=world;this.geometry=geometry;
            originEdge=edge;originT=Math.Clamp(t,0f,1f);
            this.facing=facing>=0?1:-1;
            Build();
        }

        public string? Error {get;private set;}
        public bool Found {get;private set;}
        public bool Exhausted {get;private set;}
        public QueryPeer83? Peer {get;private set;}
        public float Distance {get;private set;}
        public int SearchDirection=>facing;

        public bool Next()
        {
            if(Exhausted)return false;
            cursor++;
            if(cursor>=events.Count){Found=false;Peer=null;Exhausted=true;return true;}
            WalkEvent item=events[cursor];
            Distance=item.Distance;
            Peer=item.Peer;
            Found=true;
            return true;
        }

        private (int Edge,int Direction)? Straightest(int node,int skipEdge,float inX,float inZ)
        {
            var network=geometry.Network;
            if(node<0||node>=network.VertexCount)return null;
            var candidates=network.IncidentEdges(node);
            var nodePosition=network.Vertex(node);
            (int Edge,int Direction)? best=null;
            float bestDot=float.NegativeInfinity;
            foreach(int edge in candidates)
            {
                if(edge==skipEdge)continue;
                var info=geometry.Edges[edge];
                int other=info.A==node?info.B:info.A;
                var otherPosition=network.Vertex(other);
                float dx=otherPosition.X-nodePosition.X;
                float dz=otherPosition.Z-nodePosition.Z;
                float length=MathF.Sqrt(dx*dx+dz*dz);
                if(length<=0f)continue;
                float dot=(dx/length)*inX+(dz/length)*inZ;
                if(dot>bestDot){bestDot=dot;best=(edge,info.A==node?1:-1);}
            }
            return best;
        }

        private void Build()
        {
            if(originEdge<0||originEdge>=geometry.Edges.Length)
            {
                Error="walk:origin-edge-missing";
                Exhausted=true;
                return;
            }
            var legs=new List<(int Edge,float T,int Direction,float Length,float Dist,float EndDist,int Node)>();
            int currentEdge=originEdge;
            float currentT=originT;
            int direction=facing;
            float distance=0f;
            while(legs.Count<MaximumEdges83&&distance<MaximumDistance83)
            {
                var info=geometry.Edges[currentEdge];
                float length=info.Length;
                float remain=direction>0?1f-currentT:currentT;
                float endDistance=distance+remain*length;
                int node=direction>0?info.B:info.A;
                legs.Add((currentEdge,currentT,direction,length,distance,endDistance,node));
                distance=endDistance;
                float dx=info.BPosition.X-info.APosition.X;
                float dz=info.BPosition.Z-info.APosition.Z;
                float planarLength=MathF.Sqrt(dx*dx+dz*dz);
                if(planarLength<=0f)break;
                float inX=dx/planarLength*direction;
                float inZ=dz/planarLength*direction;
                var next=Straightest(node,currentEdge,inX,inZ);
                if(next is not{} step)break;
                currentEdge=step.Edge;
                direction=step.Direction;
                currentT=direction>0?0f:1f;
            }
            foreach(var leg in legs)
            {
                var ahead=new List<(float Delta,QueryPeer83 Peer)>();
                if(geometry.PlacementsByEdge.TryGetValue(leg.Edge,out var placements))
                    foreach(var placement in placements)
                    {
                        float t=placement.T;
                        if(leg.Direction>0&&t>leg.T+1e-6f)
                            ahead.Add((t-leg.T,ClassifyWalkPlacement83(placement)));
                        else if(leg.Direction<0&&t<leg.T-1e-6f)
                            ahead.Add((leg.T-t,ClassifyWalkPlacement83(placement)));
                    }
                if(geometry.VehiclesByEdge.TryGetValue(leg.Edge,out var vehicles))
                    foreach(var vehicle in vehicles)
                    {
                        float vehicleLength=geometry.Edges[leg.Edge].Length;
                        float t=vehicleLength>0f
                            ?Math.Clamp(vehicle.Pose.S,0f,vehicleLength)/vehicleLength:0f;
                        if(leg.Direction>0&&t>leg.T+1e-6f)
                            ahead.Add((t-leg.T,new QueryPeer83(vehicle.SourceKey,
                                vehicle.NativeIdentity,"vehicle","Vehicle",
                                NativeAuthoredClassification.VehicleWord)));
                        else if(leg.Direction<0&&t<leg.T-1e-6f)
                            ahead.Add((leg.T-t,new QueryPeer83(vehicle.SourceKey,
                                vehicle.NativeIdentity,"vehicle","Vehicle",
                                NativeAuthoredClassification.VehicleWord)));
                    }
                // Python sorts the mixed placed-object list by within-edge distance.
                ahead.Sort((left,right)=>left.Delta.CompareTo(right.Delta));
                foreach(var row in ahead)
                    events.Add(new(leg.Dist+row.Delta*leg.Length,row.Peer));
                // The reference appends the leg-end junction object after the objects
                // of that leg (trackhost.py:389-392), once per leg.
                if(geometry.JunctionNodes.ContainsKey(leg.Node))
                    events.Add(new(leg.EndDist,new QueryPeer83("junction:"+leg.Node,0,
                        "junction","JunctionBase",0x0000000982024b05UL)));
            }
        }
    }
}
