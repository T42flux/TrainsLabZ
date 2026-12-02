using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using StbImageSharp;
using TrainzLab.Assets;
using TrainzLab.Engine;

string input = Required("B98_RAW_GROUND_FIXTURE");
string stock = Required("B98_RAW_GROUND_ASSETS");
string consistFixture = Required("B98_RAW_CONSIST_FIXTURE");
string output = args[1];
bool baseline = Environment.GetEnvironmentVariable("B98_RAW_GROUND_BASELINE") == "1";
bool namedWrappers = Environment.GetEnvironmentVariable("B98_RAW_GROUND_NAMED_WRAPPERS") == "1";
using var expected = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(input, "fixture.json")));
var sources = expected.RootElement.GetProperty("assets").EnumerateArray().ToArray();
string[] grounds = sources.Select(row => row.GetProperty("kuid").GetString()!).ToArray();
string[] consists = ["8123456:410081:2", "8123456:410082:3"];
string provider = sources[2].GetProperty("folder").GetString()!;
var desktopStart = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.NonPublic | BindingFlags.Static)!;
var checks = new List<(string Name, bool Pass, string? Evidence)>();

if (namedWrappers)
{
    var decoder = typeof(AssetLoader).Assembly.GetType("TrainzLab.Assets.ClassicSourceImports98", true)!;
    var queueFolder = decoder.GetMethod("QueueFolder", BindingFlags.Public | BindingFlags.Static)!;
    foreach (string wrapper in new[] { "hash-owners", "hash-A0", "kuid2 8123456 195299 2" })
    {
        var windows = State("windows-" + wrapper);
        FolderDrop(windows, "hash-owners", wrapper);
        FolderDrop(windows, provider, "independent-loose-provider");
        Startup(windows);
        Check("Windows recognizes valid child hash buckets regardless of wrapper name " + wrapper,
            Installed(windows).SequenceEqual(grounds) && ArchivedFolder(windows, wrapper, "hash-owners") && Pending(windows).Length == 0,
            string.Join(",", Installed(windows)));

        var android = State("android-" + wrapper);
        QueueAndroid(android, "independent-loose-provider", provider);
        string? refusal = AndroidRefusal(() => QueueAndroid(android, wrapper, "hash-owners"));
        AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, android);
        Check("Android managed folder selector recognizes valid child hash buckets regardless of wrapper name " + wrapper,
            refusal is null && Installed(android).SequenceEqual(grounds) && Pending(android).Length == 0, refusal);
    }

    const string looseWrapper = "download-bundle";
    string[] unpacked = ["porcelain-swatch", "rose-swatch"];
    string arbitraryOwners = State("windows-arbitrary-owner-folders");
    for (int i = 0; i < unpacked.Length; i++)
        FolderDrop(arbitraryOwners, sources[i].GetProperty("folder").GetString()!, Path.Combine(looseWrapper, unpacked[i]));
    FolderDrop(arbitraryOwners, provider, "independent-loose-provider");
    Startup(arbitraryOwners);
    string[] archived = Directory.Exists(Archive(arbitraryOwners)) ?
        Directory.GetDirectories(Archive(arbitraryOwners), looseWrapper, SearchOption.AllDirectories) : [];
    Check("Windows discovers a wrapper with two arbitrarily named loose owner children and retains both original trees",
        Installed(arbitraryOwners).SequenceEqual(grounds) && Pending(arbitraryOwners).Length == 0 && archived.Length == 1 &&
        !Directory.Exists(Path.Combine(Inbox(arbitraryOwners), looseWrapper)) &&
        unpacked.Select((name, i) => TreeEqual(Path.Combine(input, sources[i].GetProperty("folder").GetString()!),
            Path.Combine(archived[0], name))).All(match => match), string.Join(",", Installed(arbitraryOwners)));

    string invalidChild = State("invalid-child-bucket");
    string originalBucket = Path.GetRelativePath(input, Directory.GetDirectories(Path.Combine(input, "hash-owners")).Order().First());
    FolderDrop(invalidChild, originalBucket, Path.Combine("ordinary-wrapper", "hash-bogus"));
    Startup(invalidChild);
    Check("Windows refuses an invalid child bucket without queuing or moving the wrapper",
        Installed(invalidChild).Length == 0 && Pending(invalidChild).Length == 0 && Directory.Exists(Path.Combine(Inbox(invalidChild), "ordinary-wrapper")));

    void QueueAndroid(string state, string name, string relative)
    {
        string directory = Path.Combine(input, relative);
        var files = Directory.GetFiles(directory, "*", SearchOption.AllDirectories).Select(path =>
            (Path.GetRelativePath(directory, path).Replace('\\', '/'), (Func<Stream>)(() => File.OpenRead(path))));
        queueFolder.Invoke(null, [state, name, files, CancellationToken.None]);
    }
    static string? AndroidRefusal(Action queue)
    {
        try { queue(); return null; }
        catch (TargetInvocationException error) when (error.InnerException is InvalidDataException)
        { return error.InnerException.Message; }
    }
}
else if (baseline)
{
    string state = State("all-raw-inputs");
    FileDrop(state, "paint-pair.cdp2");
    FolderDrop(state, "hash-owners", "ground-owners");
    FolderDrop(state, provider, "independent-loose-provider");
    DropConsistInputs(state);
    Startup(state);
    Check("Baseline preserves the native ground CDP2, loose owner and hash folder without registering or queuing them",
        Installed(state).Length == 0 && Pending(state).Length == 0 && SameInboxFile(state, "paint-pair.cdp2") &&
        TreeEqual(Path.Combine(input, "hash-owners"), Path.Combine(Inbox(state), "ground-owners")) &&
        TreeEqual(Path.Combine(input, provider), Path.Combine(Inbox(state), "independent-loose-provider")));
    Check("The same baseline startup still imports both directly authored Classic consists", ExactConsists(state));
}
else
{
    foreach (bool archive in new[] { true, false })
    {
        string mode = archive ? "cdp2" : "hash-folder";
        string state = State(mode);
        if (archive) FileDrop(state, "paint-pair.cdp2");
        else FolderDrop(state, "hash-owners", "ground-owners");
        DropConsistInputs(state);
        Startup(state);
        string[] pending = Pending(state);
        Check(mode + " keeps the complete two-ground package pending until the exact third KUID is available",
            pending.Length == 1 && Installed(state).Length == 0 && PackageKeys(pending[0]).SequenceEqual(grounds.Take(2)),
            string.Join(", ", pending.Select(Path.GetFileName)));
        Check(mode + " runs alongside the existing raw consist import without regression", ExactConsists(state));
        Check(mode + " retains the moved raw source byte for byte", archive ? ArchivedFile(state, "paint-pair.cdp2") : ArchivedFolder(state, "ground-owners", "hash-owners"));
        FolderDrop(state, provider, "independent-loose-provider");
        Startup(state);
        Check(mode + " restart admits the missing exact loose ground provider and both waiting surfaces",
            Installed(state).SequenceEqual(grounds) && Pending(state).Length == 0 && ExactConsists(state));
        if (Installed(state).SequenceEqual(grounds))
            foreach (var source in sources) Check(mode + " preserves original source bytes and every RGBA pixel " + source.GetProperty("kuid"),
                StoredBytesAndPixels(state, source), source.GetProperty("rgbaSha256").GetString());
        string index = Path.Combine(state, "assets-index.json");
        string? digest = File.Exists(index) ? Sha(File.ReadAllBytes(index)) : null;
        Startup(state);
        Check(mode + " unchanged restart leaves exactly three rows and the same index bytes",
            Installed(state).SequenceEqual(grounds) && digest != null && digest == Sha(File.ReadAllBytes(index)) && Pending(state).Length == 0);
    }

    string bad = State("negative-inputs");
    FileDrop(bad, "mixed-unsupported.cdp2");
    FileDrop(bad, "truncated.cdp2");
    FolderDrop(bad, "mixed-hash-owners", "mixed-hash-owners");
    File.WriteAllText(Path.Combine(Inbox(bad), "leave-in-place.txt"), "Unrelated author note.");
    FolderDrop(bad, provider, "independent-loose-provider");
    Startup(bad);
    Check("Mixed unsupported CDP2 publishes no asset even with the missing ground provider present", 
        SameInboxFile(bad, "mixed-unsupported.cdp2") && Installed(bad).SequenceEqual([grounds[2]]) && Pending(bad).Length == 0);
    Check("Mixed unsupported hash folder remains in inbox with all of its prior supported and unsupported bytes",
        TreeEqual(Path.Combine(input, "mixed-hash-owners"), Path.Combine(Inbox(bad), "mixed-hash-owners")) &&
        Installed(bad).SequenceEqual([grounds[2]]) && Pending(bad).Length == 0);
    Check("Malformed storage and unrelated file remain at their original Windows inbox paths", SameInboxFile(bad, "truncated.cdp2") &&
        File.ReadAllText(Path.Combine(Inbox(bad), "leave-in-place.txt")) == "Unrelated author note.");
    Check("Successful plain loose config.txt folder is retained separately with its original authored bytes",
        ArchivedFolder(bad, "independent-loose-provider", provider));

    string combined = State("positive-ground-and-consist-archive");
    FileDrop(combined, "supported-ground-and-consist.cdp2");
    File.Copy(Path.Combine(consistFixture, "8123456-403171-2.tlkuid"), Path.Combine(Inbox(combined), "diesel.tlkuid"));
    Startup(combined);
    string[] combinedPending = Pending(combined);
    Check("A supported Classic CDP2 with ground and consist waits as one package while a single ground dependency is missing",
        combinedPending.Length == 1 && PackageKeys(combinedPending[0]).SequenceEqual([grounds[0], grounds[1], consists[0]]) &&
        Installed(combined).Length == 0 && ImportedContentInventory98.Read(stock, combined).Find(consists[0]).Count == 0);
    FolderDrop(combined, provider, "independent-loose-provider");
    Startup(combined);
    Check("A complete supported ground and consist source admits both kinds together after the exact provider arrives",
        Installed(combined).SequenceEqual(grounds) && Pending(combined).Length == 0 &&
        ImportedContentInventory98.Read(stock, combined).Find(consists[0]).SingleOrDefault() is { Kind: "consist" } &&
        ArchivedFile(combined, "supported-ground-and-consist.cdp2"));
}

File.WriteAllText(Path.Combine(output, "raw-classic-ground-inbox.json"), JsonSerializer.Serialize(new
{
    baseline, namedWrappers, stock, input, fixtureSha256 = Sha(File.ReadAllBytes(Path.Combine(input, "fixture.json"))),
    dll = typeof(AssetLoader).Assembly.Location, dllSha256 = Sha(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location)),
    passed = checks.Count(c => c.Pass), total = checks.Count,
    checks = checks.Select(c => new { name = c.Name, pass = c.Pass, evidence = c.Evidence })
}, new JsonSerializerOptions { WriteIndented = true }));
return checks.All(c => c.Pass) ? 0 : 1;

void Check(string name, bool pass, string? evidence = null)
{
    checks.Add((name, pass, evidence));
    Console.WriteLine($"{(pass ? "PASS" : "FAIL")} {name} {evidence}");
}
string State(string name)
{
    string result = Path.Combine(output, name, "UserData");
    if (Directory.Exists(result)) throw new InvalidOperationException("Use a fresh private output directory.");
    Directory.CreateDirectory(Inbox(result));
    return result;
}
string Inbox(string state) => Path.Combine(state, "editing", "kuid-inbox");
string Archive(string state) => Path.Combine(state, "editing", "classic-source-imports");
void Startup(string state)
{
    try { desktopStart.Invoke(null, [stock, state]); }
    catch (TargetInvocationException error) when (error.InnerException != null)
    {
        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();
        throw;
    }
}
void FileDrop(string state, string name) => File.Copy(Path.Combine(input, name), Path.Combine(Inbox(state), name));
void DropConsistInputs(string state)
{
    foreach (var name in new[] { "8123456-403171-2.tlkuid", "8123456-403174-2.tlkuid", "two-consists.cdp2" })
        File.Copy(Path.Combine(consistFixture, name), Path.Combine(Inbox(state), name));
}
void FolderDrop(string state, string relative, string name)
{
    string source = Path.Combine(input, relative);
    string destination = Path.Combine(Inbox(state), name);
    foreach (string path in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
    {
        string copy = Path.Combine(destination, Path.GetRelativePath(source, path));
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        File.Copy(path, copy);
    }
}
bool SameInboxFile(string state, string name) => File.Exists(Path.Combine(Inbox(state), name)) &&
    File.ReadAllBytes(Path.Combine(input, name)).SequenceEqual(File.ReadAllBytes(Path.Combine(Inbox(state), name)));
bool ArchivedFile(string state, string name) => !File.Exists(Path.Combine(Inbox(state), name)) && Directory.Exists(Archive(state)) &&
    Directory.GetFiles(Archive(state), name, SearchOption.AllDirectories).Count(path =>
        File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(Path.Combine(input, name)))) == 1;
bool ArchivedFolder(string state, string name, string? source = null) => !Directory.Exists(Path.Combine(Inbox(state), name)) && Directory.Exists(Archive(state)) &&
    Directory.GetDirectories(Archive(state), name, SearchOption.AllDirectories).Count(path => TreeEqual(Path.Combine(input, source ?? name), path)) == 1;
bool TreeEqual(string first, string second) => Directory.Exists(second) && Tree(first).SequenceEqual(Tree(second));
IEnumerable<(string, string)> Tree(string folder) => Directory.GetFiles(folder, "*", SearchOption.AllDirectories)
    .OrderBy(file => file, StringComparer.Ordinal).Select(file => (Path.GetRelativePath(folder, file), Sha(File.ReadAllBytes(file))));
string[] Pending(string state) => Directory.GetFiles(Inbox(state), "*.tlkuid");
string[] Installed(string state) => ImportedContentInventory98.Read(stock, state).Rows.Where(row => row.Kind == "groundtexture")
    .Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
bool ExactConsists(string state) => ImportedContentInventory98.Read(stock, state).Rows.Where(row => row.Kind == "consist")
    .Select(row => row.Kuid).Order(StringComparer.Ordinal).SequenceEqual(consists);
string Key(JsonNode row) => $"{row["user"]}:{row["content"]}:{row["version"]}";
string[] PackageKeys(string path)
{
    using var zip = ZipFile.OpenRead(path);
    using var contents = zip.GetEntry("package.json")!.Open();
    return JsonNode.Parse(contents)!["assets"]!.AsArray().Select(row => Key(row!)).Order(StringComparer.Ordinal).ToArray();
}
bool StoredBytesAndPixels(string state, JsonElement source)
{
    var index = JsonNode.Parse(File.ReadAllBytes(Path.Combine(state, "assets-index.json")))!["assets"]!.AsArray();
    var row = index.Single(item => Key(item!) == source.GetProperty("kuid").GetString())!;
    if (row["name"]!.ToString() != source.GetProperty("name").GetString()) return false;
    string local = Path.Combine(state, "local");
    string original = Path.Combine(local, row["folder"]!.ToString());
    if (!source.GetProperty("originalMembers").EnumerateObject().All(member =>
        Sha(File.ReadAllBytes(Path.Combine(original, member.Name))) == member.Value.GetString())) return false;
    string converted = Path.Combine(local, row["converted"]!.ToString(), "asset.json");
    JsonNode descriptor = JsonNode.Parse(File.ReadAllBytes(converted))!;
    string path = descriptor["materials"]![0]!["texture"]!.ToString();
    if (!path.StartsWith("addons/", StringComparison.Ordinal)) return false;
    var texture = ImageResult.FromMemory(File.ReadAllBytes(Path.Combine(local, path["addons/".Length..])), ColorComponents.RedGreenBlueAlpha);
    return texture.Width == source.GetProperty("width").GetInt32() && texture.Height == source.GetProperty("height").GetInt32() &&
        Sha(texture.Data) == source.GetProperty("rgbaSha256").GetString();
}
static string Sha(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
static string Required(string name) => Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException("Set " + name);
