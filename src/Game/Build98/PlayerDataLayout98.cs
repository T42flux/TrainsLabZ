using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Build 98 player data, organised like the original's UserData folder: assets index, local and
/// editing content, settings, saves, cache, logs and dated backups. The state root holds UserData
/// (Windows: %LOCALAPPDATA%\TrainzLab or --state-dir). A state root named UserData is the UserData folder
/// itself (Android: files/UserData), and TRAINZLAB_LEGACY_STATE names the older state folder (Android:
/// files/state). Older files are copied once, verified byte for byte and kept. Each completed step leaves a
/// receipt in UserData/.migration98, so a later delete in the game cannot bring an old copy back.
/// Caches are moved instead of copied.</summary>
internal static class PlayerDataLayout98
{
    internal const string LegacyStateVariable = "TRAINZLAB_LEGACY_STATE";
    private const string ReceiptFolder = ".migration98";
    private const string ReceiptSchema = "trainzlab-userdata-migration98/1";
    private const string IndexSchema = "trainzlab-local-addons/1";
    private static readonly object Gate = new();

    private static readonly string[] LegacySettings =
    [
        "settings.json", "railyard.json", "local-ui93.json", "user-consists89.json",
        Path.Combine("surveyor", "preferences93.json"),
        Path.Combine("surveyor", "user-routes97f1.json")
    ];

    // Single settings files written at the old state root after r235.
    private static readonly string[] LegacySettingsFiles =
        ["source-help-popups111.json", "source-window-positions83.json", "installed-browser-index93.json"];

    private sealed record Step(string Name, string Legacy, string Target, bool Move);

    // Older folders below the old state root and their UserData homes, most specific first.
    private static readonly Step[] Steps =
    [
        new("user-content93", "user-content93", "local/sessions", false),
        new("surveyor-copies", "surveyor/copies", "local/routes/copies", false),
        new("surveyor-content", "surveyor/content", "local/routes/native-legacy", false),
        new("surveyor-autosaves", "surveyor/autosaves", "editing/autosaves", false),
        new("addons-route-inbox", "addons/route-inbox", "editing/route-inbox", false),
        new("addons", "addons", "local/addons", false),
        new("displacements96", "displacements96", "local/displacements96", false),
        new("ui", "ui", "settings/ui", false),
        new("turntables", "turntables", "cache/turntables", true),
        new("vm-host", "vm_host", "cache/vm_host", true),
        new("prepared-geometry97f11", "prepared-geometry97f11", "cache/prepared-geometry97f11", true),
        new("prepared-routes926", "prepared-routes926", "cache/prepared-routes926", true),
    ];

    private sealed record Context(string Root, string UserData, string? Legacy);

    private sealed class Tally
    {
        public int Files;
        public long Bytes;
        public int AlreadyPresent;
        public int Moved;
        public readonly List<string> Conflicts = [];
    }

    // ---- folders -----------------------------------------------------------------------------------------

    internal static string UserData(string? stateDir) => Open(stateDir).UserData;

    internal static string Settings(string? stateDir) => Settings(Open(stateDir));

    internal static string SettingsFile(string? stateDir, string name)
    {
        var context = Open(stateDir);
        string settings = Settings(context);
        string target = Path.Combine(settings, name);
        string? legacy = context.Legacy is null ? null : Path.Combine(context.Legacy, name);
        return CopyFileOnce(context, "settings-file-" + name, legacy, target) || legacy is null || !File.Exists(legacy)
            ? target : legacy;
    }

    internal static string Saves(string? stateDir) => Prepare(Open(stateDir), "saves",
        (legacy, stage) => CopyTree(Path.Combine(legacy, "saves"), stage, new Tally()));

    internal static string Logs(string? stateDir) => Path.Combine(Open(stateDir).UserData, "logs");

    internal static string Cache(string? stateDir, string name) => Tree(Open(stateDir), "cache/" + name);

    internal static string LocalRoutes(string? stateDir) => Path.Combine(Open(stateDir).UserData, "local", "routes");

    internal static string Editing(string? stateDir) => Path.Combine(Open(stateDir).UserData, "editing");

    internal static string ClassicHashWorkspace98(string? stateDir)
    {
        string editing = Editing(stateDir);
        string root = Path.Combine(editing, "hash-buckets");
        UserSessionRegistry93.NoLinks(root);
        if (Directory.Exists(root)) return root;

        string staging = Path.Combine(editing, ".hash-buckets-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            for (int bucket = 1; bucket <= 5; bucket++)
                Directory.CreateDirectory(Path.Combine(staging, FormattableString.Invariant($"hash-{bucket:X2}")));
            try { Directory.Move(staging, root); }
            catch (IOException) when (Directory.Exists(root)) { UserSessionRegistry93.NoLinks(root); }
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, recursive: true);
        }
        return root;
    }

    /// <summary>The user-session registry (formerly user-content93 at the state root).</summary>
    internal static string UserSessions(string? stateDir) => Tree(Open(stateDir), "local/sessions");

    internal static string ReadOnlyUserSessions98(string? stateDir)
    {
        var context = ResolveContext98(stateDir);
        string current = Path.Combine(context.UserData, "local", "sessions");
        if (context.Legacy is not { } legacy || File.Exists(Receipt(context, "user-content93"))) return current;
        string older = Path.Combine(legacy, "user-content93");
        return Directory.Exists(older) ? older : current;
    }

    /// <summary>Native Save As bundles in the older direct layout (formerly surveyor/content).</summary>
    internal static string LegacyNativeBundles(string? stateDir) => Tree(Open(stateDir), "local/routes/native-legacy");

    /// <summary>The older autosave folder while its copy is incomplete, otherwise null.</summary>
    internal static string? UnmigratedAutosaves(string? stateDir)
    {
        string path = Tree(Open(stateDir), "editing/autosaves");
        return path.Equals(Path.Combine(Editing(stateDir), "autosaves"), StringComparison.OrdinalIgnoreCase) ? null : path;
    }

    internal static string RouteInbox(string? stateDir) => Tree(Open(stateDir), "editing/route-inbox");

    internal static string? LegacyRouteInbox98(string? stateDir) => Open(stateDir).Legacy is { } legacy
        ? Path.Combine(legacy, "addons", "route-inbox") : null;

    /// <summary>The pre-r234 local add-on store (formerly addons at the state root).</summary>
    internal static string LocalAddons(string? stateDir) => Tree(Open(stateDir), "local/addons");

    /// <summary>The folder that holds displacements96 (UserData/local).</summary>
    internal static string LocalContent(string? stateDir) =>
        Path.GetDirectoryName(Tree(Open(stateDir), "local/displacements96"))!;

    /// <summary>The stock achievements store of KUID 447264:1000.</summary>
    internal static string Achievements(string? stateDir) =>
        Path.Combine(Tree(Open(stateDir), "settings/ui"), "447264-1000", "local-soup78.json");

    /// <summary>A state-relative member name ('/' separated) such as UserData/local/stock/... or
    /// addons/class47-stock/...; the name itself stays the content identity.</summary>
    internal static string StatePath(string? stateDir, string member)
    {
        var context = Open(stateDir);
        string normalized = member.Replace('\\', '/');
        if (normalized.StartsWith("UserData/", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(context.UserData, Native(normalized["UserData/".Length..]));
        if (context.Legacy is null) return Path.Combine(context.Root, Native(normalized));
        return Relocate(stateDir, Path.Combine(context.Legacy, Native(normalized)));
    }

    /// <summary>Maps a stored path below an older state folder to its migrated copy. Paths that were never
    /// migrated, or whose copy is missing, are returned unchanged.</summary>
    internal static string Relocate(string? stateDir, string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return path;
        var context = Open(stateDir);
        if (context.Legacy is null) return path;
        string full = Path.TrimEndingDirectorySeparator(AppLinkPolicy95.FromOwnerRoot(Path.GetFullPath(path)));
        foreach (var step in Steps)
        {
            if (step.Move) continue;
            string from = Path.Combine(context.Legacy, Native(step.Legacy));
            if (!Within(from, full)) continue;
            if (!RunStep(context, step)) return path;
            string relative = Path.GetRelativePath(from, full);
            string mapped = relative == "." ? Path.Combine(context.UserData, Native(step.Target))
                : Path.Combine(context.UserData, Native(step.Target), relative);
            return File.Exists(mapped) || Directory.Exists(mapped) ? mapped : path;
        }
        return path;
    }

    /// <summary>UserData/assets-index.json, with dated copies in UserData/backups/yy-MM-dd. A damaged index is
    /// kept beside its backup and replaced by assets-index.bku, the importer's copy of the previous index
    /// (the original keeps cache/assets.bku the same way).</summary>
    internal static string LocalIndex(string? stateDir)
    {
        var context = Open(stateDir);
        string index = Path.Combine(context.UserData, "assets-index.json");
        string backup = Path.Combine(context.UserData, "assets-index.bku");
        lock (Gate)
        {
            try
            {
                UserSessionRegistry93.NoLinks(index);
                UserSessionRegistry93.NoLinks(backup);
                if (File.Exists(index))
                {
                    byte[] bytes = File.ReadAllBytes(index);
                    if (ValidIndex(bytes)) DatedBackup(context.UserData, bytes);
                    else if (File.Exists(backup) && ValidIndex(File.ReadAllBytes(backup)))
                    {
                        string kept = Path.Combine(context.UserData, "backups", "damaged-assets-index-" +
                            DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", System.Globalization.CultureInfo.InvariantCulture) +
                            "-" + Guid.NewGuid().ToString("N") + ".json");
                        Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
                        File.Copy(index, kept, overwrite: false);
                        string restore = index + ".restore-" + Guid.NewGuid().ToString("N");
                        CopyVerified(backup, restore, preserveStamp: false);
                        File.Move(restore, index, overwrite: true);
                        Console.Error.WriteLine("Local asset index was unreadable; restored assets-index.bku and kept " + kept);
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine("Local asset index backup: " + error.Message);
            }
        }
        return index;
    }

    // ---- roots -------------------------------------------------------------------------------------------

    private static Context ResolveContext98(string? stateDir)
    {
        string root = Path.TrimEndingDirectorySeparator(
            AppLinkPolicy95.FromOwnerRoot(UserSessionSourceCoordinator93.StateRoot(stateDir)));
        bool isUserData = string.Equals(Path.GetFileName(root), "UserData", StringComparison.OrdinalIgnoreCase);
        string userData = isUserData ? root : Path.Combine(root, "UserData");
        string? configured = Environment.GetEnvironmentVariable(LegacyStateVariable);
        string? legacy = !string.IsNullOrWhiteSpace(configured)
            ? Path.TrimEndingDirectorySeparator(AppLinkPolicy95.FromOwnerRoot(Path.GetFullPath(configured)))
            : isUserData ? null : root;
        // The older folder must sit beside UserData (or be the state root that holds it), never inside it.
        if (legacy is not null && (Within(userData, legacy) || legacy != root && Within(legacy, userData)))
            legacy = null;
        return new Context(root, userData, legacy);
    }

    private static Context Open(string? stateDir)
    {
        var context = ResolveContext98(stateDir);
        var (root, userData, legacy) = context;
        AdoptOlderUserData(context);
        // The first use of a state root in this process runs every remaining step, so older folders reach
        // UserData even when nothing points at them yet. Completed steps only cost a receipt lookup.
        if (legacy is not null && Started.TryAdd(root, true))
        {
            try
            {
                Settings(context);
                foreach (string name in LegacySettingsFiles)
                    CopyFileOnce(context, "settings-file-" + name, Path.Combine(legacy, name), Path.Combine(userData, "settings", name));
                foreach (var step in Steps) RunStep(context, step);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Started.TryRemove(root, out _);
                Console.Error.WriteLine("Player data: migration will be retried: " + error.Message);
            }
        }
        return context;
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> Started =
        new(StringComparer.OrdinalIgnoreCase);

    // Build 98 Android test packages kept UserData inside files/state. Their copy is newer than the flat
    // legacy files, so it is adopted first. Cache and logs are rebuilt rather than copied.
    private static void AdoptOlderUserData(Context context)
    {
        if (context.Legacy is null || context.Legacy == context.Root) return;
        string source = Path.Combine(context.Legacy, "UserData");
        if (!Directory.Exists(source)) return;
        lock (Gate)
        {
            string receipt = Receipt(context, "adopt-state-userdata");
            if (File.Exists(receipt)) return;
            try
            {
                var tally = new Tally();
                UserSessionRegistry93.NoLinks(source);
                Directory.CreateDirectory(context.UserData);
                foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
                {
                    if (entry.Name is "cache" or "logs" or ReceiptFolder) continue;
                    if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                        throw new IOException("Player data migration refuses a linked entry: " + entry.FullName);
                    string target = Path.Combine(context.UserData, entry.Name);
                    if (entry is DirectoryInfo) Merge(entry.FullName, target, new HashSet<string>(), tally);
                    else MergeFile(entry.FullName, target, tally, entry.Name);
                }
                WriteReceipt(receipt, "adopt-state-userdata", source, context.UserData, tally);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine("Player data: older UserData not adopted yet: " + error.Message);
            }
        }
    }

    private static string Settings(Context context) => Prepare(context, "settings", (legacy, stage) =>
    {
        foreach (string relative in LegacySettings)
        {
            string source = Path.Combine(legacy, relative);
            if (!File.Exists(source)) continue;
            UserSessionRegistry93.NoLinks(source);
            CopyVerified(source, Path.Combine(stage, Path.GetFileName(relative)));
        }
        CopyTree(Path.Combine(legacy, ShellSettingsLibrary.FolderName),
            Path.Combine(stage, ShellSettingsLibrary.FolderName), new Tally());
    });

    // An existing destination means migration completed. Reads and deletes then
    // use only that directory, so a retained legacy file cannot reappear.
    private static string Prepare(Context context, string folder, Action<string, string> copy)
    {
        string destination = Path.Combine(context.UserData, folder);
        UserSessionRegistry93.NoLinks(destination);
        if (Directory.Exists(destination)) return destination;

        Directory.CreateDirectory(context.UserData);
        string stage = Path.Combine(context.UserData, $".{folder}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stage);
        try
        {
            if (context.Legacy is not null) copy(context.Legacy, stage);
            try { Directory.Move(stage, destination); }
            catch (IOException) when (Directory.Exists(destination))
            {
                UserSessionRegistry93.NoLinks(destination);
            }
            return destination;
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }

    // ---- steps -------------------------------------------------------------------------------------------

    // The UserData folder for a step's target, or the older folder while its copy cannot complete.
    private static string Tree(Context context, string target)
    {
        string destination = Path.Combine(context.UserData, Native(target));
        if (Steps.SingleOrDefault(s => s.Target == target) is not { } step) return destination;
        if (RunStep(context, step) || context.Legacy is null) return destination;
        string legacy = Path.Combine(context.Legacy, Native(step.Legacy));
        return Directory.Exists(legacy) ? legacy : destination;
    }

    private static bool RunStep(Context context, Step step)
    {
        if (step.Target.StartsWith("settings/", StringComparison.Ordinal)) Settings(context);
        lock (Gate)
        {
            string receipt = Receipt(context, step.Name);
            if (File.Exists(receipt)) return true;
            string target = Path.Combine(context.UserData, Native(step.Target));
            string? source = context.Legacy is null ? null : Path.Combine(context.Legacy, Native(step.Legacy));
            try
            {
                var tally = new Tally();
                if (source is not null && Directory.Exists(source))
                {
                    UserSessionRegistry93.NoLinks(source);
                    UserSessionRegistry93.NoLinks(target);
                    if (step.Move) MoveOnce(source, target, tally);
                    else
                    {
                        // A more specific step owns its own subfolder (addons/route-inbox).
                        var excluded = Steps.Where(s => s != step && s.Legacy.StartsWith(step.Legacy + "/", StringComparison.Ordinal))
                            .Select(s => Path.GetRelativePath(source, Path.Combine(context.Legacy!, Native(s.Legacy)))).ToHashSet(StringComparer.OrdinalIgnoreCase);
                        Merge(source, target, excluded, tally);
                    }
                }
                WriteReceipt(receipt, step.Name, source, target, tally);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Player data: {step.Legacy} not moved to UserData yet: {error.Message}");
                return false;
            }
        }
    }

    private static bool CopyFileOnce(Context context, string name, string? source, string target)
    {
        lock (Gate)
        {
            string receipt = Receipt(context, name);
            if (File.Exists(receipt)) return true;
            try
            {
                var tally = new Tally();
                if (source is not null && File.Exists(source))
                {
                    UserSessionRegistry93.NoLinks(source);
                    MergeFile(source, target, tally, Path.GetFileName(source));
                }
                WriteReceipt(receipt, name, source, target, tally);
                return true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"Player data: {Path.GetFileName(target)} not copied to UserData yet: {error.Message}");
                return false;
            }
        }
    }

    // A new destination is published in one rename. An existing one is merged file by file: identical
    // files are skipped and different ones keep the newer UserData copy.
    private static void Merge(string source, string target, IReadOnlySet<string> excluded, Tally tally)
    {
        if (Directory.Exists(target))
        {
            MergeInto(source, target, "", excluded, tally);
            return;
        }
        string parent = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(parent);
        string stage = Path.Combine(parent, $".{Path.GetFileName(target)}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stage);
        try
        {
            MergeInto(source, stage, "", excluded, tally);
            try { Directory.Move(stage, target); }
            catch (IOException) when (Directory.Exists(target))
            {
                MergeInto(stage, target, "", new HashSet<string>(), new Tally());
            }
        }
        finally
        {
            if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true);
        }
    }

    private static void MergeInto(string source, string target, string relative, IReadOnlySet<string> excluded, Tally tally)
    {
        Directory.CreateDirectory(target);
        foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Player data migration refuses a linked entry: " + entry.FullName);
            string name = relative.Length == 0 ? entry.Name : Path.Combine(relative, entry.Name);
            if (excluded.Contains(name) || Transient(entry)) continue;
            string destination = Path.Combine(target, entry.Name);
            if (entry is DirectoryInfo) MergeInto(entry.FullName, destination, name, excluded, tally);
            else MergeFile(entry.FullName, destination, tally, name);
        }
    }

    // Lock, temporary and failed-stage entries are recreated or kept only as evidence in the old folder.
    private static bool Transient(FileSystemInfo entry) =>
        entry.Name.StartsWith(".stage-", StringComparison.Ordinal) ||
        entry.Name.StartsWith(".pending-", StringComparison.Ordinal) ||
        entry is FileInfo && (entry.Name.EndsWith(".lock", StringComparison.OrdinalIgnoreCase) ||
            entry.Name.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase));

    private static void MergeFile(string source, string target, Tally tally, string name)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        if (File.Exists(target))
        {
            if (SameBytes(source, target)) tally.AlreadyPresent++;
            else tally.Conflicts.Add(name.Replace('\\', '/'));
            return;
        }
        CopyVerified(source, target);
        tally.Files++;
        tally.Bytes += new FileInfo(target).Length;
    }

    // Caches are regenerable: a rename keeps them without a second copy. Entries already present in
    // UserData stay in the older folder.
    private static void MoveOnce(string source, string target, Tally tally)
    {
        if (!Directory.Exists(target))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            Directory.Move(source, target);
            tally.Moved++;
            return;
        }
        foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) continue;
            string destination = Path.Combine(target, entry.Name);
            if (File.Exists(destination) || Directory.Exists(destination)) { tally.Conflicts.Add(entry.Name); continue; }
            if (entry is DirectoryInfo) Directory.Move(entry.FullName, destination);
            else File.Move(entry.FullName, destination);
            tally.Moved++;
        }
    }

    private static void CopyTree(string source, string destination, Tally tally)
    {
        if (!Directory.Exists(source)) return;
        UserSessionRegistry93.NoLinks(source);
        Directory.CreateDirectory(destination);
        foreach (var entry in new DirectoryInfo(source).EnumerateFileSystemInfos())
        {
            if ((entry.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException($"Player data migration refuses a linked entry: {entry.FullName}");
            string target = Path.Combine(destination, entry.Name);
            if (entry is DirectoryInfo) CopyTree(entry.FullName, target, tally);
            else { CopyVerified(entry.FullName, target); tally.Files++; }
        }
    }

    private static void CopyVerified(string source, string destination, bool preserveStamp = true)
    {
        DateTime stamp = File.GetLastWriteTimeUtc(source);
        using var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.Read);
        using (var output = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            input.CopyTo(output);
            output.Flush(flushToDisk: true);
        }
        input.Position = 0;
        using (var readback = File.OpenRead(destination))
        {
            if (!SHA256.HashData(input).AsSpan().SequenceEqual(SHA256.HashData(readback)))
                throw new IOException($"Player data migration failed its byte check: {source}");
        }
        if (preserveStamp) File.SetLastWriteTimeUtc(destination, stamp);
    }

    private static bool SameBytes(string first, string second)
    {
        if (new FileInfo(first).Length != new FileInfo(second).Length) return false;
        using var a = new FileStream(first, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var b = new FileStream(second, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        return SHA256.HashData(a).AsSpan().SequenceEqual(SHA256.HashData(b));
    }

    // ---- index backups -----------------------------------------------------------------------------------

    private static bool ValidIndex(byte[] bytes)
    {
        try
        {
            using var document = JsonDocument.Parse(bytes);
            return document.RootElement.ValueKind == JsonValueKind.Object &&
                document.RootElement.TryGetProperty("schema", out var schema) &&
                schema.ValueKind == JsonValueKind.String && schema.GetString() == IndexSchema &&
                document.RootElement.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array;
        }
        catch (JsonException) { return false; }
    }

    // One copy per day the index changes, named like the original's backups/yy-MM-dd folders.
    private static void DatedBackup(string userData, byte[] bytes)
    {
        string backups = Path.Combine(userData, "backups");
        string today = Path.Combine(backups,
            DateTime.Now.ToString("yy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), "assets-index.json");
        if (File.Exists(today)) return;
        if (Directory.Exists(backups))
        {
            var newest = Directory.EnumerateFiles(backups, "assets-index.json", SearchOption.AllDirectories)
                .Select(path => new FileInfo(path)).OrderByDescending(file => file.LastWriteTimeUtc).FirstOrDefault();
            if (newest is not null && newest.Length == bytes.Length &&
                SHA256.HashData(File.ReadAllBytes(newest.FullName)).AsSpan().SequenceEqual(SHA256.HashData(bytes)))
                return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(today)!);
        string temporary = today + ".tmp-" + Guid.NewGuid().ToString("N");
        File.WriteAllBytes(temporary, bytes);
        File.Move(temporary, today);
    }

    // ---- receipts and helpers ----------------------------------------------------------------------------

    private static string Receipt(Context context, string step) =>
        Path.Combine(context.UserData, ReceiptFolder, step + ".json");

    private static void WriteReceipt(string path, string step, string? source, string target, Tally tally)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temporary = path + ".tmp-" + Guid.NewGuid().ToString("N");
        using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            using var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true });
            writer.WriteStartObject();
            writer.WriteString("schema", ReceiptSchema);
            writer.WriteString("step", step);
            if (source is not null) writer.WriteString("source", source);
            writer.WriteString("target", target);
            writer.WriteBoolean("sourcePresent", source is not null && (Directory.Exists(source) || File.Exists(source)) || tally.Moved > 0);
            writer.WriteNumber("copiedFiles", tally.Files);
            writer.WriteNumber("copiedBytes", tally.Bytes);
            writer.WriteNumber("alreadyPresent", tally.AlreadyPresent);
            writer.WriteNumber("movedEntries", tally.Moved);
            writer.WriteStartArray("keptNewerUserDataCopy");
            foreach (string conflict in tally.Conflicts) writer.WriteStringValue(conflict);
            writer.WriteEndArray();
            writer.WriteString("completedUtc", DateTime.UtcNow.ToString("O", System.Globalization.CultureInfo.InvariantCulture));
            writer.WriteEndObject();
            writer.Flush();
            stream.Flush(flushToDisk: true);
        }
        try { File.Move(temporary, path); }
        catch (IOException) when (File.Exists(path)) { File.Delete(temporary); }
    }

    private static string Native(string relative) => relative.Replace('/', Path.DirectorySeparatorChar);

    private static bool Within(string root, string path) => UserSessionRegistry93.Within(
        Path.TrimEndingDirectorySeparator(root), Path.TrimEndingDirectorySeparator(path));
}
