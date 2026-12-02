using System.Text.Json;

namespace TrainzLab.Engine;

internal static class ClassicSignalAliases98
{
    internal static bool Matches(string map, JsonElement source, IReadOnlyList<JsonElement> originals)
    {
        if (RouteCatalogues98.DeclaredFormat(map, "trackDirection") != RouteCatalogues98.ClassicTrackside ||
            RouteCatalogues98.DeclaredFile(map, "signalAdmission") is null)
            return originals.Count != 0 && originals.Count == HighlandSignalRegistry98.AliasCount(map, source);

        var placements = source.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32()).ToArray();
        if (placements.Length == 0 || placements.Distinct().Count() != placements.Length || placements.Any(index => index < 0) ||
            source.GetProperty("primaryPlacementIndex").GetInt32() != placements[0]) return false;
        uint actor = source.GetProperty("recordId").GetUInt32();
        int offset = source.GetProperty("recordOffset").GetInt32();
        if (originals.Count == 1 && !originals[0].TryGetProperty("placementIndex", out _) &&
            originals[0].GetProperty("id").GetString() == FormattableString.Invariant($"native:route:{actor}"))
            return SameOriginalActor(originals[0], actor, offset);

        // Legacy exporter aliases already cover one slot each. The prepared
        // Classic exporter carries explicit slot and source identities.
        return originals.Count == placements.Length && originals.Zip(placements).All(pair =>
            SameOriginalActor(pair.First, actor, offset) && (!pair.First.TryGetProperty("placementIndex", out var index) ||
                index.GetInt32() == pair.Second));
    }

    private static bool SameOriginalActor(JsonElement row, uint actor, int offset)
    {
        return (!row.TryGetProperty("native_source_id", out var native) || native.GetUInt32() == actor) &&
            (!row.TryGetProperty("sourceRecordId", out var recorded) || recorded.GetUInt32() == actor) &&
            (!row.TryGetProperty("sourceRecordOffset", out var position) || position.GetInt32() == offset);
    }
}
