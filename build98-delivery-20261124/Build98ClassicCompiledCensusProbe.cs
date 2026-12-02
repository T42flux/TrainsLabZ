using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;

string casesPath = RequiredPath("B98_COMPILED_CENSUS_CASES");
string resultPath = RequiredPath("B98_COMPILED_CENSUS_RESULT");
string assets = Path.GetFullPath(Environment.GetEnvironmentVariable("B98_COMPILED_CENSUS_ASSETS") ??
    Path.Combine(RequiredPath("BUILD93_PAYLOAD"), "TrainzResources"));
if (!Directory.Exists(assets)) throw new DirectoryNotFoundException(assets);
byte[] caseData = File.ReadAllBytes(casesPath);
using var selection = JsonDocument.Parse(caseData);
var input = selection.RootElement;
var cases = input.GetProperty("cases");
int remainingIsolation = input.GetProperty("isolationLimit").GetInt32();
if (input.GetProperty("schema").GetString() != "trainzlab-classic-compiled-census-input/1" ||
    cases.GetArrayLength() is < 1 or > 64 || remainingIsolation is < 0 or > 64)
    throw new InvalidDataException("Invalid or unbounded compiled census selector receipt.");

var method = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)
    ?? throw new MissingMethodException(typeof(AssetLoader).FullName, "ApplyDesktopLocalContentAtStartup98");
var startup = method.CreateDelegate<Action<string, string>>();
Environment.SetEnvironmentVariable("TRAINZLAB_LEGACY_STATE", null);
string game = typeof(AssetLoader).Assembly.Location;
string stockIndex = Path.Combine(assets, "prebuilt", "assets-index.json");
string? coldStateRoot = Environment.GetEnvironmentVariable("B98_COMPILED_CENSUS_STATE");
bool coldRead = Environment.GetEnvironmentVariable("B98_COMPILED_CENSUS_COLD_READ") == "1";
string cohortHash = Hex(SHA256.HashData(caseData));
if (coldStateRoot is not null) coldStateRoot = Path.GetFullPath(coldStateRoot);
if (coldRead && coldStateRoot is null)
    throw new InvalidOperationException("Set B98_COMPILED_CENSUS_STATE for the separate cold read.");
if (coldStateRoot is not null)
{
    string marker = Path.Combine(coldStateRoot, "cohort.sha256");
    if (coldRead)
    {
        if (File.ReadAllText(marker) != cohortHash)
            throw new InvalidDataException("The cold state belongs to a different cohort.");
    }
    else
    {
        if (Directory.Exists(coldStateRoot) || File.Exists(coldStateRoot))
            throw new IOException("Intake requires a fresh state directory.");
        Directory.CreateDirectory(coldStateRoot);
        File.WriteAllText(marker, cohortHash);
    }
}
Directory.CreateDirectory(Path.GetDirectoryName(resultPath)!);
using var result = new StreamWriter(new FileStream(resultPath, FileMode.CreateNew)) { AutoFlush = true };
Write(new JsonObject {
    ["schema"] = "trainzlab-classic-compiled-census-result/1", ["record"] = "run",
    ["selection"] = casesPath, ["selectionSha256"] = cohortHash,
    ["censusSha256"] = String(input.GetProperty("census"), "sha256"),
    ["assets"] = assets, ["stockIndexSha256"] = File.Exists(stockIndex) ? FileHash(stockIndex) : null,
    ["game"] = game, ["gameSha256"] = FileHash(game),
    ["startup"] = method.Name, ["originalArchives"] = cases.GetArrayLength(), ["isolationLimit"] = remainingIsolation,
    ["processId"] = Environment.ProcessId, ["coldRead"] = coldRead
});

int expectedCount = 0, originalQueued = 0, originalPublished = 0, isolatedPublished = 0, skipped = 0, inputErrors = 0, coldVisible = 0;
foreach (var item in cases.EnumerateArray())
{
    string path = String(item, "path"), sourceHash = String(item, "sha256");
    var expected = item.GetProperty("expected").EnumerateArray().ToArray();
    var providers = expected.Select(row => String(row, "provider")).ToArray();
    expectedCount += providers.Length;
    var owners = item.GetProperty("originalOwners");
    if (coldRead)
    {
        var state = RetainedState(coldStateRoot!, sourceHash);
        var status = new JsonArray();
        string? error = null;
        try
        {
            if (!Directory.Exists(state))
                throw new DirectoryNotFoundException("No recorded intake state for " + sourceHash);
            var rows = ImportedContentInventory98.Read(assets, state).Rows;
            foreach (string provider in providers)
            {
                var row = rows.FirstOrDefault(asset => asset.Kuid == provider);
                if (row is not null) coldVisible++;
                status.Add(new JsonObject { ["provider"] = provider, ["visible"] = row is not null,
                    ["section"] = row?.Section, ["kind"] = row?.Kind,
                    ["missingDependencies"] = row is null ? null : Strings(row.Dependencies
                        .Where(dep => dep.Status == ImportedContentDependencyStatus98.Missing).Select(dep => dep.Kuid)) });
            }
        }
        catch (Exception fault) when (fault is IOException or InvalidDataException or UnauthorizedAccessException or JsonException)
        {
            inputErrors++;
            error = Detail(fault);
        }
        Write(new JsonObject { ["record"] = "cold-inventory", ["archive"] = path, ["archiveSha256"] = sourceHash,
            ["expected"] = status, ["error"] = error });
        continue;
    }
    Write(new JsonObject {
        ["record"] = "archive", ["archive"] = path, ["archiveSha256"] = sourceHash, ["length"] = item.GetProperty("length").GetInt32(),
        ["outerFrames"] = Copy(item.GetProperty("outerFrames")), ["originalOwners"] = Copy(owners), ["expected"] = Copy(item.GetProperty("expected"))
    });

    using var original = OpenOriginal();
    if (original is null) continue;
    var (queued, published) = Attempt(original, "original-cdp", sourceHash, providers, null);
    originalQueued += providers.Count(queued.Contains);
    originalPublished += providers.Count(published.Contains);
    if (owners.GetArrayLength() < 2) continue;

    foreach (var row in expected)
    {
        string provider = String(row, "provider");
        var ordinals = row.GetProperty("ownerOrdinals");
        if (published.Contains(provider)) continue;
        if (remainingIsolation == 0 || ordinals.GetArrayLength() != 1)
        {
            Write(new JsonObject { ["record"] = "isolation-skipped", ["archive"] = path, ["archiveSha256"] = sourceHash,
                ["provider"] = provider, ["reason"] = ordinals.GetArrayLength() != 1 ? "No unique original owner frame." : "Isolation limit reached." });
            skipped++;
            continue;
        }
        var owner = owners[ordinals[0].GetInt32()];
        remainingIsolation--;
        using var isolated = OwnerEnvelope(original, owner, item.GetProperty("headerVersion").GetInt32());
        string digest = Hash(isolated);
        isolated.Position = 0;
        var (_, isolatedIndex) = Attempt(isolated, "isolated-owner-cdp", digest, new[] { provider }, owner);
        if (isolatedIndex.Contains(provider)) isolatedPublished++;
    }

    FileStream? OpenOriginal()
    {
        FileStream? file = null;
        try
        {
            file = File.OpenRead(path);
            if (file.Length != item.GetProperty("length").GetInt32() || file.Length > ClassicSourceImports98.MaximumSourceBytes ||
                Hash(file) != sourceHash) throw new InvalidDataException("Original CDP differs from the selector receipt.");
            file.Position = 0;
            return file;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            file?.Dispose();
            inputErrors++;
            Write(new JsonObject { ["record"] = "input-error", ["archive"] = path, ["archiveSha256"] = sourceHash, ["detail"] = Detail(error) });
            return null;
        }
    }

    (HashSet<string> Queued, HashSet<string> Published) Attempt(Stream source, string transport, string transportHash,
        string[] wanted, JsonElement? owner)
    {
        const string tempPrefix = "trainzlab-classic-census-";
        bool retain = coldStateRoot is not null && owner is null;
        string state = retain ? RetainedState(coldStateRoot!, transportHash) : Directory.CreateTempSubdirectory(tempPrefix).FullName;
        if (retain)
        {
            if (Directory.Exists(state)) throw new IOException("Duplicate retained archive state " + transportHash);
            Directory.CreateDirectory(state);
        }
        string userData = Path.Combine(state, "UserData");
        string inbox = Path.Combine(userData, "editing", "kuid-inbox");
        string index = Path.Combine(userData, "assets-index.json");
        var timer = Stopwatch.StartNew();
        var attempt = new JsonObject { ["record"] = "attempt", ["archive"] = path, ["archiveSha256"] = sourceHash,
            ["transport"] = transport, ["transportSha256"] = transportHash, ["transportLength"] = source.Length,
            ["owner"] = owner is { } frame ? Copy(frame) : null };
        var queued = new HashSet<string>(StringComparer.Ordinal);
        var published = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            try { attempt["recognized"] = ClassicSourceImports98.TryQueue(userData, source); }
            catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or NotSupportedException or OverflowException)
            { attempt["queueError"] = Detail(error); }

            var packages = new JsonArray();
            foreach (string package in PackagePaths(inbox))
            {
                using var zip = ZipFile.OpenRead(package);
                var packageManifest = zip.GetEntry("package.json") ?? throw new InvalidDataException("Queued package lacks its manifest.");
                using var manifest = packageManifest.Open();
                using var manifestJson = JsonDocument.Parse(manifest);
                var rows = manifestJson.RootElement.GetProperty("assets");
                queued.UnionWith(rows.EnumerateArray().Select(Key));
                packages.Add(new JsonObject { ["name"] = Path.GetFileName(package), ["sha256"] = FileHash(package), ["assets"] = Copy(rows) });
            }
            attempt["queuedPackages"] = packages;
            if (packages.Count != 0)
            {
                using var stderr = new StringWriter(CultureInfo.InvariantCulture);
                var previous = Console.Error;
                Console.SetError(stderr);
                try { startup(assets, state); }
                finally { Console.SetError(previous); }
                attempt["startupDiagnostics"] = stderr.ToString();
                attempt["retainedPackages"] = Strings(PackagePaths(inbox).Select(Path.GetFileName));
            }
            if (File.Exists(index))
            {
                byte[] installed = File.ReadAllBytes(index);
                using var indexJson = JsonDocument.Parse(installed);
                var rows = indexJson.RootElement.GetProperty("assets");
                published.UnionWith(rows.EnumerateArray().Select(Key));
                attempt["publishedIndexSha256"] = Hex(SHA256.HashData(installed));
                attempt["publishedAssets"] = Copy(rows);
            }
            var status = new JsonArray();
            foreach (string key in wanted)
                status.Add(new JsonObject { ["provider"] = key, ["queued"] = queued.Contains(key), ["published"] = published.Contains(key) });
            attempt["expected"] = status;
            attempt["milliseconds"] = timer.ElapsedMilliseconds;
            Write(attempt);
            return (queued, published);
        }
        finally
        {
            if (!retain)
            {
                var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
                if (!string.Equals(Path.GetDirectoryName(Path.GetFullPath(state)), Path.TrimEndingDirectorySeparator(Path.GetFullPath(Path.GetTempPath())), comparison) ||
                    !Path.GetFileName(state).StartsWith(tempPrefix, StringComparison.Ordinal) || (File.GetAttributes(state) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Refused to remove an unexpected probe scratch path: " + state);
                Directory.Delete(state, recursive: true);
            }
        }
    }
}

Write(new JsonObject { ["record"] = "summary", ["expectedProviderOccurrences"] = expectedCount,
    ["originalQueued"] = originalQueued, ["originalPublished"] = originalPublished, ["isolatedAdditionalPublished"] = isolatedPublished,
    ["isolationSkipped"] = skipped, ["inputErrors"] = inputErrors, ["coldInventoryVisible"] = coldVisible });
Console.WriteLine(coldRead
    ? $"Cold Imported Content read: {coldVisible}/{expectedCount} visible. Read errors {inputErrors}."
    : $"Classic census complete. Original CDPs queued {originalQueued}/{expectedCount} and published {originalPublished}/{expectedCount}. " +
      $"Diagnostic owner envelopes additionally published {isolatedPublished}. Input errors {inputErrors}.");

void Write(JsonObject row) => result.WriteLine(row.ToJsonString());

static string RetainedState(string root, string hash)
{
    if (hash.Length != 64 || hash.Any(c => c is not (>= '0' and <= '9') and not (>= 'a' and <= 'f')))
        throw new InvalidDataException("Invalid retained archive digest.");
    return Path.Combine(root, "archive-" + hash);
}

static MemoryStream OwnerEnvelope(FileStream archive, JsonElement owner, int version)
{
    // Copy the selected owner frame verbatim. Only the one-owner CDP wrapper is new.
    int offset = owner.GetProperty("offset").GetInt32(), length = owner.GetProperty("length").GetInt32();
    if (offset < 16 || length < 7 || (long)offset + length > archive.Length)
        throw new InvalidDataException("Invalid original owner frame bounds.");
    const int envelopeLength = 29;
    var data = new byte[envelopeLength + length];
    archive.Position = offset;
    archive.ReadExactly(data.AsSpan(envelopeLength));
    if (Hex(SHA256.HashData(data.AsSpan(envelopeLength))) != String(owner, "sha256"))
        throw new InvalidDataException("Original CDP owner frame hash changed.");
    "ACS$"u8.CopyTo(data);
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4), version);
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(12), data.Length - 16);
    BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(16), data.Length - 20);
    data[20] = 7;
    "assets"u8.CopyTo(data.AsSpan(21));
    return new MemoryStream(data, writable: false);
}

static string[] PackagePaths(string inbox) => Directory.Exists(inbox)
    ? Directory.GetFiles(inbox, "*" + LocalKuidPackage98.Extension).OrderBy(path => path, StringComparer.Ordinal).ToArray()
    : Array.Empty<string>();
static JsonArray Strings(IEnumerable<string?> values) => new JsonArray(values.Select(value => (JsonNode?)JsonValue.Create(value)).ToArray());
static string RequiredPath(string variable) => Path.GetFullPath(Environment.GetEnvironmentVariable(variable)
    ?? throw new InvalidOperationException("Set " + variable + " for this probe."));
static JsonNode? Copy(JsonElement value) => JsonNode.Parse(value.GetRawText());
static string String(JsonElement value, string property) => value.GetProperty(property).GetString()!;
static string Key(JsonElement row) => FormattableString.Invariant($"{row.GetProperty("user").GetInt32()}:{row.GetProperty("content").GetUInt32()}:{row.GetProperty("version").GetUInt32()}");
static string Detail(Exception error) => error.GetType().Name + ": " + error.Message;
static string Hex(byte[] data) => Convert.ToHexString(data).ToLowerInvariant();
static string Hash(Stream file) => Hex(SHA256.HashData(file));
static string FileHash(string path) { using var file = File.OpenRead(path); return Hash(file); }
