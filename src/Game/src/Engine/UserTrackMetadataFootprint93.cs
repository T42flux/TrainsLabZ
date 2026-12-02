using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>First bounded runtime domain protects every actual native-coordinate
/// owner while editing unoccupied existing rail curves. Not an empty-array waiver.</summary>
public sealed class UserTrackMetadataFootprint93
{
    private readonly Dictionary<string,string> pins=new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<uint> handles=new(),knots=new();
    public IReadOnlySet<uint> Handles=>handles;
    public IReadOnlySet<uint> Knots=>knots;
    public UserTrackMetadataFootprint93(string assets, string map, IReadOnlyDictionary<string, string> authenticatedPins)
        : this(assets, map, authenticatedPins, true) { }

    internal UserTrackMetadataFootprint93(string assets, string map, IReadOnlyDictionary<string, string> authenticatedPins,
        bool collectCurveOwners, bool routeOnly98 = false)
    {
        string PathOf(string relative)
        {
            if(string.IsNullOrWhiteSpace(relative)||relative.Contains(':')||relative.Contains('\\')||relative.StartsWith('/')||relative.Split('/').Any(p=>p is "" or "." or ".."))throw new InvalidDataException("Unsafe original track metadata path.");
            string full=Path.GetFullPath(Path.Combine(assets,relative));if(!UserSessionRegistry93.Within(Path.GetFullPath(assets),full))throw new InvalidDataException("Track metadata escaped source root.");return full;
        }
        string Verify(string relative, string? chained = null)
        {
            string path = PathOf(relative);
            UserSessionRegistry93.NoLinks(path);
            string? expected = chained;
            if (expected is null && !authenticatedPins.TryGetValue(path, out expected))
                throw new InvalidDataException("Unpinned original track projection dependency: " + relative);
            using var input = File.OpenRead(path);
            if (input.Length > 32 * 1024 * 1024 || StreamHash(input) != expected)
                throw new InvalidDataException("Original track projection metadata changed: " + relative);
            pins[path] = expected!;
            return path;
        }
        JsonDocument Read(string relative, string? chained = null)
        {
            string path = Verify(relative, chained);
            byte[] bytes = File.ReadAllBytes(path);
            if (Hash(bytes) != pins[path]) throw new InvalidDataException("Original metadata changed while decoding: " + relative);
            return JsonDocument.Parse(bytes);
        }
        string index = Path.GetRelativePath(assets, NativeRouteContent111.AuthoredPlacementPath98(assets, map)).Replace('\\', '/');
        string prefix = "maps/" + map + "/";
        string bridge = "catalog/source_bridge_specs.json";
        string? bridgeHash = null;
        if (routeOnly98)
        {
            using var manifest = Read(prefix + "manifest.json");
            if (manifest.RootElement.TryGetProperty("externalBridgeSpecs98", out var declaration))
            {
                if (manifest.RootElement.GetProperty("id").GetString() != map)
                    throw new InvalidDataException("The bridge declaration belongs to another route.");
                bridge = prefix + "source_bridge_specs.json";
                bridgeHash = declaration.GetProperty("manifestSha256").GetString() ??
                    throw new InvalidDataException("The route-local bridge source has no identity.");
            }
        }
        if (!collectCurveOwners)
        {
            // The remaining-domain projection consumes actual current
            // attachments. Keep every original dependency authenticated, but
            // leave the old stationary-handle index unallocated.
            foreach (string name in new[] { "source_scenery.json", "speedboards.json", "curve_geometry.json", "link_handles.json",
                "source_attachments.json", "trackside_scripts.json", "crossing_data.json", "special_records.json" })
                Verify(prefix + name);
            Verify(bridge, bridgeHash);
            if (routeOnly98) return;
            using var sessions = Read(index);
            if (sessions.RootElement.GetProperty("schema").GetString() != "original-authored-session-placements/1")
                throw new InvalidDataException("Unknown actual session-placement schema.");
            foreach (var row in sessions.RootElement.GetProperty("profiles").EnumerateArray().Where(p => p.GetProperty("mapId").GetString() == map))
            {
                using var placement = Read(row.GetProperty("placementPath").GetString()!, row.GetProperty("placementSha256").GetString());
                if (placement.RootElement.GetProperty("sourceSha256").GetString() != row.GetProperty("sourceSha256").GetString())
                    throw new InvalidDataException("Original profile placement lineage differs.");
            }
            return;
        }
        foreach(string name in new[]{"source_scenery.json","speedboards.json","curve_geometry.json","link_handles.json"})using(Read(prefix+name)){}
        using(Read(bridge, bridgeHash)){}
        using(var attached=Read(prefix+"source_attachments.json"))
        {
            if(attached.RootElement.GetProperty("schema").GetString()!="native-source-attachments/1")throw new InvalidDataException("Unknown original attachment-coordinate schema.");
            foreach(var row in attached.RootElement.GetProperty("instances").EnumerateArray())if(row.TryGetProperty("resolvedHandle",out var handle))handles.Add(handle.GetUInt32());
        }
        using(var scripts=Read(prefix+"trackside_scripts.json"))
        {
            if(scripts.RootElement.GetProperty("schema").GetString()!="gsl-trackside-scripts/v1")throw new InvalidDataException("Unknown original track-object schema.");
            foreach(var row in scripts.RootElement.GetProperty("objects").EnumerateArray())if(row.TryGetProperty("host",out var host)&&host.ValueKind==JsonValueKind.Object&&host.TryGetProperty("source_handle",out var h))handles.Add(h.GetUInt32());
        }
        using(var crossing=Read(prefix+"crossing_data.json"))
            foreach(var row in crossing.RootElement.GetProperty("instances").EnumerateArray())
            {foreach(var h in row.GetProperty("attached").EnumerateArray())handles.Add(h.GetProperty("handle").GetUInt32());if(row.TryGetProperty("trigger_pairs",out var pairs))foreach(var p in pairs.EnumerateArray())knots.Add(p[0].GetUInt32());}
        using(var special=Read(prefix+"special_records.json"))
            foreach(var row in special.RootElement.EnumerateArray())
            {
                if(row.TryGetProperty("handles",out var hs))foreach(var h in hs.EnumerateArray())handles.Add(h.GetUInt32());
                if(row.TryGetProperty("outlets",out var outs))foreach(var o in outs.EnumerateArray())handles.Add(o.GetProperty("handle").GetUInt32());
                if(row.TryGetProperty("knotStates",out var states))foreach(var k in states.EnumerateArray())knots.Add(k[0].GetUInt32());
            }
        using (var sessions = Read(index))
        {
            if(sessions.RootElement.GetProperty("schema").GetString()!="original-authored-session-placements/1")throw new InvalidDataException("Unknown actual session-placement schema.");
            foreach(var row in sessions.RootElement.GetProperty("profiles").EnumerateArray().Where(p=>p.GetProperty("mapId").GetString()==map))
            {
                using var placement=Read(row.GetProperty("placementPath").GetString()!,row.GetProperty("placementSha256").GetString());
                if(placement.RootElement.GetProperty("sourceSha256").GetString()!=row.GetProperty("sourceSha256").GetString())throw new InvalidDataException("Original profile placement lineage differs.");
                foreach(var train in placement.RootElement.GetProperty("trains").EnumerateArray())foreach(var vehicle in train.GetProperty("vehicles").EnumerateArray())
                {if(vehicle.TryGetProperty("handle",out var h))handles.Add(h.GetUInt32());if(vehicle.TryGetProperty("resolvedHandle",out var r))handles.Add(r.GetUInt32());}
                if(placement.RootElement.TryGetProperty("semantics",out var semantics)&&semantics.TryGetProperty("objects",out var objects))
                    foreach(var item in objects.EnumerateArray())if(item.TryGetProperty("trackCoordinate",out var tc)&&tc.TryGetProperty("handle",out var h))handles.Add(h.GetUInt32());
            }
        }
    }
    public void RequireUnchanged()
    {
        foreach (var pin in pins)
        {
            UserSessionRegistry93.NoLinks(pin.Key);
            using var input = File.OpenRead(pin.Key);
            if (StreamHash(input) != pin.Value)
                throw new InvalidDataException("Original protected track-coordinate metadata changed after preparation.");
        }
    }
    private static string StreamHash(Stream input) => Convert.ToHexString(SHA256.HashData(input)).ToLowerInvariant();
    public void RequireUnchangedCurves(IReadOnlySet<uint> changed,TrainzLab.Assets.AuthoredRouteData route)
    {
        if(changed.Any(handles.Contains)||changed.Any(h=>knots.Contains(route.Links[h].Start)||knots.Contains(route.Links[h].End)))throw new NotSupportedException("Edited curve affects an original vehicle/track-object/fixed-owner coordinate; its actual placement projection must be implemented before admitting that footprint.");
    }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
