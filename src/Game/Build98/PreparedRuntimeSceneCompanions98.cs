using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class PreparedRuntimeScenes98
{
    private static HashSet<string> CompanionMembers98(JsonElement receipt, string prefix,
        Dictionary<string, string> files)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        if (!receipt.TryGetProperty("companionPackages", out var companions)) return result;
        foreach (var entry in companions.EnumerateArray())
        {
            var member = entry.GetString();
            if (member is null || !files.TryGetValue(member, out var digest) ||
                member != prefix + "companion-packages/" + digest + LocalKuidPackage98.Extension || !result.Add(member))
                throw new InvalidDataException("Invalid companion package in prepared route: " + member);
        }
        return result;
    }

    // Hand the normal content installer its own copy. It validates KUIDs and dependencies,
    // publishes to the existing stores, and consumes the inbox file after success.
    private static void QueueCompanions98(string sceneInbox, Package package)
    {
        if (package.Companions.Count == 0) return;
        string marker = Member(sceneInbox, ".companions/" + package.Digest);
        UserSessionRegistry93.NoLinks(marker);
        if (File.Exists(marker)) return;
        string inbox = Path.GetDirectoryName(sceneInbox)!;
        var staged = new List<(string Pending, string Target)>();
        try
        {
            foreach (string member in package.Companions)
            {
                string source = Member(package.Folder, member);
                if (new FileInfo(source).Length > LocalKuidPackage98.MaximumArchiveBytes)
                    throw new InvalidDataException("Companion archive exceeds the portable package size limit.");
                string digest = package.Files[member];
                string target = Member(inbox, digest + LocalKuidPackage98.Extension);
                UserSessionRegistry93.NoLinks(target);
                if (File.Exists(target))
                {
                    if (HashFile(target) != digest)
                        throw new InvalidDataException("Companion target contains different data: " + digest);
                    continue;
                }
                string pending = target + ".pending-" + Guid.NewGuid().ToString("N");
                staged.Add((pending, target));
                File.Copy(source, pending);
                if (HashFile(pending) != digest)
                    throw new InvalidDataException("Companion archive differs from its scene receipt.");
            }
            // Publish only after every member is present and valid. A retry recognizes previously delivered files.
            foreach (var file in staged) File.Move(file.Pending, file.Target, overwrite: false);
            Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
            using var delivered = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }
        finally
        {
            foreach (var file in staged) if (File.Exists(file.Pending)) File.Delete(file.Pending);
        }
    }
}
