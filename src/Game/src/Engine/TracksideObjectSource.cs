using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>One tracked object from the scene's own trackside_scripts.json.
///
/// The host record carries BOTH domains and they must not be confused: host.edge/t is
/// the TLTR v4 application edge and a 0..1 position from TrackHost.snap, while
/// source_handle and source_distance are the AUTHORED link and the distance along it.
/// Outback has 2577 as an edge in one record against only 622 authored links, so using
/// the edge would key the registry onto a tessellation - which is the fitted-authority
/// mistake the handoff forbids. The Coordinate here is built from the authored pair.</summary>
public sealed class TracksideObject
{
    public required string Id { get; init; }
    public required string Kind { get; init; }
    public required string Class { get; init; }
    public required string AssetKuid { get; init; }
    /// <summary>Only the pinned explicit replacement producer may supply an
    /// effective asset class; logical KUID/native coordinates remain original.</summary>
    internal string? ClassificationAsset922 {get;init;}
    public required string AssetUsername { get; init; }
    /// <summary>Original3639b0/4b95a8 rejected occupied-knot attachment; no Seeking or primary window.</summary>
    public bool DetachedJunction {get;init;}
    internal (float Inner, float Outer)? SignalTriggerWindow98 { get; init; }
    /// <summary>Authored domain: Edge is the source_handle, Distance the source_distance.</summary>
    public required NativeTrackCoordinate Coordinate { get; init; }
    /// <summary>host.facing, +1 or -1.</summary>
    public required int Facing { get; init; }
    public required float SourceDistance { get; init; }
    public required float[] WorldPosition { get; init; }
    public required float Yaw { get; init; }
    /// <summary>Natives observed in the lifecycle traces, as Class::Method.</summary>
    public required IReadOnlyList<string> NativeSlots { get; init; }
    /// <summary>Compiled library entry index per lifecycle method: method -> label.</summary>
    public required IReadOnlyDictionary<string,string> EntryPoints { get; init; }
}

public sealed record TracksideObjectLoadResult(
    IReadOnlyList<TracksideObject> Objects,
    int Total,
    int WithoutAuthoredHandle,
    IReadOnlyList<string> ForeignHandles);

/// <summary>Read the trackside objects a scene already ships.
///
/// The file existed all along and nothing in src/ parsed it: it appeared only in the
/// identity fingerprint list at SessionSnapshot.cs:457. The Assets layer has no signal or
/// restriction model, so the absence of a reader looked like absence of data. It is not -
/// this file holds 160 signals and their positions on Outback - and the objects are keyed
/// to the same authored link ids the registry already uses as node ids.
///
/// Objects WITHOUT a source_handle are application or topology domain only: crossings,
/// junctions, junction levers and trains. They are counted and left out rather than
/// given a fabricated authored coordinate. An object whose source_handle is not an
/// authored link is REFUSED and reported, in keeping with the registry's stance that a
/// silent fallback would be invisible downstream.</summary>
public static class TracksideObjectSource
{
    public const string FileName="trackside_scripts.json";

    public static TracksideObjectLoadResult Load(SceneAssets assets,AuthoredRouteData route,bool legacyCoordinates83=false,bool includeMissingTriggers118=false)
    {
        string directory=NativeEffectiveMetadata93.DirectoryFor(assets);
        if(assets.NativeRemainingPlan93 is null)return Load(directory,route,legacyCoordinates83,includeMissingTriggers118);
        var plan=NativeEffectiveMetadata93.Require(assets);
        if(!ReferenceEquals(assets.AuthoredRoute,route))throw new InvalidDataException("Current trackside registry borrowed another native route.");
        using var doc=JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,directory,FileName));
        var loaded=new List<TracksideObject>();var foreign=new List<string>();int total=0,withoutHandle=0;
        foreach(var row in doc.RootElement.GetProperty("objects").EnumerateArray())
        {
            total++;string id=Str(row,"id");
            // Complete native primaries have their own contact/identity/range
            // factory. Effective metadata now carries their coordinates too;
            // that does not create a second ordinary Trackside owner.
            if(Str(row,"kind")is "junction_lever" or "junction"){withoutHandle++;continue;}
            if(!row.TryGetProperty("host",out var host)||!host.TryGetProperty("source_handle",out _)){withoutHandle++;continue;}
            if(!row.TryGetProperty("native_source_member",out var member)||!row.TryGetProperty("native_source_id",out var recordId))throw new InvalidDataException("Current trackside has no exact bank-qualified native actor: "+id);
            var key=new NativeDomainKey93(member.GetString()!,recordId.GetUInt32());
            if(!plan.Scenery.Actors.TryGetValue(key,out var projected)||!plan.Scenery.ActorAliases.TryGetValue("route:"+id,out var alias)||alias!=key)throw new InvalidDataException("Current trackside alias does not identify its actual native source actor: "+id);
            var coordinate=projected.ResolvedCoordinate??projected.Actor.Coordinate??throw new InvalidDataException("Current trackside actor has no saved coordinate: "+id);
            if(coordinate.Edge<0){withoutHandle++;continue;}
            if(!route.Links.ContainsKey((uint)coordinate.Edge)){foreign.Add(coordinate.Edge.ToString());continue;}
            var resource = projected.Actor.Resource;
#if TRAINZLAB_SURVEYOR_90S1
            string scriptKuid = LocalTrackSignal98.ScriptKuid(assets, resource);
#else
            string scriptKuid = NativeDomainBytes93.Kuid(resource);
#endif
            if (host.GetProperty("source_handle").GetUInt32() != (uint)coordinate.Edge ||
                BitConverter.SingleToUInt32Bits(host.GetProperty("source_distance").GetSingle()) !=
                    BitConverter.SingleToUInt32Bits(coordinate.Distance) ||
                host.GetProperty("facing").GetInt32() != (coordinate.Flipped ? 1 : -1) ||
                row.GetProperty("asset").GetProperty("kuid").GetString() != scriptKuid)
                throw new InvalidDataException("Current script metadata differs from its native actor resource/coordinate: " + id);
            (float Inner, float Outer)? signalTriggerWindow = null;
            if (projected.SignalTrigger98)
            {
                var actor = projected.Actor;
                float inner = BitConverter.UInt32BitsToSingle(actor.InnerBits);
                float outer = BitConverter.UInt32BitsToSingle(actor.OuterBits);
                if (Str(row,"kind") != "signal" || !actor.HasPrimaryWindow ||
                    !float.IsFinite(inner) || !float.IsFinite(outer) || inner < 0 || outer < 0)
                    throw new InvalidDataException("Current Signal trigger lacks a valid saved primary window: " + id);
                signalTriggerWindow = (inner, outer);
            }
            loaded.Add(new()
            {
                Id=id, Kind=Str(row,"kind"), Class=Str(row,"class"),
                AssetKuid=row.TryGetProperty("asset",out var asset)?Str(asset,"kuid"):"",
                AssetUsername=row.TryGetProperty("asset",out var caption)?Str(caption,"username"):"",
                Coordinate=coordinate, Facing=coordinate.Flipped?1:-1, SourceDistance=coordinate.Distance,
                WorldPosition=Floats(row,"world_pos"), Yaw=Num(row,"yaw"), NativeSlots=Slots(row), EntryPoints=Entries(row),
                SignalTriggerWindow98=signalTriggerWindow
            });
        }
        if(includeMissingTriggers118)foreach(var row in NativeMissingMapTriggers118.Load(directory,route,plan.Scenery))if(!loaded.Any(o=>o.Id==row.Object.Id))loaded.Add(row.Object);
        return new(loaded,total,withoutHandle,foreign);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<AuthoredRouteData,Dictionary<(string,bool,bool),TracksideObjectLoadResult>> LoadCache926=new();
    public static TracksideObjectLoadResult Load(string mapDirectory,AuthoredRouteData route,bool legacyCoordinates83=false,bool includeMissingTriggers118=false)
    {
        // build97-fix5: cached in Surveyor builds too (every current build): the key also carries the file's write time and
        // length and the route's link count, so a saved Surveyor edit (rewritten file or changed track) is read again.
        if (!legacyCoordinates83 &&
            PreparedGeometry97f11.ReadDriverTrackside97f11(mapDirectory, route, includeMissingTriggers118) is { } prepared)
            return prepared;
        var cache=LoadCache926.GetValue(route,static _=>new());
        var info97f5=new FileInfo(Path.Combine(mapDirectory,FileName));
        var key=(Path.GetFullPath(mapDirectory)+"|"+(info97f5.Exists?info97f5.LastWriteTimeUtc.Ticks+":"+info97f5.Length:"-")+"|"+route.Links.Count,legacyCoordinates83,includeMissingTriggers118);
        lock(cache){if(cache.TryGetValue(key,out var prior))return prior;
            var result=LoadUncached926(mapDirectory,route,legacyCoordinates83,includeMissingTriggers118);cache.Add(key,result);return result;}
    }
    private static TracksideObjectLoadResult LoadUncached926(string mapDirectory,AuthoredRouteData route,bool legacyCoordinates83,bool includeMissingTriggers118)
    {
        ArgumentException.ThrowIfNullOrEmpty(mapDirectory);
        ArgumentNullException.ThrowIfNull(route);
        string path=Path.Combine(mapDirectory,FileName);
        if(!File.Exists(path))
            throw new FileNotFoundException("Scene ships no trackside objects.",path);
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
        if(!doc.RootElement.TryGetProperty("objects",out var objects)||
            objects.ValueKind!=JsonValueKind.Array)
            throw new InvalidDataException("trackside_scripts.json has no objects array.");
        var loaded=new List<TracksideObject>();
        var originals=legacyCoordinates83?null:OriginalCoordinates83(mapDirectory);
        var names=legacyCoordinates83?null:NativeMapNameSource.Load(mapDirectory);
        var foreign=new List<string>();
        int total=0,withoutHandle=0;
        foreach(var row in objects.EnumerateArray())
        {
            total++;
            if(!row.TryGetProperty("host",out var host)||host.ValueKind!=JsonValueKind.Object)
                { withoutHandle++; continue; }
            if(!host.TryGetProperty("source_handle",out var handleRow)||
                handleRow.ValueKind!=JsonValueKind.Number)
                { withoutHandle++; continue; }
            uint handle=handleRow.GetUInt32();
            if(!route.Links.ContainsKey(handle)){ foreign.Add(handle.ToString()); continue; }
            float distance=host.TryGetProperty("source_distance",out var d)&&d.ValueKind==JsonValueKind.Number
                ?d.GetSingle():0f;
            int facing=host.TryGetProperty("facing",out var f)&&f.ValueKind==JsonValueKind.Number
                ?f.GetInt32():1;
            var coordinate=new NativeTrackCoordinate((int)handle,distance,facing<0);
            if(!legacyCoordinates83)
            {
                string id=Str(row,"id");
                bool joined=names!.TryActor("route:"+id,out var original);
                if(!joined && names.SourceHashes.ContainsKey("external-map-names.json") &&
                    row.TryGetProperty("asset",out var legacyAsset) && legacyAsset.ValueKind==JsonValueKind.Object &&
                    !row.TryGetProperty("native_source_id",out _))
                {
                    // Original stock registries derive this alias from the exact asset, saved rail handle
                    // and binary32 distance. The external catalogue removes ambiguous coordinates.
                    joined=names.TryTrack(Str(legacyAsset,"kuid"),handle,distance,out original) &&
                        original.Family==NativeMapNameFamily.Trackside;
                }
                if(!joined||!originals!.TryGetValue(original.Identity,out coordinate))
                    throw new InvalidDataException("Trackside has no exact original serialized coordinate: "+id);
                if(!route.Links.ContainsKey((uint)coordinate.Edge))
                    throw new InvalidDataException("Original trackside coordinate is outside its source route: "+id);
            }
            loaded.Add(new TracksideObject
            {
                Id=Str(row,"id"),Kind=Str(row,"kind"),Class=Str(row,"class"),
                AssetKuid=row.TryGetProperty("asset",out var a)&&a.ValueKind==JsonValueKind.Object?Str(a,"kuid"):"",
                AssetUsername=row.TryGetProperty("asset",out var a2)&&a2.ValueKind==JsonValueKind.Object?Str(a2,"username"):"",
                // Mesh-export facing is in the tessellated render domain. It
                // cannot select native distance orientation. Join the actual
                // serialized record/identity and use its resolved native pose.
                Coordinate=coordinate,
                Facing=facing,SourceDistance=distance,
                WorldPosition=Floats(row,"world_pos"),Yaw=Num(row,"yaw"),
                NativeSlots=Slots(row),
                EntryPoints=Entries(row),
            });
        }
        if (NorthbayTrackTargets98.IsNorthbay(mapDirectory))
        {
            foreach (var source in NorthbayTrackTargets98.Load(mapDirectory, route, names))
            {
                int existing = loaded.FindIndex(actor => actor.Id == source.Object.Id);
                if (existing < 0)
                {
                    loaded.Add(source.Object);
                    total++;
                }
                else if (RouteCatalogues98.DeclaredFile(NorthbayFreeDrive98.MapId, "trackTriggerRanges") is not null &&
                         loaded[existing].Kind == source.Object.Kind && loaded[existing].AssetKuid == source.Object.AssetKuid)
                    loaded[existing] = source.Object;
                else
                    throw new InvalidDataException("Northbay Trackside has two providers for " + source.Object.Id);
            }
        }
        if(includeMissingTriggers118)loaded.AddRange(NativeMissingMapTriggers118.Load(mapDirectory,route).Select(row=>row.Object));
        return new(loaded,total,withoutHandle,foreign);
    }

    internal static Dictionary<uint,NativeTrackCoordinate> OriginalCoordinates83(string directory)
    {
        using var scenery=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"source_scenery.json")));
        using var attachments=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"source_attachments.json")));
        var records=scenery.RootElement.GetProperty("records").EnumerateArray().ToDictionary(r=>r.GetProperty("recordOffset").GetInt32());
        var result=new Dictionary<uint,NativeTrackCoordinate>();
        foreach(var row in attachments.RootElement.GetProperty("instances").EnumerateArray())
        {
            if(!row.TryGetProperty("resolvedHandle",out var handle))continue;
            if(!records.TryGetValue(row.GetProperty("recordOffset").GetInt32(),out var source)||
                source.GetProperty("tag").GetString()!=row.GetProperty("tag").GetString()||
                source.GetProperty("kuid").GetString()!=row.GetProperty("kuid").GetString())
                throw new InvalidDataException("Trackside coordinate does not join its original serialized record.");
            result.Add(source.GetProperty("recordId").GetUInt32(),new(checked((int)handle.GetUInt32()),
                row.GetProperty("resolvedDistance").GetSingle(),row.GetProperty("resolvedForward").GetBoolean()));
        }
        return result;
    }

    private static string Str(JsonElement row,string name)
        =>row.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.String?v.GetString()??"":"";
    private static float Num(JsonElement row,string name)
        =>row.TryGetProperty(name,out var v)&&v.ValueKind==JsonValueKind.Number?v.GetSingle():0f;
    private static float[] Floats(JsonElement row,string name)
    {
        if(!row.TryGetProperty(name,out var v)||v.ValueKind!=JsonValueKind.Array)return Array.Empty<float>();
        var list=new List<float>();foreach(var e in v.EnumerateArray())list.Add(e.GetSingle());
        return list.ToArray();
    }
    private static IReadOnlyList<string> Slots(JsonElement row)
    {
        if(!row.TryGetProperty("native_slots",out var v)||v.ValueKind!=JsonValueKind.Array)
            return Array.Empty<string>();
        var list=new List<string>();
        foreach(var e in v.EnumerateArray())
            list.Add(Str(e,"class")+"::"+Str(e,"method"));
        return list;
    }
    private static IReadOnlyDictionary<string,string> Entries(JsonElement row)
    {
        var map=new Dictionary<string,string>();
        if(row.TryGetProperty("script",out var s)&&s.ValueKind==JsonValueKind.Object&&
            s.TryGetProperty("entry_points",out var e)&&e.ValueKind==JsonValueKind.Object)
            foreach(var p in e.EnumerateObject())
                map[p.Name]=p.Value.ValueKind==JsonValueKind.Object?Str(p.Value,"label"):"";
        return map;
    }
}
