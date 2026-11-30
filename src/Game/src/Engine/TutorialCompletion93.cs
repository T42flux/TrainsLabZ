using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

public static class TutorialCompletion93
{
    public const string UpdaterKuid = "447264:1010";

    public static string? VariableKey(string sourceIdentity)
    {
        if (string.IsNullOrWhiteSpace(sourceIdentity)) return null;
        string text = sourceIdentity.Trim();
        if (text.StartsWith("<kuid:", StringComparison.OrdinalIgnoreCase) && text.EndsWith('>')) text = text[6..^1];
        else if (text.StartsWith("<kuid2:", StringComparison.OrdinalIgnoreCase) && text.EndsWith('>')) text = text[7..^1];
        string[] parts = text.Split(':');
        if (parts.Length is not (2 or 3) ||
            !int.TryParse(parts[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int user) ||
            !uint.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out uint content) ||
            (parts.Length == 3 && !uint.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out _))) return null;
        string kuid = user.ToString(CultureInfo.InvariantCulture) + ":" + content.ToString(CultureInfo.InvariantCulture);
        return "variable-<kuid:" + UpdaterKuid + ">-tutorial-<kuid:" + kuid + ">-progress";
    }

    // Source TutorialMenu::IsTutorialComplete and the existing ledger's VariableKey.
    // No Register/Update/Ensure-owner calls belong in this read path.
    public static bool? ReadValues(JsonObject values, string sourceIdentity)
    {
        string? key = VariableKey(sourceIdentity);
        if (key is null || values[key] is not JsonObject row || row["value"] is not JsonValue scalar ||
            scalar.GetValueKind() != JsonValueKind.Number) return null;
        var number = JsonSerializer.SerializeToElement(scalar);
        if (!number.TryGetDouble(out double value) || !double.IsFinite(value) || !float.IsFinite((float)value)) return null;
        // Achievements.readVariable and the original GS literal are binary32.
        return (float)value > 0.999f;
    }

    public static Func<string, bool?> Snapshot(string path, IReadOnlyDictionary<string, string> sessions)
        =>SnapshotCore(path,sessions,null);
    internal static Func<string,bool?> SnapshotUser93(UserSessionProgressScope93 scope,string baseProfileKuid)
        =>SnapshotCore(scope.LedgerPath,new Dictionary<string,string>{{scope.Namespace,baseProfileKuid}},scope.Namespace);
    private static Func<string,bool?> SnapshotCore(string path,IReadOnlyDictionary<string,string> sessions,string? userNamespace)
    {
        var result = new Dictionary<string, bool?>(StringComparer.Ordinal);
        try
        {
            // The writer atomically replaces this file. DELETE sharing avoids
            // blocking that replacement; no lock file or second store is created.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var document = JsonDocument.Parse(stream, new JsonDocumentOptions { MaxDepth = 256 });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Count() != 3 ||
                !root.TryGetProperty("schema", out var schema) || schema.ValueKind != JsonValueKind.String || schema.GetString() != DirectAchievementStore83.Schema ||
                !root.TryGetProperty("kuid", out var owner) || owner.ValueKind != JsonValueKind.String || owner.GetString() != DirectAchievementStore83.Owner ||
                !root.TryGetProperty("values", out var data) || data.ValueKind != JsonValueKind.Object)
                return _ => null;
            var values = JsonNode.Parse(data.GetRawText())!.AsObject();
            foreach (var session in sessions)
                result[session.Key] = session.Key.StartsWith("user-session:",StringComparison.Ordinal)&&session.Key!=userNamespace
                    ? null : ReadValues(values, session.Value);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        { return _ => null; }
        return id => result.GetValueOrDefault(id);
    }
}
