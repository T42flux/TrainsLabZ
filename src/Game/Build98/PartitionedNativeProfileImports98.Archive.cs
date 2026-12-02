using System.IO.Compression;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class PartitionedNativeProfileImports98
{
    public static bool TryQueueArchive(string state, string filename, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        UserSessionRegistry93.NoLinks(filename);
        using var stream = File.OpenRead(filename);
        if (stream.Length > LocalKuidPackage98.MaximumArchiveBytes)
            throw new InvalidDataException("The prepared profile ZIP exceeds the 256 MiB limit.");
        ZipArchive? archive = null;
        ZipArchiveEntry? receipt;
        try
        {
            archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            receipt = archive.GetEntry(CaptureName);
        }
        catch (InvalidDataException)
        {
            archive?.Dispose();
            return false;
        }

        using (archive)
        {
            if (receipt is null) return false;
            if (archive.Entries.Count > 4100)
                throw new InvalidDataException("The prepared profile ZIP has too many members.");
            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in archive.Entries)
                if (!entries.TryAdd(entry.FullName, entry))
                    throw new InvalidDataException("Duplicate native capture archive member " + entry.FullName);

            byte[] bytes;
            using (var input = receipt.Open()) bytes = ReadCaptureStream(input, cancellation);
            Capture capture;
            try { capture = ReadCapture(bytes); }
            catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
            { throw new InvalidDataException("Malformed native profile capture receipt in the ZIP.", error); }
            var expected = capture.Members.Select(member => member.File).ToHashSet(StringComparer.Ordinal);
            expected.Add(CaptureName);
            string optional = Auxiliary + "/" + CaptureName;
            if (entries.TryGetValue(optional, out var auxiliaryEntry))
            {
                expected.Add(optional);
                using var input = auxiliaryEntry.Open();
                var sidecars = ReadAuxiliary(ReadCaptureStream(input, cancellation), capture);
                foreach (var member in sidecars.Members) expected.Add(Auxiliary + "/" + member.File);
            }
            if (!expected.SetEquals(entries.Keys))
                throw new InvalidDataException("The prepared profile ZIP differs from its declared member set.");
            using var manifest = new MemoryStream(bytes, writable: false);
            QueueFolder(state, manifest, relative => entries.GetValueOrDefault(relative)?.Open(), cancellation);
            return true;
        }
    }

    internal static void QueueWindowsDropInputs(string state, string? routeStock = null)
    {
        string inbox = Path.Combine(PlayerDataLayout98.Editing(state), "kuid-inbox");
        if (!Directory.Exists(inbox)) return;
        UserSessionRegistry93.NoLinks(inbox);
        var drops = Directory.EnumerateFileSystemEntries(inbox).Order(StringComparer.Ordinal).ToArray();
        string userData = PlayerDataLayout98.UserData(state);
        try { WindowsClassicSourceDrops98.Resume(userData, inbox, routeStock); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            DebugLog.Add(DebugSeverity.Warning, "local-asset-import", "Classic source recovery: " + error.Message);
        }
        foreach (string source in drops)
        {
            string diagnostic = "partitioned-profile-import";
            try
            {
                if (File.Exists(source) && Path.GetExtension(source).Equals(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    if (PreparedRuntimeScenes98.IsWindowsSceneArchive98(source)) continue;
                    if (!TryQueueArchive(state, source, CancellationToken.None))
                        _ = PreparedLegacyMapImports98.TryQueueArchive(state, source, CancellationToken.None);
                }
                else if (Directory.Exists(source) && PreparedRuntimeScenes98.IsWindowsSceneDrop98(source))
                    continue;
                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, CaptureName)))
                    QueueWindowsFolder(state, source, CaptureName);
                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, PreparedLegacyMapImports98.ReceiptName)))
                    QueueWindowsFolder(state, source, PreparedLegacyMapImports98.ReceiptName);
                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, "package.json")))
                {
                    diagnostic = "local-asset-import";
                    WindowsClassicSourceDrops98.Queue(userData, source, routeStock);
                }
                else if (IsClassicSourceDrop98(source))
                {
                    try { WindowsClassicSourceDrops98.Queue(userData, source, routeStock); }
                    catch (InvalidDataException error)
                    {
                        string detail = error.Message.Contains(LocalKuidPackage98.PrepareClassicSource98, StringComparison.Ordinal)
                            ? error.Message : error.Message + " " + LocalKuidPackage98.PrepareClassicSource98;
                        DebugLog.Add(DebugSeverity.Warning, "local-asset-import", Path.GetFileName(source) + ": " + detail);
                    }
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                DebugLog.Add(DebugSeverity.Warning, diagnostic, Path.GetFileName(source) + ": " + error.Message);
            }
        }
    }

    internal static bool IsClassicSourceDrop98(string source)
    {
        if (File.Exists(source))
            return Path.GetExtension(source).Equals(".cdp", StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(source).Equals(".cdp2", StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(source).Equals(".chump", StringComparison.OrdinalIgnoreCase);
        if (!Directory.Exists(source) || (File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) return false;
        if (HashBucket(Path.GetFileName(source)) || File.Exists(Path.Combine(source, "config.txt")) ||
            File.Exists(Path.Combine(source, "config.chump"))) return true;
        return Directory.EnumerateDirectories(source).Any(directory =>
        {
            if ((File.GetAttributes(directory) & FileAttributes.ReparsePoint) != 0) return false;
            string leaf = Path.GetFileName(directory);
            return HashBucket(leaf) || leaf.StartsWith("kuid ", StringComparison.OrdinalIgnoreCase) ||
                leaf.StartsWith("kuid2 ", StringComparison.OrdinalIgnoreCase) ||
                File.Exists(Path.Combine(directory, "config.txt")) ||
                File.Exists(Path.Combine(directory, "config.chump"));
        });

        static bool HashBucket(string name) => name.Length == 7 && name.StartsWith("hash-", StringComparison.OrdinalIgnoreCase) &&
            Uri.IsHexDigit(name[5]) && Uri.IsHexDigit(name[6]);
    }

    private static void QueueWindowsFolder(string state, string source, string receiptName)
    {
        UserSessionRegistry93.NoLinks(source);
        using var receipt = Open(receiptName) ?? throw new InvalidDataException("The prepared folder receipt moved.");
        if (receiptName == CaptureName)
            QueueFolder(state, receipt, Open, CancellationToken.None);
        else
            _ = PreparedLegacyMapImports98.TryQueueFolder(state, receipt, Open, CancellationToken.None);

        Stream? Open(string relative)
        {
            string path = Path.Combine(source, relative);
            UserSessionRegistry93.NoLinks(path);
            return File.Exists(path) ? File.OpenRead(path) : null;
        }
    }
}
