using System.IO.Compression;
using System.Text;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class PreparedRuntimeScenes98
{
    private const string WindowsOriginal98 = ".original-archive";
    private const string WindowsOriginalDigest98 = ".original-archive.sha256";

    // The scene resolver runs before the desktop's ordinary asset inbox startup.
    // Leave a recognized but rejected scene to its own diagnostics.
    internal static bool IsWindowsSceneArchive98(string source)
    {
        bool hasReceipt = false;
        try
        {
            UserSessionRegistry93.NoLinks(source);
            using var stream = File.OpenRead(source);
            if (stream.Length > LocalKuidPackage98.MaximumArchiveBytes) return false;
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            if (archive.GetEntry(ReceiptName) is not { } receipt) return false;
            hasReceipt = true;
            using var input = receipt.Open();
            using var bytes = new MemoryStream();
            CopyBounded(input, bytes, ReceiptLimit, CancellationToken.None);
            bytes.Position = 0;
            using var doc = JsonDocument.Parse(bytes);
            return doc.RootElement.TryGetProperty("schema", out var schema) && schema.GetString() == Schema;
        }
        catch (Exception error) when (IsDataError(error)) { return hasReceipt; }
    }

    // Runs under startup.lock. Receipt and members are staged before claiming the archive.
    // A claimed transaction becomes a loose source, so withdrawal can retire it normally.
    private static void ImportWindowsSceneArchives98(string? state, string inbox)
    {
        string pendingRoot = Member(inbox, ".windows-archive-pending");
        string outerInbox = Path.GetDirectoryName(inbox)!;
        UserSessionRegistry93.NoLinks(pendingRoot);
        if (Directory.Exists(pendingRoot))
        {
            foreach (string pending in Directory.EnumerateDirectories(pendingRoot).Order(StringComparer.Ordinal))
            {
                string leaf = Path.GetFileName(pending);
                if (leaf.StartsWith(".pending-", StringComparison.Ordinal)) leaf = leaf[9..];
                if (!Guid.TryParseExact(leaf, "N", out _)) continue;
                Finish(pending);
            }
        }
        if (!Directory.Exists(outerInbox)) return;
        foreach (string source in Directory.EnumerateFiles(outerInbox).Where(IsZip).Order(StringComparer.Ordinal))
        {
            if (!IsWindowsSceneArchive98(source)) continue;
            string pending = Member(pendingRoot, Guid.NewGuid().ToString("N"));
            try { _ = TryQueueArchive(state, source, CancellationToken.None, pending); }
            catch (Exception error) when (IsDataError(error))
            {
                DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", Path.GetFileName(source) + ": " + error.Message);
            }
            Finish(pending);
        }

        void Finish(string pending)
        {
            try
            {
                UserSessionRegistry93.NoLinks(pending);
                if (!Directory.Exists(pending)) return;
                string original = Member(pending, WindowsOriginal98);
                UserSessionRegistry93.NoLinks(original);
                var copies = Directory.Exists(original) ? Directory.EnumerateFileSystemEntries(original).Take(2).ToArray() : [];
                if (copies.Length == 0)
                {
                    Directory.Delete(pending, recursive: true);
                    return;
                }
                if (copies.Length != 1 || !File.Exists(copies[0]) || !IsZip(copies[0]))
                    throw new InvalidDataException("The retained prepared scene transaction has an invalid original archive.");
                UserSessionRegistry93.NoLinks(copies[0]);
                string digest = Encoding.UTF8.GetString(ReadReceipt(Member(pending, WindowsOriginalDigest98)));
                if (!IsSha(digest) || HashFile(copies[0]) != digest)
                    throw new InvalidDataException("The claimed prepared scene ZIP changed before publication. Its source is retained.");
                var package = ReadPackage(pending);
                string target = Member(inbox, $"windows-{package.Map}-{Path.GetFileName(pending)}");
                UserSessionRegistry93.NoLinks(target);
                Directory.Move(pending, target);
                DebugLog.Add(DebugSeverity.Info, "prepared-runtime-scene", Path.GetFileName(copies[0]) +
                    " queued. Source copy saved to " + target);
            }
            catch (Exception error) when (IsDataError(error))
            {
                DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", pending + ": " + error.Message);
            }
        }

        static bool IsZip(string path) => Path.GetExtension(path).Equals(".zip", StringComparison.OrdinalIgnoreCase);
    }
}
