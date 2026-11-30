using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original bOnj primary objects at their saved source attachment
/// coordinates. The GS/script alias order is NativeMapNameSource's exact
/// scenery-record join; no fitted node or nearest-track placement is used.</summary>
public static partial class NativeJunctionContactSources83
{
    internal sealed record PrimaryWindow(string Key,uint ScriptIdentity,float Outer,float Inner);
    internal static IReadOnlyList<PrimaryWindow> PrimaryWindows83(SceneAssets assets,NativeTrackGraphContext graph)
        => PrimaryWindowsWithTriggerPins98(assets, graph, null);

    internal static IReadOnlyList<PrimaryWindow> PrimaryWindowsWithTriggerPins98(SceneAssets assets,
        NativeTrackGraphContext graph, IReadOnlyDictionary<string, string>? verifiedInputs)
    {
        if(assets.NativeRemainingPlan93 is not null)return EditedPrimaryWindows93(NativeEffectiveMetadata93.Require(assets),graph);
        if(assets.NativeCompletion93 is not null)
        {var current=NativeCompletionBindings93.Require(assets);return PrimaryWindowsNative93(current.Snapshot,current.Junctions,graph);}
        string directory=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        if (HighlandTrackTargets98.IsMap(directory)) return HighlandTrackTargets98.JunctionWindows(directory, graph);
        string windowPath = NorthbayJunctionScene98.SelectWindowSource(assets.AssetsDir, directory);
        using var document=JsonDocument.Parse(File.ReadAllBytes(windowPath));
        if(document.RootElement.GetProperty("schema").GetString()!="original-map-junction-trigger-ranges/1")
            throw new InvalidDataException("Unknown original Junction primary window catalogue.");
        var map=document.RootElement.GetProperty("maps").GetProperty(assets.MapId);
        foreach(string name in new[]{"source_attachments.json","trackside_scripts.json","authored_route.trk"})
        {
            string path = Path.Combine(directory, name);
            string digest = verifiedInputs is not null && verifiedInputs.TryGetValue(Path.GetFullPath(path), out var saved)
                ? saved : Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
            if(!string.Equals(digest, map.GetProperty("inputs").GetProperty(name).GetString(),
                StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Junction primary window catalogue belongs to another original source.");
        }
        var remaining=graph.Junctions.Where(j=>j.Source.Knot!=uint.MaxValue&&!j.Source.TopologyOnly922).ToDictionary(j=>j.Source.Lever?.RecordOffset??throw new InvalidDataException("Junction primary has no source attachment."));
        var result=new List<PrimaryWindow>();
        foreach(var row in map.GetProperty("rows").EnumerateArray())
        {
            int offset=row.GetProperty("recordOffset").GetInt32();
            if(!remaining.Remove(offset,out var junction)||junction.Source.Lever is not{} lever||
                lever.Kuid!=row.GetProperty("kuid").GetString()||lever.Handle!=row.GetProperty("sourceHandle").GetUInt32()||
                lever.DistanceWord!=row.GetProperty("sourceDistanceBits").GetUInt32()||lever.Forward!=row.GetProperty("forward").GetBoolean())
                throw new InvalidDataException("Junction primary range differs from its exact original graph/attachment owner.");
            var words=row.GetProperty("rangeWords");if(words.GetArrayLength()!=2)throw new InvalidDataException("Invalid original Junction legacy range words.");
            float inner=BitConverter.UInt32BitsToSingle(words[0].GetUInt32()),outer=BitConverter.UInt32BitsToSingle(words[1].GetUInt32());
            if(!float.IsFinite(inner)||!float.IsFinite(outer)||inner<0||outer<0)throw new InvalidDataException("Nonfinite original Junction range.");
            result.Add(new(junction.Source.CanonicalKey[6..],junction.Identity,outer,inner));
        }
        if(remaining.Count!=0)throw new InvalidDataException("Junction primary range catalogue omitted an original owner.");
        return result;
    }
    public static IReadOnlyList<TracksideObject> Load(SceneAssets assets)
    {
        if(assets.NativeRemainingPlan93 is not null)return LoadEditedContacts93(assets);
        if(assets.NativeCompletion93 is not null)
        {var current=NativeCompletionBindings93.Require(assets);return LoadNative93(current.Original,current.Junctions);}
        string directory=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        var names=NativeMapNameSource.Load(directory);
        using var scenery=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"source_scenery.json")));
        using var attachments=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory,"source_attachments.json")));
        var records=scenery.RootElement.GetProperty("records").EnumerateArray().ToDictionary(r=>r.GetProperty("recordOffset").GetInt32());
        bool northbay = assets.MapId == NorthbayFreeDrive98.MapId &&
            NorthbayJunctionScene98.OwnsSourceHashes(names.SourceHashes);
        var aliases=names.Actors.Where(p=>p.Value.Family==NativeMapNameFamily.Junction)
            .GroupBy(p=>p.Value.Identity).ToDictionary(g=>g.Key,g=>g.Select(p=>p.Key).Order(StringComparer.Ordinal).First());
        var result=new List<TracksideObject>();var seen=new HashSet<uint>();
        foreach(var row in attachments.RootElement.GetProperty("instances").EnumerateArray())
        {
            if(row.GetProperty("tag").GetString()!="bOnj")continue;
            int offset=row.GetProperty("recordOffset").GetInt32();string kuid=row.GetProperty("kuid").GetString()!;
            if(!records.TryGetValue(offset,out var record)||record.GetProperty("tag").GetString()!="bOnj"||record.GetProperty("kuid").GetString()!=kuid)
                throw new InvalidDataException("Junction contact differs from its original scenery record.");
            uint id=record.GetProperty("recordId").GetUInt32(),handle=row.GetProperty("resolvedHandle").GetUInt32();
            float distance=row.GetProperty("resolvedDistance").GetSingle();bool forward=row.GetProperty("resolvedForward").GetBoolean();
            if(!seen.Add(id)||!aliases.TryGetValue(id,out string? key)||!key.StartsWith("route:",StringComparison.Ordinal)||
                handle>int.MaxValue||assets.AuthoredRoute?.Links.ContainsKey(handle)!=true||!float.IsFinite(distance)||distance<0)
                throw new InvalidDataException("Junction contact has no exact original actor/coordinate owner.");
            bool approvedMotor=assets.MapId==NativeRouteContent111.Rosworth&&kuid=="67906:24166"&&
                row.TryGetProperty("renderAssetKuid",out var rendered)&&rendered.GetString()=="46415:28155"&&
                row.TryGetProperty("replacementAuthorization",out var authorization)&&authorization.GetString()=="explicit-user-authorized-existing-port-motor"&&
                record.GetProperty("renderAssetKuid").GetString()=="46415:28155";
            if(kuid is not("46415:28155" or "-1:100553")&&!approvedMotor&&
                !(northbay && NorthbayJunctionScene98.SupportsLegacyAsset(kuid)))
                throw new InvalidDataException("Junction contact asset lacks its original initialized classification: "+kuid);
            var position=row.GetProperty("position");
            result.Add(new(){Id=key[6..],Kind="junction",Class="Junction",AssetKuid=kuid,AssetUsername="",
                ClassificationAsset922=approvedMotor?"46415:28155":null,
                DetachedJunction=NativeRouteContent111.DetachedJunction(assets.MapId,offset),
                Coordinate=new((int)handle,distance,forward),Facing=forward?1:-1,SourceDistance=distance,
                WorldPosition=position.EnumerateArray().Select(p=>p.GetSingle()).ToArray(),Yaw=0,
                NativeSlots=Array.Empty<string>(),EntryPoints=new Dictionary<string,string>()});
        }
        if(!seen.SetEquals(aliases.Keys))throw new InvalidDataException("Junction contact source omitted an original alias owner.");
        return result.OrderBy(p=>p.Id,StringComparer.Ordinal).ToArray();
    }
    private static IReadOnlyList<TracksideObject> LoadEditedContacts93(SceneAssets assets)
    {
        var plan=NativeEffectiveMetadata93.Require(assets);var contacts=EditedJunctionContacts93(plan);
        // Preserve the exact previously authorized Rosworth point-motor policy;
        // source KUID/identity/coordinate remain original, only classification
        // consults its already admitted existing-port replacement resource.
        if(!contacts.Any(c=>c.AssetKuid=="67906:24166"))return contacts;
        string directory=NativeEffectiveMetadata93.DirectoryFor(assets);
        using var scenery=JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,directory,"source_scenery.json"));
        using var attachments=JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,directory,"source_attachments.json"));
        string Bank(JsonElement row)=>row.TryGetProperty("bank",out var b)&&b.GetString()=="session"?"session/profile.obs":"route/mapfile.obs";
        var records=scenery.RootElement.GetProperty("records").EnumerateArray().ToDictionary(r=>(Bank(r),r.GetProperty("recordOffset").GetInt32()));
        var attached=attachments.RootElement.GetProperty("instances").EnumerateArray().ToDictionary(r=>(Bank(r),r.GetProperty("recordOffset").GetInt32()));
        return contacts.Select(c=>
        {
            if(c.AssetKuid!="67906:24166")return c;
            if(assets.MapId!=NativeRouteContent111.Rosworth||!plan.Scenery.ActorAliases.TryGetValue("route:"+c.Id,out var key)||!plan.Source.Obs.Actors.TryGetValue(key,out var actor)||!records.TryGetValue((key.Member,actor.IdOffset+4),out var record)||!attached.TryGetValue((key.Member,actor.IdOffset+4),out var row)||!row.TryGetProperty("renderAssetKuid",out var render)||render.GetString()!="46415:28155"||!row.TryGetProperty("replacementAuthorization",out var authorization)||authorization.GetString()!="explicit-user-authorized-existing-port-motor"||record.GetProperty("renderAssetKuid").GetString()!="46415:28155")throw new InvalidDataException("Current junction metadata lost its exact explicit replacement policy.");
            return new TracksideObject{Id=c.Id,Kind=c.Kind,Class=c.Class,AssetKuid=c.AssetKuid,ClassificationAsset922="46415:28155",AssetUsername=c.AssetUsername,DetachedJunction=c.DetachedJunction,Coordinate=c.Coordinate,Facing=c.Facing,SourceDistance=c.SourceDistance,WorldPosition=c.WorldPosition,Yaw=c.Yaw,NativeSlots=c.NativeSlots,EntryPoints=c.EntryPoints};
        }).ToArray();
    }
}
