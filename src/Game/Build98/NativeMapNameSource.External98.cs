using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

public sealed partial class NativeMapNameSource
{
    private static bool HasEmptyOriginalObjects98(string directory, string? sourceObs)
    {
        if (sourceObs is null) return false;
        string path = Path.Combine(directory, "native-source", "route", "mapfile.obs");
        if (!File.Exists(path)) return false;
        UserSessionRegistry93.NoLinks(path);
        if (new FileInfo(path).Length is < 1 or > 64 * 1024 * 1024) return false;
        byte[] bytes = File.ReadAllBytes(path);
        string digest = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if (!string.Equals(digest, sourceObs, StringComparison.Ordinal)) return false;
        var original = new SurveyorNativeRecords(bytes, prefix: 9);
        return original.Records.Count == 0 && original.EndOffset == bytes.Length;
    }

    private static NativeMapNameSource? LoadExternalMapNames98(string directory)
    {
        string namesPath = Path.Combine(directory, "external-map-names.json");
        if (!File.Exists(namesPath)) return null;

        UserSessionRegistry93.NoLinks(namesPath);
        byte[] names = File.ReadAllBytes(namesPath);
        if (names.Length is < 1 or > 8 * 1024 * 1024)
            throw new InvalidDataException("External name source exceeds its allowed size.");
        using var map = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        using var doc = JsonDocument.Parse(names);
        var declaration = map.RootElement.GetProperty("externalMapNames98");
        string digest = Convert.ToHexString(SHA256.HashData(names)).ToLowerInvariant();
        var root = doc.RootElement;
        var sourceRoute = map.RootElement.GetProperty("sourceRoute");
        string? route = sourceRoute.ValueKind == JsonValueKind.Object
            ? sourceRoute.GetProperty("kuid").GetString() : sourceRoute.GetString();
        string track = UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, "authored_route.trk"), 64 * 1024 * 1024);
        using var coverage = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "import_coverage.json")));
        var sourceHashes = coverage.RootElement.GetProperty("sourceHashes");
        var verifiedMembers = new Dictionary<string, string>(StringComparer.Ordinal);
        string? sourceObs = root.TryGetProperty("sourceObsMembers", out var members)
            ? HashHighlandObsMembers98(directory, route, sourceHashes, members, verifiedMembers)
            : sourceHashes.GetProperty("mapfile.obs").GetString();
        if (root.GetProperty("schema").GetString() != "trainzlab-external-map-names/1" ||
            declaration.GetProperty("manifestSha256").GetString() != digest ||
            root.GetProperty("routeKuid").GetString() != route || root.GetProperty("trackSha256").GetString() != track ||
            root.GetProperty("sourceObsSha256").GetString() != sourceObs)
            throw new InvalidDataException("External names do not belong to this route's original OBS and TRK.");

        verifiedMembers.Add("external-map-names.json", digest);
        if (verifiedMembers.Count == 1)
            verifiedMembers.Add("mapfile.obs", sourceObs!);
        NorthbayJunctionScene98.AddSourceHashes(directory, map.RootElement, verifiedMembers);
        HighlandTrackTargets98.AddNameSourceHashes(directory, verifiedMembers);
        if (declaration.TryGetProperty("junctionSourceMembers", out var junctionMembers))
        {
            if (root.TryGetProperty("sourceObsMembers", out _) || sourceRoute.ValueKind != JsonValueKind.Object ||
                sourceRoute.GetProperty("config").GetString() != "native-source/route" ||
                junctionMembers.ValueKind != JsonValueKind.Object || junctionMembers.EnumerateObject().Count() != 2)
                throw new InvalidDataException("Classic junction inputs require their monolithic authored OBS source.");
            string original = Path.Combine(directory, "native-source", "route", "mapfile.obs");
            if (UserSessionSourceCoordinator93.HashFile(original, 64 * 1024 * 1024) != sourceObs)
                throw new InvalidDataException("Classic junction inputs differ from the original OBS catalogue.");
            foreach (string name in new[] { "source_scenery.json", "source_attachments.json" })
            {
                string actual = UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, name), 64 * 1024 * 1024);
                if (!junctionMembers.TryGetProperty(name, out var expected) || expected.GetString() != actual ||
                    !verifiedMembers.TryAdd(name, actual))
                    throw new InvalidDataException("Classic junction input differs from its declared source: " + name);
            }
        }
        var result = new NativeMapNameSource { SourceHashes = verifiedMembers };
        var ambiguities = new HashSet<TrackKey>();
        var legacyTrackmarkActors = new HashSet<uint>();
#if TRAINZLAB_SURVEYOR_90S1
        var cameraIds = new HashSet<uint>();
#endif
        var actors = root.GetProperty("actors");
        int actorCount = actors.GetArrayLength();
        if (actorCount > 150000 || (actorCount == 0 && !HasEmptyOriginalObjects98(directory, sourceObs)))
            throw new InvalidDataException("Invalid external actor identity count.");
        foreach (var row in actors.EnumerateArray())
        {
            uint id = row[0].GetUInt32();
            string? tag = row[1].GetString();
            var resource = new SurveyorNativeKuid(row[2].GetUInt32(), row[3].GetUInt32());
            string name = row[4].GetString() ?? throw new InvalidDataException("An external actor has no authored name.");
            var family = tag switch
            {
                "bOnj" => NativeMapNameFamily.Junction,
                "bOgs" or "2Ost" => NativeMapNameFamily.Trackside,
                "bOtt" => NativeMapNameFamily.Turntable,
                "tsom" when route == "852338:100184:0" => NativeMapNameFamily.Generic,
                "sbom" or "JBOm" or "bOmc" or "DNIm" or "IUBm" or "rCbo" or "TXFm" => NativeMapNameFamily.Generic,
                _ => throw new InvalidDataException("Unknown reviewed external actor class " + tag),
            };
            string kuid = NativeDomainBytes93.Kuid(resource);
            ulong flags = kuid == "-1:6131" ? 0x10000UL : kuid == "-1:6132" ? 0x4000UL : 0;
            var record = new NativeMapNameRecord(name, id, family, flags);
            bool attached = family is NativeMapNameFamily.Junction or NativeMapNameFamily.Trackside;
            if (row.GetArrayLength() != (attached ? 7 : 5) || name.Length > 4096 ||
                !result._records.TryAdd(id, record))
                throw new InvalidDataException("Duplicate or malformed external map actor.");
            result._actors.Add("route:native:route:" + id, record);
            if (tag == "2Ost" && kuid == "-1:6131") legacyTrackmarkActors.Add(id);
            if (attached)
            {
                int bits = unchecked((int)row[6].GetUInt32());
                float distance = BitConverter.Int32BitsToSingle(bits);
                uint handle = row[5].GetUInt32();
                if (handle == uint.MaxValue || !float.IsFinite(distance) || distance < 0)
                    throw new InvalidDataException("Malformed external authored track coordinate.");
                var key = new TrackKey(kuid, handle, bits);
                if (!ambiguities.Contains(key) && !result._tracks.TryAdd(key, record))
                {
                    result._tracks.Remove(key);
                    ambiguities.Add(key);
                }
            }
#if TRAINZLAB_SURVEYOR_90S1
            if (tag == "bOmc") cameraIds.Add(id);
#endif
        }
        string mapId = Path.GetFileName(Path.TrimEndingDirectorySeparator(directory));
        RouteCatalogues98.EnsureRegistered(directory);
        if (RouteCatalogues98.DeclaredFormat(mapId, "trackDirection") == RouteCatalogues98.ClassicTrackside &&
            RouteCatalogues98.DeclaredFile(mapId, "signalAdmission") is not null)
        {
            foreach (var (alias, id) in NativeDefaultSignalBindings83.Load(directory).OriginalAliases98())
            {
                string key = "route:" + alias;
                if (!result._records.TryGetValue(id, out var actor) || actor.Family != NativeMapNameFamily.Trackside ||
                    result._actors.TryGetValue(key, out var existing) && existing.Identity != id)
                    throw new InvalidDataException("Classic signal alias does not match its original OBS actor: " + alias);
                result._actors.TryAdd(key, actor);
            }
        }
        if (root.TryGetProperty("trackmarkAliases", out var trackmarkAliases))
        {
            foreach (var row in trackmarkAliases.EnumerateArray())
            {
                if (row.GetArrayLength() != 2 || row[0].GetString() is not { Length: > 0 and <= 4096 } key ||
                    !legacyTrackmarkActors.Remove(row[1].GetUInt32()) ||
                    !result._actors.TryAdd("route:" + key, result._records[row[1].GetUInt32()]))
                    throw new InvalidDataException("Duplicate or foreign external TrackMark alias.");
            }
        }
#if TRAINZLAB_SURVEYOR_90S1
        var cameras = new List<DriverLinesideCamera98>();
        foreach (var row in root.GetProperty("cameras").EnumerateArray())
        {
            uint actor = row[0].GetUInt32();
            int mode = row[1].GetInt32();
            if (row.GetArrayLength() != 4 || mode is not (0 or 1) || !cameraIds.Remove(actor))
                throw new InvalidDataException("External lineside camera does not own its source actor.");
            cameras.Add(new(actor, false, Coordinate(row[2]), Coordinate(row[3]), mode == 1));
        }
        if (cameraIds.Count != 0)
            throw new InvalidDataException("External camera bank omits source actors.");
        result.LinesideCameras98 = cameras.AsReadOnly();

        static SurveyorNativeCoordinate Coordinate(JsonElement row)
        {
            uint sector = row[0].GetUInt32();
            uint x = row[1].GetUInt32(), y = row[2].GetUInt32(), z = row[3].GetUInt32();
            if (row.GetArrayLength() != 4 || !float.IsFinite(BitConverter.UInt32BitsToSingle(x)) ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(y)) || !float.IsFinite(BitConverter.UInt32BitsToSingle(z)))
                throw new InvalidDataException("Nonfinite external camera point.");
            return new(unchecked((short)sector), unchecked((short)(sector >> 16)), x, y, z);
        }
#endif
        return result;
    }

    private static string HashHighlandObsMembers98(string directory, string? route, JsonElement sourceHashes,
        JsonElement members, Dictionary<string, string> verifiedMembers)
    {
        if (route != "852338:100184:0")
            throw new InvalidDataException("Partitioned names require the original Highland route.");
        var names = new[]
        {
            "mapfile_0_0.obs", "mapfile_0_1.obs", "mapfile_1_0.obs", "mapfile_1_1.obs",
            "mapfile_2_0.obs", "mapfile_2_1.obs", "mapfile_3_0.obs", "mapfile_4_0.obs", "mapfile_index.obs",
        };
        if (members.EnumerateObject().Count() != names.Length)
            throw new InvalidDataException("Highland names require all original OBS partitions.");
        using var aggregate = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (string name in names)
        {
            string relative = "native-source/route/" + name;
            string path = Path.Combine(directory, "native-source", "route", name);
            string actual = UserSessionSourceCoordinator93.HashFile(path, 4 * 1024 * 1024);
            if (members.GetProperty(name).GetString() != actual || sourceHashes.GetProperty(relative).GetString() != actual)
                throw new InvalidDataException($"Highland OBS partition differs from the original names input: {name}");
            aggregate.AppendData(Convert.FromHexString(actual));
            verifiedMembers.Add(relative, actual);
        }
        return Convert.ToHexString(aggregate.GetHashAndReset()).ToLowerInvariant();
    }
}
