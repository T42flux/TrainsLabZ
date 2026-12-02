using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using StbImageSharp;
using TrainzLab.Assets;

string fixture = Setting("B98_CLASSIC_MIXED_SOURCE_FIXTURE");
string consists = Setting("B98_RAW_CONSIST_FIXTURE");
string stock = Setting("B98_RAW_CONSIST_ASSETS");
string output = args[1];
var checks = new List<string>();
var packageHashes = new Dictionary<string, string>();

string loose = Path.Combine(fixture, "hash-root");
string folderState = State("folder");
ClassicSourceImports98.QueueFolder(folderState, Path.GetFileName(loose), Members(loose));
string folderPackage = OnlyPackage(folderState);
Compare("hash-root wrapper", folderPackage, Path.Combine(fixture, "oracle", "folder"));
foreach (string basename in new[] { "hash-owners", "hash-A0", "kuid2 8123456 195299 2" })
{
    string alternateWrapper = State("wrapper-" + basename);
    ClassicSourceImports98.QueueFolder(alternateWrapper, basename, Members(loose));
    string alternative = OnlyPackage(alternateWrapper);
    Check("hash-root and " + basename + " wrappers prepare identical packages",
        Path.GetFileName(alternative) == Path.GetFileName(folderPackage) &&
        File.ReadAllBytes(folderPackage).AsSpan().SequenceEqual(File.ReadAllBytes(alternative)));
}
foreach (var mode in new[] { (File: "mixed.cdp2", Oracle: "cdp"), (File: "mixed-v0.cdp", Oracle: "cdp-v0") })
{
    string source = Path.Combine(fixture, mode.File);
    string state = State(mode.Oracle);
    byte[] exact = File.ReadAllBytes(source);
    using Stream input = mode.File.EndsWith("cdp2", StringComparison.Ordinal)
        ? new SequentialInput(exact) : File.OpenRead(source);
    Check(mode.File + " is recognized without changing its source bytes", ClassicSourceImports98.TryQueue(state, input) &&
        File.ReadAllBytes(source).AsSpan().SequenceEqual(exact));
    string package = OnlyPackage(state);
    Compare(mode.File, package, Path.Combine(fixture, "oracle", mode.Oracle));
    packageHashes.Add(mode.File, Hash(File.ReadAllBytes(package)));
}
Check("equivalent v0/v1 CDP sources have the same exact native package", packageHashes.Values.Distinct().Count() == 1);

string namedSiblings = State("loose-siblings");
var withoutBuckets = Members(loose).Select(member => (member.Name[(member.Name.IndexOf('/') + 1)..], member.Open));
ClassicSourceImports98.QueueFolder(namedSiblings, "arbitrary-parent", withoutBuckets);
Check("KUID siblings and Trainz hash roots produce identical package bytes", File.ReadAllBytes(folderPackage).AsSpan()
    .SequenceEqual(File.ReadAllBytes(OnlyPackage(namedSiblings))));
string genericSiblings = State("generic-siblings");
var genericMembers = Members(loose).Select(member =>
{
    string[] parts = member.Name.Split('/');
    return ("author-" + parts[1] + "/" + string.Join('/', parts.Skip(2)), member.Open);
});
ClassicSourceImports98.QueueFolder(genericSiblings, "selected", genericMembers);
Check("ordinary named source siblings preserve all prepared bytes", File.ReadAllBytes(folderPackage).AsSpan()
    .SequenceEqual(File.ReadAllBytes(OnlyPackage(genericSiblings))));

string singleBucket = Directory.EnumerateDirectories(loose).First();
string singleState = State("selected-bucket");
ClassicSourceImports98.QueueFolder(singleState, Path.GetFileName(singleBucket), Members(singleBucket));
Check("a selected hash bucket queues its owner without a nested hash component", Packages(singleState).Length == 1);
string singleOwner = Directory.EnumerateDirectories(singleBucket).First();
string singleLeaf = State("selected-leaf");
ClassicSourceImports98.QueueFolder(singleLeaf, Path.GetFileName(singleOwner), Members(singleOwner));
Check("a selected owner folder matches its selected hash bucket", File.ReadAllBytes(OnlyPackage(singleState)).AsSpan()
    .SequenceEqual(File.ReadAllBytes(OnlyPackage(singleLeaf))));

foreach (string name in new[] { "standalone.chump", "two-consists.cdp2" })
{
    string source = Path.Combine(consists, name);
    string oldState = State("old-" + name), newState = State("new-" + name);
    using var input = File.OpenRead(source);
    Check(name + " still passes both native decoder entry points", ClassicSourceConsists98.TryQueue(oldState, source) &&
        ClassicSourceImports98.TryQueue(newState, input));
    string oldPackage = OnlyPackage(oldState), newPackage = OnlyPackage(newState);
    Check(name + " preserves the legacy ZIP bytes and package identity", Path.GetFileName(oldPackage) == Path.GetFileName(newPackage) &&
        File.ReadAllBytes(oldPackage).AsSpan().SequenceEqual(File.ReadAllBytes(newPackage)));
}
string oldFolder = State("old-folder"), newFolder = State("new-folder");
string pureFolder = Path.Combine(consists, "loose");
Check("legacy folder identifies both bare config owners", ClassicSourceConsists98.TryQueueFolder(oldFolder, pureFolder));
ClassicSourceImports98.QueueFolder(newFolder, "loose", Members(pureFolder));
Check("pure consist hash folders preserve the legacy stable queue", Path.GetFileName(OnlyPackage(oldFolder)) == Path.GetFileName(OnlyPackage(newFolder)) &&
    File.ReadAllBytes(OnlyPackage(oldFolder)).AsSpan().SequenceEqual(File.ReadAllBytes(OnlyPackage(newFolder))));

foreach (var bad in new[]
    {
        (Path.Combine(fixture, "restricted.cdp2"), "rights"),
        (Path.Combine(fixture, "wrong-contents.cdp2"), "contents table"),
        (Path.Combine(fixture, "undeclared-requirement.cdp2"), "package-only dependencies"),
        (Path.Combine(consists, "mixed-unsupported.cdp2"), "unsupported authored classic kind"),
        (Path.Combine(consists, "malformed-car.cdp2"), "direction"),
        (Path.Combine(consists, "truncated.cdp2"), "truncated"),
    })
{
    string state = State(Path.GetFileName(bad.Item1));
    byte[] raw = File.ReadAllBytes(bad.Item1);
    Refused(Path.GetFileName(bad.Item1), state, () => ClassicSourceImports98.TryQueue(state, new SequentialInput(raw)), bad.Item2);
    Check(Path.GetFileName(bad.Item1) + " remains byte-exact", File.ReadAllBytes(bad.Item1).AsSpan().SequenceEqual(raw));
}
string wrongBucketState = State("wrong-bucket");
string wrongBucket = Path.GetFileName(singleBucket).Equals("hash-00", StringComparison.OrdinalIgnoreCase) ? "hash-01" : "hash-00";
Refused("wrong selected hash bucket", wrongBucketState,
    () => ClassicSourceImports98.QueueFolder(wrongBucketState, wrongBucket, Members(singleBucket)), "hash bucket differs");
string wrongLeafState = State("wrong-direct-kuid");
Refused("wrong KUID on a directly selected config owner", wrongLeafState,
    () => ClassicSourceImports98.QueueFolder(wrongLeafState, "kuid2 8123456 195299 2", Members(singleOwner)),
    "owner differs from the binary config KUID");
string badNestedState = State("malformed-nested-bucket");
int forbiddenOpens = 0;
Refused("malformed nested Classic bucket", badNestedState, () => ClassicSourceImports98.QueueFolder(
    badNestedState, "hash-A0", Members(loose).Concat(Members(singleBucket).Select(member =>
        ("hash-GG/" + member.Name, (Func<Stream>)(() => { forbiddenOpens++; return member.Open(); }))))), "layout");
string traversalState = State("wrapper-traversal");
Refused("hash wrapper source traversal", traversalState, () => ClassicSourceImports98.QueueFolder(
    traversalState, "hash-root", Members(loose).Append(
        ("../config.chump", () => { forbiddenOpens++; return new MemoryStream([1]); }))), "member name");
Check("malformed bucket and traversal inputs fail before opening the claimed member", forbiddenOpens == 0);
string extraState = State("unknown-sibling");
Refused("unknown sibling file", extraState, () => ClassicSourceImports98.QueueFolder(extraState, "selected",
    Members(loose).Append(("unrelated.bin", () => new MemoryStream([1])))), "layout");
string memberCount = State("asset-count");
int opened = 0;
Refused("over 256 sources", memberCount, () => ClassicSourceImports98.QueueFolder(memberCount, "selected",
    Enumerable.Range(1, ClassicSourceImports98.MaximumAssets + 1).Select(index =>
        ($"kuid2 8123456 {index} 2/config.chump", (Func<Stream>)(() => { opened++; return new MemoryStream([1]); })))), "256");
Check("asset-count validation happens before callback opens", opened == 0);
var oversized = new byte[16];
"ACS$"u8.CopyTo(oversized);
oversized[4] = 1;
BinaryPrimitives.WriteInt32LittleEndian(oversized.AsSpan(12), ClassicSourceImports98.MaximumSourceBytes);
string oversizedState = State("oversized");
Refused("oversized archive claim", oversizedState, () => ClassicSourceImports98.TryQueue(oversizedState,
    new SequentialInput(oversized)), "oversized");
using (var unknown = new MemoryStream("TZARC refused"u8.ToArray()))
    Check("unrecognized magic returns false and leaves queue untouched",
        !ClassicSourceImports98.TryQueue(State("unknown"), unknown) && Packages(State("unknown")).Length == 0);

string Inbox(string state) => Path.Combine(state, "editing", "kuid-inbox");
File.Copy(Path.Combine(consists, "8123456-403171-2.tlkuid"), Path.Combine(Inbox(folderState), "diesel.tlkuid"));
AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, folderState);
Check("missing wagon keeps the entire mixed package pending", Packages(folderState).Length == 1 &&
    !Directory.Exists(Path.Combine(folderState, "local", "converted")));
File.Copy(Path.Combine(consists, "8123456-403174-2.tlkuid"), Path.Combine(Inbox(folderState), "wagon.tlkuid"));
AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, folderState);
Check("adding the exact missing wagon publishes both ground textures and both consists", Packages(folderState).Length == 0 &&
    Directory.EnumerateDirectories(Path.Combine(folderState, "local", "converted")).Count() == 4);

if (Environment.GetEnvironmentVariable("B98_CLASSIC_HUFFMAN_FIXTURE") is { } huffman)
{
    string[] archives = Directory.GetFiles(huffman, "ground-mode-*.cdp").Order(StringComparer.Ordinal).ToArray();
    Check("three adaptive-Huffman source archives are present", archives.Length == 3);
    foreach (string archive in archives)
    {
        string state = State(Path.GetFileNameWithoutExtension(archive));
        using var input = new SequentialInput(File.ReadAllBytes(archive));
        Check(Path.GetFileName(archive) + " decodes through shared preparation", ClassicSourceImports98.TryQueue(state, input));
        using var prepared = ZipFile.OpenRead(OnlyPackage(state));
        var expected = Directory.GetFiles(Path.Combine(huffman, "loose"), "*.tga", SearchOption.AllDirectories).Single();
        var actual = prepared.Entries.Single(entry => entry.Name.EndsWith(".tga", StringComparison.OrdinalIgnoreCase));
        Check(Path.GetFileName(archive) + " preserves every authored TGA byte", Read(actual).AsSpan().SequenceEqual(File.ReadAllBytes(expected)));
    }
    string badArchive = Path.Combine(huffman, "ground-truncated.cdp");
    string badState = State("truncated-huffman");
    Refused("truncated Huffman payload", badState, () => ClassicSourceImports98.TryQueue(badState,
        new SequentialInput(File.ReadAllBytes(badArchive))), "truncated");
}

string dll = typeof(AssetLoader).Assembly.Location;
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, dll, dllSha256 = Hash(File.ReadAllBytes(dll)), checks, packageHashes,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"{checks.Count} Classic mixed source checks passed.");

void Compare(string label, string native, string oracle)
{
    using var archive = ZipFile.OpenRead(native);
    using var nativeManifest = JsonDocument.Parse(Read(archive.GetEntry("package.json")!));
    using var oracleManifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(oracle, "package.json")));
    var actual = nativeManifest.RootElement;
    var expected = oracleManifest.RootElement;
    Check(label + " matches all four registrations", Equal(actual.GetProperty("assets"), expected.GetProperty("assets")));
    var members = actual.GetProperty("members");
    Check(label + " hashes and sizes every exact package member", members.EnumerateObject().All(row =>
    {
        var member = archive.GetEntry(row.Name);
        return member is not null && member.Length == row.Value.GetProperty("size").GetInt64() &&
            Hash(Read(member)) == row.Value.GetProperty("sha256").GetString();
    }));
    using var rgba = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(oracle, "oracle-rgba.json")));
    foreach (var row in expected.GetProperty("assets").EnumerateArray())
    {
        string origin = row.GetProperty("folder").GetString()! + "/";
        string converted = row.GetProperty("converted").GetString()!;
        bool ground = row.GetProperty("kind").GetString() == "groundtexture";
        var originals = expected.GetProperty("members").EnumerateObject().Where(row => row.Name.StartsWith(origin, StringComparison.Ordinal)).ToArray();
        Check(label + " original bytes " + converted, originals.Length == members.EnumerateObject().Count(row =>
            row.Name.StartsWith(origin, StringComparison.Ordinal)) && originals.All(row =>
            Read(archive.GetEntry(row.Name)!).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(oracle, row.Name)))));
        string memberName = converted + (ground ? "/asset.json" : "/consist.json");
        var description = JsonNode.Parse(Read(archive.GetEntry(memberName)!))!;
        var reference = JsonNode.Parse(File.ReadAllBytes(Path.Combine(oracle, memberName)))!;
        if (ground)
        {
            string texture = TakeTexture(description);
            _ = TakeTexture(reference);
            var pixels = ImageResult.FromMemory(Read(archive.GetEntry(texture)!), ColorComponents.RedGreenBlueAlpha);
            Check(label + " exact decoded ground pixels " + converted, Hash(pixels.Data) == rgba.RootElement.GetProperty(converted).GetString());
        }
        Check(label + " decoded payload " + converted, JsonNode.DeepEquals(description, reference));
    }
}

void Check(string name, bool pass)
{
    if (!pass) throw new InvalidOperationException(name);
    checks.Add(name);
}

void Refused(string name, string state, Action read, string reason)
{
    try { read(); }
    catch (InvalidDataException failure)
    {
        Check(name + " reports its claim and queues nothing: " + failure.Message, failure.Message.Contains(reason,
            StringComparison.OrdinalIgnoreCase) && Packages(state).Length == 0 &&
            (!Directory.Exists(Inbox(state)) || !Directory.EnumerateFiles(Inbox(state), "*.copying").Any()));
        return;
    }
    throw new InvalidOperationException(name + " was accepted.");
}

string[] Packages(string state) => Directory.Exists(Inbox(state)) ? Directory.GetFiles(Inbox(state), "*.tlkuid") : [];
string OnlyPackage(string state) => Packages(state).Single();
string State(string name) => Path.Combine(output, name, "UserData");
static string Setting(string name) => Environment.GetEnvironmentVariable(name) ?? throw new InvalidOperationException(name);
static IEnumerable<(string Name, Func<Stream> Open)> Members(string root) => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
    .Select(path => (Path.GetRelativePath(root, path).Replace('\\', '/'), (Func<Stream>)(() => File.OpenRead(path))));
static byte[] Read(ZipArchiveEntry entry)
{
    using var input = entry.Open();
    using var output = new MemoryStream();
    input.CopyTo(output);
    return output.ToArray();
}
static bool Equal(JsonElement a, JsonElement b) => JsonNode.DeepEquals(JsonNode.Parse(a.GetRawText()), JsonNode.Parse(b.GetRawText()));
static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static string TakeTexture(JsonNode asset)
{
    var material = (JsonObject)asset["materials"]![0]!;
    string path = material["texture"]!.GetValue<string>()["addons/".Length..];
    material.Remove("texture");
    return path;
}

sealed class SequentialInput(byte[] bytes) : MemoryStream(bytes, writable: false)
{
    public override bool CanSeek => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(97, count));
}
