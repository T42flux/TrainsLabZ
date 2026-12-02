using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
namespace TrainzLab.Engine;

/// <summary>Only the original search-limit classification projection. This is
/// not a substitute for the complete scanner/Map classification word. Source
///4bcb64 reads this config bool and sets/clears spec bit08000000 at4bcd24.</summary>
public sealed class NativeTrackNavigationInputs
{
    public const string CatalogueSha256="f90b0617ed1b3706dcac66f0a3d408626667e8d07147b17f7b7a6acd20d143e1";
    public IReadOnlyList<NativeTrackNavigationTopology.DirectionMarker> Markers {get;}
    private readonly Dictionary<string,NativeAuthoredPlacement> tracksides;
    private NativeTrackNavigationInputs(IReadOnlyList<NativeTrackNavigationTopology.DirectionMarker> markers,
        Dictionary<string,NativeAuthoredPlacement> tracksides)
    {Markers=markers;this.tracksides=tracksides;}
    public bool TryTrackside(string id,out NativeAuthoredPlacement placement)=>tracksides.TryGetValue(id,out placement!);
    public static NativeTrackNavigationInputs Load(SceneAssets assets)
    {
        string mapDirectory=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        var directionSource=NativeRouteContent111.DirectionSource(assets.MapId,mapDirectory);
        byte[] metadata=File.ReadAllBytes(Path.Combine(assets.AssetsDir,"backend",directionSource.File));
        if(!string.Equals(Convert.ToHexString(SHA256.HashData(metadata)),directionSource.Sha256,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Original Trackside direction policy catalogue has a different content identity.");
        using var catalogue=JsonDocument.Parse(metadata);var root=catalogue.RootElement;
        if(root.GetProperty("schema").GetString()!="original-track-direction-assets/1")throw new InvalidDataException("Invalid original direction policy schema.");
        byte[] attachmentBytes=File.ReadAllBytes(Path.Combine(mapDirectory,"source_attachments.json"));
        var map = root.GetProperty("maps").GetProperty(assets.MapId);
        string expected=map.GetProperty("attachmentSha256").GetString()!;
        if(!string.Equals(Convert.ToHexString(SHA256.HashData(attachmentBytes)),expected,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Direction policy requires the exact original attachment source.");
        var route=assets.AuthoredRoute??throw new InvalidDataException("Direction policy requires original authored geometry.");
        if (assets.MapId == HighlandProfile4Placement98.Map)
        {
            var highland = HighlandTrackNavigation98.Read(mapDirectory, route, root, map);
            return new(highland.Markers, highland.Placements);
        }
        if (assets.MapId == ClassicTrackNavigation98.OlderHighlandMap ||
            RouteCatalogues98.DeclaredFormat(assets.MapId, "trackDirection") == RouteCatalogues98.ClassicTrackside)
        {
            var classic = ClassicTrackNavigation98.Read(assets, route, root, map);
            return new(classic.Markers, classic.Placements);
        }
        if (assets.MapId == NorthbayFreeDrive98.MapId)
        {
            var northbay = NorthbayTrackNavigation98.Read(assets, route, root, map);
            return new(northbay.Markers, northbay.Placements);
        }
        using var source=JsonDocument.Parse(attachmentBytes);var rows=new List<(string Kuid,uint Handle,float Distance,bool Forward,bool Limit)>();
        var edited=assets.NativeRemainingPlan93;
        var originals=edited?.Source.Obs.OriginalActors;
        foreach(var row in source.RootElement.GetProperty("instances").EnumerateArray())
        {
            if(row.GetProperty("tag").GetString()!="2Ost")continue;
            string kuid=row.GetProperty("kuid").GetString()!;
            bool limit=root.GetProperty("assets").GetProperty(kuid).GetProperty("searchLimit").GetBoolean();
            uint handle=row.GetProperty("handle").GetUInt32();float distance=row.GetProperty("distance").GetSingle();
            bool forward=row.GetProperty("forward").GetBoolean();
            if(edited is not null)
            {
                string member=row.TryGetProperty("bank",out var bank)&&bank.GetString()=="session"
                    ?"session/profile.obs":"route/mapfile.obs";
                int offset=row.GetProperty("recordOffset").GetInt32();
                // The authored attachment table uses the source archive's
                // offsets, which can differ from the normalized editor OBS.
                if(!edited.Scenery.TryFindOriginalActorAtOffset98(member,offset,out var key)||
                    !originals!.TryGetValue(key,out var original)||original.Tag!=0x74734f32||
                    NativeDomainBytes93.Kuid(original.Resource)!=kuid)
                    throw new InvalidDataException("Direction policy has no exact native actor: "+member+":"+offset);
                if(!edited.Scenery.Actors.TryGetValue(original.Key,out var current))
                {
                    if(edited.Source.Obs.Retired.Contains(original.Key))continue;
                    throw new InvalidDataException("Direction policy lost its native actor: "+original.Key);
                }
                var coordinate=current.ResolvedCoordinate??current.Actor.Coordinate??
                    throw new InvalidDataException("Direction policy actor has no current rail: "+original.Key);
                if(coordinate.Edge<0)continue;
                handle=(uint)coordinate.Edge;distance=coordinate.Distance;forward=coordinate.Flipped;
            }
            if(!route.Links.ContainsKey(handle)||!float.IsFinite(distance)||distance<0)
                throw new InvalidDataException("Direction marker has no valid source rail: "+kuid+":"+handle);
            rows.Add((kuid,handle,distance,forward,limit));
        }
        var byCoordinate = rows.ToLookup(row => (row.Kuid, row.Handle, row.Distance));
        var placed=new Dictionary<string,NativeAuthoredPlacement>(StringComparer.Ordinal);
        foreach(var actor in TracksideObjectSource.Load(assets,route).Objects)
        {
            using var matches = byCoordinate[(actor.AssetKuid, (uint)actor.Coordinate.Edge, actor.Coordinate.Distance)].GetEnumerator();
            if (!matches.MoveNext()) continue;
            var match = matches.Current;
            if (matches.MoveNext()) throw new InvalidDataException("Trackside direction source attachment is ambiguous: "+actor.Id);
            placed.Add(actor.Id,new(actor.Id,new((int)match.Handle,match.Distance,match.Forward),
                match.Limit?0x08000000ul:0,match.Forward?(byte)1:(byte)0,null));
        }
        return new(rows.Select(row=>new NativeTrackNavigationTopology.DirectionMarker(row.Handle,row.Forward,row.Limit)).ToArray(),placed);
    }
}
