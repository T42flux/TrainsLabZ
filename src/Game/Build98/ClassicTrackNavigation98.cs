using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class ClassicTrackNavigation98
{
    internal const string OlderHighlandMap = "highland-valley-industries-legacy";
    internal const string OlderHighlandFile = "track-direction-assets-older-highland-trainz12.json";
    internal const string OlderHighlandSha = "aa18815d1e573f56a4e31fa49324ecbaee767db4aba1432e42c17a74e1086d19";
    private const uint SearchLimit = 0x08000000;

    internal static (NativeTrackNavigationTopology.DirectionMarker[] Markers, Dictionary<string, NativeAuthoredPlacement> Placements)
        Read(SceneAssets assets, AuthoredRouteData route, JsonElement catalogue, JsonElement map)
    {
        string directory = NativeEffectiveMetadata93.DirectoryFor(assets);
        var names = NativeMapNameSource.Load(assets);
        var ledger = map.GetProperty("ledger");
        foreach (string file in new[] { "source_attachments.json", "source_scenery.json", "external-map-names.json" })
        {
            if (!names.SourceHashes.TryGetValue(file, out string? actual) || actual != ledger.GetProperty(file).GetString())
                throw new InvalidDataException("The Classic Trackside policy belongs to another actor source: " + file);
        }
        foreach (string file in new[] { TracksideObjectSource.FileName, NativeSpeedboards.FileName })
            if (UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, file), 64 * 1024 * 1024) != ledger.GetProperty(file).GetString())
                throw new InvalidDataException("The Classic Trackside placement source changed: " + file);

        var contract = catalogue.GetProperty("nativeContract");
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        string? trackHash = map.GetProperty("originalTrackSha256").GetString();
        // The catalogue declares the immutable map source. F2 publishes a separate
        // validated route/profile graph, with each actor's current handle checked below.
        bool matchesTrack = trackHash == route.Sha256 ||
            trackHash is not null && assets.NativeCompletion93 is { } conversion &&
            ReferenceEquals(conversion.Geometry.Source, route) &&
            conversion.Original.AuthoredRoute?.Sha256 == trackHash &&
            conversion.Snapshot.RemainingDomains93.OriginalHashes.GetValueOrDefault("route/mapfile.trk") == trackHash;
        if (map.GetProperty("routeKuid").GetString() != manifest.RootElement.GetProperty("sourceRoute").GetProperty("kuid").GetString() ||
            !matchesTrack ||
            !names.SourceHashes.TryGetValue("mapfile.obs", out string? obs) || map.GetProperty("originalObsSha256").GetString() != obs ||
            contract.GetProperty("mask").GetUInt32() != SearchLimit || contract.GetProperty("missingValue").GetBoolean())
            throw new InvalidDataException("The Classic Trackside policy has a different route or native spec contract.");

        var coordinates = TracksideObjectSource.OriginalCoordinates83(directory);
        var sourceAssets = catalogue.GetProperty("assets");
        var instances = map.GetProperty("instances");
        int count = instances.GetArrayLength();
        var markers = new List<NativeTrackNavigationTopology.DirectionMarker>(count);
        var placements = new Dictionary<string, NativeAuthoredPlacement>(count, StringComparer.Ordinal);
        var offsets = new HashSet<int>();
        int restrictedCount = 0, nullResources = 0;
        foreach (var row in instances.EnumerateArray())
        {
            uint actor = row.GetProperty("actor").GetUInt32();
            string key = row.GetProperty("key").GetString()!;
            string wireKuid = row.GetProperty("wireKuid").GetString()!;
            uint handle = row.GetProperty("handle").GetUInt32();
            uint word = row.GetProperty("distanceBits").GetUInt32();
            float distance = BitConverter.UInt32BitsToSingle(word);
            bool forward = row.GetProperty("forward").GetBoolean();
            if (row.GetProperty("tag").GetString() != "2Ost" || key != "native:route:" + actor ||
                !offsets.Add(row.GetProperty("recordOffset").GetInt32()) ||
                !names.TryActor("route:" + key, out var name) || name.Identity != actor ||
                name.Family != NativeMapNameFamily.Trackside || name.AuthoredName != row.GetProperty("name").GetString() ||
                !route.Links.ContainsKey(handle) || !float.IsFinite(distance) || distance < 0 ||
                !coordinates.TryGetValue(actor, out var coordinate) || coordinate.Edge != (int)handle ||
                BitConverter.SingleToUInt32Bits(coordinate.Distance) != word || coordinate.Flipped != forward)
                throw new InvalidDataException("The Classic navigation row differs from its original actor coordinate: " + key);

            string? approved = row.GetProperty("approvedKuid").GetString();
            if (approved is null)
            {
                if (wireKuid != "-1:4294967295:127" || row.GetProperty("role").GetString() != "nullResource" ||
                    row.GetProperty("specSearchLimitMask").ValueKind != JsonValueKind.Null ||
                    row.GetProperty("kind").ValueKind != JsonValueKind.Null ||
                    row.GetProperty("scriptClass").ValueKind != JsonValueKind.Null)
                    throw new InvalidDataException("A Classic null Trackside record has a physical provider: " + key);
                nullResources++;
                continue;
            }
            int wireRevision = wireKuid.LastIndexOf(':'), approvedRevision = approved.LastIndexOf(':');
            if (wireRevision < 0 || approvedRevision < 0 || wireKuid[..wireRevision] != approved[..approvedRevision] ||
                !uint.TryParse(wireKuid.AsSpan(wireRevision + 1), out uint request) ||
                !uint.TryParse(approved.AsSpan(approvedRevision + 1), out uint provider) || provider < request)
                throw new InvalidDataException("A Classic asset provider changed the source resource: " + key);
            var asset = sourceAssets.GetProperty(approved);
            var config = asset.GetProperty("config");
            string? kind = config.GetProperty("kind").GetString();
            string? scriptClass = config.TryGetProperty("class", out var cls) ? cls.GetString() : null;
            string? role = scriptClass switch
            {
                "TrackMark" => "trackmark",
                "Trigger" => "trigger",
                null when kind == "mospeedboard" && !config.TryGetProperty("speedlimit", out _) &&
                    asset.TryGetProperty("navigationRole", out var navigationRole) && navigationRole.GetString() == "crossingBoard" => "crossingBoard",
                null when kind == "mospeedboard" => "speedboard",
                null when kind == "scenery" => "decoration",
                _ => null,
            };
            bool restricted = asset.GetProperty("searchLimit").GetBoolean();
            uint mask = restricted ? SearchLimit : 0;
            if (role is null || role != row.GetProperty("role").GetString() ||
                kind != row.GetProperty("kind").GetString() || scriptClass != row.GetProperty("scriptClass").GetString() ||
                mask != row.GetProperty("specSearchLimitMask").GetUInt32() || mask != asset.GetProperty("initializedSearchLimitMask").GetUInt32() ||
                !placements.TryAdd(key, new(key, coordinate, mask, forward ? (byte)1 : (byte)0, null)))
                throw new InvalidDataException("The Classic navigation row differs from its original asset policy: " + key);
            if (restricted) restrictedCount++;
            markers.Add(new(handle, forward, restricted));
        }
        if (count != map.GetProperty("records").GetInt32() || count - nullResources != map.GetProperty("concreteRecords").GetInt32() ||
            restrictedCount != map.GetProperty("searchLimitedRecords").GetInt32())
            throw new InvalidDataException("The Classic Trackside navigation population differs.");
        return (markers.ToArray(), placements);
    }
}
