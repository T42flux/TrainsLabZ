using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class PreparedRuntimeScenes98
{
    public const string ReceiptName = "scene.json";
    private const string Registry = "manifest.json";
    private const string Schema = "trainzlab-prepared-runtime-scene/1";
    internal const string Origin = "prepared-runtime-origin98.json";
    private const int ReceiptLimit = 8 * 1024 * 1024;
    private const long MemberLimit = 2L * 1024 * 1024 * 1024;
    private sealed record Package(string Folder, string Map, string Kuid, string Digest,
        Dictionary<string, string> Files, string[] Editors, string? SourceRegistry, HashSet<string> Companions);

    private static string Inbox(string? state) => Path.Combine(PlayerDataLayout98.Editing(state), "kuid-inbox", "prepared-scenes");

    public static bool TryQueueFolder(string state, Stream receipt, Func<string, Stream?> openMember,
        CancellationToken cancellation) =>
        TryQueueMembers(state, receipt, openMember, null, cancellation);

    public static bool TryQueueArchive(string state, string filename, CancellationToken cancellation)
        => TryQueueArchive(state, filename, cancellation, windowsPending: null);

    private static bool TryQueueArchive(string? state, string filename, CancellationToken cancellation, string? windowsPending)
    {
        cancellation.ThrowIfCancellationRequested();
        UserSessionRegistry93.NoLinks(filename);
        var sharing = windowsPending is null ? FileShare.Read : FileShare.Read | FileShare.Delete;
        using var stream = new FileStream(filename, FileMode.Open, FileAccess.Read, sharing);
        if (stream.Length > LocalKuidPackage98.MaximumArchiveBytes)
            throw new InvalidDataException("The prepared scene ZIP exceeds the import archive limit.");
        System.IO.Compression.ZipArchive? archive = null;
        System.IO.Compression.ZipArchiveEntry? receipt;
        try
        {
            archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read, leaveOpen: true);
            receipt = archive.GetEntry(ReceiptName);
        }
        catch (InvalidDataException)
        {
            archive?.Dispose();
            return false;
        }
        using (archive)
        {
            if (receipt is null) return false;
            if (archive.Entries.Count > 25_001)
                throw new InvalidDataException("The prepared scene ZIP has too many members.");
            var entries = new Dictionary<string, System.IO.Compression.ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            long expandedBytes = 0;
            foreach (var entry in archive.Entries)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!entries.TryAdd(entry.FullName, entry))
                    throw new InvalidDataException("Duplicate prepared scene ZIP member: " + entry.FullName);
                if (entry.Length > MemberLimit - expandedBytes)
                    throw new InvalidDataException("The prepared scene ZIP exceeds the expanded-byte limit.");
                expandedBytes += entry.Length;
            }
            using var manifest = receipt.Open();
            bool queued = TryQueueMembers(state, manifest, member => entries.GetValueOrDefault(member)?.Open(),
                entries.Keys, cancellation, windowsPending);
            if (queued && windowsPending is not null)
            {
                string original = Member(windowsPending, WindowsOriginal98);
                Directory.CreateDirectory(original);
                stream.Position = 0;
                string digest = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
                PublishSelector98(Member(windowsPending, WindowsOriginalDigest98), digest);
                File.Move(filename, Path.Combine(original, Path.GetFileName(filename)));
            }
            return queued;
        }
    }

    private static bool TryQueueMembers(string? state, Stream receipt, Func<string, Stream?> openMember,
        IReadOnlyCollection<string>? archiveMembers, CancellationToken cancellation, string? windowsPending = null)
    {
        byte[] bytes;
        using (var data = new MemoryStream())
        {
            CopyBounded(receipt, data, ReceiptLimit, cancellation);
            bytes = data.ToArray();
        }
        using var doc = JsonDocument.Parse(bytes);
        var root = doc.RootElement;
        if (!root.TryGetProperty("schema", out var schema) || schema.GetString() != Schema) return false;
        var files = root.GetProperty("files").EnumerateObject().Take(25_001).ToArray();
        if (files.Length > 25_000) throw new InvalidDataException("Too many prepared scene files.");
        if (archiveMembers is not null &&
            !files.Select(file => file.Name).Append(ReceiptName).ToHashSet(StringComparer.Ordinal).SetEquals(archiveMembers))
            throw new InvalidDataException("The prepared scene ZIP differs from its declared member set.");
        string inbox = Inbox(state);
        string digest = Hash(bytes);
        string target = windowsPending ?? Path.Combine(inbox, ".queued", digest);
        UserSessionRegistry93.NoLinks(target);
        bool inputVerified = false;
        if (!Directory.Exists(target))
        {
            try
            {
                Publish(target, pending =>
                {
                    long written = archiveMembers is null ? 0 : bytes.LongLength;
                    foreach (var file in files)
                    {
                        string path = Member(pending, file.Name);
                        if (file.Name.Equals(ReceiptName, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("The scene receipt cannot list itself.");
                        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                        using var source = openMember(file.Name) ?? throw new InvalidDataException("Missing prepared scene member: " + file.Name);
                        using (var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            CopyBounded(source, destination, archiveMembers is null ? MemberLimit : MemberLimit - written, cancellation);
                            written += destination.Length;
                        }
                        if (HashFile(path) != file.Value.GetString())
                            throw new InvalidDataException("Prepared scene file differs from its receipt: " + file.Name);
                    }
                    File.WriteAllBytes(Member(pending, ReceiptName), bytes);
                    _ = ReadPackage(pending);
                    cancellation.ThrowIfCancellationRequested();
                    inputVerified = true;
                });
            }
            catch (IOException) when (inputVerified && Directory.Exists(target)) { }
        }
        var queued = ReadPackage(target);
        if (queued.Digest != digest || queued.Files.Any(file => HashFile(Member(target, file.Key)) != file.Value))
            throw new InvalidDataException("Queued prepared scene differs from its original receipt.");
        if (!inputVerified)
        {
            // An explicit selection must authenticate its own bytes before it can reactivate the cache.
            long remaining = archiveMembers is null ? MemberLimit : MemberLimit - bytes.LongLength;
            foreach (var file in queued.Files)
            {
                cancellation.ThrowIfCancellationRequested();
                long limit = Math.Min(remaining, new FileInfo(Member(target, file.Key)).Length);
                using var input = openMember(file.Key) ?? throw new InvalidDataException("Missing prepared scene member: " + file.Key);
                using var hash = SHA256.Create();
                using var sink = new CryptoStream(Stream.Null, hash, CryptoStreamMode.Write);
                long count = CopyBounded(input, sink, limit, cancellation);
                sink.FlushFinalBlock();
                if (!Convert.ToHexString(hash.Hash!).Equals(file.Value, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Prepared scene file differs from its receipt: " + file.Key);
                if (archiveMembers is not null) remaining -= count;
            }
        }
        cancellation.ThrowIfCancellationRequested();
        if (windowsPending is not null) return true;
        using var gate = OpenStartupLock98(Store98(state), cancellation);
        string withdrawal = Withdrawal98(inbox, queued.Map, digest);
        UserSessionRegistry93.NoLinks(withdrawal);
        PublishSelector98(Member(inbox, ".active/" + queued.Map), digest);
        if (File.Exists(withdrawal)) File.Delete(withdrawal);
        return true;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> ResolvedViews98 =
        new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    internal static bool OwnsResolvedView98(string state, string assets)
    {
        string candidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(assets));
        string store = Path.GetFullPath(Store98(state));
        return ResolvedViews98.TryGetValue(candidate, out string? owner) &&
            string.Equals(owner, store, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    public static string Resolve(string stock, string? state)
    {
        if (!OperatingSystem.IsWindows() && !OperatingSystem.IsAndroid()) return stock;
        string inbox = Inbox(state);
        if (!Directory.Exists(inbox) &&
            (!OperatingSystem.IsWindows() || !Directory.Exists(Path.GetDirectoryName(inbox)))) return stock;
        try
        {
            UserSessionRegistry93.NoLinks(inbox);
            string store = Store98(state);
            using var gate = OpenStartupLock98(store);
            if (OperatingSystem.IsWindows()) ImportWindowsSceneArchives98(state, inbox);
            string view = ResolveLocked(stock, inbox, store);
            string fullView = Path.TrimEndingDirectorySeparator(Path.GetFullPath(view));
            if (!string.Equals(fullView, Path.TrimEndingDirectorySeparator(Path.GetFullPath(stock)),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                ResolvedViews98[fullView] = Path.GetFullPath(store);
            return view;
        }
        catch (Exception error) when (IsDataError(error))
        {
            DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", error.Message);
            return stock;
        }
    }

    internal static bool IsWindowsSceneDrop98(string folder)
    {
        string receipt = Path.Combine(folder, ReceiptName);
        if (!File.Exists(receipt)) return false;
        try
        {
            using var doc = JsonDocument.Parse(ReadReceipt(receipt));
            return doc.RootElement.TryGetProperty("schema", out var schema) && schema.GetString() == Schema;
        }
        catch (Exception error) when (IsDataError(error))
        {
            // The scene receiver reports malformed input. Keep it away from the ordinary asset receiver.
            return true;
        }
    }

    private static IEnumerable<string> LooseSceneFolders98(string inbox)
    {
        if (Directory.Exists(inbox))
            foreach (string folder in Directory.EnumerateDirectories(inbox))
                if (!Path.GetFileName(folder).StartsWith('.')) yield return folder;

        string? parent = Path.GetDirectoryName(inbox);
        if (!OperatingSystem.IsWindows() || !Directory.Exists(parent)) yield break;
        foreach (string folder in Directory.EnumerateDirectories(parent))
            if (!Path.GetFileName(folder).StartsWith('.') &&
                !folder.Equals(inbox, StringComparison.OrdinalIgnoreCase) && IsWindowsSceneDrop98(folder))
                yield return folder;
    }

    private static string ResolveLocked(string stock, string inbox, string store)
    {
        var withdrawals = ApplyLibraryRemovals98(inbox);
        var previous = LastAdmissions98(store);
        var sources = PrioritizeInputs98(SelectedFolders(inbox), LooseSceneFolders98(inbox), previous, store);
        if (sources.Length == 0)
        {
            RememberAdmissions98(store, previous, []);
            return stock;
        }
        stock = Path.TrimEndingDirectorySeparator(Path.GetFullPath(stock));
        if (UserSessionRegistry93.Within(stock, store))
            throw new InvalidDataException("Prepared runtime scene storage must be outside installed assets.");
        UserSessionRegistry93.NoLinks(stock);
        string rootPath = Path.Combine(stock, Registry);
        var manifest = JsonNode.Parse(ReadReceipt(rootPath))!.AsObject();
        var routes = manifest["maps"]!.AsArray();
        var mapIds = routes.Select(row => row!["id"]!.GetValue<string>()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var kuids = StockRouteKuids(stock, routes);
        var packages = new List<Package>();
        var overlay = new Dictionary<string, (string Source, string Digest)>(StringComparer.OrdinalIgnoreCase);
        var edits = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        foreach (string source in sources)
        {
            if (packages.Count == RouteLimit98)
            {
                DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene",
                    "64 prepared routes are active. Further inbox entries are deferred until a slot is available.");
                break;
            }
            try
            {
                var package = ReadPackage(source);
                if (withdrawals.Contains((package.Map, package.Digest)) ||
                    packages.Any(previous => previous.Digest == package.Digest)) continue;
                if (mapIds.Contains(package.Map) || kuids.Contains(package.Kuid) || Directory.Exists(Path.Combine(stock, "maps", package.Map)))
                    throw new InvalidDataException("This route ID or KUID is already admitted.");
                CheckCollisions(stock, overlay, package);
                string installed = Path.Combine(store, "packages", package.Digest);
                PublishPackage(package, installed, store);
                package = package with { Folder = installed };
                var descriptors = ReadEditors(package);
                QueueCompanions98(inbox, package);
                foreach (var file in package.Files)
                {
                    if (!package.Companions.Contains(file.Key) && !File.Exists(Member(stock, file.Key)) && !descriptors.ContainsKey(file.Key))
                        overlay.TryAdd(file.Key, (Member(installed, file.Key), file.Value));
                }
                foreach (var descriptor in descriptors) edits.Add(descriptor.Key, descriptor.Value);
                packages.Add(package);
                mapIds.Add(package.Map);
                kuids.Add(package.Kuid);
                routes.Add(new JsonObject { ["id"] = package.Map, ["path"] = $"maps/{package.Map}/{Registry}" });
            }
            catch (Exception error) when (IsDataError(error))
            {
                DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", Path.GetFileName(source) + ": " + error.Message);
            }
        }
        if (packages.Count == 0)
        {
            RememberAdmissions98(store, previous, packages);
            return stock;
        }

        var members = StockMembers(stock).OrderBy(file => file.Relative, StringComparer.Ordinal).ToArray();
        var stamp = new StringBuilder(stock).Append('\n');
        foreach (var file in members)
            stamp.Append(file.Relative).Append('\t').Append(file.Info.Length).Append('\t').Append(file.Info.LastWriteTimeUtc.Ticks).Append('\n');
        stamp.Append(HashFile(rootPath)).Append('\n');
        foreach (var package in packages) stamp.Append(package.Digest).Append('\n');
        string target = Path.Combine(store, "views", Hash(Encoding.UTF8.GetBytes(stamp.ToString())));
        string json = manifest.ToJsonString();
        string registryDigest = Hash(Encoding.UTF8.GetBytes(json));
        var reboundEditors = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        foreach (var descriptor in edits)
        {
            var pin = descriptor.Value["files"]!.AsArray().Single(row => row!["path"]!.GetValue<string>() == Registry)!;
            pin["sha256"] = registryDigest;
            reboundEditors.Add(descriptor.Key, Encoding.UTF8.GetBytes(descriptor.Value.ToJsonString()));
        }
        if (!Directory.Exists(target))
        {
            Publish(target, pending =>
            {
                var directories = new HashSet<string>(StringComparer.Ordinal) { pending };
                string ViewMember(string relative)
                {
                    string destination = Member(pending, relative);
                    string parent = Path.GetDirectoryName(destination)!;
                    if (directories.Add(parent)) Directory.CreateDirectory(parent);
                    return destination;
                }

                var stockLinks = members
                    .Where(file => !file.Relative.Equals(Registry, StringComparison.OrdinalIgnoreCase))
                    .Select(file => (Source: file.Info.FullName, Target: ViewMember(file.Relative)));
                bool sameDrive = OperatingSystem.IsWindows() && members.Length >= 256 &&
                    string.Equals(Path.GetPathRoot(stock), Path.GetPathRoot(pending), StringComparison.OrdinalIgnoreCase);
                LinkStockMembers(stockLinks, store, sameDrive ? Math.Min(4, Environment.ProcessorCount) : 1);
                foreach (var file in overlay)
                    LinkOrCopy(file.Value.Source, ViewMember(file.Key), store);
                File.WriteAllText(Member(pending, Registry), json);
                foreach (var descriptor in reboundEditors)
                    File.WriteAllBytes(ViewMember(descriptor.Key), descriptor.Value);
                foreach (var package in packages)
                    File.WriteAllText(Member(pending, $"maps/{package.Map}/{Origin}"), package.Digest);
            });
        }
        UserSessionRegistry93.NoLinks(target);
        if (HashFile(Member(target, Registry)) != registryDigest || packages.Any(package =>
            SceneDigest(target, package.Map) != package.Digest) ||
            overlay.Any(file => HashFile(Member(target, file.Key)) != file.Value.Digest) ||
            reboundEditors.Any(file => HashFile(Member(target, file.Key)) != Hash(file.Value)))
            throw new InvalidDataException("The prepared scene view differs from its release inputs.");
        RememberAdmissions98(store, previous, packages);
        return target;
    }

    private static IEnumerable<string> SelectedFolders(string inbox)
    {
        string selections = Path.Combine(inbox, ".active");
        if (!Directory.Exists(selections)) yield break;
        UserSessionRegistry93.NoLinks(selections);
        foreach (string path in Directory.EnumerateFiles(selections))
        {
            string map = Path.GetFileName(path);
            if (!IsMapId(map)) continue;
            string? selected = null;
            try
            {
                string digest = Encoding.UTF8.GetString(ReadReceipt(path));
                if (!IsSha(digest)) throw new InvalidDataException("Invalid queued scene identity.");
                string folder = Path.Combine(inbox, ".queued", digest);
                var package = ReadPackage(folder);
                if (package.Digest != digest || package.Map != map)
                    throw new InvalidDataException("Queued scene selection differs from its package.");
                selected = folder;
            }
            catch (Exception error) when (IsDataError(error))
            {
                DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", map + ": " + error.Message);
            }
            if (selected is not null) yield return selected;
        }
    }

    internal static string? SceneDigest(string assets, string map)
    {
        string path = Path.Combine(assets, "maps", map, Origin);
        if (!File.Exists(path)) return null;
        UserSessionRegistry93.NoLinks(path);
        if (new FileInfo(path).Length != 64) throw new InvalidDataException("Invalid prepared scene source identity.");
        string digest = File.ReadAllText(path);
        if (!IsSha(digest)) throw new InvalidDataException("Invalid prepared scene source identity.");
        return digest;
    }

    private static Package ReadPackage(string folder)
    {
        UserSessionRegistry93.NoLinks(folder);
        byte[] receipt = ReadReceipt(Member(folder, ReceiptName));
        using var doc = JsonDocument.Parse(receipt);
        var row = doc.RootElement;
        if (row.GetProperty("schema").GetString() != Schema)
            throw new InvalidDataException("Unknown prepared runtime scene format.");
        string map = row.GetProperty("map").GetString()!;
        if (!IsMapId(map))
            throw new InvalidDataException("Invalid prepared map name.");
        string kuid = AssetLoader.ImportedContentKey98(row.GetProperty("routeKuid").GetString()).ToString();
        string prefix = $"maps/{map}/";
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in row.GetProperty("files").EnumerateObject())
        {
            _ = Member(folder, file.Name);
            string digest = file.Value.GetString()!;
            if (!IsSha(digest) || files.Count >= 25_000 || !files.TryAdd(file.Name, digest) ||
                (!file.Name.StartsWith(prefix, StringComparison.Ordinal) && !OwnedSidecar(file.Name)) ||
                file.Name.Equals(prefix + Origin, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Invalid or unowned prepared scene file: " + file.Name);
        }
        if (!files.ContainsKey(prefix + Registry) || !files.ContainsKey(prefix + "route-catalogues.json"))
            throw new InvalidDataException("Prepared scene needs a renderer manifest and declared route catalogues.");
        using var mapDoc = JsonDocument.Parse(ReadReceipt(Member(folder, prefix + Registry)));
        var mapRoot = mapDoc.RootElement;
        if (mapRoot.GetProperty("id").GetString() != map || mapRoot.GetProperty("sourceRoute").GetProperty("kuid").GetString() != kuid)
            throw new InvalidDataException("Prepared scene manifest and source KUID do not match.");
        void CheckRendererFile(JsonElement row, string name, bool required)
        {
            if (!row.TryGetProperty(name, out var reference) && !required) return;
            if (reference.ValueKind != JsonValueKind.String)
                throw new InvalidDataException("Prepared renderer field is missing or invalid: " + name);
            string path = prefix + reference.GetString();
            _ = Member(folder, path);
            if (!files.ContainsKey(path)) throw new InvalidDataException("Prepared renderer member is not sealed: " + path);
        }
        foreach (string name in new[] { "terrain", "track", "scenery", "consists" })
            CheckRendererFile(mapRoot, name, required: true);
        foreach (string name in new[] { "roads", "fences", "wires", "trees", "other", "bridges2", "bridges", "portals", "linkHandles" })
            CheckRendererFile(mapRoot, name, required: false);
        foreach (var splineClass in mapRoot.GetProperty("splineClasses").EnumerateObject())
            CheckRendererFile(splineClass.Value, "stylesFile", required: true);
        using var catalogue = JsonDocument.Parse(ReadReceipt(Member(folder, prefix + "route-catalogues.json")));
        var declaration = catalogue.RootElement;
        if (declaration.GetProperty("schema").GetString() != "trainzlab-route-catalogues/1" || declaration.GetProperty("map").GetString() != map)
            throw new InvalidDataException("Prepared catalogue declares another map.");
        foreach (var item in declaration.GetProperty("catalogues").EnumerateObject())
        {
            string file = prefix + item.Value.GetProperty("file").GetString();
            if (!files.TryGetValue(file, out string? digest) || digest != item.Value.GetProperty("sha256").GetString())
                throw new InvalidDataException("Prepared route catalogue is not sealed by the package: " + file);
        }
        string[] editors = row.TryGetProperty("editors", out var editorRows)
            ? editorRows.EnumerateArray().Select(item => item.GetString()!).ToArray() : [];
        string? sourceRegistry = row.TryGetProperty("sourceRegistrySha256", out var sourceRow) ? sourceRow.GetString() : null;
        if (editors.Length > 64 || editors.Distinct(StringComparer.OrdinalIgnoreCase).Count() != editors.Length ||
            editors.Any(file => !file.StartsWith(prefix, StringComparison.Ordinal) || !files.ContainsKey(file) ||
                file.Equals(prefix + Registry, StringComparison.OrdinalIgnoreCase)) ||
            (editors.Length != 0 && !IsSha(sourceRegistry)))
            throw new InvalidDataException("Prepared editor descriptors lack their source registry binding.");
        return new(folder, map, kuid, Hash(receipt), files, editors, sourceRegistry, CompanionMembers98(row, prefix, files));
    }

    private static bool OwnedSidecar(string file) => file.StartsWith("backend/", StringComparison.Ordinal) && file.EndsWith(".json", StringComparison.Ordinal) ||
        file.StartsWith("catalog/", StringComparison.Ordinal) && file.EndsWith(".json", StringComparison.Ordinal) ||
        file.StartsWith("sounds/scenery/", StringComparison.Ordinal) &&
            (file.EndsWith(".json", StringComparison.Ordinal) || file.EndsWith(".wav", StringComparison.Ordinal));

    private static Dictionary<string, JsonObject> ReadEditors(Package package)
    {
        var result = new Dictionary<string, JsonObject>(StringComparer.OrdinalIgnoreCase);
        foreach (string file in package.Editors)
        {
            var document = JsonNode.Parse(ReadReceipt(Member(package.Folder, file)))!.AsObject();
            if (document["schema"]!.GetValue<string>() != "trainslabz-surveyor-content/1" ||
                document["mapId"]!.GetValue<string>() != package.Map ||
                document["files"]!.AsArray().Count(row => row!["path"]!.GetValue<string>() == Registry &&
                    row["sha256"]!.GetValue<string>() == package.SourceRegistry) != 1)
                throw new InvalidDataException("Prepared editor descriptor has a different map or registry binding.");
            result.Add(file, document);
        }
        return result;
    }

    private static void CheckCollisions(string stock, Dictionary<string, (string Source, string Digest)> overlay, Package package)
    {
        foreach (var file in package.Files)
        {
            string existing = Member(stock, file.Key);
            if (Directory.Exists(existing) || (File.Exists(existing) && HashFile(existing) != file.Value) ||
                (overlay.TryGetValue(file.Key, out var entry) && entry.Digest != file.Value))
                throw new InvalidDataException("Prepared scene collides with existing assets: " + file.Key);
            int slash = file.Key.LastIndexOf('/');
            while (slash >= 0)
            {
                string parent = file.Key[..slash];
                if (File.Exists(Member(stock, parent)) || package.Files.ContainsKey(parent) || overlay.ContainsKey(parent))
                    throw new InvalidDataException("Prepared scene file has a conflicting parent: " + file.Key);
                slash = parent.LastIndexOf('/');
            }
        }
    }

    private static void PublishPackage(Package package, string installed, string store)
    {
        if (!Directory.Exists(installed))
        {
            Publish(installed, pending =>
            {
                foreach (var file in package.Files)
                {
                    string source = Member(package.Folder, file.Key);
                    UserSessionRegistry93.NoLinks(source);
                    var info = new FileInfo(source);
                    if (!info.Exists || info.Length > MemberLimit) throw new InvalidDataException("Missing or oversized scene member: " + file.Key);
                    string destination = Member(pending, file.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    if (OperatingSystem.IsAndroid()) LinkOrCopy(source, destination, store);
                    else File.Copy(source, destination);
                    if (HashFile(destination) != file.Value) throw new InvalidDataException("Prepared scene file differs from its receipt: " + file.Key);
                }
                File.Copy(Member(package.Folder, ReceiptName), Member(pending, ReceiptName));
                if (HashFile(Member(pending, ReceiptName)) != package.Digest) throw new InvalidDataException("Prepared scene receipt changed during import.");
            });
        }
        UserSessionRegistry93.NoLinks(installed);
        if (HashFile(Member(installed, ReceiptName)) != package.Digest || package.Files.Any(file => HashFile(Member(installed, file.Key)) != file.Value))
            throw new InvalidDataException("Stored prepared runtime scene no longer matches its receipt.");
    }

    private static void Publish(string target, Action<string> build)
    {
        string parent = Path.GetDirectoryName(target)!;
        UserSessionRegistry93.NoLinks(parent);
        Directory.CreateDirectory(parent);
        string pending = Path.Combine(parent, ".pending-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(pending);
        try { build(pending); Directory.Move(pending, target); }
        finally { if (Directory.Exists(pending)) Directory.Delete(pending, recursive: true); }
    }

    private static HashSet<string> StockRouteKuids(string stock, JsonArray routes)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in routes)
        {
            string path = Member(stock, entry!["path"]!.GetValue<string>());
            if (!File.Exists(path)) continue;
            using var doc = JsonDocument.Parse(ReadReceipt(path));
            if (!doc.RootElement.TryGetProperty("sourceRoute", out var source)) continue;
            if (source.ValueKind == JsonValueKind.Object && source.TryGetProperty("kuid", out var kuid))
                source = kuid;
            if (source.ValueKind != JsonValueKind.String) continue;
            string text = source.GetString()!;
            if (!text.StartsWith('<') && text.Count(character => character == ':') == 1)
                text += ":0";
            if (PartitionedNativeProfileImports98.InstalledRouteIdentity(text) is { } exact)
                result.Add(exact);
        }
        return result;
    }

    private static IEnumerable<(string Relative, FileInfo Info)> StockMembers(string root)
    {
        var pending = new Stack<DirectoryInfo>();
        pending.Push(new DirectoryInfo(root));
        while (pending.TryPop(out var directory))
        {
            foreach (var entry in directory.EnumerateFileSystemInfos())
            {
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidDataException("Stock resource view cannot traverse an alias: " + entry.FullName);
                if (entry is DirectoryInfo child) pending.Push(child);
                else if (entry is FileInfo file)
                    yield return (Path.GetRelativePath(root, file.FullName).Replace('\\', '/'), file);
            }
        }
    }

    private static string Member(string root, string relative)
    {
        foreach (string part in relative.Split('/'))
        {
            if (part.Length == 0 || part is "." or ".." || part.EndsWith('.') || part.EndsWith(' ') ||
                part.Any(value => value < 32 || value is '\\' or ':' or '<' or '>' or '|' or '"' or '?' or '*') ||
                Regex.IsMatch(part, @"\A(?:con|conin\$|conout\$|prn|aux|nul|com[1-9]|lpt[1-9])(?:\.|\z)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                throw new InvalidDataException("Invalid prepared scene path: " + relative);
        }
        return Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));
    }

    private static void LinkStockMembers(IEnumerable<(string Source, string Target)> pairs, string store, int workers)
    {
        using var bankProof = OperatingSystem.IsWindows() ? new VerifiedCopyBank98() : null;
        if (workers == 1)
        {
            foreach (var (source, target) in pairs) LinkOrCopyCore98(source, target, store, bankProof);
            return;
        }

        // Materialize the validated destinations and create their parents on the owning thread.
        var links = pairs.ToArray();
        var failed = new (int? Error, System.Runtime.ExceptionServices.ExceptionDispatchInfo? Failure)[links.Length];
        Parallel.For(0, links.Length, new ParallelOptions { MaxDegreeOfParallelism = workers }, (index, loop) =>
        {
            var (source, target) = links[index];
            try
            {
                if (CreateLink(target, source)) return;
                int error = Marshal.GetLastWin32Error();
                failed[index].Error = error;
                if (!CanUseCopyBank98(error)) loop.Break();
            }
            catch (Exception error)
            {
                failed[index].Failure = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error);
                loop.Break();
            }
        });

        // Revisit failures in stock order. Only the owning thread may touch the shared copy bank.
        for (int index = 0; index < links.Length; index++)
        {
            var (error, failure) = failed[index];
            failure?.Throw();
            if (error is int reason)
                CompleteFailedLink(links[index].Source, links[index].Target, store, reason, bankProof);
        }
    }

    private static bool CanUseCopyBank98(int error) =>
        error == (OperatingSystem.IsWindows() ? 17 : 18) || IsLinkSaturated98(error);

    private static bool IsLinkSaturated98(int error) => OperatingSystem.IsWindows() && error == 1142;

    private static void LinkOrCopy(string source, string target, string store) =>
        LinkOrCopyCore98(source, target, store, null);

    private static void LinkOrCopyCore98(string source, string target, string store, VerifiedCopyBank98? bankProof)
    {
        if (!CreateLink(target, source))
            CompleteFailedLink(source, target, store, Marshal.GetLastWin32Error(), bankProof);
    }

    private static void CompleteFailedLink(string source, string target, string store, int error, VerifiedCopyBank98? bankProof)
    {
        if (!CanUseCopyBank98(error))
            throw new IOException("Failed to link prepared runtime asset: " + target, new Win32Exception(error));
        string digest = HashFile(source);
        string bank = Path.Combine(store, "shared-copy", digest);
        UserSessionRegistry93.NoLinks(bank);
        if (bankProof?.Contains(bank) == true)
        {
            LinkCheckedCopy98(target, bank, digest);
            return;
        }
        if (!File.Exists(bank))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(bank)!);
            string pending = bank + ".pending-" + Guid.NewGuid().ToString("N");
            try
            {
                File.Copy(source, pending);
                if (OperatingSystem.IsWindows())
                {
                    // Keep the exact verified file open and deny writes during the atomic rename.
                    UserSessionRegistry93.NoLinks(pending);
                    using var verified = File.Open(pending, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                    if (HashStream98(verified) != digest) throw new InvalidDataException("Stock source changed during view assembly.");
                    File.Move(pending, bank);
                    VerifyBankAndLink98(target, bank, digest, bankProof, verified);
                    return;
                }
                if (HashFile(pending) != digest) throw new InvalidDataException("Stock source changed during view assembly.");
                File.Move(pending, bank);
            }
            finally { if (File.Exists(pending)) File.Delete(pending); }
        }

        if (OperatingSystem.IsWindows()) VerifyBankAndLink98(target, bank, digest, bankProof, null);
        else
        {
            if (HashFile(bank) != digest) throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target);
            LinkCheckedCopy98(target, bank, digest);
        }
    }

    private static void VerifyBankAndLink98(string target, string bank, string digest, VerifiedCopyBank98? bankProof,
        FileStream? verifiedPending)
    {
        UserSessionRegistry93.NoLinks(bank);
        FileStream? handle = File.OpenRead(bank);
        try
        {
            // Hash the published bank unless both simultaneously open handles prove it is the file just checked.
            if ((verifiedPending is null || !SameCopyIdentity98(verifiedPending, handle)) && HashStream98(handle) != digest)
                throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target);
            LinkCheckedCopy98(target, bank, digest);
            if (bankProof is not null)
            {
                bankProof.Hold(bank, handle);
                handle = null;
            }
        }
        finally { handle?.Dispose(); }
    }

    private static void LinkCheckedCopy98(string target, string bank, string digest)
    {
        if (CreateLink(target, bank)) return;
        int error = Marshal.GetLastWin32Error();
        if (!IsLinkSaturated98(error))
            throw new IOException("Failed to admit the shared cross-volume runtime asset: " + target, new Win32Exception(error));

        // This digest is already verified. Publish a separate checked file without retrying either saturated inode.
        string pending = Path.Combine(Path.GetDirectoryName(target)!, ".link-overflow-" + Guid.NewGuid().ToString("N"));
        try
        {
            File.Copy(bank, pending);
            if (HashFile(pending) != digest)
                throw new InvalidDataException("Link-limited prepared asset differs from its verified source: " + target);
            File.Move(pending, target);
        }
        finally
        {
            if (File.Exists(pending))
            {
                var attributes = File.GetAttributes(pending);
                if ((attributes & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(pending, attributes & ~FileAttributes.ReadOnly);
                File.Delete(pending);
            }
        }
    }

    private sealed class VerifiedCopyBank98 : IDisposable
    {
        private const int MaxHandles = 32;
        private readonly Dictionary<string, FileStream> handles = new(StringComparer.Ordinal);
        private readonly Queue<string> order = new();

        // FileShare.Read protects both the bank name and its bytes for this link batch only.
        public bool Contains(string bank) => handles.ContainsKey(bank);

        public void Hold(string bank, FileStream handle)
        {
            if (handles.Count == MaxHandles)
            {
                handles.Remove(order.Dequeue(), out var expired);
                expired!.Dispose();
            }
            handles.Add(bank, handle);
            order.Enqueue(bank);
        }

        public void Dispose()
        {
            foreach (var handle in handles.Values) handle.Dispose();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CopyIdentity98
    {
        public ulong Volume;
        public ulong IdLow;
        public ulong IdHigh;
    }

    private static bool SameCopyIdentity98(FileStream first, FileStream second)
    {
        const int FileIdInfo = 18;
        int size = Marshal.SizeOf<CopyIdentity98>();
        return CopyIdentityForHandle98(first.SafeFileHandle, FileIdInfo, out var a, size) &&
            CopyIdentityForHandle98(second.SafeFileHandle, FileIdInfo, out var b, size) &&
            (a.IdLow != 0 || a.IdHigh != 0) && a.Volume == b.Volume && a.IdLow == b.IdLow && a.IdHigh == b.IdHigh;
    }

    [DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CopyIdentityForHandle98(Microsoft.Win32.SafeHandles.SafeFileHandle file,
        int informationClass, out CopyIdentity98 identity, int size);

    private static bool CreateLink(string target, string source) => OperatingSystem.IsWindows()
        ? HardLink(target, source, IntPtr.Zero)
        : UnixLink(source, target) == 0;

    private static long CopyBounded(Stream source, Stream destination, long limit, CancellationToken cancellation)
    {
        byte[] buffer = new byte[64 * 1024];
        long bytes = 0;
        int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) != 0)
        {
            cancellation.ThrowIfCancellationRequested();
            bytes += read;
            if (bytes > limit) throw new InvalidDataException("Prepared runtime scene member exceeds its bound.");
            destination.Write(buffer, 0, read);
        }
        cancellation.ThrowIfCancellationRequested();
        return bytes;
    }

    private static byte[] ReadReceipt(string path)
    {
        UserSessionRegistry93.NoLinks(path);
        using var stream = File.OpenRead(path);
        if (stream.Length > ReceiptLimit) throw new InvalidDataException("Prepared scene metadata exceeds its bound.");
        var bytes = new byte[(int)stream.Length];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static string HashFile(string path)
    {
        UserSessionRegistry93.NoLinks(path);
        using var stream = File.OpenRead(path);
        return HashStream98(stream);
    }

    private static string HashStream98(Stream stream) => Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static bool IsSha(string? value) => value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private static bool IsMapId(string value) => Regex.IsMatch(value, @"\A[a-z0-9][a-z0-9-]{0,78}\z", RegexOptions.CultureInvariant);
    private static bool IsDataError(Exception error) => error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or
        ArgumentException or InvalidOperationException or KeyNotFoundException or NullReferenceException or NotSupportedException;

    [DllImport("Kernel32.dll", EntryPoint = "CreateHardLinkW", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool HardLink(string destination, string source, IntPtr reserved);

    [DllImport("libc.so", EntryPoint = "link", SetLastError = true)]
    private static extern int UnixLink([MarshalAs(UnmanagedType.LPUTF8Str)] string existing,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string destination);
}
