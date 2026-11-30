using System.Diagnostics;
using System.Text.Json;

namespace TrainzLab.Backend;

/// <summary>Per-archive statistics collected by a full scan.</summary>
public sealed class ArchiveStat
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public required string FullPath { get; init; }
    public int Entries { get; set; }
    public int RawEntries { get; set; }
    public int CfilSingle { get; set; }
    public int CfilMulti { get; set; }
    public int RawChunks { get; set; }
    public int CrcOk { get; set; }
    public int CrcFail { get; set; }
    public int DecodeFail { get; set; }
    public int IdxMismatches { get; set; }
    public double Seconds { get; set; }
    public int Failures => CrcFail + DecodeFail + IdxMismatches;
}

/// <summary>One scanned archive entry plus the fields needed by the DB writer.</summary>
public sealed class ScanEntry
{
    public required AssetDbEntry Db { get; init; }
    public required uint StoredSize { get; init; }
    public required uint UncompressedSize { get; init; }
    public required uint Checksum { get; init; }
    public required uint EntryFlags { get; init; }
    public required string ArchiveName { get; init; }
}

/// <summary>
/// Full-archive driver behind the <c>--ja-check</c> and <c>--scandb</c> CLI
/// flags: opens the eight shipped Trainz mobile archives with the C# JA reader,
/// decodes and CRC-verifies every entry, cross-checks FIL against IDX, parses
/// KUIDs out of asset directory paths and (for <c>--scandb</c>) writes the
/// backend asset database.
/// </summary>
public static class JaScan
{
    public const string DefaultArchiveRoot =
        @"C:\Users\tracy\Downloads\Trainz mobile\files\TrainzResources";

    public static readonly (int Id, string RelativePath, string Name)[] Archives =
    {
        (0, "Base.ja", "Base.ja"),
        (1, "Data.ja", "Data.ja"),
        (2, "prebuilt.ja", "prebuilt.ja"),
        (3, Path.Combine("builtin", "android-1.ja"), "android-1.ja"),
        (4, Path.Combine("builtin", "android-2.ja"), "android-2.ja"),
        (5, Path.Combine("builtin", "mobile-1.ja"), "mobile-1.ja"),
        (6, Path.Combine("builtin", "mobile-2.ja"), "mobile-2.ja"),
        (7, Path.Combine("builtin", "mobile-3.ja"), "mobile-3.ja"),
    };

    /// <summary>Entry total of the shipped dump, cross-checked against the Python reader.</summary>
    public const int ExpectedEntries = 15_852;

    // ------------------------------------------------------------------ scan

    public static (List<ScanEntry> Entries, List<ArchiveStat> Stats) ScanAll(string root)
    {
        var allEntries = new List<ScanEntry>(ExpectedEntries);
        var stats = new List<ArchiveStat>(Archives.Length);

        foreach ((int id, string relative, string name) in Archives)
        {
            string path = Path.Combine(root, relative);
            var watch = Stopwatch.StartNew();
            var stat = new ArchiveStat { Id = id, Name = name, FullPath = path };

            using var archive = new JaArchive(path);
            stat.Entries = archive.Entries.Count;
            stat.IdxMismatches = archive.CrossCheckIdx().Count;

            foreach (JaEntry entry in archive.Entries)
            {
                byte[] stored = archive.ReadStored(entry);
                bool cfil = entry.Compressed && stored.Length >= 4 &&
                            stored[0] == (byte)'C' && stored[1] == (byte)'F' &&
                            stored[2] == (byte)'I' && stored[3] == (byte)'L';
                bool rawChunk = false;
                bool multiChunk = false;
                if (cfil)
                {
                    ushort seg1 = JaFormat.ReadU16(stored, 12);
                    rawChunk = (seg1 & JaFormat.CfilRawChunkBit) != 0;
                    multiChunk = seg1 != stored.Length - JaFormat.CfilHeaderSize;
                }

                byte[] data;
                bool decoded = true;
                try
                {
                    data = entry.Compressed
                        ? JaFormat.DecompressCfil(stored, allowPartial: false).Data
                        : stored;
                }
                catch (JaException ex)
                {
                    stat.DecodeFail++;
                    Console.Error.WriteLine($"  !! {name}:{entry.Name}: {ex.Message}");
                    data = Array.Empty<byte>();
                    decoded = false;
                }

                if (decoded)
                {
                    if (data.Length != entry.UncompressedSize)
                    {
                        stat.DecodeFail++;
                        Console.Error.WriteLine(
                            $"  !! {name}:{entry.Name}: size {data.Length} != unc {entry.UncompressedSize}");
                    }
                    else if (JaFormat.Crc32Bzip2(data) != entry.Checksum)
                    {
                        stat.CrcFail++;
                        Console.Error.WriteLine($"  !! {name}:{entry.Name}: CRC mismatch");
                    }
                    else
                    {
                        stat.CrcOk++;
                    }
                }

                if (!entry.Compressed)
                    stat.RawEntries++;
                else if (multiChunk)
                    stat.CfilMulti++;
                else
                    stat.CfilSingle++;
                if (rawChunk)
                    stat.RawChunks++;

                ushort flags = 0;
                int userId = 0, contentId = 0, version = 0;
                (int User, int Content, int Version)? kuid =
                    JaDatabase.ParseKuidFromPath(entry.Name);
                if (kuid is { } k)
                {
                    userId = k.User;
                    contentId = k.Content;
                    version = k.Version;
                    flags |= JaDatabase.FlagHasKuid;
                }
                if (entry.Compressed)
                    flags |= JaDatabase.FlagCompressed;
                if (cfil)
                    flags |= JaDatabase.FlagCfil;
                if (multiChunk)
                    flags |= JaDatabase.FlagMultiChunk;
                if (rawChunk)
                    flags |= JaDatabase.FlagRawChunk;

                allEntries.Add(new ScanEntry
                {
                    Db = new AssetDbEntry
                    {
                        UserId = userId,
                        ContentId = contentId,
                        Version = version,
                        Flags = flags,
                        ArchiveId = (byte)id,
                        Name = entry.Name,
                    },
                    StoredSize = entry.StoredSize,
                    UncompressedSize = entry.UncompressedSize,
                    Checksum = entry.Checksum,
                    EntryFlags = entry.Flags,
                    ArchiveName = name,
                });
            }

            watch.Stop();
            stat.Seconds = watch.Elapsed.TotalSeconds;
            stats.Add(stat);
            Console.WriteLine(
                $"  {name,-12} {stat.Entries,6} entries  raw={stat.RawEntries,5} " +
                $"cfil={stat.CfilSingle,5} cfil*={stat.CfilMulti,5} chunk-raw={stat.RawChunks,5}  " +
                $"crc_ok={stat.CrcOk,5} crc_fail={stat.CrcFail} decode_fail={stat.DecodeFail} " +
                $"idx={stat.IdxMismatches}  {stat.Seconds,6:F1}s");
        }

        return (allEntries, stats);
    }

    private static void PrintHeader() =>
        Console.WriteLine("  archive       entries  raw  cfil  cfil*  chunk-raw   crc_ok  fail");

    // -------------------------------------------------------------- ja-check

    public static int RunCheck(string root)
    {
        Console.WriteLine($"ja-check: {Archives.Length} archives under {root}");
        PrintHeader();
        try
        {
            var (entries, stats) = ScanAll(root);
            int total = entries.Count;
            int crcOk = stats.Sum(s => s.CrcOk);
            int failures = stats.Sum(s => s.Failures);
            bool countMatch = total == ExpectedEntries;

            Console.WriteLine(
                $"ja-check: {(failures == 0 && countMatch ? "PASS" : "FAIL")} — " +
                $"{total:N0} entries ({crcOk:N0} CRC-verified, {failures} failures)" +
                (countMatch ? "" : $"; expected {ExpectedEntries:N0} entries"));
            return failures == 0 && countMatch ? 0 : 1;
        }
        catch (Exception ex) when (ex is IOException or JaException)
        {
            Console.Error.WriteLine($"ja-check: error: {ex.Message}");
            return 1;
        }
    }

    // ---------------------------------------------------------------- scandb

    public static int RunScanDb(string root, string outputDir)
    {
        Console.WriteLine($"scandb: {Archives.Length} archives under {root}");
        PrintHeader();
        try
        {
            var (entries, stats) = ScanAll(root);
            if (stats.Sum(s => s.Failures) != 0)
            {
                Console.Error.WriteLine(
                    $"scandb: refusing to write DB: {stats.Sum(s => s.Failures)} scan failures");
                return 1;
            }

            Directory.CreateDirectory(outputDir);
            string binPath = Path.Combine(outputDir, "assetdb.bin");
            string jsonPath = Path.Combine(outputDir, "assetdb.json");
            string manifestPath = Path.Combine(outputDir, "manifest.json");

            JaDatabase.Write(binPath, entries.Select(e => e.Db).ToList(),
                Archives.Select(a => a.Name).ToList());

            int kuidEntries = entries.Count(e => e.Db.HasKuid);
            int distinct = entries.Where(e => e.Db.HasKuid)
                .Select(e => (e.Db.UserId, e.Db.ContentId, e.Db.Version)).Distinct().Count();

            WriteSidecar(jsonPath, root, entries, stats);
            WriteManifest(manifestPath, binPath, jsonPath, entries, stats);

            long binBytes = new FileInfo(binPath).Length;
            long jsonBytes = new FileInfo(jsonPath).Length;

            Console.WriteLine(
                $"scandb: {entries.Count:N0} entries, {kuidEntries:N0} with KUID " +
                $"({distinct:N0} distinct), {stats.Sum(s => s.CrcOk):N0} CRC-verified, 0 failures");
            Console.WriteLine($"scandb: wrote {binPath} ({binBytes:N0} bytes)");
            Console.WriteLine($"scandb: wrote {jsonPath} ({jsonBytes:N0} bytes)");
            Console.WriteLine($"scandb: wrote {manifestPath}");
            return entries.Count == ExpectedEntries ? 0 : 1;
        }
        catch (Exception ex) when (ex is IOException or JaException)
        {
            Console.Error.WriteLine($"scandb: error: {ex.Message}");
            return 1;
        }
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private sealed class SidecarDto
    {
        public string Schema { get; init; } = "trainzlab-assetdb/1";
        public string GeneratedUtc { get; init; } = "";
        public string SourceRoot { get; init; } = "";
        public int ArchiveCount { get; init; }
        public int EntryCount { get; init; }
        public int KuidEntryCount { get; init; }
        public int DistinctKuidCount { get; init; }
        public List<SidecarArchiveDto> Archives { get; init; } = new();
        public List<SidecarEntryDto> Entries { get; init; } = new();
    }

    private sealed class SidecarArchiveDto
    {
        public int Id { get; init; }
        public string Name { get; init; } = "";
        public string File { get; init; } = "";
        public int Entries { get; init; }
        public int RawEntries { get; init; }
        public int CfilSingle { get; init; }
        public int CfilMulti { get; init; }
        public int RawChunks { get; init; }
        public int CrcOk { get; init; }
        public int CrcFail { get; init; }
        public int DecodeFail { get; init; }
        public int IdxMismatches { get; init; }
        public double Seconds { get; init; }
    }

    private sealed class SidecarEntryDto
    {
        public string Name { get; init; } = "";
        public int ArchiveId { get; init; }
        public string Archive { get; init; } = "";
        public string? Kuid { get; init; }
        public int User { get; init; }
        public int Content { get; init; }
        public int Version { get; init; }
        public int Flags { get; init; }
        public uint Stored { get; init; }
        public uint Unc { get; init; }
        public uint Checksum { get; init; }
        public uint EntryFlags { get; init; }
    }

    private static void WriteSidecar(
        string path, string root, List<ScanEntry> entries, List<ArchiveStat> stats)
    {
        var dto = new SidecarDto
        {
            GeneratedUtc = DateTime.UtcNow.ToString("o"),
            SourceRoot = root,
            ArchiveCount = stats.Count,
            EntryCount = entries.Count,
            KuidEntryCount = entries.Count(e => e.Db.HasKuid),
            DistinctKuidCount = entries.Where(e => e.Db.HasKuid)
                .Select(e => (e.Db.UserId, e.Db.ContentId, e.Db.Version)).Distinct().Count(),
            Archives = stats.Select(s => new SidecarArchiveDto
            {
                Id = s.Id,
                Name = s.Name,
                File = Path.GetFileName(s.FullPath),
                Entries = s.Entries,
                RawEntries = s.RawEntries,
                CfilSingle = s.CfilSingle,
                CfilMulti = s.CfilMulti,
                RawChunks = s.RawChunks,
                CrcOk = s.CrcOk,
                CrcFail = s.CrcFail,
                DecodeFail = s.DecodeFail,
                IdxMismatches = s.IdxMismatches,
                Seconds = Math.Round(s.Seconds, 2),
            }).ToList(),
            Entries = entries.Select(e => new SidecarEntryDto
            {
                Name = e.Db.Name,
                ArchiveId = e.Db.ArchiveId,
                Archive = e.ArchiveName,
                Kuid = e.Db.HasKuid ? e.Db.KuidString : null,
                User = e.Db.UserId,
                Content = e.Db.ContentId,
                Version = e.Db.Version,
                Flags = e.Db.Flags,
                Stored = e.StoredSize,
                Unc = e.UncompressedSize,
                Checksum = e.Checksum,
                EntryFlags = e.EntryFlags,
            }).ToList(),
        };

        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write,
            FileShare.None, bufferSize: 1 << 20);
        JsonSerializer.Serialize(stream, dto, JsonOptions);
    }

    private sealed class ManifestDto
    {
        public string Schema { get; init; } = "trainzlab-backend/1";
        public string GeneratedUtc { get; init; } = "";
        public string Database { get; init; } = "assetdb.bin";
        public long DatabaseBytes { get; init; }
        public string Sidecar { get; init; } = "assetdb.json";
        public long SidecarBytes { get; init; }
        public int Archives { get; init; }
        public int Entries { get; init; }
        public int KuidEntries { get; init; }
        public int DistinctKuids { get; init; }
        public int CompressedEntries { get; init; }
        public int MultiChunkEntries { get; init; }
        public int RawChunkEntries { get; init; }
        public int CrcVerified { get; init; }
        public List<SidecarArchiveDto> PerArchive { get; init; } = new();
    }

    private static void WriteManifest(
        string path, string binPath, string jsonPath,
        List<ScanEntry> entries, List<ArchiveStat> stats)
    {
        var manifest = new ManifestDto
        {
            GeneratedUtc = DateTime.UtcNow.ToString("o"),
            DatabaseBytes = new FileInfo(binPath).Length,
            SidecarBytes = new FileInfo(jsonPath).Length,
            Archives = stats.Count,
            Entries = entries.Count,
            KuidEntries = entries.Count(e => e.Db.HasKuid),
            DistinctKuids = entries.Where(e => e.Db.HasKuid)
                .Select(e => (e.Db.UserId, e.Db.ContentId, e.Db.Version)).Distinct().Count(),
            CompressedEntries = entries.Count(e => e.Db.Compressed),
            MultiChunkEntries = entries.Count(e => e.Db.MultiChunk),
            RawChunkEntries = entries.Count(e => e.Db.RawChunk),
            CrcVerified = stats.Sum(s => s.CrcOk),
            PerArchive = stats.Select(s => new SidecarArchiveDto
            {
                Id = s.Id,
                Name = s.Name,
                File = Path.GetFileName(s.FullPath),
                Entries = s.Entries,
                RawEntries = s.RawEntries,
                CfilSingle = s.CfilSingle,
                CfilMulti = s.CfilMulti,
                RawChunks = s.RawChunks,
                CrcOk = s.CrcOk,
                CrcFail = s.CrcFail,
                DecodeFail = s.DecodeFail,
                IdxMismatches = s.IdxMismatches,
                Seconds = Math.Round(s.Seconds, 2),
            }).ToList(),
        };

        File.WriteAllText(path, JsonSerializer.Serialize(manifest, JsonOptions));
    }
}
