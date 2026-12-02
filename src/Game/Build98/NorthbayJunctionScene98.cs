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
        => Documents.All(document => hashes.TryGetValue(document.File, out var sha) && sha == document.Sha256);

    internal static string SelectWindowSource(string assetsDirectory, string mapDirectory)
    {
        string path = Path.Combine(assetsDirectory, "backend",
            NativeRouteContent111.JunctionTriggerFile(Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory))));
        if (!IsVerified(mapDirectory)) return path;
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
