using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Additive session-sidecar contract. This is port authoring data, not a
/// claimed original Trainz save format. Existing session/save documents are untouched.</summary>
public sealed record SessionNavigationDocument93(int Version, string RouteId, string SessionId,
    SessionNavigationPoint93[] Points)
{
    private static readonly JsonSerializerOptions Options = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public void Validate(string routeId, string sessionId)
    {
        if (Version != 1 || string.IsNullOrWhiteSpace(RouteId) || string.IsNullOrWhiteSpace(SessionId) ||
            !string.Equals(RouteId, routeId, StringComparison.Ordinal) ||
            !string.Equals(SessionId, sessionId, StringComparison.Ordinal))
            throw new InvalidDataException("Navigation definitions belong to a different route/session or version.");
        SessionNavigation93.Validate(Points);
        string prefix = "session:" + SessionId + ":rule:";
        foreach (var point in Points)
        {
            if (!point.ObjectiveId.StartsWith(prefix, StringComparison.Ordinal) ||
                !int.TryParse(point.ObjectiveId[prefix.Length..], System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out int index) || index < 0)
                throw new InvalidDataException("Navigation objective is not a rule of this session.");
            if (!CanonicalTarget(point.TargetKey))
                throw new InvalidDataException("Navigation target requires a canonical route, signal or vehicle key.");
        }
    }

    public static SessionNavigationDocument93 Read(string json, string routeId, string sessionId)
    {
        var document = JsonSerializer.Deserialize<SessionNavigationDocument93>(json, Options)
            ?? throw new InvalidDataException("Navigation document is null.");
        document.Validate(routeId, sessionId);
        return document;
    }

    public string Write()
    {
        Validate(RouteId, SessionId);
        return JsonSerializer.Serialize(this, Options);
    }

    private static bool CanonicalTarget(string key)
        => (key.StartsWith("route:", StringComparison.Ordinal) && key.Length > 6) ||
           (key.StartsWith("signal:", StringComparison.Ordinal) && key.Length > 7) ||
           (key.StartsWith("vehicle:", StringComparison.Ordinal) && key.Length > 8);
}

/// <summary>Original navpoints.gsl serializes these three fields for each row.
/// ObjectiveId/Id are supplied explicitly by the binding, not inferred from distance.</summary>
public sealed record OriginalNavigationRow93(string Id, string ObjectiveId, string Trackmark, int Icon, string Text);

public static class OriginalNavigationBinding93
{
    public static SessionNavigationPoint93[] Bind(int style, IReadOnlyList<OriginalNavigationRow93> rows,
        Func<string, string> resolveExactTrackmark)
    {
        // Original entry4 offsets26..65 and95..148 respectively.
        if (style < 0 || style >= 3) throw new InvalidDataException("Original navigation style must be 0..2.");
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(resolveExactTrackmark);
        var result = new SessionNavigationPoint93[rows.Count];
        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            if (row is null || row.Icon < 0 || row.Icon >= 9 || string.IsNullOrWhiteSpace(row.Trackmark))
                throw new InvalidDataException("Original navigation row has no valid trackmark/icon.");
            result[i] = new(row.Id, row.ObjectiveId, resolveExactTrackmark(row.Trackmark),
                (SessionNavigationIcon93)row.Icon, row.Text);
        }
        SessionNavigation93.Validate(result);
        return result;
    }
}
