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
    private static void QueueCompanions98(string sceneInbox, IEnumerable<Package> packages)
    {
        foreach (var package in packages)
        {
            if (package.Companions.Count == 0) continue;
            string marker = Member(sceneInbox, ".companions/" + package.Digest);
            UserSessionRegistry93.NoLinks(marker);
            if (File.Exists(marker)) continue;
            string inbox = Path.GetDirectoryName(sceneInbox)!;
            foreach (string member in package.Companions)
            {
                string source = Member(package.Folder, member);
                var sourceInfo = new FileInfo(source);
                if (sourceInfo.Length > LocalKuidPackage98.MaximumArchiveBytes)
                    throw new InvalidDataException("Companion archive exceeds the portable package size limit.");
                string digest = package.Files[member];
                string target = Member(inbox, digest + LocalKuidPackage98.Extension);
                UserSessionRegistry93.NoLinks(target);
                if (File.Exists(target) && HashFile(target) == digest) continue;
                string pending = target + ".pending-" + Guid.NewGuid().ToString("N");
                try
                {
                    File.Copy(source, pending);
                    if (HashFile(pending) != digest)
                        throw new InvalidDataException("Companion archive differs from its scene receipt.");
                    File.Move(pending, target, overwrite: false);
                }
                finally { if (File.Exists(pending)) File.Delete(pending); }
            }
            Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
            using var delivered = new FileStream(marker, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        }
    }
}
