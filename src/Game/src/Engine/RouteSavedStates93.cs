namespace TrainzLab.Engine;

/// <summary>Both browser surfaces use the same physical snapshot identity.</summary>
public static class RouteSavedStates93
{
    public sealed record Entry(string Path, string Title, string? RouteId,
        double Seconds, DateTime Date, string? Error);

    public static IReadOnlyList<Entry> Read(string? stateDirectory, string? routeId = null)
    {
        string root = PlayerDataLayout98.Saves(stateDirectory);
        if (!Directory.Exists(root)) return Array.Empty<Entry>();
        var entries = new List<Entry>();
        var scan = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = true,
            MatchType = MatchType.Win32,
            AttributesToSkip = 0
        };
        foreach (string path in Directory.EnumerateFiles(root, "*.json", scan))
        {
            var doc = SnapshotStore.Load(path, out string error);
            string? map = doc?.Identity?.MapId;
            if (routeId is not null && !string.Equals(map, routeId, StringComparison.Ordinal)) continue;
            string? title = doc?.Ui?.SaveName;
            entries.Add(new(Path.GetFullPath(path), string.IsNullOrWhiteSpace(title)
                ? "game-state-snapshot" : title, map, doc?.SimClock ?? 0,
                File.GetLastWriteTime(path), doc is null ? error : null));
        }
        return entries.OrderByDescending(e => e.Date).ThenBy(e => e.Path, StringComparer.Ordinal).ToArray();
    }
}
