using System.IO.Compression;
using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    public static void QueuePreparedLocalKuidFolder98(string userData, Func<string, Stream?> openMember,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using var manifest = new MemoryStream();
        using (var source = openMember("package.json") ??
            throw new InvalidDataException("Choose a prepared folder containing package.json. " + LocalKuidPackage98.PrepareClassicSource98))
        {
            byte[] buffer = new byte[64 * 1024];
            int count;
            while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
            {
                cancellation.ThrowIfCancellationRequested();
                if (manifest.Length + count > 4 * KuidMiB98)
                    throw new InvalidDataException("Package manifest exceeds 4 MiB.");
                manifest.Write(buffer, 0, count);
            }
        }

        Dictionary<string, (long Size, string Sha256)> members;
        try
        {
            using var document = JsonDocument.Parse(manifest.ToArray());
            var root = document.RootElement;
            if (root.GetProperty("schema").GetString() != "trainzlab-prepared-kuid/1")
                throw new InvalidDataException("Unsupported prepared package format.");
            members = ReadPortableMemberDeclarations98(root.GetProperty("members"),
                ReadPortableKuids98(root.GetProperty("assets")));
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new InvalidDataException("Invalid prepared folder manifest.", error);
        }

        string inbox = Path.Combine(userData, "editing", "kuid-inbox");
        UserSessionRegistry93.NoLinks(inbox);
        Directory.CreateDirectory(inbox);
        string name = Path.Combine(inbox, Guid.NewGuid().ToString("N"));
        string temporary = name + ".copying";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                using (var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
                {
                    var manifestEntry = archive.CreateEntry("package.json", CompressionLevel.Fastest);
                    using (var output = manifestEntry.Open()) manifest.WriteTo(output);
                    foreach (var (path, member) in members)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        using var input = openMember(path) ?? throw new InvalidDataException($"Missing prepared member {path}.");
                        using var output = archive.CreateEntry(path, CompressionLevel.Fastest).Open();
                        if (ReadPortableMember98(input, output, member.Size, cancellation) != member.Sha256)
                            throw new InvalidDataException($"Checksum mismatch for prepared member {path}.");
                    }
                }
                if (file.Length > LocalKuidPackage98.MaximumArchiveBytes)
                    throw new InvalidDataException("The queued package exceeds the 256 MiB archive limit.");
                file.Flush(flushToDisk: true);
            }
            cancellation.ThrowIfCancellationRequested();
            File.Move(temporary, name + LocalKuidPackage98.Extension);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }
}
