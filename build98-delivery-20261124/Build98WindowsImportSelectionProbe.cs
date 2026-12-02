using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

const BindingFlags HiddenStatic = BindingFlags.NonPublic | BindingFlags.Static;
string phase = Environment.GetEnvironmentVariable("B98_WIN_SELECTION_PHASE") ?? "stage";
string proof = Setting("B98_WIN_SELECTION_PROOF");
string fixture = Setting("B98_WIN_SELECTION_FIXTURE");
string assets = Setting("B98_WIN_SELECTION_ASSETS");
string output = Path.GetFullPath(args[1]);
string state = Path.Combine(proof, "state", "UserData");
string editing = Path.Combine(state, "editing");
string inbox = Path.Combine(editing, "kuid-inbox");
string index = Path.Combine(state, "assets-index.json");
string stock = Path.Combine(assets, "prebuilt", "assets-index.json");
string stockHash = Hash(stock);
string specification = Path.Combine(fixture, "fixture.json");
string fixtureHash = Hash(specification);
using var data = JsonDocument.Parse(File.ReadAllBytes(specification));
var archive = data.RootElement.GetProperty("archive");
var folder = data.RootElement.GetProperty("folder");
var folderOriginal = folder.GetProperty("original");
string archivePath = Text(archive, "path");
string archiveName = Path.GetFileName(archivePath);
string archiveHash = Text(archive, "sha256");
string bucketName = Text(folder, "leaf");
string bucket = Path.Combine(fixture, bucketName);
var folderMembers = folder.GetProperty("members").EnumerateObject().ToDictionary(member => member.Name, member => member.Value.GetString()!);
string folderConfig = Text(folder, "config");
string[] expected = new[] { Text(archive, "kuid"), Text(folderOriginal, "kuid") }.Order(StringComparer.Ordinal).ToArray();
string[] pendingNames = new[] { archiveName, bucketName }.Order(StringComparer.Ordinal).ToArray();
string stageReceipt = Path.Combine(proof, "staged.json");
string publishReceipt = Path.Combine(proof, "published.json");
string dll = typeof(AssetLoader).Assembly.Location;
var checks = new List<string>();
var refusals = new Dictionary<string, string>(StringComparer.Ordinal);
Environment.SetEnvironmentVariable("TRAINZLAB_LEGACY_STATE", null);

CheckOriginals();
switch (phase)
{
    case "stage":
        Require(!Directory.Exists(state) && !File.Exists(stageReceipt), "Stage into a fresh private state.");
        var picker = typeof(AssetLoader).Assembly.GetType("TrainzLab.Engine.WindowsLocalImportSelection98", throwOnError: true)!;
        var stage = (picker.GetMethod("StageSelection", HiddenStatic) ?? throw new MissingMethodException(picker.FullName, "StageSelection"))
            .CreateDelegate<Func<string, string, string>>();
        string controls = Path.Combine(proof, "controls");
        Directory.CreateDirectory(controls);
        string invalid = Path.Combine(controls, "not-an-import.txt");
        File.WriteAllText(invalid, "Rejected selection control");
        Refuse<InvalidDataException>("invalid extension", () => stage(state, invalid), "Choose a Trainz asset file");
        Check("invalid extension left no queue", !Directory.Exists(inbox));
        string empty = Path.Combine(controls, "hash-fe");
        Directory.CreateDirectory(empty);
        Refuse<InvalidDataException>("empty hash folder", () => stage(state, empty), "selected folder is empty");
        Check("empty folder left no queued entry or temporary copy", !AnyEntries(inbox) && !HasStaging());
        string locked = Path.Combine(controls, "locked.cdp");
        File.Copy(archivePath, locked);
        using (File.Open(locked, FileMode.Open, FileAccess.Read, FileShare.None))
            Refuse<IOException>("source read failure", () => stage(state, locked), null);
        Check("file read failure left source and queue intact", Hash(locked) == archiveHash && !AnyEntries(inbox) && !HasStaging());
        Check("file picker selection returned archived filename", stage(state, archivePath) == archiveName);
        Check("folder picker selection returned custom hash bucket", stage(state, bucket) == bucketName);
        ConfirmStaged();
        Refuse<IOException>("duplicate file", () => stage(state, archivePath), "already waiting in the inbox");
        Refuse<IOException>("duplicate folder", () => stage(state, bucket), "already waiting in the inbox");
        Check("selecting the already staged file is idempotent", stage(state, Path.Combine(inbox, archiveName)) == archiveName);
        Check("selecting the already staged folder is idempotent", stage(state, Path.Combine(inbox, bucketName)) == bucketName);
        ConfirmStaged();
        Write(stageReceipt, new { fixtureHash, stockHash, gameSha256 = Hash(dll), archiveHash, folderMembers, checks, refusals });
        break;
    case "publish":
        ConfirmMarker(stageReceipt);
        ConfirmStaged();
        var startup = (typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", HiddenStatic)
            ?? throw new MissingMethodException(typeof(AssetLoader).FullName, "ApplyDesktopLocalContentAtStartup98"))
            .CreateDelegate<Action<string, string>>();
        startup(assets, state);
        foreach (var row in DebugLog.Snapshot().Where(row => row.Source is "local-asset-import" or "classic-source-import"))
            Console.WriteLine($"{row.Severity} {row.Source} {row.Message}");
        ConfirmPublished();
        Write(publishReceipt, new { fixtureHash, stockHash, gameSha256 = Hash(dll), indexHash = Hash(index), checks });
        break;
    case "cold":
        ConfirmMarker(publishReceipt);
        ConfirmPublished();
        using (var published = JsonDocument.Parse(File.ReadAllBytes(publishReceipt)))
            Check("published local index is byte-identical on the third process", Text(published.RootElement, "indexHash") == Hash(index));
        break;
    default:
        throw new InvalidDataException("Unknown Windows selection test phase: " + phase);
}
CheckOriginals();
Check("stock asset index bytes are unchanged", Hash(stock) == stockHash);
Write(Path.Combine(output, "result.json"), new { passed = true, phase, checks, refusals, game = dll, gameSha256 = Hash(dll),
    stockHash, fixtureHash, archiveHash, folderMembers, localIndexSha256 = File.Exists(index) ? Hash(index) : null });
Console.WriteLine($"PASS Windows import selection {phase} ({checks.Count} checks)");

void ConfirmStaged()
{
    Check("exact file and custom bucket appear in the inbox", Entries(inbox).SequenceEqual(pendingNames));
    Check("staged CDP matches every original archive byte", Hash(Path.Combine(inbox, archiveName)) == archiveHash);
    Check("staged hash bucket matches all original members", SameTree(Path.Combine(inbox, bucketName), folderMembers));
    Check("picker has made no local registrations", !File.Exists(index) && !ImportedContentInventory98.Read(assets, state).Rows.Any());
    Check("picker has left no temporary selection directories", !HasStaging());
}

void ConfirmPublished()
{
    var actual = ImportedContentInventory98.Read(assets, state).Rows.Select(row => row.Kuid).Order(StringComparer.Ordinal);
    Check("exact file and folder KUIDs are visible after startup", actual.SequenceEqual(expected));
    using var manifest = JsonDocument.Parse(File.ReadAllBytes(index));
    var rows = manifest.RootElement.GetProperty("assets").EnumerateArray().ToArray();
    Check("local index contains exactly the two requested registrations", rows.Select(Key).Order(StringComparer.Ordinal).SequenceEqual(expected));
    var loose = rows.Single(row => Key(row) == Text(folderOriginal, "kuid"));
    Check("physical loose CHUMP is unchanged in the registered owner", Hash(Path.Combine(state, "local", Text(loose, "folder"), "config.chump")) == folderMembers[folderConfig]);
    Check("the startup consumed both pending selections with no scratch directories", !AnyEntries(inbox) && !HasStaging());
    string retained = Path.Combine(editing, "classic-source-imports");
    var actualArchive = Directory.EnumerateFiles(retained, archiveName, SearchOption.AllDirectories).Single();
    var actualFolder = Directory.EnumerateDirectories(retained, bucketName, SearchOption.AllDirectories).Single();
    Check("startup retained the exact raw file and folder bytes", Hash(actualArchive) == archiveHash && SameTree(actualFolder, folderMembers));
}

void ConfirmMarker(string path)
{
    using var marker = JsonDocument.Parse(File.ReadAllBytes(path));
    Check("prior phase used this fixture, stock index and runtime", Text(marker.RootElement, "fixtureHash") == fixtureHash &&
        Text(marker.RootElement, "stockHash") == stockHash && Text(marker.RootElement, "gameSha256") == Hash(dll));
}

void CheckOriginals()
{
    Check("external source CDP and original folder archive remain unchanged", Hash(archivePath) == archiveHash &&
        Hash(Text(folderOriginal, "path")) == Text(folderOriginal, "sha256"));
    Check("external hash bucket and CHUMP remain unchanged", SameTree(bucket, folderMembers));
}

bool HasStaging() => Directory.Exists(editing) && Directory.EnumerateDirectories(editing, ".import-*").Any();

void Refuse<T>(string name, Action attempt, string? message) where T : Exception
{
    try { attempt(); }
    catch (T error) when (message is null || error.Message.Contains(message, StringComparison.OrdinalIgnoreCase))
    {
        refusals.Add(name, error.Message);
        checks.Add(name + " refused");
        return;
    }
    throw new InvalidDataException($"Expected {typeof(T).Name} for {name}.");
}

void Check(string check, bool passed)
{
    Require(passed, check);
    checks.Add(check);
}

static void Require(bool passed, string check)
{
    if (!passed) throw new InvalidDataException(check);
}

static string Setting(string key) => Path.GetFullPath(Environment.GetEnvironmentVariable(key)
    ?? throw new InvalidOperationException("Set " + key));
static string Text(JsonElement source, string key) => source.GetProperty(key).GetString()!;
static string Key(JsonElement row) => $"{row.GetProperty("user").GetInt32()}:{row.GetProperty("content").GetUInt32()}:{row.GetProperty("version").GetUInt32()}";
static void Write(string path, object value) => File.WriteAllText(path, JsonSerializer.Serialize(value, new JsonSerializerOptions { WriteIndented = true }));
static bool AnyEntries(string folder) => Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any();
static IEnumerable<string> Entries(string folder) => Directory.EnumerateFileSystemEntries(folder).Select(path => Path.GetFileName(path)).Order(StringComparer.Ordinal);

static string Hash(string path)
{
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
}

static bool SameTree(string root, IReadOnlyDictionary<string, string> expected)
{
    if (!Directory.Exists(root)) return false;
    var actual = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToDictionary(
        path => Path.GetRelativePath(root, path).Replace('\\', '/'), Hash, StringComparer.Ordinal);
    return actual.Count == expected.Count && expected.All(pair => actual.TryGetValue(pair.Key, out string? hash) && hash == pair.Value);
}
