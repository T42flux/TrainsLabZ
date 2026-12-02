using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

internal static class NorthbayJunctionScene98
{
    internal const string SignalSha256 = "b4282e9e21b26944bef151e8e1d31e2ee858ec1fe7cd8bc632c7871dc62691c9";
    internal const string WindowFile = "junction-trigger-ranges-northbay-ts10.json";
    private const string WindowSha256 = "b4f9f39ceecb367668101088d8f93ccdfe0b0fcf6d405579f765242bcdb23c2c";
    internal const string AssetProof = "cadfc61cc343af799d76643e08706436efb92dbd11de86cdd2284c99557a0447";
    private static readonly (string File, string Sha256)[] Documents =
    [
        ("source_scenery.json", "754c3db3b134aaf439f31937ba76f3ab0a440805e4b64b541069aa311c04ccbc"),
        ("source_attachments.json", "fb22a38f548a058e4ace7600dedd05bdfdb7728650b4facd05346ff1e27fd008"),
        ("trackside_scripts.json", "06daf53eef2efb00dce78e4a5057b5d70886eb077156d910b274bfe10a6bc31f"),
    ];

    internal static bool SupportsLegacyAsset(string kuid)
        => kuid is "63290:24043" or "63290:24044" or "63290:24045" or "63290:24046" or
            "63290:24112" or "63290:24113" or "63290:24114";

    private static bool IsNorthbay(string directory)
        => Path.GetFileName(Path.TrimEndingDirectorySeparator(directory)) == NorthbayFreeDrive98.MapId;

    internal static bool AddSourceHashes(string directory, JsonElement source, Dictionary<string, string> hashes)
    {
        if (!IsNorthbay(directory) || !source.TryGetProperty("externalNorthbayJunctions98", out var junctions))
            return false;
        if (source.GetProperty("id").GetString() != NorthbayFreeDrive98.MapId ||
            source.GetProperty("sourceRoute").GetProperty("kuid").GetString() != "44700:829045:1" ||
            source.GetProperty("routePreparationOnly98").ValueKind != JsonValueKind.True ||
            junctions.GetProperty("assetProofSha256").GetString() != AssetProof ||
            junctions.GetProperty("windowSha256").GetString() != WindowSha256 ||
            junctions.GetProperty("signalAdmissionSha256").GetString() != SignalSha256 ||
            Hash(Path.Combine(directory, "external-junction-sources", "manifest.json")) != AssetProof)
            throw new InvalidDataException("Northbay junction sources do not own the original private route.");
        RouteCatalogues98.EnsureRegistered(directory);
        if (RouteCatalogues98.DeclaredFile(NorthbayFreeDrive98.MapId, "junctionTriggerRanges") is not null &&
            source.GetProperty("externalMapNames98").TryGetProperty("junctionSourceMembers", out _))
        {
            VerifySharedJunctionLedger98(directory);
            hashes.Add("external-junction-sources/manifest.json", AssetProof);
            return true;
        }
        foreach (var document in Documents)
        {
            if (junctions.GetProperty("inputs").GetProperty(document.File).GetString() != document.Sha256 ||
                Hash(Path.Combine(directory, document.File)) != document.Sha256)
                throw new InvalidDataException("Northbay's original junction ledger differs: " + document.File);
            hashes.Add(document.File, document.Sha256);
        }
        return true;
    }

    internal static bool IsVerified(string directory)
    {
        if (!IsNorthbay(directory)) return false;
        using var map = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        return AddSourceHashes(directory, map.RootElement, new(StringComparer.Ordinal));
    }

    internal static bool OwnsSourceHashes(IReadOnlyDictionary<string, string> hashes)
        => hashes.TryGetValue("external-junction-sources/manifest.json", out var assets) && assets == AssetProof ||
            Documents.All(document => hashes.TryGetValue(document.File, out var sha) && sha == document.Sha256);

    // The old full-ledger digest also covered unrelated trackside rows. A Classic
    // rebuild can add those rows while the original junction owner remains intact.
    private static void VerifySharedJunctionLedger98(string directory)
    {
        using var proof = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "external-junction-sources", "manifest.json")));
        var root = proof.RootElement;
        if (Hash(Path.Combine(directory, "native-source", "route", "mapfile.obs")) != root.GetProperty("originalObsSha256").GetString() ||
            Hash(Path.Combine(directory, "authored_route.trk")) != root.GetProperty("originalTrackSha256").GetString())
            throw new InvalidDataException("The shared junction ledger differs from its original OBS/TRK sources.");
        using var scenery = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "source_scenery.json")));
        using var attachments = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "source_attachments.json")));
        var records = Junctions(scenery, "records");
        var mounts = Junctions(attachments, "instances");
        var owners = root.GetProperty("actors");
        if (records.Count != owners.GetArrayLength() || mounts.Count != owners.GetArrayLength())
            throw new InvalidDataException("The shared junction ledger differs from the original actor population.");
        foreach (var original in owners.EnumerateArray())
        {
            int offset = original.GetProperty("rawTagOffset").GetInt32();
            if (!records.TryGetValue(offset, out var record) || !mounts.TryGetValue(offset, out var mount) ||
                record.GetProperty("recordId").GetUInt32() != original.GetProperty("actor").GetUInt32() ||
                record.GetProperty("sourceKuid").GetString() != original.GetProperty("exactWireKuid").GetString() ||
                mount.GetProperty("sourceKuid").GetString() != original.GetProperty("exactWireKuid").GetString() ||
                mount.GetProperty("resolvedHandle").GetUInt32() != original.GetProperty("routeHandle").GetUInt32() ||
                BitConverter.SingleToUInt32Bits(mount.GetProperty("resolvedDistance").GetSingle()) != original.GetProperty("distanceBits").GetUInt32() ||
                mount.GetProperty("resolvedForward").GetBoolean() != original.GetProperty("forward").GetBoolean() ||
                !Words(record, "sourcePoseWords").SequenceEqual(Words(original, "originalPoseWords")) ||
                !Words(record, "placementIndices").SequenceEqual(Words(mount, "placementIndices")) ||
                !Floats(mount, "resolvedPosition").SequenceEqual(Floats(original, "resolvedPosition")) ||
                BitConverter.SingleToUInt32Bits(mount.GetProperty("yaw").GetSingle()) !=
                    BitConverter.SingleToUInt32Bits(original.GetProperty("resolvedYawDegrees").GetSingle()))
                throw new InvalidDataException("The shared junction mount differs from its original actor at " + offset);
        }

        static Dictionary<int, JsonElement> Junctions(JsonDocument bank, string rows) => bank.RootElement.GetProperty(rows)
            .EnumerateArray().Where(row => row.GetProperty("tag").GetString() == "bOnj")
            .ToDictionary(row => row.GetProperty("recordOffset").GetInt32());
        static IEnumerable<uint> Words(JsonElement row, string name) => row.GetProperty(name).EnumerateArray().Select(value => value.GetUInt32());
        static IEnumerable<uint> Floats(JsonElement row, string name) => row.GetProperty(name).EnumerateArray()
            .Select(value => BitConverter.SingleToUInt32Bits(value.GetSingle()));
    }

    internal static string SelectWindowSource(string assetsDirectory, string mapDirectory)
    {
        string map = Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory));
        RouteCatalogues98.EnsureRegistered(mapDirectory);
        string path = Path.Combine(assetsDirectory, "backend", NativeRouteContent111.JunctionTriggerFile(map));
        if (RouteCatalogues98.DeclaredFile(map, "junctionTriggerRanges") is not null || !IsVerified(mapDirectory)) return path;
        path = Path.Combine(assetsDirectory, "backend", WindowFile);
        if (Hash(path) != WindowSha256)
            throw new InvalidDataException("Northbay's original 109 junction windows differ.");
        return path;
    }

    private static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
