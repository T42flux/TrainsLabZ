using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class HighlandTrackNavigation98
{
    internal const string File = "track-direction-assets-highland-trs22.json";
    internal const string Sha256 = "b4b7520a788290d20746bf14f1e8b37818a52f23f74d3cc0b73a8a3a59f090da";
    private const uint SearchLimit = 0x08000000;

    internal static (NativeTrackNavigationTopology.DirectionMarker[] Markers, Dictionary<string, NativeAuthoredPlacement> Placements)
        Read(string directory, AuthoredRouteData route, JsonElement catalogue, JsonElement map)
    {
        var names = NativeMapNameSource.Load(directory);
        if (map.GetProperty("routeKuid").GetString() != HighlandProfile4Placement98.RouteKuid ||
            map.GetProperty("originalTrackSha256").GetString() != route.Sha256 ||
            !names.SourceHashes.TryGetValue("source_attachments.json", out string? attachmentSha) ||
            map.GetProperty("attachmentSha256").GetString() != attachmentSha ||
            catalogue.GetProperty("nativeContract").GetProperty("mask").GetUInt32() != SearchLimit)
            throw new InvalidDataException("Highland direction policy belongs to another source route.");

        var actors = TracksideObjectSource.Load(directory, route).Objects.ToDictionary(actor => actor.Id, StringComparer.Ordinal);
        var requirements = catalogue.GetProperty("assets");
        var markers = new List<NativeTrackNavigationTopology.DirectionMarker>(108);
        var placements = new Dictionary<string, NativeAuthoredPlacement>(StringComparer.Ordinal);
        var identities = new HashSet<uint>();
        foreach (var row in map.GetProperty("instances").EnumerateArray())
        {
            uint id = row.GetProperty("id").GetUInt32();
            uint handle = row.GetProperty("handle").GetUInt32();
            uint distanceBits = row.GetProperty("distanceBits").GetUInt32();
            float distance = BitConverter.UInt32BitsToSingle(distanceBits);
            bool forward = row.GetProperty("forward").GetBoolean();
            string kuid = row.GetProperty("kuid").GetString()!;
            string role = row.GetProperty("role").GetString()!;
            bool restricted = requirements.GetProperty(kuid).GetProperty("searchLimit").GetBoolean();
            uint mask = restricted ? SearchLimit : 0;
            if (!identities.Add(id) || handle > int.MaxValue || !route.Links.ContainsKey(handle) ||
                !float.IsFinite(distance) || distance < 0f || row.GetProperty("mask").GetUInt32() != mask ||
                role is not ("speedboard" or "trackmark" or "trigger" or "decoration"))
                throw new InvalidDataException("Highland has an invalid original navigation frame: " + id);

            markers.Add(new(handle, forward, restricted));
            if (role == "speedboard") continue; // The speed-board receiver owns its placed aliases.
            string key = "native:route:" + id;
            var coordinate = new NativeTrackCoordinate((int)handle, distance, forward);
            if (!actors.TryGetValue(key, out var actor) || actor.Kind != role || actor.AssetKuid != kuid ||
                actor.Coordinate != coordinate)
                throw new InvalidDataException("Highland Trackside direction differs from its fitted actor: " + key);
            placements.Add(key, new(key, coordinate, mask, forward ? (byte)1 : (byte)0, null));
        }
        if (markers.Count != 108 || placements.Count != 22)
            throw new InvalidDataException("Highland's navigation registry omits original Trackside records.");
        return (markers.ToArray(), placements);
    }
}
