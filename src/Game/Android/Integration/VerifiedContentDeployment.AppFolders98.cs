using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Platform.Android.Integration;

/// <summary>Build 98: built-in content in the app's files folder, laid out like the Windows release folder.
/// The index's asset root becomes files/TrainzResources (the same tree as the Windows TrainzResources), and its
/// other folders sit beside it (files/ui, files/gameplay/bridge), next to the writable files/UserData.
/// A new or changed index is built in files/.content-pending-*: unchanged files are hardlinked from the current
/// folders, or once from the newest older files/content epoch, and checked against the pinned hash unless the
/// same-boot receipt vouches for them; everything else is copied from the APK and hashed. The folders are then
/// swapped in under a journal, so an interrupted swap is finished on the next start, and the displaced copy is
/// removed. Older files/content epochs are removed once the new folders are published and verified: they only
/// ever held copies of APK data. UserData, state and every other folder are never touched.</summary>
public static partial class VerifiedContentDeployment
{
    public const string ResourcesFolder = "TrainzResources";
    private const string AppReceiptName = ".verified-content-receipt-v2.json";
    private const string AppIndexName = ".verified-content-index-v2.json";
    private const string JournalName = ".content-journal-v2.json";
    private const string PendingPrefix = ".content-pending-";
    private const string RetiredPrefix = ".content-retired-";
    private const string LegacyEpochFolder = "content";
    private static readonly string[] ReservedFolders = { "UserData", "state", LegacyEpochFolder };
    private sealed record SwapJournal(int Version, string Pending, string Retired, string[] Install, string[] Retire);
    private sealed record Published(Receipt Receipt, ContentIndex? Index);
    private static readonly SemaphoreSlim AppFolderWriter = new(1, 1);
    [JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
    [JsonSerializable(typeof(SwapJournal))]
    private sealed partial class AppFolderJson : JsonSerializerContext;

    public static Deployment DeployAppFolders(IContentStorage source, string appFilesRoot, string indexPath,
        string expectedIndexSha256, long maximumTotalBytes, CancellationToken cancellation, Options options)
    {
        // A replacement Activity may start while the old worker is cancelling.
        // Wait before reclaiming pending folders or changing the publication journal.
        AppFolderWriter.Wait(cancellation);
        try { return DeployAppFoldersCore(source, appFilesRoot, indexPath, expectedIndexSha256, maximumTotalBytes, cancellation, options); }
        finally { AppFolderWriter.Release(); }
    }

    private static Deployment DeployAppFoldersCore(IContentStorage source, string appFilesRoot, string indexPath,
        string expectedIndexSha256, long maximumTotalBytes, CancellationToken cancellation, Options options)
    {
        Digest(expectedIndexSha256); if (maximumTotalBytes < 1) throw new ArgumentOutOfRangeException(nameof(maximumTotalBytes));
        var timer = Stopwatch.StartNew(); var io = new Metrics(); double lastReport = -1; string? lastPhase = null;
        int completed = 0; long processed = 0, total = 0; ContentIndex? index = null;
        void Report(string phase, string? path = null, bool force = false)
        {
            if (force || phase != lastPhase || timer.Elapsed.TotalSeconds - lastReport >= .1)
            { lastPhase = phase; lastReport = timer.Elapsed.TotalSeconds; options.Report?.Invoke(new(phase, completed, index?.Files.Length ?? 0, processed, total, lastReport, path)); }
        }
        cancellation.ThrowIfCancellationRequested(); Report("Read pinned index");
        byte[] buffer = new byte[65536], bytes;
        using (var input = source.OpenRead(Relative(indexPath))) using (var output = new MemoryStream())
        {
            int n; while ((n = input.Read(buffer)) > 0)
            { cancellation.ThrowIfCancellationRequested(); if (output.Length + n > 16 * 1024 * 1024) throw new InvalidDataException("Index exceeds16MiB."); output.Write(buffer, 0, n); io.IndexBytesRead += n; }
            bytes = output.ToArray();
        }
        string identity = Hash(bytes); if (!identity.Equals(expectedIndexSha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Build-pinned index SHA mismatch.");
        index = JsonSerializer.Deserialize(bytes, DeploymentJson.Default.ContentIndex) ?? throw new InvalidDataException("Empty content index.");
        if (index.Version != 1 || index.Files is null || index.Files.Length == 0) throw new InvalidDataException("Unsupported/empty content index.");
        string assets = Relative(index.AssetRoot), bridge = Relative(index.BridgeRoot); var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in index.Files)
        {
            if (row is null || !names.Add(Relative(row.Path))) throw new InvalidDataException("Duplicate/case-aliased content path.");
            Digest(row.Sha256); if (row.Bytes < 0 || row.Bytes > maximumTotalBytes - total) throw new InvalidDataException("Content exceeds approved bytes."); total += row.Bytes;
        }
        if (!names.Contains(assets + "/manifest.json") || !names.Contains(bridge + "/signal_configs.json")) throw new InvalidDataException("Missing actual assets/bridge metadata.");
        string[] physical = index.Files.Select(row => PhysicalPath(row.Path, assets)).ToArray();
        var files = new HashSet<string>(physical, StringComparer.OrdinalIgnoreCase);
        if (files.Count != physical.Length) throw new InvalidDataException("Duplicate physical content path.");
        foreach (string path in physical)
        {
            for (int slash = path.LastIndexOf('/'); slash > 0; slash = path.LastIndexOf('/', slash - 1))
                if (files.Contains(path[..slash])) throw new InvalidDataException("Content path is both a file and a folder: " + path[..slash]);
        }
        string[] install = OwnedFolders(physical);
        if (physical.Any(p => p.Equals(ResourcesFolder + "/" + AppReceiptName, StringComparison.OrdinalIgnoreCase) ||
            p.Equals(ResourcesFolder + "/" + AppIndexName, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Content uses a reserved receipt name.");
        var compact = source as ICompactContentSource;
        if (compact is not null)
        {
            var advertised = compact.Entries.ToDictionary(r => r.Path, StringComparer.Ordinal);
            if (advertised.Count != index.Files.Length || index.Files.Any(r => !advertised.TryGetValue(r.Path, out var entry) || entry.Bytes != r.Bytes || entry.Sha256 != r.Sha256))
                throw new InvalidDataException("Compact provider differs from build-pinned logical index.");
        }

        string root = Path.GetFullPath(appFilesRoot); Directory.CreateDirectory(root); NoLink(root);
        var deployment = new Deployment(root, Path.Combine(root, ResourcesFolder), Path.Combine(root, Native(PhysicalPath(bridge, assets))), identity) { Io = io };
        string? journalIssue = FinishInterruptedSwap(root);
        if (journalIssue is null) RemoveAbandoned(root);
        else io.Policy = "rebuild: " + journalIssue;
        Published? current = null;
        try { current = ReadPublished(root); }
        catch (Exception error) when (error is InvalidDataException or IOException or JsonException) { io.Policy = "rebuild: " + error.Message; }

        // Same index already published: verify it in place (metadata only on the same boot).
        if (current is not null && current.Receipt.IndexSha256 == identity)
        {
            bool warm = journalIssue is null && !string.IsNullOrWhiteSpace(options.TrustedBootIdentity) &&
                current.Receipt.BootIdentity == options.TrustedBootIdentity;
            Report(warm ? "Validate cached metadata" : "Verify existing content");
            string? failure = null; bool changed = false; var stamps = new List<Stamp>(physical.Length);
            var directories = new HashSet<string>(StringComparer.Ordinal); var hashedThisRun = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (current.Receipt.Files.Length != physical.Length) throw new InvalidDataException("Receipt file count differs.");
                for (int i = 0; i < physical.Length; i++)
                {
                    cancellation.ThrowIfCancellationRequested(); var row = index.Files[i]; var stamp = current.Receipt.Files[i];
                    if (stamp is null || stamp.Path != physical[i] || stamp.Bytes != row.Bytes) throw new InvalidDataException("Receipt file identities differ.");
                    string file = CheckedFile(root, physical[i], directories); var info = new FileInfo(file); io.MetadataFilesChecked++;
                    if (!info.Exists || info.Length != row.Bytes) throw new InvalidDataException("Installed file missing or resized: " + physical[i]);
                    bool needsHash = !warm || stamp.LastWriteUtcTicks != info.LastWriteTimeUtc.Ticks;
                    if (needsHash && hashedThisRun.TryGetValue(row.Sha256, out string? verified) && options.SameFile is not null && options.SameFile(verified, file))
                    { needsHash = false; processed += row.Bytes; }
                    if (needsHash)
                    {
                        if (!FileHashMatches(file, row.Sha256, io, ref processed, cancellation, isExisting: true)) throw new InvalidDataException("Installed content hash changed: " + physical[i]);
                        info.Refresh(); if (info.Length != row.Bytes) throw new InvalidDataException("Installed file changed during verification: " + physical[i]);
                        changed = true; hashedThisRun[row.Sha256] = file;
                    }
                    ReadOnly(file); stamps.Add(new(physical[i], row.Bytes, new FileInfo(file).LastWriteTimeUtc.Ticks)); completed++;
                    Report(warm ? "Validate cached metadata" : "Verify existing content", physical[i]);
                }
            }
            catch (Exception error) when (error is InvalidDataException or IOException or UnauthorizedAccessException) { failure = error.Message; }
            if (failure is null)
            {
                if (!warm || changed) { Report("Commit verified receipt", force: true); WriteAppReceipt(Path.Combine(root, ResourcesFolder), new(2, identity, options.TrustedBootIdentity, stamps.ToArray()), io); }
                io.Policy = warm ? "same-boot receipt plus all-file metadata" : "full verification: new or unknown boot";
                if (journalIssue is not null)
                {
                    File.Delete(Path.Combine(root, JournalName));
                    RemoveAbandoned(root);
                    io.Policy = "recovered content journal after full verification";
                }
                RetireLegacyEpochs(root, io, install);
                io.ElapsedSeconds = timer.Elapsed.TotalSeconds; Report("Content ready", force: true);
                return deployment;
            }
            io.Policy = "rebuild: " + failure; completed = 0; processed = 0;
        }

        // Build the new folders beside the current ones, reusing every unchanged file.
        string pendingName = PendingPrefix + Guid.NewGuid().ToString("N"), pending = Path.Combine(root, pendingName);
        Directory.CreateDirectory(pending); NoLink(pending);
        var reuse = new Dictionary<string, (string Path, long Bytes, long TrustedTicks)>(StringComparer.OrdinalIgnoreCase);
        string[] previousFolders = Array.Empty<string>();
        if (current is { Index: { } previous })
        {
            bool previousWarm = journalIssue is null && !string.IsNullOrWhiteSpace(options.TrustedBootIdentity) &&
                current.Receipt.BootIdentity == options.TrustedBootIdentity;
            string previousAssets = Relative(previous.AssetRoot);
            for (int i = 0; i < previous.Files.Length && i < current.Receipt.Files.Length; i++)
            {
                var stamp = current.Receipt.Files[i]; var row = previous.Files[i];
                if (stamp.Path != PhysicalPath(row.Path, previousAssets) || stamp.Bytes != row.Bytes) { reuse.Clear(); break; }
                reuse.TryAdd(row.Sha256, (Path.Combine(root, Native(stamp.Path)), row.Bytes, previousWarm ? stamp.LastWriteUtcTicks : -1));
            }
            previousFolders = OwnedFolders(previous.Files.Select(row => PhysicalPath(row.Path, previousAssets)).ToArray());
        }
        string? legacyEpoch = NewestLegacyEpoch(root);
        int reusedCurrent = 0, reusedLegacy = 0;
        var canonicalByHash = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var built = new List<Stamp>(physical.Length);
        Report("Copy and verify");
        for (int i = 0; i < physical.Length; i++)
        {
            cancellation.ThrowIfCancellationRequested(); var row = index.Files[i];
            string file = Path.Combine(pending, Native(physical[i])); Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            bool alias = canonicalByHash.TryGetValue(row.Sha256, out string? canonical);
            if (alias && options.CreateVerifiedHardLink is not null && options.CreateVerifiedHardLink(canonical!, file, row.Bytes))
            {
                if (options.SameFile is null || !options.SameFile(canonical!, file)) throw new IOException("Alias materializer did not prove real same-file identity.");
                NoLink(file); if (new FileInfo(file).Length != row.Bytes) throw new InvalidDataException("Hardlinked alias length differs.");
                io.HardlinkedAliases++; processed += row.Bytes;
            }
            else if (!alias && reuse.TryGetValue(row.Sha256, out var earlier) && earlier.Bytes == row.Bytes &&
                Reuse(earlier.Path, file, row, earlier.TrustedTicks, options, io, ref processed, cancellation)) reusedCurrent++;
            else if (!alias && legacyEpoch is not null &&
                Reuse(Path.Combine(legacyEpoch, Native(Relative(row.Path))), file, row, -1, options, io, ref processed, cancellation)) reusedLegacy++;
            else
            {
                using var input = alias ? new FileStream(canonical!, FileMode.Open, FileAccess.Read, FileShare.Read) : compact?.OpenBlob(row.Sha256) ?? source.OpenRead(row.Path);
                if (!alias) io.SourceFilesOpened++;
                using var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); long count = 0; int n;
                while ((n = input.Read(buffer)) > 0)
                {
                    cancellation.ThrowIfCancellationRequested(); count += n; if (alias) io.LocalAliasBytesRead += n; else io.SourceBytesRead += n;
                    if (count > row.Bytes) throw new InvalidDataException("Source stream longer than pinned file: " + row.Path);
                    hash.AppendData(buffer, 0, n); output.Write(buffer, 0, n); processed += n; Report("Copy and verify", physical[i]);
                }
                if (count != row.Bytes || !Convert.ToHexString(hash.GetHashAndReset()).Equals(row.Sha256, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Source length/hash mismatch: " + row.Path);
                output.Flush(); io.BufferedFileFlushes++;
                if (!alias) io.UniqueBlobsCopied++;
            }
            if (!alias) canonicalByHash[row.Sha256] = file;
            ReadOnly(file);
            var stamp = new FileInfo(file); if (stamp.Length != row.Bytes) throw new InvalidDataException("Copied/verified file length changed: " + row.Path);
            built.Add(new(physical[i], row.Bytes, stamp.LastWriteTimeUtc.Ticks)); completed++;
            Report("Copy and verify", physical[i]);
        }
        cancellation.ThrowIfCancellationRequested();
        Report("Commit verified receipt", force: true);
        string resources = Path.Combine(pending, ResourcesFolder);
        using (var stream = new FileStream(Path.Combine(resources, AppIndexName), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        { stream.Write(bytes); stream.Flush(true); }
        WriteAppReceipt(resources, new(2, identity, options.TrustedBootIdentity, built.ToArray()), io);
        cancellation.ThrowIfCancellationRequested();
        Report("Publish content folders", force: true);
        string[] retire = previousFolders.Where(folder => !install.Contains(folder, StringComparer.Ordinal)).ToArray();
        var journal = new SwapJournal(2, pendingName, RetiredPrefix + Guid.NewGuid().ToString("N"), install, retire);
        string journalPath = Path.Combine(root, JournalName), journalPending = journalPath + ".pending-" + Guid.NewGuid().ToString("N");
        using (var stream = new FileStream(journalPending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        { JsonSerializer.Serialize(stream, journal, AppFolderJson.Default.SwapJournal); stream.Flush(true); }
        File.Move(journalPending, journalPath, true);
        CompleteSwap(root, journal);
        if (journalIssue is not null) RemoveAbandoned(root);
        string action = current is null ? "first copy" : "update";
        io.Policy = (io.Policy.Length > 0 ? io.Policy + "; " : "") +
            $"{action}: {reusedCurrent} files reused from the current folders, {reusedLegacy} from older epoch {Path.GetFileName(legacyEpoch) ?? "(none)"}, {io.UniqueBlobsCopied} copied from the package";
        RetireLegacyEpochs(root, io, install);
        io.ElapsedSeconds = timer.Elapsed.TotalSeconds; Report("Content ready", force: true);
        return deployment;
    }

    // assets/X -> TrainzResources/X; every other logical folder keeps its name.
    private static string PhysicalPath(string logical, string assetRoot)
    {
        string path = Relative(logical);
        if (path == assetRoot) return ResourcesFolder;
        return path.StartsWith(assetRoot + "/", StringComparison.Ordinal) ? ResourcesFolder + path[assetRoot.Length..] : path;
    }

    // The folders this deployment owns below the app files folder, TrainzResources last (it carries the receipt).
    private static string[] OwnedFolders(string[] physical)
    {
        var folders = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string path in physical)
        {
            int slash = path.IndexOf('/');
            if (slash <= 0) throw new InvalidDataException("Top-level content file has no owned folder: " + path);
            string folder = path[..slash];
            if (!SafeFolder(folder)) throw new InvalidDataException("Content folder is reserved for user or older data: " + folder);
            folders.Add(folder);
        }
        if (!folders.Remove(ResourcesFolder)) throw new InvalidDataException("Index has no TrainzResources asset root.");
        return folders.Append(ResourcesFolder).ToArray();
    }

    private static bool SafeFolder(string name) => name.Length > 0 && !name.StartsWith('.') && !name.Contains('/') && !name.Contains('\\') &&
        !ReservedFolders.Any(reserved => reserved.Equals(name, StringComparison.OrdinalIgnoreCase));

    private static string Native(string relative) => relative.Replace('/', Path.DirectorySeparatorChar);

    private static void ReadOnly(string file)
    {
        var attributes = File.GetAttributes(file);
        if ((attributes & FileAttributes.ReadOnly) == 0) File.SetAttributes(file, attributes | FileAttributes.ReadOnly);
    }

    private static bool FileHashMatches(string file, string sha256, Metrics io, ref long processed, CancellationToken cancellation, bool isExisting)
    {
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (isExisting) io.ExistingFilesOpened++;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256); byte[] buffer = new byte[65536]; int n;
        while ((n = stream.Read(buffer)) > 0)
        {
            cancellation.ThrowIfCancellationRequested(); hash.AppendData(buffer, 0, n); processed += n;
            if (isExisting) io.ExistingBytesRead += n; else io.LocalAliasBytesRead += n;
        }
        return Convert.ToHexString(hash.GetHashAndReset()).Equals(sha256, StringComparison.OrdinalIgnoreCase);
    }

    // Hardlink an earlier verified file into the pending folder. Unless the same-boot receipt vouches for it, the
    // linked bytes are hashed; a mismatch removes only the new link and the caller copies from the package.
    private static bool Reuse(string candidate, string target, ContentFile row, long trustedTicks, Options options, Metrics io,
        ref long processed, CancellationToken cancellation)
    {
        if (options.CreateVerifiedHardLink is null || !File.Exists(candidate)) return false;
        try { NoLink(candidate); } catch (IOException) { return false; }
        var info = new FileInfo(candidate);
        if (info.Length != row.Bytes) return false;
        bool trusted = trustedTicks >= 0 && info.LastWriteTimeUtc.Ticks == trustedTicks;
        if (!options.CreateVerifiedHardLink(candidate, target, row.Bytes)) return false;
        if (options.SameFile is null || !options.SameFile(candidate, target)) throw new IOException("Alias materializer did not prove real same-file identity.");
        NoLink(target);
        long before = processed;
        if (!trusted && !FileHashMatches(target, row.Sha256, io, ref processed, cancellation, isExisting: false))
        {
            // The link shares the earlier file's read-only flag; lift it only to remove the new name.
            var attributes = File.GetAttributes(target);
            if ((attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(target, attributes & ~FileAttributes.ReadOnly);
            File.Delete(target); processed = before;
            if (File.Exists(candidate) && (attributes & FileAttributes.ReadOnly) != 0) File.SetAttributes(candidate, attributes);
            return false;
        }
        if (trusted) processed += row.Bytes;
        io.HardlinkedAliases++;
        return true;
    }

    private static Published? ReadPublished(string root)
    {
        string resources = Path.Combine(root, ResourcesFolder), path = Path.Combine(resources, AppReceiptName);
        if (!File.Exists(path)) return null;
        NoLink(resources); NoLink(path);
        if (new FileInfo(path).Length > 16 * 1024 * 1024) throw new InvalidDataException("Oversized content receipt.");
        Envelope envelope;
        try { envelope = JsonSerializer.Deserialize(File.ReadAllBytes(path), DeploymentJson.Default.Envelope) ?? throw new InvalidDataException("Empty receipt."); }
        catch (JsonException error) { throw new InvalidDataException("Corrupt content receipt.", error); }
        var receipt = envelope.Payload;
        if (receipt is null || receipt.Version != 2 || receipt.Files is null || receipt.IndexSha256 is not { Length: 64 } ||
            Hash(JsonSerializer.SerializeToUtf8Bytes(receipt, DeploymentJson.Default.Receipt)) != envelope.PayloadSha256)
            throw new InvalidDataException("Content receipt identity/checksum mismatch.");
        ContentIndex? index = null;
        string stored = Path.Combine(resources, AppIndexName);
        if (File.Exists(stored) && new FileInfo(stored).Length <= 16 * 1024 * 1024)
        {
            NoLink(stored); byte[] bytes = File.ReadAllBytes(stored);
            if (Hash(bytes) == receipt.IndexSha256)
            {
                var parsed = JsonSerializer.Deserialize(bytes, DeploymentJson.Default.ContentIndex);
                if (parsed is { Version: 1, Files.Length: > 0 } && parsed.Files.Length == receipt.Files.Length) index = parsed;
            }
        }
        return new(receipt, index);
    }

    private static void WriteAppReceipt(string resources, Receipt receipt, Metrics io)
    {
        string target = Path.Combine(resources, AppReceiptName), pending = target + ".pending-" + Guid.NewGuid().ToString("N");
        var envelope = new Envelope(Hash(JsonSerializer.SerializeToUtf8Bytes(receipt, DeploymentJson.Default.Receipt)), receipt);
        using (var stream = new FileStream(pending, FileMode.CreateNew, FileAccess.Write, FileShare.None))
        { JsonSerializer.Serialize(stream, envelope, DeploymentJson.Default.Envelope); stream.Flush(true); io.DurableReceiptFlushes++; }
        File.Move(pending, target, true);
    }

    // Each step is repeatable: a folder already moved is skipped, so a swap cut short is finished here.
    private static void CompleteSwap(string root, SwapJournal journal)
    {
        string pending = Path.Combine(root, journal.Pending), retired = Path.Combine(root, journal.Retired);
        foreach (string folder in journal.Install)
        {
            string staged = Path.Combine(pending, folder), live = Path.Combine(root, folder);
            if (!Directory.Exists(staged)) continue;
            if (Directory.Exists(live)) Displace(live, Path.Combine(retired, folder));
            Directory.Move(staged, live);
        }
        foreach (string folder in journal.Retire)
        {
            string live = Path.Combine(root, folder);
            if (Directory.Exists(live)) Displace(live, Path.Combine(retired, folder));
        }
        File.Delete(Path.Combine(root, JournalName));
        if (DeleteTree(retired) | DeleteTree(pending)) MarkReadOnly(root, journal.Install);
    }

    private static void Displace(string live, string retiredFolder)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(retiredFolder)!);
        if (Directory.Exists(retiredFolder)) DeleteTree(retiredFolder);
        Directory.Move(live, retiredFolder);
    }

    private static string? FinishInterruptedSwap(string root)
    {
        string path = Path.Combine(root, JournalName);
        if (!File.Exists(path)) return null;
        NoLink(path);
        SwapJournal journal;
        try
        {
            if (new FileInfo(path).Length > 64 * 1024) return "oversized content swap journal";
            journal = JsonSerializer.Deserialize(File.ReadAllBytes(path), AppFolderJson.Default.SwapJournal)
                ?? throw new InvalidDataException("Empty content swap journal.");
            bool Owned(string? name, string prefix) => name is not null && name.StartsWith(prefix, StringComparison.Ordinal) &&
                name.Length == prefix.Length + 32 && name[prefix.Length..].All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
            if (journal.Version != 2 || !Owned(journal.Pending, PendingPrefix) || !Owned(journal.Retired, RetiredPrefix) ||
                journal.Install is null || journal.Retire is null || journal.Install.Concat(journal.Retire).Any(folder => folder is null || !SafeFolder(folder)))
                return "invalid content swap journal folder list";
        }
        catch (JsonException error) { return "unreadable content swap journal: " + error.Message; }
        catch (InvalidDataException error) { return error.Message; }
        CompleteSwap(root, journal);
        return null;
    }

    // Pending and retired folders left without a journal never became the live content.
    private static void RemoveAbandoned(string root)
    {
        foreach (string directory in Directory.EnumerateDirectories(root))
        {
            string name = Path.GetFileName(directory);
            if (name.StartsWith(PendingPrefix, StringComparison.Ordinal) || name.StartsWith(RetiredPrefix, StringComparison.Ordinal))
                DeleteTree(directory);
        }
        foreach (string file in Directory.EnumerateFiles(root, JournalName + ".pending-*")) File.Delete(file);
    }

    private static bool LegacyEpochName(string name) => name.Length >= 64 && name[..64].All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f') &&
        (name.Length == 64 || name[64..].StartsWith(".pending-", StringComparison.Ordinal));

    // The newest completed epoch from the older files/content layout (its receipt marks completion).
    private static string? NewestLegacyEpoch(string root)
    {
        string folder = Path.Combine(root, LegacyEpochFolder);
        if (!Directory.Exists(folder)) return null;
        try
        {
            NoLink(folder);
            return Directory.EnumerateDirectories(folder).Where(path => Path.GetFileName(path) is { Length: 64 } name && LegacyEpochName(name) &&
                    File.Exists(Path.Combine(path, ReceiptName)))
                .OrderByDescending(path => File.GetLastWriteTimeUtc(Path.Combine(path, ReceiptName))).FirstOrDefault();
        }
        catch (IOException) { return null; }
    }

    private static void RetireLegacyEpochs(string root, Metrics io, string[] live)
    {
        string folder = Path.Combine(root, LegacyEpochFolder);
        if (!Directory.Exists(folder)) return;
        int retired = 0; string? problem = null; bool lifted = false;
        try
        {
            NoLink(folder);
            foreach (string epoch in Directory.EnumerateDirectories(folder).ToArray())
                if (LegacyEpochName(Path.GetFileName(epoch))) { lifted |= DeleteTree(epoch); retired++; }
            if (!Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { problem = error.Message; }
        if (lifted) MarkReadOnly(root, live);
        if (retired > 0 || problem is not null)
            io.Policy = (io.Policy.Length > 0 ? io.Policy + "; " : "") + $"removed {retired} older content epochs" + (problem is null ? "" : " (stopped: " + problem + ")");
    }

    // Content files are read-only; links are removed, never followed. Android unlinks a read-only name directly.
    // Where a platform refuses (Windows), the flag is lifted first; it is shared with any hardlink of the same file,
    // so the caller then re-marks the live folders. Returns whether any flag was lifted.
    private static bool DeleteTree(string path)
    {
        if (!Directory.Exists(path)) return false;
        bool lifted = false;
        var directory = new DirectoryInfo(path);
        if ((directory.Attributes & FileAttributes.ReparsePoint) != 0) { directory.Delete(); return false; }
        foreach (var entry in directory.EnumerateFileSystemInfos())
        {
            if (entry is DirectoryInfo child && (child.Attributes & FileAttributes.ReparsePoint) == 0) { lifted |= DeleteTree(child.FullName); continue; }
            try { entry.Delete(); }
            catch (UnauthorizedAccessException) when (entry is FileInfo)
            {
                File.SetAttributes(entry.FullName, FileAttributes.Normal); lifted = true;
                File.Delete(entry.FullName);
            }
        }
        directory.Delete();
        return lifted;
    }

    private static void MarkReadOnly(string root, IEnumerable<string> folders)
    {
        foreach (string folder in folders)
        {
            string live = Path.Combine(root, folder);
            if (!Directory.Exists(live)) continue;
            foreach (string file in Directory.EnumerateFiles(live, "*", SearchOption.AllDirectories))
                if (!Path.GetFileName(file).StartsWith(".verified-content-", StringComparison.Ordinal)) ReadOnly(file);
        }
    }
}
