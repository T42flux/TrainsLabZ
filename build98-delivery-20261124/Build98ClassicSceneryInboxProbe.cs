using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

string assets = Environment.GetEnvironmentVariable("B98_SCENERY_ASSETS")!;
string fixture = Environment.GetEnvironmentVariable("B98_SCENERY_FIXTURE")!;
string provider = Environment.GetEnvironmentVariable("B98_SCENERY_PROVIDER")!;
string output = args[1];
bool baseline = Environment.GetEnvironmentVariable("B98_SCENERY_CASE") == "baseline";
const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", Hidden)!;
var remove = typeof(AssetLoader).GetMethod("QueueAndroidLocalRemovalFromAssets98", Hidden)!;
using var expected = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
var sceneryRows = expected.RootElement.GetProperty("assets").EnumerateArray().ToArray();
string[] scenery = sceneryRows.Select(asset => asset.GetProperty("kuid").GetString()!).Order(StringComparer.Ordinal).ToArray();
const string diesel = "8123456:403171:2";
string[] mixed = scenery.Concat(new[] { "8123456:195201:2", diesel, "8123456:410081:2" }).Order(StringComparer.Ordinal).ToArray();
var cases = new (string Source, string[] Expected)[] {
    ("loose-text", [scenery[0]]), ("loose-chump", [scenery[1]]), ("scenery.cdp2", scenery),
    ("mixed-owners", mixed), ("mixed.cdp2", mixed), ("prepared-folder", scenery),
    ("mixed-no-scenery-model", []), ("mixed-no-scenery-model.cdp2", []),
};
var checks = new List<object>();
bool passed = true;
foreach (var (source, identities) in cases)
{
    string state = Path.Combine(output, source + "-state", "UserData");
    string inbox = Path.Combine(state, "editing", "kuid-inbox");
    string archive = Path.Combine(state, "editing", "classic-source-imports");
    string sourceRoot = identities.Length != 0 ? fixture : Environment.GetEnvironmentVariable("B98_SCENERY_REFUSALS")!;
    string original = Path.Combine(sourceRoot, source);
    string delivered = Path.Combine(inbox, source);
    Directory.CreateDirectory(inbox);
    bool mixedSource = source == "mixed-owners" || source == "mixed.cdp2";
    bool controlsInstalled = !baseline && identities.Length == 0;
    if (controlsInstalled)
    {
        AddProvider(inbox);
        Start(state);
    }
    if (File.Exists(original)) File.Copy(original, delivered);
    else Copy(original, delivered);
    string[] before = Snapshot(delivered);
    Start(state);
    if (!baseline && mixedSource)
    {
        string[] deferred = Directory.GetFiles(inbox, "*.tlkuid");
        string[] retainedRaw = Retained(archive, source);
        bool held = deferred.Length == 1 && ImportedContentInventory98.Read(assets, state).Rows.Count == 0 &&
            retainedRaw.Length == 1 && Snapshot(retainedRaw[0]).SequenceEqual(before) && Snapshot(delivered).Length == 0;
        checks.Add(new { source, stage = "await exact diesel", deferred, retainedRaw, ok = held });
        passed &= held;
        Console.WriteLine($"{(held ? "PASS" : "FAIL")} {source} holds the full batch until the exact diesel arrives");
        AddProvider(inbox);
        Start(state);
    }
    var actual = ImportedContentInventory98.Read(assets, state).Rows.OrderBy(row => row.Kuid, StringComparer.Ordinal).ToArray();
    string[] keys = actual.Select(row => row.Kuid).ToArray();
    bool blocked = identities.Length == 0 || baseline && source != "prepared-folder";
    string[] retained = Retained(archive, source);
    bool exactInput = blocked ? retained.Length == 0 && Snapshot(delivered).SequenceEqual(before) :
        retained.Length == 1 && Snapshot(retained[0]).SequenceEqual(before);
    bool noPending = Directory.GetFiles(inbox, "*.tlkuid").Length == 0;
    string[] blockedKeys = controlsInstalled ? [diesel] : [];
    bool identity = blocked ? keys.SequenceEqual(blockedKeys) : keys.SequenceEqual(identities) && sceneryRows
        .Where(row => identities.Contains(row.GetProperty("kuid").GetString()!)).All(row => actual.Any(entry =>
            entry.Kuid == row.GetProperty("kuid").GetString() && entry.Name == row.GetProperty("name").GetString() && entry.Kind == "scenery"));
    string index = Path.Combine(state, "assets-index.json");
    string? firstIndex = File.Exists(index) ? Hash(index) : null;
    Start(state);
    var restarted = ImportedContentInventory98.Read(assets, state).Rows.Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
    bool stable = restarted.SequenceEqual(keys) && firstIndex == (File.Exists(index) ? Hash(index) : null);
    bool ok = exactInput && noPending && identity && stable;
    checks.Add(new { source, blocked, controlsInstalled, installed = keys, exactInput, noPending, identity, stable, retained, ok });
    passed &= ok;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {source} {(blocked ? "retained without admission" : string.Join(", ", keys))}");
    if (baseline || source != "mixed.cdp2" || !ok) continue;

    string copper = scenery[1];
    string queueStatus = (string)remove.Invoke(null, [assets, state, copper])!;
    bool queued = queueStatus.StartsWith("Removal queued.", StringComparison.Ordinal) &&
        ImportedContentInventory98.Read(assets, state).Find(copper).Count == 1;
    Start(state);
    string? removedIndex = File.Exists(index) ? Hash(index) : null;
    Start(state);
    var withoutCopper = ImportedContentInventory98.Read(assets, state).Rows.Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
    bool persists = withoutCopper.SequenceEqual(keys.Where(key => key != copper)) && removedIndex == Hash(index) &&
        Snapshot(retained.Single()).SequenceEqual(before) && !File.Exists(delivered);
    File.Copy(original, delivered);
    Start(state);
    var restored = ImportedContentInventory98.Read(assets, state).Rows.Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
    bool reDrop = restored.SequenceEqual(keys) && !File.Exists(delivered) && Directory.GetDirectories(archive)
        .Count(path => File.Exists(Path.Combine(path, source)) && Snapshot(Path.Combine(path, source)).SequenceEqual(before)) == 2;
    checks.Add(new { source, copper, queued, persists, reDrop, queueStatus, withoutCopper, restored, ok = queued && persists && reDrop });
    passed &= queued && persists && reDrop;
    Console.WriteLine($"{(queued && persists && reDrop ? "PASS" : "FAIL")} Copper removal, durable restart, and explicit re-drop");
}
File.WriteAllText(Path.Combine(output, "raw-scenery-inbox.json"), JsonSerializer.Serialize(
    new { passed, baseline, provider = new { path = provider, sha256 = Hash(provider) }, checks },
    new JsonSerializerOptions { WriteIndented = true }));
return passed ? 0 : 1;

void Start(string state)
{
    try { startup.Invoke(null, [assets, state]); }
    catch (TargetInvocationException error) when (error.InnerException is not null)
    { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); }
}

void AddProvider(string inbox) => File.Copy(provider, Path.Combine(inbox, Path.GetFileName(provider)));

static string[] Retained(string archive, string source) => !Directory.Exists(archive) ? [] :
    Directory.GetDirectories(archive).SelectMany(path => Directory.GetFileSystemEntries(path, source)).ToArray();

static void Copy(string from, string to)
{
    foreach (string item in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
    {
        string target = Path.Combine(to, Path.GetRelativePath(from, item));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(item, target);
    }
}

static string[] Snapshot(string path) => File.Exists(path) ? [Hash(path)] : !Directory.Exists(path) ? [] :
    Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(path, file) + ":" + Hash(file)).Order(StringComparer.Ordinal).ToArray();

static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
