using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>
/// Per-route catalogue files that an imported route declares in
/// <c>maps/&lt;id&gt;/route-catalogues.json</c>. A declared catalogue replaces the
/// shared stock file for that route only, so a new route needs data rather than
/// a code change and a recompile. Routes without a declaration keep their
/// existing files, hashes and save identities. Each declared file is pinned by
/// SHA-256 in the declaration, which the importer writes after deriving the file
/// from the route's original data.
/// </summary>
public static class RouteCatalogues98
{
    public const string FileName = "route-catalogues.json";
    public const string Schema = "trainzlab-route-catalogues/1";
    /// <summary>Track direction rows read from original 2Ost Trackside records.</summary>
    public const string ClassicTrackside = "classic-2ost/1";

    /// <param name="Directory">Stock directory under the asset root that the runtime reads this kind from.</param>
    /// <param name="Depth">Number of path segments in <paramref name="Directory"/>.</param>
    /// <param name="Entry">Object holding one entry per map, or null for a whole-file catalogue.</param>
    public sealed record Kind(string Name, string Directory, int Depth, string? Entry, string? EntrySchema, bool Optional);

    /// <summary>Every per-route catalogue the runtime reads, in startup order.</summary>
    public static readonly IReadOnlyList<Kind> Kinds =
    [
        new("trackDirection", "backend", 1, "maps", "original-track-direction-assets/1", false),
        new("trackTriggerRanges", "backend", 1, "maps", "original-map-track-trigger-ranges/1", false),
        new("junctionTriggerRanges", "backend", 1, "maps", "original-map-junction-trigger-ranges/1", false),
        new("signalAdmission", "backend", 1, "instances", "original-default-signal-admission83/1", false),
        new("commodityProducts", "catalog", 1, "routes", "original-commodity-route-products/1", false),
        new("industryAttachments", "catalog", 1, null, "original-industry-attachments83/1", false),
        new("portalAttachments", "catalog", 1, null, "original-portal-attachments83/1", false),
        new("scenerySounds", "sounds/scenery", 2, "placements", "original-placed-sound-scripts/1", false),
        new("lighting", "lighting", 1, null, "simulator-lighting/1", true),
        new("lightingProfiles", "lighting", 1, null, "simulator-lighting-profiles/2", false),
        new(PreparedRouteWorldEnvironment98.Kind, "lighting", 1, null, PreparedRouteWorldEnvironment98.Schema, true),
        new("bufferSpeeds", "backend", 1, "maps", "original-route-buffer-speeds/1", true),
        new("installedTracksidePlacements", "catalog", 1, null, "trainzlab-classic-installed-trackside-placements/1", true),
        new("classicScenerySupplement", "catalog", 1, null, "trainzlab-classic-scenery-supplement/1", true),
        new("classicFixedTrackShapes", "catalog", 1, null, "trainzlab-classic-fixed-track-shapes/1", true),
        new(Assets.ClassicRoadTrafficRoute98.Catalogue, "catalog", 1, null, Assets.ClassicRoadTrafficRoute98.Schema, true),
        new("authoredSessions", "catalog", 1, "routes", "original-authored-sessions/1", true),
        new("authoredSessionPlacements", "catalog", 1, null, "original-authored-session-placements/1", true),
        new("authoredSessionPrograms", "catalog/m5", 2, null, "avd-m5-compiled-sessions/1", true),
    ];

    public sealed record Entry(string Kind, string File, string Sha256, string? Format);
    public sealed record Declaration(string AssetsDir, string Map, IReadOnlyDictionary<string, Entry> Catalogues,
        IReadOnlyDictionary<string, string> Pending);
    public sealed record Gap(string Kind, string File, string Problem);

    private sealed record Selection(string Directory, Declaration? Declaration);
    private static readonly ConcurrentDictionary<string, Selection> active = new(StringComparer.Ordinal);
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

    // Stock routes and the two imported routes with their own readers are complete by construction.
    private static readonly HashSet<string> dedicated = new(StringComparer.Ordinal)
    {
        "outback-australia", "british-midlands", "usa-city-and-country", NativeRouteContent111.BlackForest,
        NativeRouteContent111.Rosworth, NativeRouteContent111.NewRoute97f1, NorthbayFreeDrive98.MapId,
        HighlandProfile4Placement98.Map, HighlandCompoundDriver98.Map,
    };

    public static Declaration? Find(string map) => active.TryGetValue(map, out var value) ? value.Declaration : null;

    internal sealed record AuthoredProfileFiles98(string Inventory, string Placements, string Programs);

    internal static AuthoredProfileFiles98? AuthoredProfiles98(string assetsDir, string map)
    {
        string assets = Path.GetFullPath(assetsDir);
        string directory = Path.Combine(assets, "maps", map);
        var declaration = active.TryGetValue(map, out var cached) && string.Equals(directory, cached.Directory, PathComparison)
            ? cached.Declaration : Register(assets, map);
        if (declaration is null) return null;
        var entries = declaration.Catalogues;
        string? File(string kind) => entries.TryGetValue(kind, out var entry) ? Path.Combine(directory, entry.File) : null;
        string? inventory = File("authoredSessions");
        string? placements = File("authoredSessionPlacements");
        string? programs = File("authoredSessionPrograms");
        if (inventory is null && placements is null && programs is null) return null;
        if (inventory is null || placements is null || programs is null)
            throw new InvalidDataException("A route's authored profiles require their inventory, placement index and compiled programs together.");
        return new(inventory, placements, programs);
    }

    internal static void RequireAuthoredProfileMember98(string map, string relative)
    {
        if (!SafeRelative(relative) || !relative.StartsWith("maps/" + map + "/", StringComparison.Ordinal))
            throw new InvalidDataException("An imported authored profile references content outside its own route: " + relative);
    }

    /// <summary>Read and verify a route's declaration, or forget an earlier one when the route has none.
    /// AssetLoader calls this for every route it loads.</summary>
    public static Declaration? Register(string assetsDir, string map)
    {
        string assets = Path.GetFullPath(assetsDir);
        string mapDirectory = Path.Combine(assets, "maps", map);
        string path = Path.Combine(mapDirectory, FileName);
        active.TryGetValue(map, out var previous);
        try
        {
            var declaration = System.IO.File.Exists(path) ? Read(assets, map, path) : null;
            active[map] = new(mapDirectory, declaration);
            return declaration;
        }
        catch
        {
            if (previous != null && string.Equals(mapDirectory, previous.Directory, PathComparison))
                ((ICollection<KeyValuePair<string, Selection>>)active).Remove(new(map, previous));
            throw;
        }
    }

    /// <summary>Register once for callers that receive only a <c>maps/&lt;id&gt;</c> folder.</summary>
    public static void EnsureRegistered(string mapDirectory)
    {
        string full = Path.GetFullPath(Path.TrimEndingDirectorySeparator(mapDirectory));
        string? parent = Path.GetDirectoryName(full);
        if (parent is null || !string.Equals(Path.GetFileName(parent), "maps", PathComparison)) return;
        string map = Path.GetFileName(full);
        if (active.TryGetValue(map, out var previous) && string.Equals(full, previous.Directory, PathComparison))
            return;
        Register(Path.GetDirectoryName(parent)!, map);
    }

    /// <summary>The declared file for <paramref name="kind"/>, relative to that kind's stock directory,
    /// or null when the route uses the stock file.</summary>
    public static string? DeclaredFile(string map, string kind) => Resolve(map, kind)?.Relative;

    public static string? DeclaredSha(string map, string kind) => Resolve(map, kind)?.Sha256;

    public static (string File, string Sha256)? DeclaredSource(string map, string kind) =>
        Resolve(map, kind) is { } value ? (value.Relative, value.Sha256) : null;

    public static string? DeclaredFormat(string map, string kind) =>
        Find(map) is { } value && value.Catalogues.TryGetValue(kind, out var entry) ? entry.Format : null;

    /// <summary>Every catalogue gap of a route at once: missing files, changed identities, wrong schemas,
    /// missing entries for this map and entries that belong to other route files.</summary>
    public static IReadOnlyList<Gap> Check(string assetsDir, string map)
    {
        string assets = Path.GetFullPath(assetsDir);
        string mapDirectory = Path.Combine(assets, "maps", map);
        EnsureRegistered(mapDirectory);
        var declaration = Find(map);
        var gaps = new List<Gap>();
        foreach (var kind in Kinds)
        {
            if (declaration is not null && declaration.Pending.TryGetValue(kind.Name, out var reason))
            {
                gaps.Add(new(kind.Name, "", "pending: " + reason));
                continue;
            }
            (string file, string? sha) = Effective(kind.Name, map, mapDirectory, kind.Optional);
            if (kind.Optional && file.Length == 0 && sha is null) continue;
            string path = Path.GetFullPath(Path.Combine(assets, kind.Directory, file));
            string shown = Path.GetRelativePath(assets, path).Replace('\\', '/');
            if (!System.IO.File.Exists(path))
            {
                if (!kind.Optional || sha is not null) gaps.Add(new(kind.Name, shown, "file is missing"));
                continue;
            }
            byte[] raw = System.IO.File.ReadAllBytes(path);
            if (sha is not null && !string.Equals(Convert.ToHexString(SHA256.HashData(raw)), sha, StringComparison.OrdinalIgnoreCase))
            {
                gaps.Add(new(kind.Name, shown, "content differs from its pinned identity"));
                continue;
            }
            if (kind.EntrySchema is null) continue;
            try
            {
                using var document = JsonDocument.Parse(raw);
                var root = document.RootElement;
                if (!root.TryGetProperty("schema", out var schema) || schema.GetString() != kind.EntrySchema)
                {
                    gaps.Add(new(kind.Name, shown, "schema is not " + kind.EntrySchema));
                    continue;
                }
                if (kind.Entry is null) continue;
                if (!root.TryGetProperty(kind.Entry, out var entries) || entries.ValueKind != JsonValueKind.Object ||
                    !entries.TryGetProperty(map, out var entry))
                {
                    gaps.Add(new(kind.Name, shown, $"has no {kind.Entry}.{map} entry"));
                    continue;
                }
                if (entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty("inputs", out var inputs) &&
                    inputs.ValueKind == JsonValueKind.Object)
                    foreach (var input in inputs.EnumerateObject())
                    {
                        string member = Path.Combine(mapDirectory, input.Name);
                        if (!System.IO.File.Exists(member))
                            gaps.Add(new(kind.Name, shown, "route input is missing: " + input.Name));
                        else if (!string.Equals(Hash(member), input.Value.GetString(), StringComparison.OrdinalIgnoreCase))
                            gaps.Add(new(kind.Name, shown, "entry was made from a different " + input.Name));
                    }
            }
            catch (JsonException error)
            {
                gaps.Add(new(kind.Name, shown, "invalid JSON: " + error.Message));
            }
        }
        return gaps;
    }

    /// <summary>Throw one error that lists every gap, for admission checks and tools.</summary>
    public static void RequireComplete(string assetsDir, string map)
    {
        var gaps = Check(assetsDir, map);
        if (gaps.Count != 0)
            throw new InvalidDataException($"Route {map} has {gaps.Count} catalogue gap(s):\n  " +
                string.Join("\n  ", gaps.Select(gap => $"{gap.Kind}: {gap.File}: {gap.Problem}")));
    }

    /// <summary>Print every catalogue gap of an imported route when it loads, so a single run shows
    /// all of them instead of stopping at the first missing entry. Stock routes are skipped.</summary>
    public static IReadOnlyList<Gap> Report(string assetsDir, string map)
    {
        IReadOnlyList<Gap> gaps;
        try
        {
            if (!ShouldCheck(assetsDir, map)) return [];
            gaps = Check(assetsDir, map);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or
                                      JsonException or KeyNotFoundException or InvalidOperationException)
        {
            Console.WriteLine($"route-catalogues: {map}: check failed: {error.Message}");
            return [];
        }
        Console.WriteLine(gaps.Count == 0
            ? $"route-catalogues: {map}: complete"
            : $"route-catalogues: {map}: {gaps.Count} gap(s)");
        foreach (var gap in gaps)
            Console.WriteLine($"route-catalogues: {map}: {gap.Kind}: {gap.File}: {gap.Problem}");
        return gaps;
    }

    private static bool ShouldCheck(string assetsDir, string map)
    {
        if (Find(map) is not null) return true;
        if (dedicated.Contains(map)) return false;
        // Imported Classic routes name their original source route in the map manifest.
        string manifest = Path.Combine(assetsDir, "maps", map, "manifest.json");
        if (!System.IO.File.Exists(manifest)) return false;
        using var document = JsonDocument.Parse(System.IO.File.ReadAllBytes(manifest));
        return document.RootElement.ValueKind == JsonValueKind.Object &&
               document.RootElement.TryGetProperty("sourceRoute", out _);
    }

    private static (string File, string? Sha) Effective(string kind, string map, string mapDirectory, bool optional) => kind switch
    {
        "trackDirection" => NativeRouteContent111.DirectionSource(map, mapDirectory),
        "signalAdmission" => NativeRouteContent111.SignalSource(map, mapDirectory),
        "trackTriggerRanges" => (NativeRouteContent111.TrackTriggerFile(map), DeclaredSha(map, kind)),
        "junctionTriggerRanges" => (NativeRouteContent111.JunctionTriggerFile(map), DeclaredSha(map, kind)),
        "commodityProducts" => (NativeRouteContent111.CommodityFile(map), DeclaredSha(map, kind)),
        "industryAttachments" => (NativeRouteContent111.IndustryAttachmentFile922(map, false),
            NativeRouteContent111.IndustryAttachmentHash922(map, false)),
        "portalAttachments" => (NativeRouteContent111.IndustryAttachmentFile922(map, true),
            NativeRouteContent111.IndustryAttachmentHash922(map, true)),
        "scenerySounds" => (NativeRouteContent111.SceneryFile(map), DeclaredSha(map, kind)),
        "lighting" => (NativeRouteContent111.LightingFile(map), DeclaredSha(map, kind)),
        "lightingProfiles" => (NativeRouteContent111.LightingProfilesFile(map), DeclaredSha(map, kind)),
        PreparedRouteWorldEnvironment98.Kind => (DeclaredFile(map, kind) ?? "", DeclaredSha(map, kind)),
        _ when optional => (DeclaredFile(map, kind) ?? "", DeclaredSha(map, kind)),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown route catalogue kind"),
    };

    private static (string Relative, string Sha256)? Resolve(string map, string kind)
    {
        if (Find(map) is not { } declaration || !declaration.Catalogues.TryGetValue(kind, out var entry))
            return null;
        var info = Kinds.First(item => item.Name == kind);
        return (string.Concat(Enumerable.Repeat("../", info.Depth)) + "maps/" + map + "/" + entry.File, entry.Sha256);
    }

    private static Declaration Read(string assets, string map, string path)
    {
        using var document = JsonDocument.Parse(System.IO.File.ReadAllBytes(path));
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("schema", out var schema) ||
            schema.GetString() != Schema)
            throw new InvalidDataException("Unknown route catalogue declaration schema: " + path);
        if (!root.TryGetProperty("map", out var owner) || owner.GetString() != map)
            throw new InvalidDataException("The route catalogue declaration belongs to another map: " + path);
        string mapDirectory = Path.GetDirectoryName(path)!;
        var problems = new List<string>();
        var catalogues = new Dictionary<string, Entry>(StringComparer.Ordinal);
        if (root.TryGetProperty("catalogues", out var list) && list.ValueKind == JsonValueKind.Object)
            foreach (var item in list.EnumerateObject())
            {
                if (!Kinds.Any(kind => kind.Name == item.Name))
                {
                    problems.Add(item.Name + ": unknown catalogue kind");
                    continue;
                }
                string file = item.Value.TryGetProperty("file", out var f) ? f.GetString() ?? "" : "";
                string sha = item.Value.TryGetProperty("sha256", out var s) ? (s.GetString() ?? "").ToLowerInvariant() : "";
                string? format = item.Value.TryGetProperty("format", out var fmt) ? fmt.GetString() : null;
                if (!SafeRelative(file))
                {
                    problems.Add($"{item.Name}: file must be a relative path inside the route folder: {file}");
                    continue;
                }
                string full = Path.Combine(mapDirectory, file.Replace('/', Path.DirectorySeparatorChar));
                if (!System.IO.File.Exists(full))
                    problems.Add($"{item.Name}: declared file is missing: {file}");
                else if (Hash(full) != sha)
                    problems.Add($"{item.Name}: {file} differs from its declared SHA-256");
                else
                    catalogues[item.Name] = new(item.Name, file, sha, format);
            }
        var pending = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.TryGetProperty("pending", out var waiting) && waiting.ValueKind == JsonValueKind.Object)
            foreach (var item in waiting.EnumerateObject())
            {
                if (!Kinds.Any(kind => kind.Name == item.Name)) problems.Add(item.Name + ": unknown pending catalogue kind");
                else if (catalogues.ContainsKey(item.Name)) problems.Add(item.Name + ": declared both as a file and as pending");
                else pending[item.Name] = item.Value.ValueKind == JsonValueKind.String ? item.Value.GetString()! : "";
            }
        if (problems.Count != 0)
            throw new InvalidDataException($"The route catalogue declaration for {map} is invalid:\n  " +
                                           string.Join("\n  ", problems));
        return new(assets, map, catalogues, pending);
    }

    private static bool SafeRelative(string file) =>
        file.Length is > 0 and < 260 && !Path.IsPathRooted(file) && !file.Contains('\\') && !file.Contains(':') &&
        file.Split('/').All(part => part.Length != 0 && part != "." && part != "..");

    private static string Hash(string path) =>
        Convert.ToHexString(SHA256.HashData(System.IO.File.ReadAllBytes(path))).ToLowerInvariant();
}
