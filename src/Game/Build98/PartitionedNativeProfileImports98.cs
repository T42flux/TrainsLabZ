using System.Buffers.Binary;
using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace TrainzLab.Engine;

public static partial class PartitionedNativeProfileImports98
{
    public const string CaptureName = "capture-receipt.json";
    private const string Auxiliary = "auxiliary";
    internal const string SessionKind = "partitioned-native-profile";
    private const int MiB = 1024 * 1024;
    private static readonly string[] Banks = ["obs", "trk", "vtx", "rlr"];
    private static readonly byte[] EmptyVtxPartition =
        Convert.FromHexString("0800000002000000ffffffffffffffffffffffffffffffff00000000");
    private static readonly string[] Required = ["config.txt", "profile.dat", "profile.lyr",
        "profile_index.obs", "profile_index.trk", "profile_index.vtx", "profile_index.rlr"];
    private static readonly Regex Partition = new(@"\Aprofile_(0|-?[1-9][0-9]{0,4})_(0|-?[1-9][0-9]{0,4})\.(obs|trk|vtx|rlr)\z",
        RegexOptions.CultureInvariant);

    private sealed record Member(string File, int Size, string Hash);
    private sealed record Capture(string Route, string Profile, Member[] Members);
    private sealed record Sidecars(byte[] Receipt, Member[] Members);
    internal sealed record Profile(string Digest, string Route, string Identity, string Name, string Description, string Folder,
        IReadOnlyDictionary<string,(int Bytes, string Sha256)> Members)
    {
        internal byte[] ReadMember(string name)
        {
            if (!Members.TryGetValue(name, out var expected))
                throw new InvalidDataException("Native capture did not declare member " + name);
            string path = Path.Combine(Folder, name);
            UserSessionRegistry93.NoLinks(path);
            using var input = File.OpenRead(path);
            if (input.Length != expected.Bytes)
                throw new InvalidDataException("Native profile extent differs for " + name);
            byte[] data = new byte[expected.Bytes];
            input.ReadExactly(data);
            if (Hash(data) != expected.Sha256)
                throw new InvalidDataException("Native profile checksum differs for " + name);
            return data;
        }
    }

    public static void QueueFolder(string state, Stream manifest, Func<string, Stream?> openMember,
        CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        byte[] receipt = ReadCaptureStream(manifest, cancellation);
        Capture capture;
        try { capture = ReadCapture(receipt); }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        { throw new InvalidDataException("Malformed native profile capture receipt.", error); }
        using var auxiliarySource = openMember(Auxiliary + "/" + CaptureName);
        Sidecars? sidecars = auxiliarySource is null ? null : ReadAuxiliary(ReadCaptureStream(auxiliarySource, cancellation), capture);
        string digest = Hash(receipt);
        string local = LocalStore(state);
        if (TryReuseStoredAlias(local, digest, sidecars, cancellation)) return;
        string installed = Path.Combine(local, digest);
        UserSessionRegistry93.NoLinks(installed);
        if (Directory.Exists(installed))
        {
            VerifyExisting(installed);
            return;
        }
        string inbox = Path.Combine(PlayerDataLayout98.Editing(state), "partitioned-profile-inbox");
        string destination = Path.Combine(inbox, digest);
        UserSessionRegistry93.NoLinks(destination);
        if (Directory.Exists(destination))
        {
            VerifyExisting(destination);
            return;
        }
        string temporary = Path.Combine(inbox, ".profile-copying-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(temporary);
        try
        {
            File.WriteAllBytes(Path.Combine(temporary, CaptureName), receipt);
            CopyMembers(temporary, "", capture.Members, openMember, cancellation);
            if (sidecars is not null) WriteAuxiliary(Path.Combine(temporary, Auxiliary), sidecars, openMember, cancellation);
            try { _ = ReadProfile(temporary, digest, capture, rehash: false); }
            catch (DecoderFallbackException error) { throw new InvalidDataException("Native profile config is not UTF-8.", error); }
            cancellation.ThrowIfCancellationRequested();
            try { Directory.Move(temporary, destination); }
            catch (IOException) when (Directory.Exists(destination)) { VerifyExisting(destination); }
        }
        finally
        {
            if (Directory.Exists(temporary)) Directory.Delete(temporary, recursive: true);
        }

        void VerifyExisting(string folder)
        {
            string original = Path.Combine(folder, CaptureName);
            UserSessionRegistry93.NoLinks(original);
            using var existing = File.OpenRead(original);
            if (Hash(ReadCaptureStream(existing, cancellation)) != digest)
                throw new InvalidDataException("The previously received native capture receipt changed.");
            _ = ReadProfile(folder, digest, capture, rehash: true);
            if (sidecars is not null) KeepAuxiliary(folder, sidecars, openMember, cancellation);
        }
    }

    internal static IReadOnlyList<Profile> InstallAndList(string state, IReadOnlySet<string> installedRoutes)
    {
        string local = LocalStore(state);
        string inbox = Path.Combine(PlayerDataLayout98.Editing(state), "partitioned-profile-inbox");
        var profiles = new List<Profile>();
        var pending = Candidates(inbox);
        using var lease = pending.Length == 0 ? null : TryClaim(local);
        foreach (string folder in Candidates(local)) TryRead(folder, publish: false);
        if (lease is not null)
            foreach (string folder in pending) TryRead(folder, publish: true);
        return profiles;

        void TryRead(string folder, bool publish)
        {
            try
            {
                UserSessionRegistry93.NoLinks(folder);
                string digest = Path.GetFileName(folder);
                Capture capture = ReadVerifiedReceipt(folder, digest);
                if (!installedRoutes.Contains(capture.Route))
                    throw new InvalidDataException("Native profile requires installed route " + capture.Route);
                var result = ReadProfile(folder, digest, capture, rehash: true);
                int priorIndex = profiles.FindIndex(row => row.Identity == result.Identity);
                if (priorIndex >= 0)
                {
                    var prior = profiles[priorIndex];
                    if (prior.Digest == digest) return;
                    Capture original = ReadVerifiedReceipt(prior.Folder, prior.Digest);
                    if (!SameCoreMembers(original, capture))
                        throw new InvalidDataException("A different native source already owns profile " + result.Identity);
                    if (publish)
                    {
                        PublishCaptureAlias(local, inbox, folder, prior, result, capture);
                        profiles[priorIndex] = ReadProfile(prior.Folder, prior.Digest, original, rehash: true);
                    }
                    return;
                }
                if (publish)
                {
                    string target = Path.Combine(local, digest);
                    UserSessionRegistry93.NoLinks(target);
                    Directory.CreateDirectory(local);
                    Directory.Move(folder, target);
                    result = result with { Folder = target };
                }
                profiles.Add(result);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or JsonException or
                InvalidOperationException or KeyNotFoundException or ArgumentException or OverflowException)
            {
                DebugLog.Add(DebugSeverity.Warning, "partitioned-profile-import", error.Message);
            }
        }
    }

    internal static Profile OpenInstalled(string state, string captureReceiptSha256, string exactRouteKuid, string exactProfileKuid)
    {
        if (!Digest(captureReceiptSha256)) throw new InvalidDataException("Invalid native profile capture digest.");
        var (folder, _, capture) = ResolveStoredCapture(LocalStore(state), captureReceiptSha256);
        if (capture.Route != exactRouteKuid || capture.Profile != exactProfileKuid)
            throw new InvalidDataException("The installed native capture does not match the requested exact route/profile.");
        return ReadProfile(folder, captureReceiptSha256, capture, rehash: true);
    }

    private static Capture ReadVerifiedReceipt(string folder, string digest)
    {
        string receipt = Path.Combine(folder, CaptureName);
        UserSessionRegistry93.NoLinks(receipt);
        using var input = File.OpenRead(receipt);
        byte[] bytes = ReadCaptureStream(input, CancellationToken.None);
        if (Hash(bytes) != digest) throw new InvalidDataException("Native profile capture receipt differs from the queued digest.");
        return ReadCapture(bytes);
    }

    internal const string StoreDirectory98 = "partitioned-native";

    private static string LocalStore(string state) => Path.Combine(PlayerDataLayout98.UserSessions(state), StoreDirectory98);

    private static void KeepAuxiliary(string folder, Sidecars sidecars, Func<string, Stream?> openMember, CancellationToken cancellation)
    {
        string destination = Path.Combine(folder, Auxiliary);
        UserSessionRegistry93.NoLinks(destination);
        if (!Directory.Exists(destination))
        {
            string stage = Path.Combine(Path.GetDirectoryName(folder)!, ".auxiliary-copying-" + Guid.NewGuid().ToString("N"));
            try
            {
                WriteAuxiliary(stage, sidecars, openMember, cancellation);
                cancellation.ThrowIfCancellationRequested();
                try { Directory.Move(stage, destination); }
                catch (IOException) when (Directory.Exists(destination)) { UserSessionRegistry93.NoLinks(destination); }
            }
            finally { if (Directory.Exists(stage)) Directory.Delete(stage, recursive: true); }
        }
        string receipt = Path.Combine(destination, CaptureName);
        UserSessionRegistry93.NoLinks(receipt);
        using var actual = File.OpenRead(receipt);
        if (!ReadCaptureStream(actual, cancellation).AsSpan().SequenceEqual(sidecars.Receipt))
            throw new InvalidDataException("A different auxiliary capture already owns these original files.");
        VerifyMembers(destination, sidecars.Members, includeAuxiliary: false, rehash: true);
    }

    private static void WriteAuxiliary(string folder, Sidecars sidecars, Func<string, Stream?> openMember, CancellationToken cancellation)
    {
        Directory.CreateDirectory(folder);
        File.WriteAllBytes(Path.Combine(folder, CaptureName), sidecars.Receipt);
        CopyMembers(folder, Auxiliary + "/", sidecars.Members, openMember, cancellation);
    }

    private static void CopyMembers(string folder, string prefix, Member[] members, Func<string, Stream?> openMember,
        CancellationToken cancellation)
    {
        var buffer = new byte[64 * 1024];
        foreach (var member in members)
        {
            cancellation.ThrowIfCancellationRequested();
            using var source = openMember(prefix + member.File) ?? throw new InvalidDataException("Missing native member " + member.File);
            using var output = new FileStream(Path.Combine(folder, member.File), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            if (CopyHash(source, output, member.Size, buffer, cancellation) != member.Hash)
                throw new InvalidDataException("Native profile checksum differs for " + member.File);
            output.Flush(flushToDisk: true);
        }
    }

    internal static IEnumerable<(Profile Profile, IReadOnlySet<string> Dependencies)> InstalledDependencyInventory98(
        string sessionsDirectory)
    {
        foreach (string folder in Candidates(Path.Combine(sessionsDirectory, "partitioned-native")))
        {
            Profile profile;
            var dependencies = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                string digest = Path.GetFileName(folder);
                var capture = ReadVerifiedReceipt(folder, digest);
                profile = ReadProfile(folder, digest, capture, rehash: true, dependencies);
                dependencies.Remove(profile.Identity);
                dependencies.Add(profile.Route);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or
                JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException or OverflowException)
            {
                DebugLog.Add(DebugSeverity.Warning, "partitioned-profile-inventory", error.Message);
                continue;
            }
            yield return (profile, dependencies);
        }
    }

    private static string[] Candidates(string root)
    {
        try
        {
            UserSessionRegistry93.NoLinks(root);
            return !Directory.Exists(root) ? [] : Directory.EnumerateDirectories(root)
                .Where(folder => Digest(Path.GetFileName(folder))).Order(StringComparer.Ordinal).ToArray();
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            DebugLog.Add(DebugSeverity.Warning, "partitioned-profile-import", error.Message);
            return [];
        }
    }

    private static FileStream? TryClaim(string local)
    {
        try
        {
            string path = Path.Combine(local, "import.lock");
            UserSessionRegistry93.NoLinks(path);
            Directory.CreateDirectory(local);
            return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            DebugLog.Add(DebugSeverity.Warning, "partitioned-profile-import", error.Message);
            return null;
        }
    }

    private static Capture ReadCapture(byte[] bytes)
    {
        using var manifest = JsonDocument.Parse(bytes);
        var row = manifest.RootElement;
        if (row.GetProperty("schema").GetString() != "trainzlab-user-original-profile-capture/1" ||
            row.GetProperty("profileVersion").GetInt32() != 4)
            throw new InvalidDataException("Expected an original partitioned native profile version 4 capture.");
        string route = ExactKuid(row.GetProperty("routeKuid").GetString());
        string profile = ExactKuid(row.GetProperty("profileKuid").GetString());
        if (route == profile) throw new InvalidDataException("The native route and profile identities are identical.");
        Member[] declared = ReadMembers(row.GetProperty("members"), 7, 4096, file => Required.Contains(file) ||
            file is "profile.amd" or "profile.not" or "thumbnail.jpg" or "living_railroad.dat" || Partition.IsMatch(file));
        var members = declared.ToDictionary(member => member.File, StringComparer.Ordinal);
        if (!Required.All(members.ContainsKey) || members["config.txt"].Size > MiB)
            throw new InvalidDataException("The complete DAT, layers, config, and partition indexes are required.");
        string profileSha = row.GetProperty("profileSha256").GetString() ?? "";
        if (profileSha != members["profile.dat"].Hash)
            throw new InvalidDataException("The DAT SHA-256 is inconsistent with its capture receipt.");
        return new(route, profile, declared);
    }

    private static Sidecars ReadAuxiliary(byte[] bytes, Capture capture)
    {
        try
        {
            using var manifest = JsonDocument.Parse(bytes);
            var row = manifest.RootElement;
            if (row.GetProperty("schema").GetString() != "trainzlab-user-original-profile-auxiliary-capture/1" ||
                ExactKuid(row.GetProperty("routeKuid").GetString()) != capture.Route ||
                ExactKuid(row.GetProperty("profileKuid").GetString()) != capture.Profile)
                throw new InvalidDataException("The auxiliary capture belongs to a different native profile.");
            return new(bytes, ReadMembers(row.GetProperty("members"), 1, 2, file =>
                file is "living_railroad.dat" or "thumbnail.jpg" && !capture.Members.Any(member => member.File == file)));
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        { throw new InvalidDataException("Malformed auxiliary native profile capture receipt.", error); }
    }

    private static Member[] ReadMembers(JsonElement list, int minimum, int maximum, Func<string,bool> accepts)
    {
        if (list.GetArrayLength() < minimum || list.GetArrayLength() > maximum)
            throw new InvalidDataException("Unsupported native profile member count.");
        var members = new Dictionary<string, Member>(StringComparer.Ordinal);
        long total = 0;
        foreach (var declaration in list.EnumerateArray())
        {
            string file = declaration.GetProperty("file").GetString() ?? "";
            int size = declaration.GetProperty("bytes").GetInt32();
            string digest = declaration.GetProperty("sha256").GetString() ?? "";
            if (!accepts(file) || size is < 1 or > 128 * MiB || (total += size) > 512L * MiB || !Digest(digest) ||
                !members.TryAdd(file, new(file, size, digest)))
                throw new InvalidDataException("Invalid native profile member " + file);
        }
        return members.Values.ToArray();
    }

    private static Profile ReadProfile(string folder, string digest, Capture capture, bool rehash,
        HashSet<string>? dependencies = null)
    {
        string auxiliary = Path.Combine(folder, Auxiliary);
        UserSessionRegistry93.NoLinks(auxiliary);
        bool hasAuxiliary = Directory.Exists(auxiliary);
        VerifyMembers(folder, capture.Members, hasAuxiliary, rehash);
        var members = capture.Members.ToDictionary(member => member.File, member => (member.Size, member.Hash), StringComparer.Ordinal);
        if (hasAuxiliary)
        {
            string receipt = Path.Combine(auxiliary, CaptureName);
            UserSessionRegistry93.NoLinks(receipt);
            using var input = File.OpenRead(receipt);
            var sidecars = ReadAuxiliary(ReadCaptureStream(input, CancellationToken.None), capture);
            VerifyMembers(auxiliary, sidecars.Members, includeAuxiliary: false, rehash);
            foreach (var member in sidecars.Members)
                members.Add(Auxiliary + "/" + member.File, (member.Size, member.Hash));
        }
        if (FileVersion(Path.Combine(folder, "profile.dat")) != 4)
            throw new InvalidDataException("The profile.dat is not a native version 4 save.");
        var config = ReadConfig(Path.Combine(folder, "config.txt"), dependencies);
        if (config.GetValueOrDefault("kind") != "profile" || ExactKuid(config.GetValueOrDefault("kuid")) != capture.Profile ||
            ExactKuid(config.GetValueOrDefault("map-kuid")) != capture.Route ||
            config.GetValueOrDefault("username") is not { Length: > 0 } title)
            throw new InvalidDataException("Native config and capture route/profile identities differ.");

        var perBank = new Dictionary<string, HashSet<(short X, short Y)>>(StringComparer.Ordinal);
        foreach (string bank in Banks)
            perBank.Add(bank, ReadIndex(Path.Combine(folder, "profile_index." + bank)));
        if (!perBank["trk"].IsSubsetOf(perBank["vtx"]) || perBank["rlr"].Count != 0)
            throw new InvalidDataException("The paired TRK/VTX and empty RLR indexes are required for this native profile family.");
        var expected = perBank.SelectMany(bank => bank.Value.Select(point => FormattableString.Invariant($"profile_{point.X}_{point.Y}.{bank.Key}")))
            .ToHashSet(StringComparer.Ordinal);
        if (!expected.SetEquals(capture.Members.Where(member => Partition.IsMatch(member.File)).Select(member => member.File)))
            throw new InvalidDataException("Native partition indexes and declared bank files differ.");
        foreach (var point in perBank["vtx"].Except(perBank["trk"]))
        {
            string name = FormattableString.Invariant($"profile_{point.X}_{point.Y}.vtx");
            if (!IsExactEmptyVtxPartition(Path.Combine(folder, name)))
                throw new InvalidDataException("Unpaired VTX is not an exact empty native partition: " + name);
        }
        foreach (string bank in expected)
            if (FileVersion(Path.Combine(folder, bank)) != 8)
                throw new InvalidDataException("Unsupported partition record version in " + bank);
        return new(digest, capture.Route, capture.Profile, title, config.GetValueOrDefault("description") ?? "", folder,
            new ReadOnlyDictionary<string,(int, string)>(members));
    }

    private static void VerifyMembers(string folder, Member[] members, bool includeAuxiliary, bool rehash)
    {
        var files = members.Select(row => row.File).ToHashSet(StringComparer.Ordinal);
        files.Add(CaptureName);
        if (includeAuxiliary) files.Add(Auxiliary);
        if (!files.SetEquals(Directory.EnumerateFileSystemEntries(folder).Select(path => Path.GetFileName(path))))
            throw new InvalidDataException("Native profile files differ from their capture receipt.");
        foreach (var member in members)
        {
            string path = Path.Combine(folder, member.File);
            UserSessionRegistry93.NoLinks(path);
            using var file = File.OpenRead(path);
            if (file.Length != member.Size || rehash && Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant() != member.Hash)
                throw new InvalidDataException("Native profile checksum differs for " + member.File);
        }
    }

    private static HashSet<(short X, short Y)> ReadIndex(string path)
    {
        const int maximum = 16 + 4096 * 5;
        var file = new FileInfo(path);
        if (file.Length is < 16 or > maximum) throw new InvalidDataException("Native partition index size is out of bounds.");
        byte[] bytes = File.ReadAllBytes(path);
        int count = BinaryPrimitives.ReadInt32LittleEndian(bytes.AsSpan(4));
        if (BinaryPrimitives.ReadInt32LittleEndian(bytes) != 2 || count < 0 || count > 4096 || bytes.Length != 16 + count * 5)
            throw new InvalidDataException("Unsupported native partition index framing.");
        var coordinates = new HashSet<(short X, short Y)>();
        for (int row = 0; row < count; row++)
        {
            var data = bytes.AsSpan(8 + row * 5, 5);
            if (data[4] != 0 || !coordinates.Add((BinaryPrimitives.ReadInt16LittleEndian(data), BinaryPrimitives.ReadInt16LittleEndian(data[2..]))))
                throw new InvalidDataException("Unsupported or duplicate partition index row.");
        }
        return coordinates;
    }

    private static bool IsExactEmptyVtxPartition(string path)
    {
        using var input = File.OpenRead(path);
        if (input.Length != EmptyVtxPartition.Length) return false;
        Span<byte> frame = stackalloc byte[EmptyVtxPartition.Length];
        input.ReadExactly(frame);
        return frame.SequenceEqual(EmptyVtxPartition);
    }

    private static uint FileVersion(string path)
    {
        Span<byte> prefix = stackalloc byte[4];
        using var input = File.OpenRead(path);
        input.ReadExactly(prefix);
        return BinaryPrimitives.ReadUInt32LittleEndian(prefix);
    }

    private static Dictionary<string, string> ReadConfig(string path, HashSet<string>? dependencies)
    {
        string[] fields = ["kind", "kuid", "map-kuid", "username", "description"];
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        int depth = 0;
        string pending = "", container = "";
        foreach (string line in File.ReadLines(path, new UTF8Encoding(false, true)))
        {
            string text = line.Trim();
            if (text.StartsWith("//", StringComparison.Ordinal)) continue;
            if (depth == 0)
            {
                int separator = text.IndexOfAny([' ', '\t']);
                string name = separator < 0 ? text : text[..separator];
                if (name.Length != 0 && name[0] != '{')
                    pending = name.TrimEnd('{');
                if (fields.Contains(name))
                {
                    string value = separator < 0 ? "" : text[(separator + 1)..].Trim();
                    if (value.Length > 4096 || !result.TryAdd(name, value.Trim('"')))
                        throw new InvalidDataException("Duplicate or oversized native profile config field " + name);
                }
            }
            bool quoted = false, escaped = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (escaped) { escaped = false; continue; }
                if (quoted && c == '\\') { escaped = true; continue; }
                if (c == '"') { quoted = !quoted; continue; }
                if (quoted) continue;
                if (c == '/' && i + 1 < text.Length && text[i + 1] == '/') break;
                if (c == '{')
                {
                    if (depth == 0) container = pending;
                    depth++;
                }
                if (c == '}' && --depth < 0) throw new InvalidDataException("Unbalanced native profile config.");
                if (dependencies is not null && c == '<' && (depth == 0 || depth == 1 && container == "kuid-table"))
                {
                    int end = text.IndexOf('>', i + 1);
                    if (end > i && end - i < 64 && InstalledRouteIdentity(text[i..(end + 1)]) is string key)
                        dependencies.Add(key);
                }
            }
            if (quoted) throw new InvalidDataException("Unterminated native profile config string.");
        }
        if (depth != 0) throw new InvalidDataException("Unbalanced native profile config.");
        return result;
    }

    internal static string? InstalledRouteIdentity(string? text)
    {
        try { return ExactKuid(text); }
        catch (InvalidDataException) { return null; }
    }

    private static string ExactKuid(string? text)
    {
        string wire = text ?? "";
        bool versionless = wire.StartsWith("<kuid:", StringComparison.Ordinal) && wire.EndsWith('>');
        if (versionless) wire = wire[6..^1] + ":0";
        else if (wire.StartsWith("<kuid2:", StringComparison.Ordinal) && wire.EndsWith('>')) wire = wire[7..^1];
        var parts = wire.Split(':');
        if (parts.Length != 3 || !int.TryParse(parts[0], out int user) || user is < -16777216 or > 16777215 ||
            !uint.TryParse(parts[1], out uint asset) || !byte.TryParse(parts[2], out byte version) || version > 127 ||
            wire != FormattableString.Invariant($"{user}:{asset}:{version}"))
            throw new InvalidDataException("Invalid exact native KUID " + text);
        return wire;
    }

    private static byte[] ReadCaptureStream(Stream input, CancellationToken cancellation)
    {
        using var output = new MemoryStream();
        var buffer = new byte[64 * 1024];
        int count;
        while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
        {
            cancellation.ThrowIfCancellationRequested();
            if (output.Length + count > MiB) throw new InvalidDataException("Native profile capture receipt is too large.");
            output.Write(buffer, 0, count);
        }
        return output.ToArray();
    }

    private static string CopyHash(Stream source, Stream output, int expected, byte[] buffer, CancellationToken cancellation)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        long total = 0;
        int count;
        while ((count = source.Read(buffer, 0, buffer.Length)) != 0)
        {
            cancellation.ThrowIfCancellationRequested();
            if ((total += count) > expected) throw new InvalidDataException("Native profile member exceeds its declared extent.");
            hash.AppendData(buffer, 0, count);
            output.Write(buffer, 0, count);
        }
        if (total != expected) throw new InvalidDataException("Native profile member is shorter than its declared extent.");
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    private static bool Digest(string value) => value.Length == 64 && value.All(c => c is >= 'a' and <= 'f' or >= '0' and <= '9');
    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
