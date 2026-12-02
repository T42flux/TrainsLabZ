using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

public static partial class PreparedRuntimeScenes98
{
    internal sealed record LibraryRoute(string Map, string Kuid, string Name, string Digest,
        long Bytes, DateTime InstalledUtc, string? Config, string? ConfigSha);

    private static string Store98(string? state) =>
        Path.GetFullPath(Path.Combine(PlayerDataLayout98.LocalRoutes(state), "prepared-runtime98"));

    private static FileStream OpenStartupLock98(string store, CancellationToken cancellation = default)
    {
        string guard = Member(store, "startup.lock");
        UserSessionRegistry93.NoLinks(guard);
        Directory.CreateDirectory(store);
        long deadline = Environment.TickCount64 + 2_000;
        while (true)
        {
            cancellation.ThrowIfCancellationRequested();
            try { return new FileStream(guard, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (IOException) when (Environment.TickCount64 < deadline) { Thread.Sleep(50); }
        }
    }

    private static bool IsInstalledView98(string assets, string store)
    {
        var view = new DirectoryInfo(assets);
        return IsSha(view.Name) && view.Parent is { } parent &&
            string.Equals(parent.FullName, Path.Combine(store, "views"),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    internal static IReadOnlyList<LibraryRoute> Library98(string assets, string? state)
    {
        var result = new List<LibraryRoute>();
        string store = Store98(state);
        if (!IsInstalledView98(assets, store)) return result;
        UserSessionRegistry93.NoLinks(assets);
        using var registry = JsonDocument.Parse(ReadReceipt(Member(assets, Registry)));
        foreach (var route in registry.RootElement.GetProperty("maps").EnumerateArray())
        {
            if (route.GetProperty("id").GetString() is not { } map || !IsMapId(map)) continue;
            try
            {
                if (SceneDigest(assets, map) is not { } digest) continue;
                var package = ReadPackage(Path.Combine(store, "packages", digest));
                if (package.Map != map || package.Digest != digest)
                    throw new InvalidDataException("Prepared library route identity differs: " + map);
                string prefix = $"maps/{map}/";
                using var manifest = JsonDocument.Parse(ReadReceipt(Member(package.Folder, prefix + Registry)));
                var source = manifest.RootElement.GetProperty("sourceRoute");
                string? config = null;
                string? configSha = null;
                if (source.TryGetProperty("config", out var folder) && folder.ValueKind == JsonValueKind.String)
                {
                    string relative = prefix + folder.GetString() + "/config.chump";
                    if (package.Files.TryGetValue(relative, out configSha)) config = Member(package.Folder, relative);
                }
                long bytes = 0;
                foreach (string member in package.Files.Keys)
                {
                    string path = Member(package.Folder, member);
                    UserSessionRegistry93.NoLinks(path);
                    bytes = checked(bytes + new FileInfo(path).Length);
                }
                result.Add(new(map, package.Kuid, manifest.RootElement.GetProperty("name").GetString() ?? map,
                    digest, bytes, File.GetCreationTimeUtc(Member(package.Folder, ReceiptName)), config, configSha));
            }
            catch (Exception error) when (IsDataError(error))
            {
                DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", map + ": " + error.Message);
            }
        }
        return result;
    }

    internal static string QueueLibraryRemoval98(string assets, string? state, string map, string digest)
    {
        try
        {
            string store = Store98(state);
            if (!IsMapId(map) || !IsSha(digest) || !IsInstalledView98(assets, store))
                return "The selected installed route has changed. Reopen Imported Content.";
            using var gate = OpenStartupLock98(store);
            if (SceneDigest(assets, map) != digest)
                return "The selected installed route has changed. Reopen Imported Content.";
            PublishSelector98(Withdrawal98(Inbox(state), map, digest), digest);
            return "Route removal queued. Restart TrainzLab to apply it. Your saves are kept.";
        }
        catch (Exception error) when (IsDataError(error))
        {
            return "Could not queue the route removal: " + error.Message;
        }
    }

    private static string Withdrawal98(string inbox, string map, string digest) =>
        Member(inbox, $".withdrawals/{map}.{digest}");

    private static void PublishSelector98(string path, string digest)
    {
        UserSessionRegistry93.NoLinks(path);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string pending = path + ".pending-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(pending, digest);
            File.Move(pending, path, overwrite: true);
        }
        finally { if (File.Exists(pending)) File.Delete(pending); }
    }

    // Runs under the scene startup lock. Retire only selectors and inbox copies that
    // still name the exact revision selected in the UI. A different replacement survives.
    private static HashSet<(string Map, string Digest)> ApplyLibraryRemovals98(string inbox)
    {
        var excluded = new HashSet<(string Map, string Digest)>();
        string markers = Path.Combine(inbox, ".withdrawals");
        if (!Directory.Exists(markers)) return excluded;
        UserSessionRegistry93.NoLinks(markers);
        foreach (string marker in Directory.EnumerateFiles(markers))
        {
            string name = Path.GetFileName(marker);
            int separator = name.IndexOf('.');
            if (separator <= 0) continue;
            string map = name[..separator], digest = name[(separator + 1)..];
            if (!IsMapId(map) || !IsSha(digest)) continue;
            try
            {
                if (Encoding.UTF8.GetString(ReadReceipt(marker)) != digest)
                    throw new InvalidDataException("Invalid queued route revision.");
                excluded.Add((map, digest));
                string retired = Member(inbox, ".retired/" + digest);
                UserSessionRegistry93.NoLinks(retired);
                Directory.CreateDirectory(retired);
                foreach (string folder in LooseSceneFolders98(inbox).ToArray())
                {
                    string receipt = Member(folder, ReceiptName);
                    if (File.Exists(receipt) && ReadLibraryIdentity98(receipt) == (map, digest))
                        Directory.Move(folder, Path.Combine(retired, Guid.NewGuid().ToString("N")));
                }
                string active = Member(inbox, ".active/" + map);
                if (File.Exists(active) && Encoding.UTF8.GetString(ReadReceipt(active)) == digest)
                    File.Move(active, Path.Combine(retired, Guid.NewGuid().ToString("N") + ".selection"));
                string companions = Member(inbox, ".companions/" + digest);
                UserSessionRegistry93.NoLinks(companions);
                if (File.Exists(companions)) File.Delete(companions);
                File.Delete(marker);
            }
            catch (Exception error) when (IsDataError(error))
            {
                DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", map + ": " + error.Message);
            }
        }
        return excluded;
    }

    private static (string? Map, string? Digest) ReadLibraryIdentity98(string path)
    {
        try
        {
            byte[] receipt = ReadReceipt(path);
            using var document = JsonDocument.Parse(receipt);
            return (document.RootElement.GetProperty("map").GetString(), Hash(receipt));
        }
        catch (Exception error) when (IsDataError(error))
        {
            DebugLog.Add(DebugSeverity.Warning, "prepared-runtime-scene", error.Message);
            return default;
        }
    }
}
