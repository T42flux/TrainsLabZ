using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

string stock = Required("B98_WIN_PREPARED_ASSETS");
string fixture = Required("B98_WIN_PREPARED_FIXTURE");
string rawGround = Required("B98_RAW_GROUND_FIXTURE");
string rawConsists = Required("B98_RAW_CONSIST_FIXTURE");
string output = args[1];
bool baseline = Environment.GetEnvironmentVariable("B98_WIN_PREPARED_BASELINE") == "1";
string original = Path.Combine(fixture, "mixed-folder");
using var descriptor = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(original, "package.json")));
var definitions = descriptor.RootElement.GetProperty("assets").EnumerateArray().ToArray();
string[] keys = definitions.Select(Key).Order(StringComparer.Ordinal).ToArray();
var members = descriptor.RootElement.GetProperty("members").EnumerateObject().ToArray();
const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
var start = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", Hidden)!;
var remove = typeof(AssetLoader).GetMethod("QueueAndroidLocalRemovalFromAssets98", Hidden)!;
var checks = new List<(string Name, bool Pass, string? Detail)>();

string desktop = State("desktop-folder");
const string folderName = "Mixed prepared test folder";
Drop(desktop, original, folderName);
Start(desktop);
if (baseline)
{
    Check("r715 Windows startup leaves the ordinary prepared folder in the inbox without queuing or admission",
        Identical(original, Path.Combine(Inbox(desktop), folderName)) && Pending(desktop) == 0 && Installed(desktop).Length == 0);
}
else
{
    Check("Windows startup admits all five prepared folder rows and both Railyard vehicles", Exact(desktop) && Pending(desktop) == 0,
        string.Join(",", Installed(desktop)));
    Check("Windows files the single inbox copy under the restart archive with exactly all original members and manifest",
        Retained(desktop, folderName, original) == 1 && !Directory.Exists(Path.Combine(Inbox(desktop), folderName)), $"{members.Length} pins + package.json");
    Check("Every admitted file matches the exact original prepared folder member", MembersMatch(desktop), members.Length.ToString());
    string index = Path.Combine(desktop, "assets-index.json");
    string? initial = File.Exists(index) ? Hash(index) : null;
    Start(desktop);
    Check("An unchanged restart keeps only one row per KUID, the original index bytes, and a single archive copy",
        Exact(desktop) && initial != null && Hash(index) == initial && Pending(desktop) == 0 && Retained(desktop, folderName, original) == 1);

    string[] withdraw = ["8123456:193001:2", "8123456:403171:2"];
    string[] statuses = withdraw.Select(key => (string)Invoke(remove, [stock, desktop, key])!).ToArray();
    Start(desktop);
    Start(desktop);
    Check("Remove on Restart withdraws the selected paint and diesel without reimporting the archived drop",
        statuses.All(status => status.StartsWith("Removal queued.", StringComparison.Ordinal)) &&
        Installed(desktop).SequenceEqual(keys.Except(withdraw)) && Pending(desktop) == 0 && Retained(desktop, folderName, original) == 1 && MembersMatch(desktop),
        string.Join(" | ", statuses));
    Drop(desktop, original, folderName);
    Start(desktop);
    Check("Explicitly re-dropping the same prepared folder restores both rows without duplicating its peers",
        Exact(desktop) && Pending(desktop) == 0 && Retained(desktop, folderName, original) == 2 && MembersMatch(desktop));

    string recovered = State("interrupted-prepared-folder");
    string transaction = Path.Combine(Archive(recovered), "4f6eb56f2d7541efa546758ce41843f3.pending");
    Copy(original, Path.Combine(transaction, folderName));
    Start(recovered);
    Check("Normal startup resumes a previously claimed prepared folder and retains it exactly once",
        Exact(recovered) && !Directory.Exists(transaction) && Retained(recovered, folderName, original) == 1 && Pending(recovered) == 0);

    string locked = State("locked-prepared-folder");
    string lockedSource = Drop(locked, original, folderName);
    using (File.Open(Path.Combine(lockedSource, "package.json"), FileMode.Open, FileAccess.Read, FileShare.None))
    {
        Start(locked);
        Check("An externally locked manifest cannot publish any portion of a claimed prepared folder",
            Directory.Exists(lockedSource) && Installed(locked).Length == 0 && Pending(locked) == 0 && RetainedFolders(locked).Length == 0);
    }
    Start(locked);
    Check("Releasing the lock lets ordinary restart admit and retain the exact folder",
        Exact(locked) && Pending(locked) == 0 && Retained(locked, folderName, original) == 1);

    string damaged = State("invalid-prepared-folder");
    string wrongJson = Drop(damaged, original, "malformed manifest");
    File.WriteAllText(Path.Combine(wrongJson, "package.json"), "{ malformed");
    string wrongBytes = Drop(damaged, original, "damaged member");
    var victim = members.First(member => member.Name.StartsWith("vehicles/", StringComparison.Ordinal) && member.Name.EndsWith("vehicle.json", StringComparison.Ordinal));
    File.AppendAllText(Path.Combine(wrongBytes, victim.Name), "damaged member");
    string missingFile = Drop(damaged, original, "missing member");
    File.Delete(Path.Combine(missingFile, members.First().Name));
    var badTrees = new[] { wrongJson, wrongBytes, missingFile }.ToDictionary(path => path, Tree);
    Start(damaged);
    Check("Malformed JSON, missing and changed members leave original inbox trees and publish no partial asset",
        badTrees.All(row => Directory.Exists(row.Key) && row.Value.SequenceEqual(Tree(row.Key))) &&
        Pending(damaged) == 0 && Installed(damaged).Length == 0 && RetainedFolders(damaged).Length == 0);

    string preferred = State("prepared-before-raw");
    string hybrid = Drop(preferred, original, "valid prepared with raw config");
    File.Copy(Path.Combine(rawConsists, "standalone.chump"), Path.Combine(hybrid, "config.chump"));
    var hybridTree = Tree(hybrid);
    Start(preferred);
    string[] retainedHybrid = RetainedFolders(preferred).Where(path => Path.GetFileName(path) == "valid prepared with raw config").ToArray();
    Check("A valid package.json takes precedence over an unrelated raw config and retains the extra original file",
        Exact(preferred) && Pending(preferred) == 0 && retainedHybrid.Length == 1 && hybridTree.SequenceEqual(Tree(retainedHybrid[0])));

    string badPrepared = State("malformed-prepared-before-raw");
    using var fixtureDocument = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(rawGround, "fixture.json")));
    string rawOwner = fixtureDocument.RootElement.GetProperty("assets")[2].GetProperty("folder").GetString()!;
    string colliding = Drop(badPrepared, Path.Combine(rawGround, rawOwner), "valid raw with invalid manifest");
    File.WriteAllText(Path.Combine(colliding, "package.json"), "{ malformed");
    var collidingTree = Tree(colliding);
    Start(badPrepared);
    Check("Malformed package.json refuses the folder without falling through to a valid raw ground config",
        Directory.Exists(colliding) && collidingTree.SequenceEqual(Tree(colliding)) &&
        Installed(badPrepared).Length == 0 && Pending(badPrepared) == 0 && RetainedFolders(badPrepared).Length == 0);

    foreach (string marker in new[] { "capture-receipt.json", "receipt.json" })
    {
        string special = State("specialized-" + marker);
        string source = Drop(special, original, "ambiguous prepared folder");
        File.WriteAllText(Path.Combine(source, marker), "{}");
        var originalTree = Tree(source);
        Start(special);
        Check("The existing specialized " + marker + " takes precedence and does not fall through to package.json",
            Directory.Exists(source) && originalTree.SequenceEqual(Tree(source)) && Installed(special).Length == 0 &&
            Pending(special) == 0 && RetainedFolders(special).Length == 0);
    }
}

string zip = State("desktop-zip-control");
File.Copy(Path.Combine(fixture, "mixed.tlkuid"), Path.Combine(Inbox(zip), "mixed.tlkuid"));
Start(zip);
Check("The same mixed asset data still installs as a normal Windows .tlkuid document", Exact(zip) && MembersMatch(zip) && Pending(zip) == 0);
string android = State("android-folder-control");
AssetLoader.QueuePreparedLocalKuidFolder98(android, relative =>
{
    string path = Path.Combine(original, relative);
    return File.Exists(path) ? File.OpenRead(path) : null;
}, default);
Check("The managed Android folder callback stages the same five-row prepared package", Pending(android) == 1 && Installed(android).Length == 0);
AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, android);
Check("Android managed startup installs the same five prepared rows and exact member bytes", Exact(android) && MembersMatch(android) && Pending(android) == 0);

File.WriteAllText(Path.Combine(output, "windows-prepared-folder.json"), JsonSerializer.Serialize(new
{
    baseline, stock, fixture, manifestSha256 = Hash(Path.Combine(original, "package.json")),
    dll = typeof(AssetLoader).Assembly.Location, dllSha256 = Hash(typeof(AssetLoader).Assembly.Location),
    passed = checks.Count(c => c.Pass), total = checks.Count,
    checks = checks.Select(c => new { name = c.Name, pass = c.Pass, detail = c.Detail })
}, new JsonSerializerOptions { WriteIndented = true }));
return checks.All(c => c.Pass) ? 0 : 1;

string State(string name)
{
    string state = Path.Combine(output, name, "UserData");
    if (Directory.Exists(state)) throw new InvalidOperationException("Use fresh private acceptance state.");
    Directory.CreateDirectory(Inbox(state));
    return state;
}
string Inbox(string state) => Path.Combine(state, "editing", "kuid-inbox");
string Archive(string state) => Path.Combine(state, "editing", "classic-source-imports");
void Start(string state) => Invoke(start, [stock, state]);
int Pending(string state) => Directory.GetFiles(Inbox(state), "*.tlkuid").Length;
string[] RetainedFolders(string state) => !Directory.Exists(Archive(state)) ? [] : Directory.GetDirectories(Archive(state))
    .Where(path => !path.EndsWith(".pending", StringComparison.Ordinal)).SelectMany(path => Directory.GetDirectories(path)).ToArray();
int Retained(string state, string name, string source) => RetainedFolders(state).Count(path => Path.GetFileName(path) == name && Identical(source, path));
string Drop(string state, string source, string name)
{
    string path = Path.Combine(Inbox(state), name);
    Copy(source, path);
    return path;
}
static void Copy(string from, string to)
{
    foreach (string file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
    {
        string target = Path.Combine(to, Path.GetRelativePath(from, file));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(file, target);
    }
}
static bool Identical(string expected, string observed) => Directory.Exists(observed) && Tree(expected).SequenceEqual(Tree(observed));
static (string Path, string Pin)[] Tree(string directory) => Directory.GetFiles(directory, "*", SearchOption.AllDirectories)
    .Select(file => (Path.GetRelativePath(directory, file), Hash(file))).OrderBy(file => file.Item1, StringComparer.Ordinal).ToArray();
string[] Installed(string state) => ImportedContentInventory98.Read(stock, state).Rows.Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
bool Exact(string state)
{
    var inventory = ImportedContentInventory98.Read(stock, state);
    return inventory.Rows.Select(row => row.Kuid).Order(StringComparer.Ordinal).SequenceEqual(keys) && definitions.All(expected =>
    {
        var actual = inventory.Find(Key(expected)).Single();
        string kind = expected.GetProperty("kind").GetString()!;
        return actual.Kind == kind && actual.Name == expected.GetProperty("name").GetString() &&
            (kind != "traincar" || actual.RailyardManifestSha256?.Length == 64);
    });
}
bool MembersMatch(string state) => members.All(member =>
{
    string portable = member.Name.StartsWith("vehicles/", StringComparison.Ordinal)
        ? "vehicles/.portable/" + member.Name["vehicles/".Length..] : member.Name;
    string stored = Path.Combine(state, "local", portable);
    return File.Exists(stored) && Hash(stored) == member.Value.GetProperty("sha256").GetString();
});
void Check(string name, bool pass, string? detail = null)
{
    checks.Add((name, pass, detail));
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name} {detail}");
}
static object? Invoke(MethodInfo method, object?[] parameters)
{
    try { return method.Invoke(null, parameters); }
    catch (TargetInvocationException error) when (error.InnerException != null)
    {
        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();
        throw;
    }
}
static string Key(JsonElement row) => $"{row.GetProperty("user")}:{row.GetProperty("content")}:{row.GetProperty("version")}";
static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
static string Required(string name) => Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException("Set " + name);
