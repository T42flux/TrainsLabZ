using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

string stock = Environment.GetEnvironmentVariable("B98_SCENERY_ASSETS")!;
string fixture = Environment.GetEnvironmentVariable("B98_SCENERY_FIXTURE")!;
string output = args[1];
using var specification = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
string carried = specification.RootElement.GetProperty("carried").GetString()!;
var expected = specification.RootElement.GetProperty("bridges").EnumerateArray().ToArray();
var keys = expected.Select(row => row.GetProperty("kuid").GetString()!).Append(carried).Order(StringComparer.Ordinal).ToArray();
var activate = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!;
var cases = new List<object>();
bool passed = true;
Dictionary<string, string>? looseShapes = null;
foreach (var (sourceName, originalOwners, shouldPass, preparedInput) in new[]
{
    ("authored-owners", "authored-owners", true, false),
    ("bridges-and-carried-rail.cdp2", "archive-owners", true, false),
    ("bridges-nonfinite-lane.cdp2", "nonfinite-archive-owners", false, false),
    ("prepared-loose-r1", "authored-owners", true, true),
    ("prepared-cdp2-r1", "archive-owners", true, true),
})
{
    string state = Path.Combine(output, sourceName + "-state", "UserData");
    string inbox = Path.Combine(state, "editing", "kuid-inbox");
    string destination = Path.Combine(inbox, sourceName);
    string source = Path.Combine(fixture, sourceName);
    string archive = Path.Combine(state, "editing", "classic-source-imports");
    string index = Path.Combine(state, "assets-index.json");
    string local = Path.Combine(state, "local");
    Directory.CreateDirectory(inbox);
    if (File.Exists(source)) File.Copy(source, destination);
    else foreach (string path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
    {
        string target = Path.Combine(destination, Path.GetRelativePath(source, path));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(path, target);
    }

    activate.Invoke(null, [stock, state]);
    string[] entries = Inventory();
    string? firstIndex = File.Exists(index) ? Hash(index) : null;
    string[] retained = Directory.Exists(archive) ? Directory.GetDirectories(archive)
        .SelectMany(path => Directory.GetFileSystemEntries(path, sourceName)).ToArray() : [];
    bool original = preparedInput ? File.Exists(Path.Combine(source, "package.json")) && Snapshot(destination).Length == 0 :
        shouldPass ? retained.Length == 1 && Snapshot(retained[0]).SequenceEqual(Snapshot(source)) && Snapshot(destination).Length == 0
        : retained.Length == 0 && Snapshot(destination).SequenceEqual(Snapshot(source));
    activate.Invoke(null, [stock, state]);
    bool restart = entries.SequenceEqual(Inventory()) && firstIndex == (File.Exists(index) ? Hash(index) : null);
    bool emptyQueue = Directory.GetFiles(inbox, "*.tlkuid").Length == 0;
    bool pass = entries.SequenceEqual(shouldPass ? keys : []) && original && restart && emptyQueue;
    var definitions = new List<object>();
    if (shouldPass && pass)
    {
        var shapes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var bridge in expected)
        {
            string key = bridge.GetProperty("kuid").GetString()!;
            string converted = Path.Combine(local, "converted", key.Replace(':', '-'));
            using var asset = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(converted, "asset.json")));
            var spline = asset.RootElement.GetProperty("spline");
            var descriptor = spline.GetProperty("bridge");
            var rawOffsetWords = descriptor.GetProperty("trackoffsets").EnumerateArray().Select(value => value.GetSingle()).ToArray();
            var rawDirections = descriptor.GetProperty("trackdirections").EnumerateArray().Select(value => value.GetSingle()).ToArray();
            var active = rawOffsetWords.Select((offset, i) => (offset, direction: i < rawDirections.Length && rawDirections[i] > 0f))
                .Where(lane => lane.offset != 0f).ToArray();
            string rawRoot = Path.Combine(fixture, originalOwners);
            string owner = Directory.GetDirectories(rawRoot, "kuid2 " + key.Replace(':', ' '), SearchOption.AllDirectories).Single();
            string cfg = Directory.GetFiles(owner, "config.*", SearchOption.TopDirectoryOnly).Single();
            bool sourceHash = Hash(cfg) == descriptor.GetProperty("sourceSha256").GetString();
            bool identicallyStored = Directory.EnumerateFiles(owner, "*", SearchOption.AllDirectories)
                .All(path => Hash(path) == Hash(Path.Combine(local, Path.GetRelativePath(rawRoot, path))));
            var role = spline.GetProperty("roles").GetProperty("body");
            bool schema = asset.RootElement.GetProperty("kind").GetString() == "track" && spline.GetProperty("class").GetString() == "bridge" &&
                descriptor.GetProperty("carried").GetString() == carried &&
                descriptor.GetProperty("height").GetSingle() == bridge.GetProperty("height").GetSingle() &&
                spline.GetProperty("length").GetSingle() == bridge.GetProperty("length").GetSingle() && role.GetArrayLength() == 3 &&
                active.Select(lane => lane.offset).SequenceEqual(bridge.GetProperty("offsets").EnumerateArray().Select(value => value.GetSingle())) &&
                active.Select(lane => lane.direction).SequenceEqual(bridge.GetProperty("directions").EnumerateArray().Select(value => value.GetBoolean()));
            string mesh = Hash(Path.Combine(converted, "meshes.bin"));
            shapes[key] = mesh;
            bool sameGeometry = looseShapes is null || looseShapes[key] == mesh;
            pass &= schema && sourceHash && identicallyStored && sameGeometry;
            definitions.Add(new { key, schema, sourceHash, identicallyStored, sameGeometry, mesh });
        }
        looseShapes ??= shapes;
    }
    passed &= pass;
    cases.Add(new { sourceName, shouldPass, preparedInput, original, restart, emptyQueue, entries, definitions, pass });
    Console.WriteLine($"{sourceName} passed={pass}");

    string[] Inventory() => ImportedContentInventory98.Read(stock, state).Rows.Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
}

File.WriteAllText(Path.Combine(output, "bridge-inbox.json"), JsonSerializer.Serialize(new
{
    passed, cases, dllSha256 = Hash(typeof(AssetLoader).Assembly.Location), fixtureSha256 = Hash(Path.Combine(fixture, "fixture.json")),
}, new JsonSerializerOptions { WriteIndented = true }));
return passed ? 0 : 1;

static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
static string[] Snapshot(string path) => File.Exists(path) ? [Hash(path)] : !Directory.Exists(path) ? [] :
    Directory.GetFiles(path, "*", SearchOption.AllDirectories).Select(file => Path.GetRelativePath(path, file) + ":" + Hash(file)).Order(StringComparer.Ordinal).ToArray();
