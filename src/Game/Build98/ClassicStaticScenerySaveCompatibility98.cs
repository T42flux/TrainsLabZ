using System.Text;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal static class ClassicStaticScenerySaveCompatibility98
{
    private const int ManifestBudget = 1024 * 1024;
    private const int LedgerBudget = 32 * 1024 * 1024;

    internal sealed record Proof(string Map, string ObsSha256, string PreviousLedger, string CurrentLedger)
    {
        internal bool MatchesJunctionSources(IReadOnlyDictionary<string, string> saved,
            IReadOnlyDictionary<string, string> current)
        {
            const string ledger = "source_scenery.json";
            return saved.Count == current.Count &&
                saved.GetValueOrDefault("mapfile.obs") == ObsSha256 &&
                saved.GetValueOrDefault(ledger) == PreviousLedger &&
                current.GetValueOrDefault(ledger) == CurrentLedger &&
                saved.All(member => member.Key == ledger ||
                    current.TryGetValue(member.Key, out string? hash) && hash == member.Value);
        }

        internal bool MatchesCompiledSources(SceneAssets assets, IReadOnlyDictionary<string, string> saved,
            IReadOnlyDictionary<string, string> current)
        {
            const string ledger = "source_scenery.json";
            if (assets.MapId != Map || saved.Count != current.Count ||
                saved.GetValueOrDefault(ledger) != PreviousLedger || current.GetValueOrDefault(ledger) != CurrentLedger)
                return false;
            string directory = Path.Combine(assets.AssetsDir, "maps", Map);
            var signal = NativeRouteContent111.SignalSource(Map, directory);
            string signalKey = "../../backend/" + signal.File;
            foreach (var member in saved)
            {
                if (!current.TryGetValue(member.Key, out string? hash)) return false;
                if (member.Value == hash || member.Key == ledger) continue;
                if (member.Key != signalKey || hash != signal.Sha256 || !IsSha256(member.Value))
                    return false;
                byte[] bytes = PreparedLocalVehicleStore98.Read(Path.Combine(assets.AssetsDir, "backend", signal.File),
                    LedgerBudget, signal.Sha256);
                using var catalogue = JsonDocument.Parse(bytes);
                var root = catalogue.RootElement;
                if (root.GetProperty("schema").GetString() != "original-default-signal-admission83/1" ||
                    root.GetProperty("sourceInputs").GetProperty("assets/maps/" + Map + "/" + ledger).GetString() != CurrentLedger ||
                    !ReconstructsPredecessor(bytes, CurrentLedger, PreviousLedger, member.Value))
                    return false;
            }
            return true;
        }

        internal bool MatchesScenerySounds(string map, byte[] catalogue, string savedHash)
        {
            if (map != Map || !IsSha256(savedHash)) return false;
            try
            {
                using var doc = JsonDocument.Parse(catalogue);
                var root = doc.RootElement;
                var source = root.GetProperty("mapSources").GetProperty(Map);
                return root.GetProperty("schema").GetString() == "original-placed-sound-scripts/1" &&
                    source.GetProperty("path").GetString() == "native-source/route/mapfile.obs" &&
                    source.GetProperty("sha256").GetString() == ObsSha256 &&
                    source.GetProperty("scenerySha256").GetString() == CurrentLedger &&
                    ReconstructsPredecessor(catalogue, CurrentLedger, PreviousLedger, savedHash);
            }
            catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException)
            {
                return false;
            }
        }
    }

    internal static bool TryMatch(SceneAssets assets, SnapshotIdentity saved, SnapshotIdentity current,
        string? savedManifest, string? currentManifest, out Proof? accepted)
    {
        accepted = null;
        if (savedManifest is null || currentManifest is null ||
            saved.AuthoredRouteSha256 is null || saved.AuthoredTerrainSha256 is null ||
            assets.NativeRemainingPlan93 is not null ||
            RouteCatalogues98.Find(assets.MapId) is not { } catalogues || catalogues.AssetsDir != assets.AssetsDir ||
            !catalogues.Catalogues.TryGetValue("classicScenerySupplement", out var supplement))
            return false;
        string directory = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        try
        {
            using var declaration = ReadJson(directory, supplement.File, ManifestBudget, supplement.Sha256);
            var proof = declaration.RootElement;
            if (!proof.TryGetProperty("saveResumeCompatibility", out var compatibility) ||
                compatibility.GetProperty("schema").GetString() != "trainzlab-static-scenery-save-compatibility/1" ||
                compatibility.GetProperty("currentManifestSha256").GetString() != currentManifest.ToLowerInvariant() ||
                proof.GetProperty("map").GetString() != assets.MapId ||
                proof.GetProperty("routeKuid").GetString() != current.RouteKuid ||
                proof.GetProperty("trackSha256").GetString() != current.AuthoredRouteSha256 ||
                proof.GetProperty("terrainSha256").GetString() != assets.AuthoredTerrain?.SourceSha256)
                return false;
            var predecessors = compatibility.GetProperty("predecessors").EnumerateArray();
            string savedHash = savedManifest.ToLowerInvariant();
            string? previousLedger = null;
            foreach (var predecessor in predecessors)
            {
                if (predecessor.GetProperty("manifestSha256").GetString() != savedHash) continue;
                if (previousLedger is not null) return false;
                previousLedger = predecessor.GetProperty("sourceScenerySha256").GetString();
                if (!IsSha256(previousLedger)) return false;
            }
            if (previousLedger is null) return false;

            byte[] manifest = PreparedLocalVehicleStore98.Read(Path.Combine(directory, "manifest.json"),
                ManifestBudget, currentManifest.ToLowerInvariant());
            using var currentDocument = JsonDocument.Parse(manifest);
            string? currentLedger = currentDocument.RootElement.GetProperty("externalMapNames98")
                .GetProperty("junctionSourceMembers").GetProperty("source_scenery.json").GetString();
            if (!IsSha256(currentLedger) || previousLedger == currentLedger ||
                !ReconstructsPredecessor(manifest, currentLedger!, previousLedger, savedHash))
                return false;

            string? obsHash = proof.GetProperty("obsSha256").GetString();
            if (!IsSha256(obsHash)) return false;
            byte[] obs = PreparedLocalVehicleStore98.Read(Path.Combine(directory, "native-source", "route", "mapfile.obs"),
                LedgerBudget, obsHash);
            using var previous = ReadJson(directory, "catalogues/static-scenery-save-compatibility/" + previousLedger + ".json",
                LedgerBudget, previousLedger);
            using var next = ReadJson(directory, "source_scenery.json", LedgerBudget, currentLedger);
            string? receiptHash = proof.GetProperty("receiptSha256").GetString();
            if (!IsSha256(receiptHash)) return false;
            using var receipt = ReadJson(directory, "extra-static-scenery/receipt.json", ManifestBudget, receiptHash);
            string? bankHash = receipt.RootElement.GetProperty("fileHashes").GetProperty("scenery.json").GetString();
            if (!IsSha256(bankHash)) return false;
            using var bank = ReadJson(directory, "extra-static-scenery/scenery.json", LedgerBudget, bankHash);
            if (!IsStaticAppend(assets, proof, obs, obsHash!, previous.RootElement, next.RootElement, bank.RootElement))
                return false;
            accepted = new(assets.MapId, obsHash!, previousLedger, currentLedger!);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or
            InvalidOperationException or KeyNotFoundException or ArgumentException or FormatException or OverflowException)
        {
            return false;
        }
    }

    private static bool IsStaticAppend(SceneAssets assets, JsonElement proof, byte[] obs, string obsHash,
        JsonElement previous, JsonElement current, JsonElement bank)
    {
        if (previous.GetProperty("schema").GetString() != "source-scenery/1" ||
            previous.GetProperty("sourceObsSha256").GetString() != obsHash ||
            bank.GetProperty("sourceObsSha256").GetString() != obsHash ||
            !SameFields(previous, current, "records"))
            return false;

        int first = proof.GetProperty("first").GetInt32();
        int count = proof.GetProperty("parts").GetInt32();
        int end = checked(first + count);
        if (first < 0 || count <= 0 || end > assets.Placements.Count) return false;
        int next = first;
        var models = bank.GetProperty("models");
        var owners = new Dictionary<uint, (string Kuid, int First, int Parts)>();
        foreach (var owner in bank.GetProperty("actors").EnumerateArray())
        {
            if (owner.GetArrayLength() != 11) return false;
            uint id = owner[0].GetUInt32();
            string? kuid = owner[1].GetString();
            if (kuid is null) return false;
            int parts = models.GetProperty(kuid).GetProperty("parts").GetArrayLength();
            if (parts <= 0 || !owners.TryAdd(id, (kuid, next, parts))) return false;
            next = checked(next + parts);
        }
        if (next != end) return false;

        var source = new SurveyorNativeRecords(obs, 0, 9).Records.ToDictionary(row => row.Id);
        var before = previous.GetProperty("records");
        var after = current.GetProperty("records");
        int rows = before.GetArrayLength();
        if (rows != after.GetArrayLength()) return false;
        var restored = new HashSet<int>();
        for (int index = 0; index < rows; index++)
        {
            var original = before[index];
            var updated = after[index];
            if (original.GetRawText() == updated.GetRawText()) continue;
            if (original.TryGetProperty("bank", out var scope) && scope.GetString() == "session") return false;
            uint id = original.GetProperty("recordId").GetUInt32();
            if (!source.TryGetValue(id, out var actor) || actor.Tag is not (0x6d4f424a or 0x6d6f6273) ||
                !owners.TryGetValue(id, out var owner) || actor.Asset.ToString() != owner.Kuid ||
                original.GetProperty("sourceKuid").GetString() != owner.Kuid ||
                original.GetProperty("placementIndices").GetArrayLength() != 0 ||
                original.GetProperty("runtimeSupported").GetBoolean() ||
                !updated.GetProperty("runtimeSupported").GetBoolean() ||
                !SameFields(original, updated, "placementIndices", "runtimeSupported"))
                return false;
            var indices = updated.GetProperty("placementIndices");
            if (indices.GetArrayLength() != owner.Parts) return false;
            for (int part = 0; part < indices.GetArrayLength(); part++)
                if (indices[part].GetInt32() != owner.First + part || !restored.Add(owner.First + part))
                    return false;
        }
        return restored.Count > 0 && restored.SetEquals(Enumerable.Range(end - restored.Count, restored.Count));
    }

    private static bool SameFields(JsonElement previous, JsonElement current, params string[] exclude)
    {
        var prior = previous.EnumerateObject().Where(field => !exclude.Contains(field.Name))
            .ToDictionary(field => field.Name, field => field.Value.GetRawText(), StringComparer.Ordinal);
        var next = current.EnumerateObject().Where(field => !exclude.Contains(field.Name))
            .ToDictionary(field => field.Name, field => field.Value.GetRawText(), StringComparer.Ordinal);
        return prior.Count == next.Count && prior.All(field => next.TryGetValue(field.Key, out var value) &&
            (field.Value == value || JsonNode.DeepEquals(JsonNode.Parse(field.Value), JsonNode.Parse(value))));
    }

    private static bool ReconstructsPredecessor(ReadOnlySpan<byte> bytes, string current, string previous, string expect)
    {
        byte[] needle = Encoding.ASCII.GetBytes(current);
        int position = bytes.IndexOf(needle);
        if (position < 0 || bytes[(position + needle.Length)..].IndexOf(needle) >= 0) return false;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(bytes[..position]);
        hash.AppendData(Encoding.ASCII.GetBytes(previous));
        hash.AppendData(bytes[(position + needle.Length)..]);
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant() == expect;
    }

    private static JsonDocument ReadJson(string directory, string relative, int maximum, string? expected) =>
        JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(directory, relative), maximum, expected));

    private static bool IsSha256(string? value) =>
        value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
}
