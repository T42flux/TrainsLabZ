using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

const BindingFlags HiddenStatic = BindingFlags.NonPublic | BindingFlags.Static;
string phase = Environment.GetEnvironmentVariable("B98_WIN_SELECTION_PHASE") ?? "stage";
bool legacyPendingRecovery = Environment.GetEnvironmentVariable("B98_WIN_SELECTION_LEGACY_PENDING") == "1";
string proof = Setting("B98_WIN_SELECTION_PROOF");
string fixture = Setting("B98_WIN_SELECTION_FIXTURE");
string assets = Setting("B98_WIN_SELECTION_ASSETS");
string output = Path.GetFullPath(args[1]);
string stock = Path.Combine(assets, "prebuilt", "assets-index.json");
string stockHash = Hash(stock);
string specification = Path.Combine(fixture, "fixture.json");
string fixtureHash = Hash(specification);
var game = typeof(AssetLoader).Assembly;
string gameSha256 = Hash(game.Location);
var checks = new List<string>();
var refusals = new Dictionary<string, string>(StringComparer.Ordinal);
Environment.SetEnvironmentVariable("TRAINZLAB_LEGACY_STATE", null);

using var data = JsonDocument.Parse(File.ReadAllBytes(specification));
var archive = data.RootElement.GetProperty("archive");
var folder = data.RootElement.GetProperty("folder");
var original = folder.GetProperty("original");
string archivePath = Text(archive, "path");
string archiveName = Path.GetFileName(archivePath);
string archiveHash = Text(archive, "sha256");
string recoveredName = "recovered-" + archiveName;
const string claim = "e104f1ba501c4afd9530882316680e5f";
string excluded = Text(archive, "kuid");
string kuid = Text(original, "kuid");
string config = Text(folder, "config");
string ownerLeaf = config.Split('/')[0];
string bucket = Path.Combine(fixture, Text(folder, "leaf"));
string owner = Path.Combine(bucket, ownerLeaf);
var bucketMembers = folder.GetProperty("members").EnumerateObject()
    .ToDictionary(member => member.Name, member => member.Value.GetString()!, StringComparer.Ordinal);
var ownerMembers = bucketMembers.ToDictionary(member => member.Key[(ownerLeaf.Length + 1)..],
    member => member.Value, StringComparer.Ordinal);
var sources = new[]
{
    new FolderCase("hash-af", bucket, bucketMembers, true),
    new FolderCase("loose-kuid", owner, ownerMembers, false),
};
string[] starters = Enumerable.Range(1, 5).Select(id => $"hash-{id:X2}").ToArray();
byte[] customBytes = Encoding.UTF8.GetBytes("Custom hash bucket control\n");
string customHash = Convert.ToHexString(SHA256.HashData(customBytes)).ToLowerInvariant();
var workspace = Method<Func<string, string>>(GameType("TrainzLab.Engine.PlayerDataLayout98"), "ClassicHashWorkspace98");

if (phase == "stage")
{
    var stage = Method<Func<string, string, string>>(GameType("TrainzLab.Engine.WindowsLocalImportSelection98"), "StageSelection");
    foreach (var source in sources)
    {
        string state = State(source);
        Require(!Directory.Exists(state), "Stage into fresh private state.");
        string hashWorkspace = workspace(state);
        CaseCheck(source, "exactly five empty starter buckets",
            Entries(hashWorkspace).SequenceEqual(starters) &&
            starters.All(leaf => Directory.Exists(Path.Combine(hashWorkspace, leaf)) && !Entries(Path.Combine(hashWorkspace, leaf)).Any()));
        string custom = Path.Combine(hashWorkspace, "hash-af");
        Directory.CreateDirectory(custom);
        File.WriteAllBytes(Path.Combine(custom, "retained.txt"), customBytes);
        ConfirmWorkspace(source);

        if (source.ArchiveDrop)
        {
            Refuse(source, "original CDP file", () => stage(state, archivePath));
            Refuse(source, "adjacent loose CHUMP file", () => stage(state, Path.Combine(owner, "config.chump")));
            CaseCheck(source, "picker refusals produced no inbox entries or registry",
                !Entries(Inbox(source)).Any() && !File.Exists(Index(source)) && !HasScratch(source));
        }

        CaseCheck(source, "folder selection returns the exact leaf", stage(state, source.Path) == source.Leaf);
        string staged = Path.Combine(Inbox(source), source.Leaf);
        CaseCheck(source, "staged path is idempotent", stage(state, staged) == source.Leaf);
        CaseCheck(source, "staged folder preserves every original member", SameFiles(staged, source.Members));
        if (source.ArchiveDrop)
        {
            File.Copy(archivePath, Path.Combine(Inbox(source), archiveName));
            ConfirmDrop(source);
            if (legacyPendingRecovery)
            {
                string pending = Pending(source);
                Directory.CreateDirectory(pending);
                File.Copy(archivePath, Path.Combine(pending, recoveredName));
                CaseCheck(source, "legacy pending file starts byte-identical and outside the inbox",
                    Entries(pending).SequenceEqual([recoveredName]) &&
                    Hash(Path.Combine(pending, recoveredName)) == archiveHash &&
                    !File.Exists(Path.Combine(Inbox(source), recoveredName)));
            }
        }
        CaseCheck(source, "staging has not published any assets", !File.Exists(Index(source)) &&
            !ImportedContentInventory98.Read(assets, state).Rows.Any() && !HasScratch(source));
    }
}
else if (phase == "publish")
{
    using var prior = ConfirmPrior("stage");
    var prepare = Method<Action<string, string>>(typeof(AssetLoader), "PrepareDesktopLocalContentInputs98");
    var publish = Method<Action<string, string>>(typeof(AssetLoader), "ApplyDesktopPublishedLocalContentAtStartup98");
    foreach (var source in sources)
    {
        string state = State(source);
        prepare(assets, state);
        CaseCheck(source, "Prepare retained no published asset index", !File.Exists(Index(source)));
        ConfirmRecovery(source);
        var prepared = Entries(Inbox(source)).ToArray();
        CaseCheck(source, "Prepare produced exactly one internal package", prepared.Count(name =>
            name.EndsWith(".tlkuid", StringComparison.OrdinalIgnoreCase)) == 1);
        ConfirmDrop(source);
        publish(assets, state);
        ConfirmPublished(source);
    }
    foreach (var row in DebugLog.Snapshot().Where(row => row.Source is "local-asset-import" or "classic-source-import"))
        Console.WriteLine($"{row.Severity} {row.Source} {row.Message}");
}
else if (phase == "cold")
{
    using var prior = ConfirmPrior("publish");
    foreach (var source in sources)
    {
        ConfirmPublished(source);
        CaseCheck(source, "cold local index bytes match publication",
            Text(prior.RootElement.GetProperty("localIndexSha256"), source.Label) == Hash(Index(source)));
    }
}
else
    throw new InvalidDataException("Unknown Windows folder selection phase: " + phase);

Check("both original source archives retain their exact hashes", Hash(archivePath) == archiveHash &&
    Hash(Text(original, "path")) == Text(original, "sha256"));
Check("original hash bucket and loose owner remain byte-identical",
    SameFiles(bucket, bucketMembers) && SameFiles(owner, ownerMembers));
Check("stock index remains byte-identical", Hash(stock) == stockHash);
var localIndexSha256 = sources.ToDictionary(source => source.Label,
    source => File.Exists(Index(source)) ? Hash(Index(source)) : null);
var payload = new { passed = true, phase, legacyPendingRecovery, count = checks.Count, checks, refusals, game = game.Location, gameSha256,
    fixtureHash, stockHash, archiveHash, excluded, imported = kuid, bucketMembers, localIndexSha256 };
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(payload));
Console.WriteLine($"PASS Windows KUID folder selection {phase} ({checks.Count} checks)");

string State(FolderCase source) => Path.Combine(proof, "state", source.Label, "UserData");
string Editing(FolderCase source) => Path.Combine(State(source), "editing");
string Inbox(FolderCase source) => Path.Combine(Editing(source), "kuid-inbox");
string Index(FolderCase source) => Path.Combine(State(source), "assets-index.json");
string Retained(FolderCase source) => Path.Combine(Editing(source), "classic-source-imports");
string Pending(FolderCase source) => Path.Combine(Retained(source), claim + ".pending");
bool HasScratch(FolderCase source) => Directory.EnumerateDirectories(Editing(source))
    .Any(path => Path.GetFileName(path).StartsWith(".", StringComparison.Ordinal));

void ConfirmWorkspace(FolderCase source)
{
    string root = workspace(State(source));
    CaseCheck(source, "starter buckets remain empty and a custom hash bucket retains its bytes",
        Entries(root).SequenceEqual(starters.Append("hash-af")) &&
        starters.All(name => Directory.Exists(Path.Combine(root, name)) && !Entries(Path.Combine(root, name)).Any()) &&
        SameFiles(Path.Combine(root, "hash-af"), new Dictionary<string, string> { ["retained.txt"] = customHash }));
}

void ConfirmDrop(FolderCase source)
{
    if (!source.ArchiveDrop) return;
    string dropped = Path.Combine(Inbox(source), archiveName);
    CaseCheck(source, "direct CDP remains in the inbox with its exact bytes",
        File.Exists(dropped) && Hash(dropped) == archiveHash);
}

void ConfirmRecovery(FolderCase source)
{
    if (!source.ArchiveDrop || !legacyPendingRecovery) return;
    string recovered = Path.Combine(Inbox(source), recoveredName);
    CaseCheck(source, "the legacy pending CDP returns to the inbox byte-identically",
        File.Exists(recovered) && Hash(recovered) == archiveHash);
    CaseCheck(source, "the refused CDP leaves no pending claim or finalized retained copy",
        !Directory.Exists(Pending(source)) && !Directory.Exists(Path.Combine(Retained(source), claim)) &&
        !Directory.EnumerateFiles(Retained(source), recoveredName, SearchOption.AllDirectories).Any());
}

void ConfirmPublished(FolderCase source)
{
    string state = State(source);
    CaseCheck(source, "only the selected exact folder KUID appears in local inventory",
        ImportedContentInventory98.Read(assets, state).Rows.Select(row => row.Kuid).SequenceEqual([kuid]));
    using var manifest = JsonDocument.Parse(File.ReadAllBytes(Index(source)));
    var rows = manifest.RootElement.GetProperty("assets").EnumerateArray().ToArray();
    CaseCheck(source, "local index registers the selected exact KUID and excludes the CDP owner",
        rows.Select(Key).SequenceEqual([kuid]));
    var entry = rows.Single();
    string localConfig = Path.Combine(state, "local", Text(entry, "folder"), "config.chump");
    CaseCheck(source, "registered config retains the authored SHA-256", Hash(localConfig) == bucketMembers[config]);
    string retained = Retained(source);
    var folders = Directory.EnumerateDirectories(retained, source.Leaf, SearchOption.AllDirectories);
    CaseCheck(source, "startup retains the exact original folder tree", folders.Any(path => SameFiles(path, source.Members)));
    string[] refusedFiles = !source.ArchiveDrop ? [] : legacyPendingRecovery ? [archiveName, recoveredName] : [archiveName];
    CaseCheck(source, "only the intentionally refused CDP files can remain in the inbox",
        Entries(Inbox(source)).SequenceEqual(refusedFiles) && !HasScratch(source));
    if (source.ArchiveDrop)
        CaseCheck(source, "startup produced no retained import from the dropped CDP",
            !Directory.EnumerateFiles(retained, archiveName, SearchOption.AllDirectories).Any());
    ConfirmDrop(source);
    ConfirmRecovery(source);
    ConfirmWorkspace(source);
}

JsonDocument ConfirmPrior(string name)
{
    var receipt = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(proof, name, "result.json")));
    var marker = receipt.RootElement;
    Check("prior process used the same fixture, mode, stock index and runtime",
        Text(marker, "fixtureHash") == fixtureHash && Text(marker, "stockHash") == stockHash &&
        Text(marker, "gameSha256") == gameSha256 && marker.GetProperty("legacyPendingRecovery").GetBoolean() == legacyPendingRecovery);
    return receipt;
}

void Refuse(FolderCase source, string label, Action attempt)
{
    try { attempt(); }
    catch (InvalidDataException error) when (error.Message.Contains("Choose a KUID folder or a Trainz hash folder",
        StringComparison.OrdinalIgnoreCase))
    {
        refusals.Add(label, error.Message);
        CaseCheck(source, label + " refused", true);
        return;
    }
    throw new InvalidDataException("Expected folder-only refusal for " + label);
}

void Check(string label, bool passed)
{
    Require(passed, label);
    checks.Add(label);
}

void CaseCheck(FolderCase source, string label, bool passed) => Check(source.Label + " / " + label, passed);
Type GameType(string name) => game.GetType(name, throwOnError: true)!;
static T Method<T>(Type type, string name) where T : Delegate =>
    (type.GetMethod(name, HiddenStatic) ?? throw new MissingMethodException(type.FullName, name)).CreateDelegate<T>();
static void Require(bool passed, string label)
{
    if (!passed) throw new InvalidDataException(label);
}
static string Setting(string key) => Path.GetFullPath(Environment.GetEnvironmentVariable(key)
    ?? throw new InvalidOperationException("Set " + key));
static string Text(JsonElement source, string key) => source.GetProperty(key).GetString()!;
static string Key(JsonElement row) =>
    $"{row.GetProperty("user").GetInt32()}:{row.GetProperty("content").GetUInt32()}:{row.GetProperty("version").GetUInt32()}";
static IEnumerable<string> Entries(string path) => Directory.Exists(path)
    ? Directory.EnumerateFileSystemEntries(path).Select(entry => Path.GetFileName(entry)!).Order(StringComparer.Ordinal)
    : Array.Empty<string>();
static string Hash(string path)
{
    using var stream = File.OpenRead(path);
    return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
}
static bool SameFiles(string root, IReadOnlyDictionary<string, string> expected)
{
    if (!Directory.Exists(root)) return false;
    var actual = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToDictionary(
        path => Path.GetRelativePath(root, path).Replace('\\', '/'), Hash, StringComparer.Ordinal);
    return actual.Count == expected.Count &&
        expected.All(pair => actual.TryGetValue(pair.Key, out string? hash) && hash == pair.Value);
}

sealed record FolderCase(string Label, string Path, IReadOnlyDictionary<string, string> Members, bool ArchiveDrop)
{
    public string Leaf => System.IO.Path.GetFileName(Path);
}
