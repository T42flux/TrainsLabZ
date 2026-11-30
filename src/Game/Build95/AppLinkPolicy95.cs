namespace TrainzLab.Engine;

/// <summary>build95 (mobile Surveyor "... cannot traverse links"): the storage checks walk every parent folder and refuse
/// links, but Android reaches an app's own storage through OS-managed links such as /data/user/0 -> /data/data and
/// /sdcard -> /storage/emulated/0. Those system mount levels (three or fewer path levels) are not the game's folders,
/// so they are not treated as game links; any link inside the game's own folders is still refused. Desktop unchanged.</summary>
internal static class AppLinkPolicy95
{
    // Installation and default user-state roots can be relocated as Windows directory junctions.
    // Resolve only junctions belonging to those two startup roots. Paths below them still undergo
    // the normal registry/envelope link checks (including previously saved absolute envelope paths).
    internal static string FromOwnerRoot(string path)
    {
        if (!OperatingSystem.IsWindows()) return path;
        string full = Path.GetFullPath(path);
        foreach (var (alias, target) in WindowsOwnerAliases.Value)
        {
            if (full.Equals(alias, StringComparison.OrdinalIgnoreCase)) return target;
            if (full.StartsWith(alias + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                return Path.Combine(target, full.Substring(alias.Length + 1));
        }
        return full;
    }

    private static readonly Lazy<(string Alias, string Target)[]> WindowsOwnerAliases = new(() =>
    {
        var aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        string userRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrainzLab");
        foreach (string owner in new[] { AppContext.BaseDirectory, userRoot })
        {
            var ancestry = new Stack<DirectoryInfo>();
            for (var dir = new DirectoryInfo(Path.GetFullPath(owner)); dir != null; dir = dir.Parent) ancestry.Push(dir);
            string? actual = null;
            foreach (var dir in ancestry)
            {
                actual = actual == null ? dir.FullName : Path.Combine(actual, dir.Name);
                var info = new DirectoryInfo(actual);
                if (!info.Exists || (info.Attributes & FileAttributes.ReparsePoint) == 0) continue;
                if (info.ResolveLinkTarget(true) is not DirectoryInfo resolved) continue;
                actual = resolved.FullName;
                aliases[Path.TrimEndingDirectorySeparator(dir.FullName)] = actual;
            }
        }
        return aliases.OrderByDescending(p => p.Key.Length).Select(p => (p.Key,p.Value)).ToArray();
    });

    internal static string? DefaultStateOverride()
    {
        if (!OperatingSystem.IsWindows()) return null;
        string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrainzLab");
        string physical = FromOwnerRoot(path);
        return physical.Equals(path, StringComparison.OrdinalIgnoreCase) ? null : physical;
    }

    internal static bool IsForeignAlias(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return false;
        var attributes = File.GetAttributes(path);
        return (attributes & FileAttributes.ReparsePoint) != 0 &&
            ((attributes & FileAttributes.Directory) == 0 || !OsManaged(new DirectoryInfo(path)));
    }

    internal static bool OsManaged(FileSystemInfo info)
    {
        if (!OperatingSystem.IsAndroid()) return false;
        string path = info.FullName.TrimEnd('/');
        int levels = 0;
        foreach (char c in path) if (c == '/') levels++;
        return levels <= 3;
    }
}
