using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Platform;

namespace TrainzLab.Platform.Android;

// Deployment may use this without depending on the content-index DTO or Activity.
public interface ICompactContentSource : IContentStorage
{
    IReadOnlyList<CompactContentEntry> Entries { get; }
    Stream OpenBlob(string sha256);
    void CopyVerifiedBlob(string sha256, Stream destination);
}
public sealed record CompactContentEntry(string Path, string Blob, long Bytes, string Sha256);

/// <summary>Read-only logical-to-physical APK adapter. Both metadata pins must
/// originate inside the signed APK bootstrap (never external app storage).</summary>
public sealed class CompactPackageStorage : ICompactContentSource
{
    readonly IContentStorage physical;
    readonly byte[] pinnedIndex;
    readonly Dictionary<string, CompactContentEntry> logical = new(StringComparer.Ordinal);
    readonly Dictionary<string, CompactContentEntry> blobs = new(StringComparer.Ordinal);
    readonly IReadOnlyList<CompactContentEntry> entries;
    public IReadOnlyList<CompactContentEntry> Entries => entries;
    static bool Hash(string s) => s != null && s.Length == 64 && s.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    static void PathCheck(string s)
    {
        if (string.IsNullOrEmpty(s) || s.Any(char.IsControl) || s.Contains('\\') || s.Contains(':') ||
            s.Split('/').Any(p => p is "" or "." or "..")) throw new InvalidDataException("Unsafe logical content path");
    }
    static void Pin(byte[] data, string pin)
    {
        if (!Hash(pin) || !Convert.ToHexString(SHA256.HashData(data)).Equals(pin, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Signed content metadata pin mismatch");
    }
    public CompactPackageStorage(IContentStorage physical, byte[] indexBytes, string indexPin, byte[] mapBytes, string mapPin)
    {
        this.physical = physical ?? throw new ArgumentNullException(nameof(physical));
        Pin(indexBytes, indexPin); Pin(mapBytes, mapPin);
        pinnedIndex = (byte[])indexBytes.Clone();
        using var index = JsonDocument.Parse(indexBytes);
        using var map = JsonDocument.Parse(mapBytes);
        if (map.RootElement.GetProperty("Version").GetInt32() != 1 ||
            map.RootElement.GetProperty("ContentIndexSha256").GetString() != indexPin)
            throw new InvalidDataException("Wrong compact map version/index");
        var expected = new Dictionary<string, (long Bytes, string Sha)>(StringComparer.Ordinal);
        var folded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in index.RootElement.GetProperty("Files").EnumerateArray())
        {
            var path = row.GetProperty("Path").GetString()!; PathCheck(path);
            long length = row.GetProperty("Bytes").GetInt64(); var digest = row.GetProperty("Sha256").GetString()!;
            if (!folded.Add(path) || length < 0 || !Hash(digest) || !expected.TryAdd(path, (length, digest)))
                throw new InvalidDataException("Invalid/aliased index identity");
        }
        foreach (var row in map.RootElement.GetProperty("Files").EnumerateArray())
        {
            var entry = new CompactContentEntry(row.GetProperty("Path").GetString()!, row.GetProperty("Blob").GetString()!,
                row.GetProperty("Bytes").GetInt64(), row.GetProperty("Sha256").GetString()!);
            PathCheck(entry.Path);
            if (!expected.TryGetValue(entry.Path, out var identity) || identity != (entry.Bytes, entry.Sha256) ||
                entry.Blob != "content-blobs/" + entry.Sha256 || !logical.TryAdd(entry.Path, entry))
                throw new InvalidDataException("Compact map identity/path mismatch");
            if (blobs.TryGetValue(entry.Sha256, out var prior) && prior.Bytes != entry.Bytes)
                throw new InvalidDataException("Inconsistent duplicate length");
            blobs[entry.Sha256] = entry;
        }
        if (logical.Count != expected.Count) throw new InvalidDataException("Missing logical aliases");
        entries = Array.AsReadOnly(logical.Values.ToArray());
    }
    public bool Exists(string relativePath) { PathCheck(relativePath); return relativePath == "content-index.json" || logical.ContainsKey(relativePath); }
    public Stream OpenRead(string relativePath)
    {
        PathCheck(relativePath);
        if (relativePath == "content-index.json") return new MemoryStream(pinnedIndex, false);
        if (!logical.TryGetValue(relativePath, out var entry)) throw new FileNotFoundException("Unknown logical content", relativePath);
        return physical.OpenRead(entry.Blob);
    }
    // Stream to an epoch-private temporary file, hash/count incrementally, then
    // publish atomically. Caller must verify the stream; this method does not
    // falsely imply verification before the consumer has reached EOF.
    public Stream OpenBlob(string sha256)
    {
        if (!Hash(sha256) || !blobs.TryGetValue(sha256, out var entry)) throw new FileNotFoundException("Unknown blob");
        return physical.OpenRead(entry.Blob);
    }
    public void CopyVerifiedBlob(string sha256, Stream destination)
    {
        using var source = OpenBlob(sha256);
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buffer = new byte[64 * 1024]; long count = 0; int read;
        while ((read = source.Read(buffer, 0, buffer.Length)) != 0)
        {
            count = checked(count + read);
            if (count > blobs[sha256].Bytes) throw new InvalidDataException("Oversized physical blob");
            digest.AppendData(buffer, 0, read); destination.Write(buffer, 0, read);
        }
        if (count != blobs[sha256].Bytes || Convert.ToHexString(digest.GetHashAndReset()).ToLowerInvariant() != sha256)
            throw new InvalidDataException("Physical blob hash/length mismatch");
    }
}
