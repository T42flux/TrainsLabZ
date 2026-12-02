using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

const string PreparationCommand = "import_local_kuid98.py --package";
string resources = Environment.GetEnvironmentVariable("B98_MIXED_ASSETS")!;
string fixture = Environment.GetEnvironmentVariable("B98_MIXED_FIXTURE")!;
string raw = Environment.GetEnvironmentVariable("B98_RAW_SOURCE_CDP")!;
string output = args[1];
bool baseline = Environment.GetEnvironmentVariable("B98_RAW_INPUT_BASELINE") == "1";
string prepared = Path.Combine(fixture, "mixed.tlkuid");
string preparedFolder = Path.Combine(fixture, "mixed-folder");
using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(preparedFolder, "package.json")));
var rows = manifest.RootElement.GetProperty("assets").EnumerateArray().ToArray();
string[] keys = rows.Select(row => $"{row.GetProperty("user")}:{row.GetProperty("content")}:{row.GetProperty("version")}").ToArray();
string bucketMember = rows.Single(row => row.GetProperty("kind").GetString() == "scenery").GetProperty("folder").GetString()!;
string bucket = bucketMember.Split('/')[0];
string rawHash = Hash(raw);
string preparedHash = Hash(prepared);
var checks = new List<(string Name, bool Pass, string? Detail)>();
var loader = typeof(AssetLoader);
var desktopStart = loader.GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!;
var validate = loader.GetMethod("ValidatePreparedLocalKuidDocument98", BindingFlags.Public | BindingFlags.Static);
Check("The selected DLL has the expected document validation owner", (validate is null) == baseline);

string android = NewState("android-document");
string? reject = AndroidDocumentResult(android, raw, "from-picker");
Check(baseline ? "Historical picker fallback queues the raw CDP2" : "The picker rejects the raw CDP2 with the preparation command",
    baseline ? reject is null && Queued(android) == 1 : reject?.Contains(PreparationCommand, StringComparison.Ordinal) == true &&
        Queued(android) == 0 && !Directory.EnumerateFiles(Inbox(android), "*.copying").Any(), reject);
AssetLoader.ApplyAndroidLocalContentAtStartup98(resources, android);
Check(baseline ? "Historical Android startup refuses the previously queued raw bytes" : "No refused raw Android document is published or pending",
    Inventory(android).Rows.Count == 0 &&
    (baseline ? Queued(android) == 1 && DebugLog.Snapshot().Any(item => item.Source == "from-picker.tlkuid") : Queued(android) == 0));

string desktop = NewState("desktop-inbox");
string dropped = Path.Combine(Inbox(desktop), "authored-source.cdp2");
File.Copy(raw, dropped);
string rawTree = Path.Combine(Inbox(desktop), bucketMember);
CopyTree(Path.Combine(preparedFolder, bucketMember), rawTree);
string config = Directory.GetFiles(rawTree, "config.*").Single();
string configSha = Hash(config);
File.Copy(prepared, Path.Combine(Inbox(desktop), "prepared.tlkuid"));
desktopStart.Invoke(null, [resources, desktop]);
var rawWarnings = DebugLog.Snapshot().Where(item => item.Source == "local-asset-import" &&
    item.Message.Contains(PreparationCommand, StringComparison.Ordinal)).ToArray();
Check(baseline ? "Historical Windows inbox silently ignores both raw inputs" : "Windows inbox identifies each raw drop and shows the preparation command",
    baseline ? rawWarnings.Length == 0 : rawWarnings.Any(item => item.Message.StartsWith(Path.GetFileName(dropped) + ":", StringComparison.Ordinal)) &&
        rawWarnings.Any(item => item.Message.StartsWith(bucket + ":", StringComparison.Ordinal)),
    string.Join(" | ", rawWarnings.Select(item => item.Message)));
Check("Windows keeps the original raw CDP2 and loose source byte-for-byte and admits the unrelated prepared package",
    Hash(dropped) == rawHash && Hash(config) == configSha && Queued(desktop) == 0 && HasAll(desktop));

string folderState = NewState("android-folder");
try
{
    AssetLoader.QueuePreparedLocalKuidFolder98(folderState,
        name => File.Exists(Path.Combine(Inbox(desktop), bucket, name)) ?
            File.OpenRead(Path.Combine(Inbox(desktop), bucket, name)) : null, default);
    Check("The raw hash folder is refused before publication", false);
}
catch (InvalidDataException error)
{
    Check("The raw hash folder is refused before publication",
        error.Message.Contains("package.json", StringComparison.Ordinal) && (baseline || error.Message.Contains(PreparationCommand, StringComparison.Ordinal)) &&
        Queued(folderState) == 0 && Inventory(folderState).Rows.Count == 0, error.Message);
}
AssetLoader.QueuePreparedLocalKuidFolder98(folderState, name => File.OpenRead(Path.Combine(preparedFolder, name)), default);
Check("The valid prepared folder queues independently of the refused raw folder",
    Queued(folderState) == 1 && Inventory(folderState).Rows.Count == 0);
AssetLoader.ApplyAndroidLocalContentAtStartup98(resources, folderState);
Check("The prepared-folder startup still admits all five assets", Queued(folderState) == 0 && HasAll(folderState));

string androidPrepared = NewState("android-prepared-document");
string? good = AndroidDocumentResult(androidPrepared, prepared, "mixed");
Check("The valid prepared Android document queues until startup",
    good is null && Queued(androidPrepared) == 1 && Inventory(androidPrepared).Rows.Count == 0, good);
AssetLoader.ApplyAndroidLocalContentAtStartup98(resources, androidPrepared);
Check("The prepared Android document still admits all five assets", Queued(androidPrepared) == 0 && HasAll(androidPrepared));

if (!baseline)
{
    foreach (var (name, body, expected) in new (string, string?, string)[]
    {
        ("mapfile.trc", null, PreparationCommand),
        ("package.json", "{", "Invalid prepared asset package manifest."),
    })
    {
        string invalidZip = Path.Combine(output, "invalid-" + name + ".zip");
        using (var archive = ZipFile.Open(invalidZip, ZipArchiveMode.Create))
        using (var writer = new StreamWriter(archive.CreateEntry(name).Open()))
            writer.Write(body ?? "independently authored unknown content");
        string? invalid = AndroidDocumentResult(androidPrepared, invalidZip, "wrong");
        Check("The picker immediately reports the invalid portable document " + name,
            invalid?.Contains(expected, StringComparison.Ordinal) == true && Queued(androidPrepared) == 0, invalid);
    }
}
Check("The authored raw and portable input fixtures remain untouched", Hash(raw) == rawHash && Hash(prepared) == preparedHash);

bool passed = checks.All(check => check.Pass);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed, baseline, sourceCdp2Sha256 = rawHash, preparedPackageSha256 = preparedHash,
    assemblySha256 = Hash(loader.Assembly.Location), checks = checks.Select(check => new { check.Name, check.Pass, check.Detail })
}, new JsonSerializerOptions { WriteIndented = true }));
return passed ? 0 : 1;

string? AndroidDocumentResult(string state, string source, string name)
{
    string copying = Path.Combine(Inbox(state), name + ".copying");
    File.Copy(source, copying);
    try
    {
        // Replay the generated Activity's document dispatch after staging the selected stream.
        if (!PartitionedNativeProfileImports98.TryQueueArchive(state, copying, default) &&
            !PreparedLegacyMapImports98.TryQueueArchive(state, copying, default))
        {
            validate?.Invoke(null, [copying, CancellationToken.None]);
            File.Move(copying, Path.Combine(Inbox(state), name + LocalKuidPackage98.Extension));
        }
        return null;
    }
    catch (TargetInvocationException e) when (e.InnerException is InvalidDataException failure) { return failure.Message; }
    finally { File.Delete(copying); }
}

void CopyTree(string source, string target)
{
    foreach (string from in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
    {
        string to = Path.Combine(target, Path.GetRelativePath(source, from));
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        File.Copy(from, to);
    }
}
string NewState(string name)
{
    string state = Path.Combine(output, name, "files", "UserData");
    if (Directory.Exists(state)) throw new InvalidOperationException("Use fresh private app data.");
    Directory.CreateDirectory(Inbox(state));
    return state;
}
string Inbox(string state) => Path.Combine(state, "editing", "kuid-inbox");
int Queued(string state) => Directory.GetFiles(Inbox(state), "*.tlkuid").Length;
string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
ImportedContentInventory98 Inventory(string state) => ImportedContentInventory98.Read(resources, state);
bool HasAll(string state) => Inventory(state).Rows.Select(row => row.Kuid).ToHashSet().SetEquals(keys);
void Check(string name, bool value, string? detail = null)
{
    checks.Add((name, value, detail));
    Console.WriteLine($"{(value ? "PASS" : "FAIL")} {name} {detail}");
}
