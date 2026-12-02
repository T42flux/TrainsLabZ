using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;
using TrainzLab.Engine;

string assets = RequiredEnvironment("B98_RAW_CONSIST_ASSETS");
string fixture = RequiredEnvironment("B98_RAW_CONSIST_FIXTURE");
string output = args[1];
string phase = Environment.GetEnvironmentVariable("B98_RAW_CONSIST_PHASE") ?? "baseline";
string[] consists = ["8123456:410081:2", "8123456:410082:3"];
string diesel = "8123456-403171-2.tlkuid";
string wagon = "8123456-403174-2.tlkuid";
const string raw = "two-consists.cdp2";
const BindingFlags Member = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
MethodInfo desktop = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", Member)!;
MethodInfo remove = typeof(AssetLoader).GetMethod("QueueAndroidLocalRemovalFromAssets98", Member)!;
var checks = new List<(string Name, bool Pass, string? Detail)>();

if (phase == "baseline")
{
    foreach (bool android in new[] { false, true })
    {
        string label = android ? "android-startup" : "windows-startup";
        string prepared = State(label + "-prepared");
        Providers(prepared);
        Stage(prepared, "python-cdp2.tlkuid");
        Start(prepared, android);
        Start(prepared, android);
        Check(label + " admits both previously prepared consists", ExactConsists(prepared) && Pending(prepared).Length == 0);
    }
    string state = State("windows-startup-raw");
    Providers(state);
    Stage(state, raw);
    Stage(state, "standalone.chump");
    Start(state);
    Check("r710 Windows preserves both raw inputs without preparing them",
        ExactConsists(state, []) && Pending(state).Length == 0 && Original(state, raw) && Original(state, "standalone.chump"));
}
else if (phase == "windows")
{
    string state = State("windows-cdp2");
    Stage(state, diesel);
    Stage(state, raw);
    byte[] note = [82, 65, 87, 13, 10];
    File.WriteAllBytes(Path.Combine(Inbox(state), "unrelated.txt"), note);
    foreach (string name in new[] { "mixed-unsupported.cdp2", "malformed-car.cdp2", "truncated.cdp2" }) Stage(state, name);
    Start(state);
    Check("Windows archives only the successfully converted drop and retains its exact bytes",
        ArchivedFile(state, raw) == 1 && !File.Exists(Path.Combine(Inbox(state), raw)) &&
        File.ReadAllBytes(Path.Combine(Inbox(state), "unrelated.txt")).SequenceEqual(note) &&
        new[] { "mixed-unsupported.cdp2", "malformed-car.cdp2", "truncated.cdp2" }.All(name => Original(state, name)));
    Check("One missing wagon holds the whole two-consist package atomically",
        ExactConsists(state, []) && Pending(state).Length == 1 &&
        ImportedContentInventory98.Read(assets, state).Find("8123456:403171:2").Count == 1,
        string.Join(",", Pending(state)));
    if (Pending(state).Length == 1) Compare(Pending(state).Single(), "python-cdp2.tlkuid", consists);
    Stage(state, wagon);
    Start(state);
    Check("Restart after the exact wagon arrives admits both consists with no pending ZIP",
        ExactConsists(state) && Pending(state).Length == 0);
    string index = Path.Combine(state, "assets-index.json");
    string? firstIndex = File.Exists(index) ? Hash(File.ReadAllBytes(index)) : null;
    Start(state);
    Check("An unchanged restart preserves exactly one inventory row per consist", ExactConsists(state) &&
        firstIndex != null && firstIndex == Hash(File.ReadAllBytes(index)) && ArchivedFile(state, raw) == 1);
    string[] removalStatus = consists.Select(key => (string)Invoke(remove, [assets, state, key])!).ToArray();
    var savedSources = Directory.GetFiles(Path.Combine(state, "local"), "config.chump", SearchOption.AllDirectories)
        .ToDictionary(path => path, path => Hash(File.ReadAllBytes(path)), StringComparer.Ordinal);
    Start(state);
    Start(state);
    Check("Remove on restart leaves the archive retained and does not reinstall a removed consist",
        removalStatus.All(status => status.StartsWith("Removal queued.", StringComparison.Ordinal)) &&
        ExactConsists(state, []) && Pending(state).Length == 0 && ArchivedFile(state, raw) == 1 &&
        savedSources.Count >= 2 && savedSources.All(pair => File.Exists(pair.Key) && Hash(File.ReadAllBytes(pair.Key)) == pair.Value),
        $"{string.Join(", ", removalStatus)} Retained typed rows: {ImportedContentInventory98.Read(assets, state).Rows.Count(row => row.Kind == "consist")}");
    Stage(state, raw);
    Start(state);
    Check("Re-dropping the source admits each consist once and retains a second identical inbox copy",
        ExactConsists(state) && Pending(state).Length == 0 && ArchivedFile(state, raw) == 2);

    string folder = State("windows-loose-hash");
    Stage(folder, diesel);
    StageFolder(folder, "loose");
    StageFolder(folder, "mixed-loose");
    StageFolder(folder, "invalid-loose");
    Start(folder);
    Check("Windows folder discovery retains both original hash buckets and refuses mixed and malformed siblings",
        ArchivedFolder(folder, "loose") &&
        FolderEqual(Path.Combine(fixture, "mixed-loose"), Path.Combine(Inbox(folder), "mixed-loose")) &&
        FolderEqual(Path.Combine(fixture, "invalid-loose"), Path.Combine(Inbox(folder), "invalid-loose")) &&
        ExactConsists(folder, []) && Pending(folder).Length == 1);
    if (Pending(folder).Length == 1) Compare(Pending(folder).Single(), "python-loose.tlkuid", consists);
    Stage(folder, wagon);
    Start(folder);
    Check("Windows loose folder admits both consists after dependency retry", ExactConsists(folder) && Pending(folder).Length == 0);

    string single = State("windows-standalone");
    Stage(single, "standalone.chump", "config.chump");
    Start(single);
    Check("Windows recognizes standalone CHUMP and waits for its diesel", Pending(single).Length == 1 &&
        ExactConsists(single, []) && ArchivedFile(single, "config.chump", "standalone.chump") == 1);
    if (Pending(single).Length == 1) Compare(Pending(single).Single(), "python-loose.tlkuid", [consists[0]]);
    Stage(single, diesel);
    Start(single);
    Check("Windows standalone CHUMP admits only its own consist", ExactConsists(single, [consists[0]]) && Pending(single).Length == 0);

    string locked = State("windows-locked-source");
    Stage(locked, raw);
    using (File.Open(Path.Combine(Inbox(locked), raw), FileMode.Open, FileAccess.Read, FileShare.None))
    {
        Start(locked);
        Check("Windows leaves an exclusively locked raw source at its inbox path without a prepared package",
            File.Exists(Path.Combine(Inbox(locked), raw)) && Pending(locked).Length == 0 && ExactConsists(locked, []));
    }
    Start(locked);
    Check("Windows queues and retains the exact source once the external lock is released",
        ArchivedFile(locked, raw) == 1 && Pending(locked).Length == 1 && ExactConsists(locked, []));

    string interrupted = State("windows-interrupted-source");
    string pendingRetained = Path.Combine(Archive(interrupted), "eb5ed5ee96ac4d1bba6f30f1be343238.pending");
    Directory.CreateDirectory(pendingRetained);
    File.Copy(Path.Combine(fixture, raw), Path.Combine(pendingRetained, raw));
    Providers(interrupted);
    Start(interrupted);
    Check("Windows resumes an interrupted archive transaction and admits both consists once",
        !Directory.Exists(pendingRetained) && ArchivedFile(interrupted, raw) == 1 &&
        ExactConsists(interrupted) && Pending(interrupted).Length == 0);
}
else if (phase == "android")
{
    Type decoder = typeof(AssetLoader).Assembly.GetType("TrainzLab.Assets.ClassicSourceConsists98", true)!;
    MethodInfo queue = decoder.GetMethod("TryQueue", Member)!;
    MethodInfo configs = decoder.GetMethod("QueueConfigs", Member)!;
    string doc = State("android-document");
    Stage(doc, diesel);
    bool accepted = (bool)Invoke(queue, [doc, Path.Combine(fixture, raw), CancellationToken.None])!;
    Check("Android managed document decoder stages the CDP2 until startup", accepted && ExactConsists(doc, []) && Pending(doc).Length == 2);
    Start(doc, android: true);
    Check("Android startup waits atomically for the missing wagon", ExactConsists(doc, []) && Pending(doc).Length == 1);
    if (Pending(doc).Length == 1) Compare(Pending(doc).Single(), "python-cdp2.tlkuid", consists);
    Stage(doc, wagon);
    Start(doc, android: true);
    Start(doc, android: true);
    Check("Android cold startup admits both typed rows and restart does not duplicate them", ExactConsists(doc) && Pending(doc).Length == 0);
    var removed = (string)Invoke(remove, [assets, doc, consists[0]])!;
    Start(doc, android: true);
    Check("Previously supported Android Remove on Restart withdraws just the chosen preset", removed.StartsWith("Removal queued.", StringComparison.Ordinal) &&
        ExactConsists(doc, [consists[1]]) && Pending(doc).Length == 0, removed);
    Invoke(queue, [doc, Path.Combine(fixture, raw), CancellationToken.None]);
    Start(doc, android: true);
    Check("Android reselection imports the withdrawn preset once without duplicating its peer", ExactConsists(doc) && Pending(doc).Length == 0);
    foreach (string name in new[] { "mixed-unsupported.cdp2", "malformed-car.cdp2", "truncated.cdp2" })
    {
        string state = State("android-reject-" + name);
        Check("Android managed document rejects " + name + " without prepared output",
            Refuses(() => Invoke(queue, [state, Path.Combine(fixture, name), CancellationToken.None])) &&
            Pending(state).Length == 0 && ExactConsists(state, []));
    }
    string unsupported = State("android-unknown");
    string unknown = Path.Combine(unsupported, "unknown.txt");
    File.WriteAllText(unknown, "Unrelated source");
    Check("Android shared document decoder declines an unknown signature", !(bool)Invoke(queue, [unsupported, unknown, CancellationToken.None])! && Pending(unsupported).Length == 0);

    string folder = State("android-folder-callback");
    Stage(folder, diesel);
    Invoke(configs, [folder, Configs("loose"), CancellationToken.None]);
    Start(folder, android: true);
    Check("Android managed folder callback prepares the exact two-config selection and waits atomically",
        ExactConsists(folder, []) && Pending(folder).Length == 1);
    if (Pending(folder).Length == 1) Compare(Pending(folder).Single(), "python-loose.tlkuid", consists);
    Stage(folder, wagon);
    Start(folder, android: true);
    Check("Android managed folder startup admits both exact rows", ExactConsists(folder) && Pending(folder).Length == 0);
    foreach (string name in new[] { "mixed-loose", "invalid-loose" })
    {
        string state = State("android-reject-" + name);
        Check("Android managed folder callback rejects " + name + " atomically",
            Refuses(() => Invoke(configs, [state, Configs(name), CancellationToken.None])) && Pending(state).Length == 0);
    }
    string single = State("android-standalone");
    bool singleAccepted = (bool)Invoke(queue, [single, Path.Combine(fixture, "standalone.chump"), CancellationToken.None])!;
    Check("Android managed document recognizes bare CHUMP", singleAccepted && Pending(single).Length == 1);
    if (Pending(single).Length == 1) Compare(Pending(single).Single(), "python-loose.tlkuid", [consists[0]]);
    Stage(single, diesel);
    Start(single, android: true);
    Check("Android bare CHUMP admits only its own consist", ExactConsists(single, [consists[0]]) && Pending(single).Length == 0);
}
else throw new InvalidOperationException($"Unknown probe phase {phase}.");

var receipt = new
{
    phase,
    assets,
    fixture,
    fixtureSha256 = Hash(File.ReadAllBytes(Path.Combine(fixture, "fixture.json"))),
    dll = typeof(AssetLoader).Assembly.Location,
    dllSha256 = Hash(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location)),
    passed = checks.Count(row => row.Pass),
    total = checks.Count,
    checks = checks.Select(row => new { name = row.Name, pass = row.Pass, detail = row.Detail })
};
File.WriteAllText(Path.Combine(output, "classic-source-consists.json"), JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true }));
return checks.All(row => row.Pass) ? 0 : 1;

void Check(string name, bool pass, string? detail = null)
{
    checks.Add((name, pass, detail));
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name}{(detail == null ? "" : ": " + detail)}");
}

string Inbox(string state) => Path.Combine(state, "editing", "kuid-inbox");
string Archive(string state) => Path.Combine(state, "editing", "classic-source-imports");
string[] Pending(string state) => Directory.GetFiles(Inbox(state), "*.tlkuid");
string State(string name)
{
    string state = Path.Combine(output, name, "UserData");
    if (Directory.Exists(state)) throw new InvalidOperationException("Use a fresh evidence directory.");
    Directory.CreateDirectory(Inbox(state));
    return state;
}
void Start(string state, bool android = false)
{
    if (android) AssetLoader.ApplyAndroidLocalContentAtStartup98(assets, state);
    else Invoke(desktop, [assets, state]);
}
void Providers(string state)
{
    Stage(state, diesel);
    Stage(state, wagon);
}
void Stage(string state, string name, string? dest = null) => File.Copy(Path.Combine(fixture, name), Path.Combine(Inbox(state), dest ?? name));
void StageFolder(string state, string name)
{
    string source = Path.Combine(fixture, name);
    foreach (string full in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
    {
        string dest = Path.Combine(Inbox(state), name, Path.GetRelativePath(source, full));
        Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
        File.Copy(full, dest);
    }
}
bool Original(string state, string name) => File.Exists(Path.Combine(Inbox(state), name)) &&
    File.ReadAllBytes(Path.Combine(fixture, name)).SequenceEqual(File.ReadAllBytes(Path.Combine(Inbox(state), name)));
int ArchivedFile(string state, string name, string? source = null) => !Directory.Exists(Archive(state)) ? 0 :
    Directory.GetFiles(Archive(state), name, SearchOption.AllDirectories).Count(path =>
        File.ReadAllBytes(Path.Combine(fixture, source ?? name)).SequenceEqual(File.ReadAllBytes(path)));
bool ArchivedFolder(string state, string name) => !Directory.Exists(Path.Combine(Inbox(state), name)) && Directory.Exists(Archive(state)) &&
    Directory.GetDirectories(Archive(state), name, SearchOption.AllDirectories).Count(path => FolderEqual(Path.Combine(fixture, name), path)) == 1;
bool FolderEqual(string source, string actual)
{
    if (!Directory.Exists(actual)) return false;
    var files = Directory.GetFiles(source, "*", SearchOption.AllDirectories).Select(path => Path.GetRelativePath(source, path)).ToArray();
    return files.Length == Directory.GetFiles(actual, "*", SearchOption.AllDirectories).Length && files.All(path =>
        File.Exists(Path.Combine(actual, path)) && File.ReadAllBytes(Path.Combine(source, path)).SequenceEqual(File.ReadAllBytes(Path.Combine(actual, path))));
}
IEnumerable<(string Name, Func<Stream> Open)> Configs(string name)
{
    string source = Path.Combine(fixture, name);
    return Directory.GetFiles(source, "config.chump", SearchOption.AllDirectories).OrderBy(path => path, StringComparer.Ordinal)
        .Select(path => (Path.GetRelativePath(source, path).Replace('\\', '/'), (Func<Stream>)(() => File.OpenRead(path))));
}
bool ExactConsists(string state, string[]? expected = null)
{
    var rows = ImportedContentInventory98.Read(assets, state).Rows.Where(row => row.Kind == "consist").ToArray();
    return rows.Select(row => row.Kuid).OrderBy(key => key, StringComparer.Ordinal)
        .SequenceEqual((expected ?? consists).OrderBy(key => key, StringComparer.Ordinal));
}
void Compare(string actual, string expected, string[] keys)
{
    using var got = ZipFile.OpenRead(actual);
    using var reference = ZipFile.OpenRead(Path.Combine(fixture, expected));
    JsonNode actualManifest = JsonNode.Parse(MemberBytes(got.GetEntry("package.json")!))!;
    JsonNode referenceManifest = JsonNode.Parse(MemberBytes(reference.GetEntry("package.json")!))!;
    bool accepted = actualManifest["schema"]?.ToString() == referenceManifest["schema"]?.ToString();
    var wantedRows = referenceManifest["assets"]!.AsArray().Where(row => keys.Contains(Key(row!))).ToDictionary(row => Key(row!));
    var actualRows = actualManifest["assets"]!.AsArray().ToDictionary(row => Key(row!));
    var wantedMembers = new HashSet<string>(StringComparer.Ordinal) { "package.json" };
    var exactRows = new List<string>();
    var differences = new List<string>();
    foreach (string key in keys)
    {
        JsonNode row = wantedRows[key]!;
        if (!actualRows.TryGetValue(key, out var converted) || converted is null || !JsonNode.DeepEquals(row, converted))
        {
            differences.Add(key + " manifest row: " + converted?.ToJsonString() + " expected " + row.ToJsonString());
            accepted = false;
            continue;
        }
        string source = row["folder"] + "/config.chump";
        string typed = row["converted"] + "/consist.json";
        wantedMembers.Add(source);
        wantedMembers.Add(typed);
        var rawEntry = got.GetEntry(source);
        var jsonEntry = got.GetEntry(typed);
        if (rawEntry == null || jsonEntry == null ||
            !MemberBytes(rawEntry).SequenceEqual(MemberBytes(reference.GetEntry(source)!)) ||
            !JsonNode.DeepEquals(JsonNode.Parse(MemberBytes(jsonEntry)), JsonNode.Parse(MemberBytes(reference.GetEntry(typed)!))))
        {
            differences.Add(key + " raw CHUMP or decoded typed consist differs");
            accepted = false;
            continue;
        }
        exactRows.Add(key);
    }
    var pins = actualManifest["members"]!.AsObject();
    bool sealedMembers = got.Entries.Count == wantedMembers.Count && wantedMembers.SetEquals(got.Entries.Select(entry => entry.FullName)) &&
        pins.Count == wantedMembers.Count - 1 && got.Entries.Where(entry => entry.FullName != "package.json").All(entry =>
            pins[entry.FullName] is JsonObject pin && Hash(MemberBytes(entry)) == pin["sha256"]?.ToString() && entry.Length == pin["size"]?.GetValue<long>());
    Check($"{expected}: manifest rows and decoded consist JSON agree, raw CHUMP is byte-identical, and ZIP pins verify",
        accepted && sealedMembers && actualRows.Count == keys.Length,
        $"exact={string.Join(',', exactRows)}; sealed={sealedMembers}; {string.Join("; ", differences)}");
    File.Copy(actual, Path.Combine(output, $"observed-{checks.Count}-{expected}"));
}
string Key(JsonNode row) => $"{row["user"]}:{row["content"]}:{row["version"]}";
byte[] MemberBytes(ZipArchiveEntry entry)
{
    using var stream = entry.Open();
    using var content = new MemoryStream();
    stream.CopyTo(content);
    return content.ToArray();
}
static bool Refuses(Func<object?> action)
{
    try { action(); return false; }
    catch (InvalidDataException) { return true; }
}
static object? Invoke(MethodInfo method, object?[] arguments)
{
    try { return method.Invoke(null, arguments); }
    catch (TargetInvocationException error) when (error.InnerException != null)
    {
        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();
        throw;
    }
}
static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static string RequiredEnvironment(string name) => Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException($"Set {name}.");
