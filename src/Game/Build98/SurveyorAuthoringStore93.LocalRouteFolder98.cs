using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public static partial class SurveyorAuthoringStore93
{
    private const int RouteFolderMiB98 = 1024 * 1024;
    private static readonly string[] RequiredRouteMembers98 =
    ["route/config.chump", "session/config.chump", "route/mapfile.gnd", "route/mapfile.trk",
        "route/mapfile.obs", "session/profile.dat"];

    public static void QueueLocalRouteFolder98(string state, Stream manifestSource,
        Func<string, Stream?> openMember, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using var manifestBytes = new MemoryStream();
        var buffer = new byte[64 * 1024];
        var (_, digest) = CopyRouteFolderStream98(manifestSource, manifestBytes, buffer,
            8 * RouteFolderMiB98, ManifestName, cancellation);
        Manifest manifest;
        try
        {
            manifest = JsonSerializer.Deserialize(manifestBytes.ToArray(), StoreJson98.Default.Manifest)
                ?? throw new InvalidDataException("The Surveyor export manifest is empty.");
        }
        catch (JsonException error)
        {
            throw new InvalidDataException("The Surveyor export manifest is unreadable.", error);
        }
        if (manifest.Schema != "trainslabz-surveyor-envelope/1" || !RouteFolderDigest98(manifest.AuthoringSha256) ||
            manifest.NativeHashes is null || manifest.NativeHashes.Count > 4096 ||
            !RequiredRouteMembers98.All(manifest.NativeHashes.ContainsKey))
            throw new InvalidDataException("The Surveyor export is missing its native route and paired profile.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, hash) in manifest.NativeHashes)
            if (!RouteFolderDigest98(hash) || !SafeRouteFolderMember98(name) || !names.Add(name))
                throw new InvalidDataException($"Invalid Surveyor export member '{name}'.");

        string inbox = Path.Combine(PlayerDataLayout98.Editing(state), "route-inbox");
        UserSessionRegistry93.NoLinks(inbox);
        Directory.CreateDirectory(inbox);
        string destination = Path.Combine(inbox, digest);
        UserSessionRegistry93.NoLinks(destination);
        if (Directory.Exists(destination))
        {
            if (File.Exists(Path.Combine(destination, "receipt.json")))
            {
                string request = Path.Combine(destination, LocalRoutePackages98.ReimportRequest98);
                UserSessionRegistry93.NoLinks(request);
                using var requested = new FileStream(request, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
            }
            return;
        }
        string temporary = Path.Combine(inbox, ".route-copying-" + Guid.NewGuid().ToString("N"));
        string envelope = Path.Combine(temporary, "envelope");
        Directory.CreateDirectory(envelope);
        try
        {
            File.WriteAllBytes(Path.Combine(envelope, ManifestName), manifestBytes.ToArray());
            CopyMember(DocumentName, manifest.AuthoringSha256, 8 * RouteFolderMiB98);
            long remaining = 512L * RouteFolderMiB98;
            foreach (var (name, hash) in manifest.NativeHashes)
                remaining -= CopyMember("native/" + name, hash, Math.Min(remaining, 128L * RouteFolderMiB98));
            cancellation.ThrowIfCancellationRequested();
            try { Directory.Move(temporary, destination); }
            catch (IOException) when (Directory.Exists(destination)) { UserSessionRegistry93.NoLinks(destination); }
        }
        finally
        {
            if (Directory.Exists(temporary)) Directory.Delete(temporary, recursive: true);
        }

        long CopyMember(string relative, string expected, long limit)
        {
            cancellation.ThrowIfCancellationRequested();
            using var input = openMember(relative) ?? throw new InvalidDataException($"Missing Surveyor export member '{relative}'.");
            string file = Path.Combine(envelope, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            using var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            var (size, actual) = CopyRouteFolderStream98(input, output, buffer, limit, relative, cancellation);
            if (actual != expected) throw new InvalidDataException($"Surveyor export checksum differs for '{relative}'.");
            output.Flush(flushToDisk: true);
            return size;
        }
    }

    private static (long Size, string Hash) CopyRouteFolderStream98(Stream source, Stream output,
        byte[] buffer, long limit, string member, CancellationToken cancellation)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long size = 0;
        int count;
        while ((count = source.Read(buffer, 0, buffer.Length)) != 0)
        {
            cancellation.ThrowIfCancellationRequested();
            size += count;
            if (size > limit) throw new InvalidDataException($"Surveyor export member '{member}' exceeds its byte budget.");
            hash.AppendData(buffer, 0, count);
            output.Write(buffer, 0, count);
        }
        return (size, Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant());
    }

    private static bool RouteFolderDigest98(string? value)
        => value is { Length: 64 } && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');

    private static bool SafeRouteFolderMember98(string path)
        => path.Length <= 1024 && path.Split('/').All(part => part.Length is > 0 and <= 255 &&
            !part.EndsWith('.') && !part.EndsWith(' ') && !part.EndsWith(".tzarc", StringComparison.OrdinalIgnoreCase) &&
            !part.Any(c => char.IsControl(c) || "\\<>:\"|?*".Contains(c)) &&
            !System.Text.RegularExpressions.Regex.IsMatch(part.Split('.')[0].TrimEnd(),
                @"^(CON|PRN|AUX|NUL|(?:COM|LPT)[1-9¹²³])$", System.Text.RegularExpressions.RegexOptions.IgnoreCase |
                System.Text.RegularExpressions.RegexOptions.CultureInvariant));
}
