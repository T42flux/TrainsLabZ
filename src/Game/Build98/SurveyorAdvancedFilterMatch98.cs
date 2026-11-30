#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.IO.Compression;
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal static partial class AdvancedFilterMatcher98
{
    private readonly record struct KUID(int User, uint Item, byte? Version);
    private sealed record AssetRecord(string? Author, string? Category, string? Era, string? Keywords,
        string? Region, float? Build, bool? BuiltIn, bool? HasScriptSource);
    private sealed record Catalog(Dictionary<KUID, AssetRecord> Assets, Dictionary<KUID, KUID> Unversioned,
        Dictionary<int, (string Value, string Label)[]> Choices);

    private static readonly Lazy<Catalog> Metadata = new(Load);

    private static Catalog Load()
    {
        using var compressed = new MemoryStream(Convert.FromBase64String(Metadata98));
        using var payload = new GZipStream(compressed, CompressionMode.Decompress);
        using var document = JsonDocument.Parse(payload);
        var assets = new Dictionary<KUID, AssetRecord>();
        var choices = new Dictionary<int, SortedSet<string>>
        {
            [3] = new(StringComparer.OrdinalIgnoreCase),
            [6] = new(StringComparer.OrdinalIgnoreCase),
            [19] = new(StringComparer.OrdinalIgnoreCase),
        };
        foreach (var property in document.RootElement.EnumerateObject())
        {
            if (ParseKuid(property.Name) is not { } key) throw new InvalidDataException("Invalid installed Surveyor asset identity.");
            var row = property.Value;
            string? Text(string id) => row.TryGetProperty(id, out var value) ? value.GetString() : null;
            bool? Boolean(string id) => row.TryGetProperty(id, out var value) ? value.GetBoolean() : null;
            float? build = row.TryGetProperty("20", out var buildValue) ? buildValue.GetSingle() : null;
            assets.Add(key, new AssetRecord(Text("1"), Text("3"), Text("6"), Text("11"), Text("19"), build,
                Boolean("2"), Boolean("21")));
            foreach (var pair in choices)
                if (Text(pair.Key.ToString(CultureInfo.InvariantCulture)) is { } text)
                    pair.Value.UnionWith(SplitTags(text));
        }
        var unversioned = assets.GroupBy(pair => pair.Key with { Version = null })
            .Where(group => group.Count() == 1).ToDictionary(group => group.Key, group => group.Single().Key);
        return new Catalog(assets, unversioned,
            choices.ToDictionary(pair => pair.Key, pair => pair.Value.Select(value => (value, value)).ToArray()));
    }

    internal static IReadOnlyList<(string Value, string Label)> Choices(int type) =>
        type is 3 or 6 or 19 ? Metadata.Value.Choices[type] : Array.Empty<(string, string)>();

    internal static bool Supported(int type) => type is 0 or 1 or 2 or 3 or 6 or 11 or 14 or 19 or 20 or 21 or 23 or 24 or 25;

    internal static bool Matches(string key, string name, IReadOnlyList<SurveyorEditorDesktop.AdvancedCriterion98> rows)
    {
        if (rows.Count == 0) return true;
        KUID? asset = ParseKuid(key);
        AssetRecord? metadata = null;
        if (asset is { } id && rows.Any(row => row.Type is 0 or 1 or 2 or 3 or 6 or 11 or 19 or 20 or 21))
        {
            var catalog = Metadata.Value;
            if (!id.Version.HasValue && catalog.Unversioned.TryGetValue(id, out var exact)) asset = id = exact;
            catalog.Assets.TryGetValue(id, out metadata);
        }

        // Original mobile Apply builds an AND of OR groups of AND clauses.
        // The AND NOT token negates the next clause, preserving unknown values.
        bool? all = true, group = false, clause = true;
        bool haveGroup = false, haveClause = false, negate = false;
        void EndClause()
        {
            if (haveClause)
            {
                group |= negate ? !clause : clause;
                haveGroup = true;
            }
            clause = true;
            haveClause = false;
            negate = false;
        }
        void EndGroup()
        {
            EndClause();
            if (haveGroup) all &= group;
            group = false;
            haveGroup = false;
        }
        foreach (var row in rows)
        {
            if (row.Type is 23 or 24)
            {
                EndGroup();
                negate = row.Type == 24;
            }
            else if (row.Type == 25) EndClause();
            else if (Supported(row.Type) && !string.IsNullOrWhiteSpace(row.Value))
            {
                clause &= Match(row.Type, row.Value.Trim(), asset, name, metadata);
                haveClause = true;
            }
        }
        EndGroup();
        return all == true;
    }

    private static bool? Match(int type, string value, KUID? asset, string name, AssetRecord? metadata) => type switch
    {
        0 => MatchKuid(asset, ParseKuid(value)),
        1 when value.StartsWith('#') => int.TryParse(value.AsSpan(1), NumberStyles.Integer, CultureInfo.InvariantCulture, out int user) &&
            asset is { } id && id.User == user,
        1 => ContainsText(metadata?.Author, value),
        2 => MatchBoolean(metadata?.BuiltIn, value),
        3 => ContainsTag(metadata?.Category, value),
        6 => ContainsTag(metadata?.Era, value),
        11 => MatchKeywords(metadata?.Keywords, value),
        14 => ContainsText(name, value),
        19 => ContainsTag(metadata?.Region, value),
        20 => MatchBuild(metadata?.Build, value),
        21 => MatchBoolean(metadata?.HasScriptSource, value),
        _ => null,
    };

    private static bool? ContainsText(string? field, string query) => field?.Contains(query, StringComparison.OrdinalIgnoreCase);
    private static bool? ContainsTag(string? field, string query) => field is null ? null :
        SplitTags(field).Contains(query, StringComparer.OrdinalIgnoreCase);
    private static string[] SplitTags(string text) => text.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    private static bool? MatchBoolean(bool? field, string query) => query switch { "1" => field, "0" => !field, _ => null };

    private static bool? MatchKuid(KUID? asset, KUID? sought)
    {
        if (sought is not { } query) return false;
        if (asset is not { } id) return null;
        if (query.User != id.User || query.Item != id.Item) return false;
        return query.Version is null ? true : id.Version is null ? null : query.Version == id.Version;
    }

    private static bool? MatchKeywords(string? field, string query)
    {
        if (field is null) return null;
        // The original indexed list comparator 0x7ff0c0 joins tokens by ';'
        // within a choice and alternatives by '|'. A tag is a complete token.
        var tokens = SplitTags(field);
        var alternatives = query.Split('|');
        int count = alternatives.Length - (query.EndsWith('|') ? 1 : 0);
        for (int index = 0; index < count; index++)
            if (!alternatives[index].StartsWith(';') && alternatives[index].Split(';', StringSplitOptions.RemoveEmptyEntries)
                .All(token => tokens.Contains(token, StringComparer.Ordinal))) return true;
        return false;
    }

    private static bool? MatchBuild(float? build, string query)
    {
        if (build is not float actual ||
            !double.TryParse(query, NumberStyles.Float, CultureInfo.InvariantCulture, out double requested) ||
            !double.IsFinite(requested)) return null;
        // These are separate original conversions at 0x794ea4 and 0x79aa80.
        float minimum = (float)(requested * 100d) + .01f;
        return minimum >= int.MinValue && minimum < 2147483648f ? (int)(actual * 100f + .1f) >= (int)minimum : null;
    }

    private static KUID? ParseKuid(string text)
    {
        ReadOnlySpan<char> value = text.AsSpan().Trim();
        if (value.StartsWith("<") && value.EndsWith(">")) value = value[1..^1].Trim();
        if (value.StartsWith("kuid2", StringComparison.OrdinalIgnoreCase)) value = value[5..].TrimStart(':').Trim();
        else if (value.StartsWith("kuid", StringComparison.OrdinalIgnoreCase)) value = value[4..].TrimStart(':').Trim();
        Span<Range> fields = stackalloc Range[4];
        int count = value.SplitAny(fields, " :", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (count is < 2 or > 3 || !int.TryParse(value[fields[0]], NumberStyles.Integer, CultureInfo.InvariantCulture, out int user) ||
            !uint.TryParse(value[fields[1]], NumberStyles.None, CultureInfo.InvariantCulture, out uint item)) return null;
        if (count == 2) return new KUID(user, item, null);
        if (!byte.TryParse(value[fields[2]], NumberStyles.None, CultureInfo.InvariantCulture, out byte version) || version > 127) return null;
        return new KUID(user, item, version == 127 ? (byte)0 : version);
    }
}

public sealed partial class SurveyorEditorDesktop
{
    partial void MatchAdvancedFilter98(string key, string name, IReadOnlyList<AdvancedCriterion98> rows, ref bool accepted)
        => accepted &= AdvancedFilterMatcher98.Matches(key, name, rows);

    partial void ReadAdvancedFilterChoices98(int type, ref IReadOnlyList<(string Value, string Label)> choices)
    {
        if (AdvancedFilterMatcher98.Choices(type) is { Count: > 0 } supported) choices = supported;
    }

    partial void ReadAdvancedFilterSupport98(int type, ref bool supported) => supported = AdvancedFilterMatcher98.Supported(type);
}
#endif
