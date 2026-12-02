using System.Text.Json;

namespace TrainzLab.Engine;

public static partial class PreparedRuntimeScenes98
{
    private const int RouteLimit98 = 64;
    private const string LastAdmissionsFile98 = "last-admitted-routes.json";

    private static Dictionary<string, string> LastAdmissions98(string store)
    {
        string path = Path.Combine(store, LastAdmissionsFile98);
        try
        {
            if (!File.Exists(path)) return [];
            var active = JsonSerializer.Deserialize<Dictionary<string, string>>(ReadReceipt(path));
            if (active is null || active.Count > RouteLimit98 ||
                active.Any(pair => !IsMapId(pair.Key) || pair.Value is null || !IsSha(pair.Value)))
                throw new InvalidDataException("Invalid previous route selections.");
            return active;
        }
        catch (Exception error) when (IsDataError(error))
        {
            DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", error.Message);
            return [];
        }
    }

    private static string[] PrioritizeInputs98(IEnumerable<string> selected, IEnumerable<string> folders,
        Dictionary<string, string> previous, string store)
    {
        var inputs = selected.Order(StringComparer.Ordinal).Select(path => (Path: path, Selected: true))
            .Concat(folders.Order(StringComparer.Ordinal).Select(path => (Path: path, Selected: false))).ToArray();
        if (inputs.Length <= RouteLimit98)
            return inputs.Select(input => input.Path).ToArray();

        var published = previous.Count == 0 && !File.Exists(Path.Combine(store, LastAdmissionsFile98))
            ? LegacyPublishedAdmissions98(store) : [];
        if (previous.Count == 0 && published.Count == 0)
            return inputs.Select(input => input.Path).ToArray();

        // At capacity, both an exact old package and an updated copy of the same route
        // keep their slot. An explicit document selection takes precedence over loose copies.
        int Priority((string Path, bool Selected) input)
        {
            var (map, digest) = ReadLibraryIdentity98(Member(input.Path, ReceiptName));
            if (map is not null && previous.TryGetValue(map, out var old))
                return input.Selected ? 0 : digest == old ? 1 : 2;
            if (map is not null && published.TryGetValue(map, out var versions))
                return input.Selected ? 0 : digest is not null && versions.Contains(digest) ? 1 : 2;
            return input.Selected ? 3 : 4;
        }
        return inputs.OrderBy(Priority).Select(input => input.Path).ToArray();
    }

    // Older releases kept completed views but no admission-order journal. Only use the
    // original view markers to rank packages that are still present in today's inbox.
    private static Dictionary<string, HashSet<string>> LegacyPublishedAdmissions98(string store)
    {
        var published = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        string views = Path.Combine(store, "views");
        try
        {
            if (!Directory.Exists(views)) return published;
            UserSessionRegistry93.NoLinks(views);
            foreach (string view in Directory.EnumerateDirectories(views))
            {
                if (!IsInstalledView98(view, store)) continue;
                try
                {
                    UserSessionRegistry93.NoLinks(view);
                    using var manifest = JsonDocument.Parse(ReadReceipt(Member(view, Registry)));
                    foreach (var route in manifest.RootElement.GetProperty("maps").EnumerateArray())
                    {
                        if (route.GetProperty("id").GetString() is not { } map || !IsMapId(map)) continue;
                        if (SceneDigest(view, map) is not { } digest) continue;
                        if (!published.TryGetValue(map, out var versions))
                            published.Add(map, versions = new(StringComparer.Ordinal));
                        versions.Add(digest);
                    }
                }
                catch (Exception error) when (IsDataError(error))
                {
                    DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", error.Message);
                }
            }
        }
        catch (Exception error) when (IsDataError(error))
        {
            DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", error.Message);
        }
        return published;
    }

    private static void RememberAdmissions98(string store, Dictionary<string, string> previous,
        List<Package> admitted)
    {
        if (previous.Count == admitted.Count &&
            admitted.All(item => previous.TryGetValue(item.Map, out var digest) && digest == item.Digest))
            return;
        try
        {
            string state = JsonSerializer.Serialize(admitted.ToDictionary(item => item.Map, item => item.Digest));
            PublishSelector98(Path.Combine(store, LastAdmissionsFile98), state);
        }
        catch (Exception error) when (IsDataError(error))
        {
            // Remembering startup order is advisory. The published view is already complete.
            DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", error.Message);
        }
    }
}
