using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>Transfers a prepared Classic map into app-owned storage without admitting it to Driver.</summary>
public static class PreparedLegacyMapImports98
{
    public const string ReceiptName = "receipt.json";
    private const string Schema = "trainzlab-native-loose-map-preparation/1";
    private const int MiB = 1024 * 1024;
    private static readonly string[] RequiredSource = ["mapfile.gnd", "mapfile.trk", "mapfile.obs"];
    private static readonly HashSet<string> SourceNames = new(
        ["config.chump", "config.txt", "mapfile.gnd", "mapfile.trk", "mapfile.obs", "mapfile.bmk",
            "mapfile.lyr", "mapfile.rlr", "mapfile.trc"], StringComparer.Ordinal);
    private static readonly HashSet<string> PreparedNames = new(
        ["authored_route.json", "authored_route.trk", "authored_terrain.json", "authored_terrain.bin",
            "classic_ground.json", "terrain.bin", "source_ground_paint.bin", "source_ground_water.bin"],
        StringComparer.Ordinal);
    private static readonly Regex ThumbnailName = new(@"\Athumbnail(?:-[0-9]+)?\.jpg\z", RegexOptions.CultureInvariant);

    internal sealed record Pin(string Name, int Length, string Hash);
    internal sealed record Receipt(byte[] Bytes, string Digest, SurveyorNativeKuid Key, string Name,
        Pin[] Source, Pin[] Prepared, IReadOnlyDictionary<SurveyorNativeKuid, SurveyorNativeKuid> References)
    {
        internal IEnumerable<(string Path, Pin Pin)> Members =>
            Source.Select(pin => ("source/" + pin.Name, pin)).Concat(Prepared.Select(pin => ("prepared/" + pin.Name, pin)));
    }

    public static bool TryQueueFolder(string state, Stream receipt, Func<string, Stream?> openMember,
        CancellationToken cancellation)
    {
        if (ReadReceipt(receipt, cancellation) is not { } package) return false;
        Queue(state, package, openMember, cancellation);
        return true;
    }

    public static bool TryQueueArchive(string state, string filename, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        UserSessionRegistry93.NoLinks(filename);
        using var stream = File.OpenRead(filename);
        if (stream.Length > LocalKuidPackage98.MaximumArchiveBytes)
            throw new InvalidDataException("The prepared map ZIP exceeds the import archive limit.");
        ZipArchive archive;
        try { archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true); }
        catch (InvalidDataException) { return false; }
        using (archive)
        {
            if (archive.GetEntry(ReceiptName) is not { } manifest) return false;
            Receipt? package;
            using (var input = manifest.Open()) package = ReadReceipt(input, cancellation);
            if (package is null) return false;
            if (archive.Entries.Count > 65) throw new InvalidDataException("The prepared map ZIP has too many members.");
            var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in archive.Entries)
                if (!entries.TryAdd(entry.FullName, entry))
                    throw new InvalidDataException("Duplicate prepared map archive member " + entry.FullName);
            var expected = package.Members.Select(member => member.Path).Append(ReceiptName);
            if (!expected.ToHashSet(StringComparer.Ordinal).SetEquals(entries.Keys))
                throw new InvalidDataException("The prepared map ZIP differs from its declared member set.");
            Queue(state, package, member => entries.GetValueOrDefault(member)?.Open(), cancellation);
            return true;
        }
    }

    internal static Receipt? ReadReceipt(Stream receipt, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        using var bytes = new MemoryStream();
        byte[] buffer = new byte[64 * 1024];
        int count;
        while ((count = receipt.Read(buffer, 0, buffer.Length)) != 0)
        {
            cancellation.ThrowIfCancellationRequested();
            if (bytes.Length + count > 2 * MiB) throw new InvalidDataException("The prepared map receipt exceeds its byte budget.");
            bytes.Write(buffer, 0, count);
        }
        byte[] raw = bytes.ToArray();
        try
        {
            using var document = JsonDocument.Parse(raw);
            var row = document.RootElement;
            if (!row.TryGetProperty("schema", out var schema) || schema.GetString() != Schema) return null;
            if (row.GetProperty("status").GetString() != "prepared" ||
                row.GetProperty("trainzBuild").GetDecimal() is <= 0 or > 3.8m)
                throw new InvalidDataException("The receipt does not describe a prepared Classic map.");
            string digest = row.GetProperty("digest").GetString() ?? "";
            string identity = row.GetProperty("mapKuid").GetString() ?? "";
            var key = AssetLoader.ImportedContentKey98(identity);
            string name = row.GetProperty("displayName").GetString() ?? "";
            if (!IsDigest(digest) || key.ToString() != identity || key.IsNullResource97f11 || name.Length is 0 or > 1024)
                throw new InvalidDataException("The receipt lacks a canonical map identity and name.");

            Pin[] source = ReadPins(row.GetProperty("members"), source: true);
            Pin[] prepared = ReadPins(row.GetProperty("prepared"), source: false);
            var names = source.Select(pin => pin.Name).ToHashSet(StringComparer.Ordinal);
            if (!RequiredSource.All(names.Contains) || !(names.Contains("config.chump") || names.Contains("config.txt")) ||
                !PreparedNames.SetEquals(prepared.Select(pin => pin.Name)) || SourceDigest(identity, source) != digest)
                throw new InvalidDataException("The receipt has missing banks or a different source digest.");
            var references = new Dictionary<SurveyorNativeKuid, SurveyorNativeKuid>();
            string nullResource = new SurveyorNativeKuid(uint.MaxValue, uint.MaxValue).ToString();
            foreach (var dependency in row.GetProperty("resources").EnumerateArray())
            {
                string? wire = dependency.GetProperty("kuid").GetString();
                if (wire == nullResource) continue;
                var target = AssetLoader.ImportedContentKey98(wire);
                if (target != key) references.TryAdd(target, target);
            }
            return new(raw, digest, key, name, source, prepared, references);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or
            KeyNotFoundException or FormatException or ArgumentException or OverflowException)
        {
            throw new InvalidDataException("The prepared map receipt is malformed.", error);
        }
    }

    private static Pin[] ReadPins(JsonElement members, bool source)
    {
        var pins = new List<Pin>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        long bytes = 0;
        foreach (var entry in members.EnumerateObject())
        {
            string name = entry.Name;
            string? hash = entry.Value.GetProperty("sha256").GetString();
            int length = entry.Value.GetProperty("bytes").GetInt32();
            bool known = source ? SourceNames.Contains(name) || ThumbnailName.IsMatch(name) : PreparedNames.Contains(name);
            if (name.Length > 80 || !known || !seen.Add(name) || !IsDigest(hash) ||
                length is < 0 or > 128 * MiB || (bytes += length) > 512L * MiB || pins.Count >= 32)
                throw new InvalidDataException("The prepared map receipt has an invalid bank pin or size.");
            pins.Add(new(name, length, hash!));
        }
        return pins.ToArray();
    }

    private static string SourceDigest(string identity, Pin[] source)
    {
        // Same restricted ASCII, sorted keys and LF-delimited canonical record as the host preparation tool.
        using var bytes = new MemoryStream();
        using (var json = new Utf8JsonWriter(bytes, new JsonWriterOptions { Indented = true }))
        {
            json.WriteStartObject();
            json.WriteString("mapKuid", identity);
            json.WriteStartObject("members");
            foreach (var pin in source.OrderBy(pin => pin.Name, StringComparer.Ordinal))
            {
                json.WriteStartObject(pin.Name);
                json.WriteNumber("bytes", pin.Length);
                json.WriteString("sha256", pin.Hash);
                json.WriteEndObject();
            }
            json.WriteEndObject();
            json.WriteEndObject();
        }
        bytes.WriteByte((byte)'\n');
        // Utf8JsonWriter in .NET 8 indents with platform line endings.
        string canonical = System.Text.Encoding.UTF8.GetString(bytes.GetBuffer(), 0, (int)bytes.Length)
            .Replace("\r\n", "\n", StringComparison.Ordinal);
        return Hex(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(canonical)));
    }

    internal static void VerifyStored(string folder, Receipt package)
    {
        foreach (var (name, pin) in package.Members)
        {
            string path = Path.Combine(folder, name);
            UserSessionRegistry93.NoLinks(path);
            using var input = File.OpenRead(path);
            if (input.Length != pin.Length || Hex(SHA256.HashData(input)) != pin.Hash)
                throw new InvalidDataException("The prepared map bank no longer matches its receipt: " + name);
        }
    }

    private static void Queue(string state, Receipt package, Func<string, Stream?> openMember, CancellationToken cancellation)
    {
        string inbox = Path.Combine(PlayerDataLayout98.Editing(state), "native-map-inbox");
        UserSessionRegistry93.NoLinks(inbox);
        Directory.CreateDirectory(inbox);
        string destination = Path.Combine(inbox, package.Digest);
        UserSessionRegistry93.NoLinks(destination);
        if (Directory.Exists(destination))
        {
            VerifyDuplicate();
            return;
        }

        string temporary = Path.Combine(inbox, ".native-map-copying-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(temporary, "source"));
            Directory.CreateDirectory(Path.Combine(temporary, "prepared"));
            byte[] buffer = new byte[64 * 1024];
            foreach (var (name, pin) in package.Members)
            {
                cancellation.ThrowIfCancellationRequested();
                using var input = openMember(name) ?? throw new InvalidDataException("Missing prepared map member " + name);
                using var output = new FileStream(Path.Combine(temporary, name), FileMode.CreateNew, FileAccess.Write, FileShare.None);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                int count, total = 0;
                while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
                {
                    cancellation.ThrowIfCancellationRequested();
                    if ((total += count) > pin.Length) throw new InvalidDataException("Prepared map member exceeds its pin: " + name);
                    hash.AppendData(buffer, 0, count);
                    output.Write(buffer, 0, count);
                }
                if (total != pin.Length || Hex(hash.GetHashAndReset()) != pin.Hash)
                    throw new InvalidDataException("Prepared map checksum differs for " + name);
                output.Flush(flushToDisk: true);
            }
            File.WriteAllBytes(Path.Combine(temporary, ReceiptName), package.Bytes);
            cancellation.ThrowIfCancellationRequested();
            try { Directory.Move(temporary, destination); }
            catch (IOException) when (Directory.Exists(destination)) { VerifyDuplicate(); }
        }
        finally
        {
            if (Directory.Exists(temporary)) Directory.Delete(temporary, recursive: true);
        }

        void VerifyDuplicate()
        {
            string path = Path.Combine(destination, ReceiptName);
            UserSessionRegistry93.NoLinks(path);
            using var receipt = File.OpenRead(path);
            if (ReadReceipt(receipt, cancellation) is not { } existing || !existing.Bytes.AsSpan().SequenceEqual(package.Bytes))
                throw new InvalidDataException("Different preparation already exists for the same source map.");
            VerifyStored(destination, existing);
        }
    }

    private static string Hex(byte[] hash) => Convert.ToHexString(hash).ToLowerInvariant();
    private static bool IsDigest(string? value) => value is { Length: 64 } &&
        value.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
}
