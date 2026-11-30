using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class NorthbayTrackNavigation98
{
    internal const string FileName = "track-direction-assets-northbay-ts10.json";
    internal const string ManifestSha256 = "590289cf32bd0799b5a9560628fbbe421f33299ab3375c7fa064c17ea136759c";
    private const uint SearchLimit = 0x08000000;
    private const string NullWireResource = "-1:4294967295:127";

    internal static (NativeTrackNavigationTopology.DirectionMarker[] Markers, Dictionary<string, NativeAuthoredPlacement> Placements)
        Read(SceneAssets assets, AuthoredRouteData route, JsonElement catalogue, JsonElement map)
    {
        var names = NativeMapNameSource.Load(assets);
        var ledgers = map.GetProperty("ledger");
        foreach (string file in new[] { "source_attachments.json", "source_scenery.json", "external-map-names.json", "trackside_scripts.json" })
        {
            if (!names.SourceHashes.TryGetValue(file, out string? actual) || actual != ledgers.GetProperty(file).GetString())
                throw new InvalidDataException("Northbay Trackside navigation belongs to another original contact ledger: " + file);
        }
        var native = catalogue.GetProperty("nativeContract");
        if (map.GetProperty("routeKuid").GetString() != "44700:829045:1" ||
            map.GetProperty("originalTrackSha256").GetString() != route.Sha256 ||
            !names.SourceHashes.TryGetValue("mapfile.obs", out string? obs) || map.GetProperty("originalObsSha256").GetString() != obs ||
            native.GetProperty("mask").GetUInt32() != SearchLimit || native.GetProperty("missingValue").GetBoolean())
            throw new InvalidDataException("Northbay Trackside navigation has a different original route or spec policy.");

        var saved = map.GetProperty("instances");
        var markers = new List<NativeTrackNavigationTopology.DirectionMarker>(104);
        var placements = new Dictionary<string, NativeAuthoredPlacement>(StringComparer.Ordinal);
        var identities = new HashSet<uint>();
        var offsets = new HashSet<int>();
        var sourceAssets = catalogue.GetProperty("assets");
        int nulls = 0;
        int searchLimited = 0;
        foreach (var row in saved.EnumerateArray())
        {
            uint id = row.GetProperty("actor").GetUInt32();
            string key = row.GetProperty("key").GetString()!;
            uint handle = row.GetProperty("handle").GetUInt32();
            float distance = BitConverter.UInt32BitsToSingle(row.GetProperty("distanceBits").GetUInt32());
            bool forward = row.GetProperty("forward").GetBoolean();
            if (row.GetProperty("tag").GetString() != "2Ost" || key != "native:route:" + id ||
                !identities.Add(id) || !offsets.Add(row.GetProperty("recordOffset").GetInt32()) ||
                !names.TryActor("route:" + key, out var name) || name.Identity != id ||
                name.Family != NativeMapNameFamily.Trackside || name.AuthoredName != row.GetProperty("name").GetString() ||
                handle > int.MaxValue || !route.Links.ContainsKey(handle) || !float.IsFinite(distance) || distance < 0f)
                throw new InvalidDataException("A saved Northbay Trackside cannot join its original actor and rail: " + id);

            var role = row.GetProperty("role").GetString();
            var mask = row.GetProperty("specSearchLimitMask");
            string? approved = row.GetProperty("approvedKuid").GetString();
            if (approved is null)
            {
                if (role != "nullResource" || row.GetProperty("wireKuid").GetString() != NullWireResource ||
                    mask.ValueKind != JsonValueKind.Null || row.GetProperty("scriptClass").ValueKind != JsonValueKind.Null)
                    throw new InvalidDataException("Northbay's original null Trackside resource differs: " + id);
                nulls++;
                continue;
            }

            var asset = sourceAssets.GetProperty(approved);
            var config = asset.GetProperty("config");
            string kind = config.GetProperty("kind").GetString()!;
            string? scriptClass = config.TryGetProperty("class", out var cls) ? cls.GetString() : null;
            string expectedRole = scriptClass switch
            {
                "TrackMark" => "trackmark",
                "Trigger" => "trigger",
                null when kind == "mospeedboard" => "crossingBoard",
                null when kind == "scenery" => "decoration",
                _ => throw new InvalidDataException("Original Northbay Trackside kind or class changed: " + approved),
            };
            bool limit = asset.GetProperty("searchLimit").GetBoolean();
            uint word = limit ? SearchLimit : 0;
            if (role != expectedRole || row.GetProperty("kind").GetString() != kind ||
                row.GetProperty("scriptClass").GetString() != scriptClass ||
                mask.GetUInt32() != word || asset.GetProperty("initializedSearchLimitMask").GetUInt32() != word)
                throw new InvalidDataException("Saved Northbay Trackside has a different typed asset or search-limit: " + id);

            if (limit) searchLimited++;
            markers.Add(new(handle, forward, limit));
            placements.Add(key, new(key, new(checked((int)handle), distance, forward), word, forward ? (byte)1 : (byte)0, null));
        }
        if (saved.GetArrayLength() != 134 || map.GetProperty("records").GetInt32() != 134 ||
            placements.Count != 104 || map.GetProperty("concreteRecords").GetInt32() != placements.Count ||
            nulls != 30 || searchLimited != map.GetProperty("searchLimitedRecords").GetInt32())
            throw new InvalidDataException("Northbay's original placed Trackside population differs.");
        return (markers.ToArray(), placements);
    }
}
