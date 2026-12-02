using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class NorthbayTrackTargets98
{
    internal const string FileName = "track-trigger-ranges-northbay-ts10.json";
    internal const string ManifestSha256 = "0f47ccc02d32d5b5af33f22f64b46b6ba34810b55d2815f3e44354219534fb34";

    internal sealed record Source(TracksideObject Object, float Inner, float Outer,
        int FittedEdge, double FittedT, IReadOnlyList<double> SavedPosition);

    internal static bool IsNorthbay(string directory)
        => Path.GetFileName(Path.TrimEndingDirectorySeparator(directory)) == NorthbayFreeDrive98.MapId;

    private static void CompareSharedTargets98(string directory, (string File, string Sha256) source, JsonElement original)
    {
        string path = Path.Combine(directory, "..", "..", "backend", source.File);
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(path, 4 * 1024 * 1024, source.Sha256));
        var map = document.RootElement.GetProperty("maps").GetProperty(NorthbayFreeDrive98.MapId);
        foreach (var input in map.GetProperty("inputs").EnumerateObject())
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, input.Name), 64 * 1024 * 1024, input.Value.GetString());
        var rows = map.GetProperty("rows").EnumerateArray().ToDictionary(row => row.GetProperty("routeId").GetString()!, StringComparer.Ordinal);
        if (rows.Count != original.GetArrayLength())
            throw new InvalidDataException("The shared Trackside catalogue omits original Northbay targets.");
        foreach (var expected in original.EnumerateArray())
        {
            string key = expected.GetProperty("routeId").GetString()!;
            if (!rows.TryGetValue(key, out var current) ||
                current.GetProperty("kuid").GetString() != expected.GetProperty("kuid").GetString() ||
                current.GetProperty("recordOffset").GetUInt32() != expected.GetProperty("recordOffset").GetUInt32() ||
                current.GetProperty("sourceHandle").GetUInt32() != expected.GetProperty("sourceHandle").GetUInt32() ||
                current.GetProperty("sourceDistanceBits").GetUInt32() != expected.GetProperty("sourceDistanceBits").GetUInt32() ||
                current.GetProperty("facing").GetInt32() != expected.GetProperty("facing").GetInt32() ||
                !current.GetProperty("rangeWords").EnumerateArray().Select(value => value.GetUInt32())
                    .SequenceEqual(expected.GetProperty("rangeWords").EnumerateArray().Select(value => value.GetUInt32())))
                throw new InvalidDataException("The shared target differs from the original Northbay source: " + key);
        }
    }

    internal static IReadOnlyList<Source> Load(string directory, AuthoredRouteData? route = null,
        NativeMapNameSource? names = null)
    {
        _ = NorthbayBufferSignals98.Source(directory);
        string file = Path.GetFullPath(Path.Combine(directory, "..", "..", "backend", FileName));
        byte[] raw = File.ReadAllBytes(file);
        if (Convert.ToHexString(SHA256.HashData(raw)).ToLowerInvariant() != ManifestSha256)
            throw new InvalidDataException("Northbay's original Trigger and TrackMark windows differ.");
        using var document = JsonDocument.Parse(raw);
        var root = document.RootElement;
        var map = root.GetProperty("maps").GetProperty(NorthbayFreeDrive98.MapId);
        if (root.GetProperty("schema").GetString() != "original-map-track-trigger-ranges/1" ||
            root.GetProperty("navigationSha256").GetString() != NorthbayTrackNavigation98.ManifestSha256 ||
            map.GetProperty("routeKuid").GetString() != "44700:829045:1")
            throw new InvalidDataException("Northbay's original Trackside window source identity differs.");

        names ??= NativeMapNameSource.Load(directory);
        RouteCatalogues98.EnsureRegistered(directory);
        if (RouteCatalogues98.DeclaredSource(NorthbayFreeDrive98.MapId, "trackTriggerRanges") is { } shared)
            CompareSharedTargets98(directory, shared, map.GetProperty("rows"));
        else
        {
            var input = map.GetProperty("inputs");
            foreach (string member in new[] { "source_attachments.json", "source_scenery.json", "external-map-names.json", "trackside_scripts.json" })
                if (!names.SourceHashes.TryGetValue(member, out string? expected) || expected != input.GetProperty(member).GetString())
                    throw new InvalidDataException("Northbay source Trackside windows belong to another original contact ledger: " + member);
        }
        if (!names.SourceHashes.TryGetValue("mapfile.obs", out string? obs) ||
            obs != map.GetProperty("originalObsSha256").GetString() ||
            route is not null && route.Sha256 != map.GetProperty("originalTrackSha256").GetString())
            throw new InvalidDataException("Northbay Trackside windows have a different original route.");

        var targets = new List<Source>(53);
        var identities = new HashSet<uint>();
        var offsets = new HashSet<int>();
        int trackmarks = 0;
        int triggers = 0;
        foreach (var row in map.GetProperty("rows").EnumerateArray())
        {
            string kind = row.GetProperty("kind").GetString()!;
            var role = kind switch
            {
                "trackmark" => (Kuid: "-1:6131", Class: "TrackMark", NameFlags: 0x10000UL),
                "trigger" => (Kuid: "-1:6132", Class: "Trigger", NameFlags: 0x4000UL),
                _ => throw new InvalidDataException("Unsupported Northbay Trackside window class: " + kind),
            };
            uint id = row.GetProperty("recordId").GetUInt32();
            string key = row.GetProperty("routeId").GetString()!;
            uint handle = row.GetProperty("sourceHandle").GetUInt32();
            float distance = Float(row, "sourceDistanceBits");
            bool forward = row.GetProperty("forward").GetBoolean();
            int facing = row.GetProperty("facing").GetInt32();
            if (key != "native:route:" + id || !identities.Add(id) || !offsets.Add(row.GetProperty("recordOffset").GetInt32()) ||
                role.Kuid != row.GetProperty("kuid").GetString() || role.Kuid + ":127" != row.GetProperty("wireKuid").GetString() ||
                role.Class != row.GetProperty("scriptClass").GetString() || role.NameFlags != row.GetProperty("nameFlags").GetUInt64() ||
                !names.TryActor("route:" + key, out var name) || name.Identity != id || name.Family != NativeMapNameFamily.Trackside ||
                name.NameFlags != role.NameFlags || name.AuthoredName != row.GetProperty("name").GetString() ||
                handle > int.MaxValue || (route is not null && !route.Links.ContainsKey(handle)) ||
                !float.IsFinite(distance) || distance < 0f || facing != (forward ? 1 : -1))
                throw new InvalidDataException("Northbay's original Trackside window has a different actor, class or rail: " + id);

            var words = row.GetProperty("rangeWords");
            if (words.GetArrayLength() != 2)
                throw new InvalidDataException("Northbay Trackside primary window word layout differs: " + id);
            float inner = BitConverter.UInt32BitsToSingle(words[0].GetUInt32());
            float outer = BitConverter.UInt32BitsToSingle(words[1].GetUInt32());
            var position = row.GetProperty("worldPosition").EnumerateArray().Select(p => p.GetDouble()).ToArray();
            float yaw = Float(row, "yawBits");
            int fittedEdge = row.GetProperty("fittedEdge").GetInt32();
            double t = row.GetProperty("fittedT").GetDouble();
            if (!float.IsFinite(inner) || !float.IsFinite(outer) || inner < 0f || outer < 0f ||
                position.Length != 3 || position.Any(value => !double.IsFinite(value)) || !float.IsFinite(yaw) ||
                fittedEdge < 0 || !double.IsFinite(t) || t < 0d || t > 1d)
                throw new InvalidDataException("Northbay's original Trackside window or pose is invalid: " + id);

            var actor = new TracksideObject
            {
                Id = key, Kind = kind, Class = role.Class, AssetKuid = role.Kuid,
                AssetUsername = row.GetProperty("username").GetString()!,
                Coordinate = new(checked((int)handle), distance, forward),
                Facing = facing, SourceDistance = distance,
                WorldPosition = position.Select(value => (float)value).ToArray(),
                Yaw = yaw, NativeSlots = Array.Empty<string>(), EntryPoints = new Dictionary<string, string>(),
            };
            targets.Add(new(actor, inner, outer, fittedEdge, t, Array.AsReadOnly(position)));
            if (kind == "trackmark") trackmarks++;
            else triggers++;
        }
        if (trackmarks != 4 || triggers != 49)
            throw new InvalidDataException("Northbay's original Trigger and TrackMark populations differ.");
        return targets;
    }

    internal static IReadOnlyList<(string Id,float Outer,float Inner,bool IsTrackmark)> RangeRows(
        SceneAssets assets, string directory)
    {
        var route = assets.AuthoredRoute ?? throw new InvalidDataException("Northbay Trackside windows have no original route.");
        var actors = TracksideObjectSource.Load(assets, route).Objects
            .Where(actor => actor.Kind is "trackmark" or "trigger").ToDictionary(actor => actor.Id, StringComparer.Ordinal);
        var windows = new List<(string,float,float,bool)>(53);
        foreach (var source in Load(directory, route))
        {
            var actor = source.Object;
            if (!actors.Remove(actor.Id, out var actual) || actual.Class != actor.Class ||
                actual.AssetKuid != actor.AssetKuid || actual.Coordinate != actor.Coordinate || actual.Facing != actor.Facing)
                throw new InvalidDataException("Northbay's Trackside window lacks its corresponding live actor: " + actor.Id);
            windows.Add((actor.Id, source.Outer, source.Inner, actor.Kind == "trackmark"));
        }
        if (actors.Count != 0)
            throw new InvalidDataException("Northbay's source windows omit a registered Trackside actor.");
        return windows;
    }

    private static float Float(JsonElement row, string key)
        => BitConverter.UInt32BitsToSingle(row.GetProperty(key).GetUInt32());
}
