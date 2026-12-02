using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class WindowsClassicSourceDrops98
{
    internal static void Queue(string userData, string source)
    {
        UserSessionRegistry93.NoLinks(source);
        string retained = Path.Combine(userData, "editing", "classic-source-imports");
        UserSessionRegistry93.NoLinks(retained);
        Directory.CreateDirectory(retained);
        using var guard = OpenLock(retained);
        string pending = Path.Combine(retained, Guid.NewGuid().ToString("N") + ".pending");
        Directory.CreateDirectory(pending);
        // Claim the inbox copy before publishing. An open file that cannot
        // be moved must not enqueue a package that could later reinstall itself.
        string claimed = Path.Combine(pending, Path.GetFileName(source));
        try { MoveSource(source, claimed); }
        catch
        {
            Directory.Delete(pending);
            throw;
        }
        Complete(userData, Path.GetDirectoryName(source)!, pending);
    }

    internal static void Resume(string userData, string inbox)
    {
        string retained = Path.Combine(userData, "editing", "classic-source-imports");
        if (!Directory.Exists(retained)) return;
        UserSessionRegistry93.NoLinks(retained);
        var pendingDrops = Directory.EnumerateDirectories(retained, "*.pending").ToArray();
        if (pendingDrops.Length == 0) return;
        using var guard = OpenLock(retained);
        foreach (string pending in pendingDrops)
        {
            if (!Guid.TryParseExact(Path.GetFileNameWithoutExtension(pending), "N", out _)) continue;
            try { Complete(userData, inbox, pending); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                DebugLog.Add(DebugSeverity.Warning, "local-asset-import", pending + ": " + error.Message);
            }
        }
    }

    private static FileStream OpenLock(string retained)
    {
        string path = Path.Combine(retained, "queue.lock");
        UserSessionRegistry93.NoLinks(path);
        return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
    }

    private static void MoveSource(string source, string target)
    {
        if (Directory.Exists(source)) Directory.Move(source, target);
        else File.Move(source, target);
    }

    private static void Complete(string userData, string inbox, string pending)
    {
        UserSessionRegistry93.NoLinks(pending);
        var entries = Directory.EnumerateFileSystemEntries(pending).Take(2).ToArray();
        if (entries.Length == 0)
        {
            Directory.Delete(pending);
            return;
        }
        if (entries.Length != 1) throw new InvalidDataException("Expected one retained Classic inbox drop.");
        string source = entries[0];
        string name = Path.GetFileName(source);
        UserSessionRegistry93.NoLinks(source);
        try
        {
            bool queued = Directory.Exists(source)
                ? ClassicSourceConsists98.TryQueueFolder(userData, source)
                : ClassicSourceConsists98.TryQueue(userData, source);
            if (!queued) throw new InvalidDataException(LocalKuidPackage98.PrepareClassicSource98);
        }
        catch
        {
            // Preserve both copies if a new drop arrived under the same name.
            string original = Path.Combine(inbox, name);
            if (!File.Exists(original) && !Directory.Exists(original))
            {
                MoveSource(source, original);
                Directory.Delete(pending);
            }
            throw;
        }

        string target = Path.ChangeExtension(pending, null)!;
        Directory.Move(pending, target);
        DebugLog.Add(DebugSeverity.Info, "local-asset-import", name + " queued. Source copy saved to " + target);
    }
}
