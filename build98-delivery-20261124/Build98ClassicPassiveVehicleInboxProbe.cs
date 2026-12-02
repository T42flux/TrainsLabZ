using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using StbImageSharp;
using TrainzLab.Assets;

string stock = Environment.GetEnvironmentVariable("B98_WAGON_ASSETS")!;
string fixture = Environment.GetEnvironmentVariable("B98_WAGON_FIXTURE")!;
string output = args[1];
bool baseline = Environment.GetEnvironmentVariable("B98_WAGON_CASE") == "baseline";
using var document = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
var spec = document.RootElement;
string wagon = spec.GetProperty("wagon").GetString()!;
string hostVehicle = spec.GetProperty("hostVehicle").GetString()!;
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!;
var checks = new List<object>();
bool passed = true;

foreach (var (name, refuse) in new (string, bool)[]
{
    ("wagon-owners", baseline), ("wagon.cdp2", baseline), ("missing-engine", true),
    ("missing-engine.cdp2", true), ("older-bogey", true), ("older-bogey.cdp2", true), ("host-folder", false),
})
{
    string state = Path.Combine(output, name + "-state", "UserData");
    string source = Path.Combine(fixture, name);
    string inbox = Path.Combine(state, "editing", "kuid-inbox");
    string delivered = Path.Combine(inbox, name);
    string archive = Path.Combine(state, "editing", "classic-source-imports");
    string index = Path.Combine(state, "assets-index.json");
    string[] before = Snapshot(source);
    Directory.CreateDirectory(inbox);
    if (File.Exists(source)) File.Copy(source, delivered);
    else foreach (string path in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
    {
        string target = Path.Combine(delivered, Path.GetRelativePath(source, path));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(path, target);
    }

    startup.Invoke(null, [stock, state]);
    string? firstIndex = File.Exists(index) ? Hash(index) : null;
    var inventory = ImportedContentInventory98.Read(stock, state);
    string[] rows = Rows(inventory), expectedRows = refuse ? [] : [wagon];
    string[] retained = Directory.Exists(archive) ? Directory.GetDirectories(archive)
        .SelectMany(folder => Directory.GetFileSystemEntries(folder, name)).ToArray() : [];
    bool exactInput = refuse ? retained.Length == 0 && Snapshot(delivered).SequenceEqual(before) :
        retained.Length == 1 && Snapshot(retained.Single()).SequenceEqual(before) && Snapshot(delivered).Length == 0;
    startup.Invoke(null, [stock, state]);
    bool stable = Rows(ImportedContentInventory98.Read(stock, state)).SequenceEqual(rows) &&
        firstIndex == (File.Exists(index) ? Hash(index) : null);
    bool noPending = Directory.GetFiles(inbox, "*.tlkuid").Length == 0;
    bool pass = rows.SequenceEqual(expectedRows) && exactInput && stable && noPending && before.SequenceEqual(Snapshot(source));
    Report(new { name, rows, expectedRows, retained, exactInput, stable, noPending, pass }, pass);
    if (pass && !refuse) Compare(name, state, inventory);
}

string dllSha256 = Hash(typeof(AssetLoader).Assembly.Location);
string fixtureSha256 = Hash(Path.Combine(fixture, "fixture.json"));
File.WriteAllText(Path.Combine(output, "wagon-inbox.json"), JsonSerializer.Serialize(new
{
    passed, baseline, dllSha256, fixtureSha256, stock, fixture, checks,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"{checks.Count} authored wagon checks, passed={passed}");
return passed ? 0 : 1;

void Compare(string input, string state, ImportedContentInventory98 inventory)
{
    string leaf = wagon.Replace(':', '-');
    string local = Directory.GetFiles(Path.Combine(state, "local", "vehicles"), "vehicle.json", SearchOption.AllDirectories)
        .Select(path => Path.GetDirectoryName(path)!).Single(path => Path.GetFileName(path) == leaf);
    string host = Path.Combine(fixture, input.EndsWith(".cdp2", StringComparison.Ordinal) ? "host-from-cdp" : "host-folder", hostVehicle);
    using var expected = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(host, "vehicle.json")));
    using var actual = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(local, "vehicle.json")));
    var left = actual.RootElement;
    var right = expected.RootElement;
    string[] carFields = ["schema", "kuid", "name", "massKg", "enginespec", "engineProvider", "engineConfigSha256", "nativePlacement"];
    bool body = carFields.All(field => Same(left.GetProperty(field), right.GetProperty(field))) &&
        !left.TryGetProperty("donor", out _) && (!left.TryGetProperty("powered", out var power) || !power.GetBoolean());
    var mounts = left.GetProperty("bogeys").EnumerateArray().ToArray();
    var expectedMounts = right.GetProperty("bogeys").EnumerateArray().ToArray();
    string[] mountFields = ["requested", "source", "attachmentGl", "orientationTrainz", "groundTrainz", "sourceMeshSha256", "parts"];
    bool bogeys = mounts.Length == expectedMounts.Length && mounts.Zip(expectedMounts).All(pair =>
        mountFields.All(field => Same(pair.First.GetProperty(field), pair.Second.GetProperty(field))));
    string mesh = Hash(Path.Combine(local, "meshes.bin"));
    bool geometry = mesh == Hash(Path.Combine(host, "meshes.bin"));
    string[] original = Snapshot(Path.Combine(local, "original"));
    bool exactOriginal = original.SequenceEqual(Snapshot(Path.Combine(host, "original")));
    var bodyMesh = left.GetProperty("bodyLevels").EnumerateArray().Single();
    var wantedBodyMesh = right.GetProperty("bodyLevels").EnumerateArray().Single();
    bool bodyBinding = new[] { "sourceMeshSha256", "parts" }.All(field =>
        Same(bodyMesh.GetProperty(field), wantedBodyMesh.GetProperty(field)));
    var texture = Textures(local, left);
    var wantedTextures = Textures(host, right);
    bool textures = texture.SequenceEqual(wantedTextures) && texture.Length == 2;
    bool railyard = inventory.Find(wagon).Single().RailyardManifestSha256?.Length == 64;
    bool pass = body && bogeys && geometry && bodyBinding && exactOriginal && textures && railyard;
    Report(new { input, wagon, body, bogeys, geometry, bodyBinding, mesh, exactOriginal, original, textures, texture, railyard, pass }, pass);
}

static Material[] Textures(string root, JsonElement manifest) => manifest.GetProperty("materials").EnumerateArray().Select(entry =>
{
    string reference = entry.GetProperty("texture").GetString()!;
    if (!reference.StartsWith("addons/textures/", StringComparison.Ordinal)) throw new InvalidDataException("Prepared texture has an invalid path.");
    string path = Path.Combine(root, "textures", Path.GetFileName(reference));
    var image = ImageResult.FromMemory(File.ReadAllBytes(path), ColorComponents.RedGreenBlueAlpha);
    string color = string.Join(",", entry.GetProperty("baseColor").EnumerateArray().Select(word => BitConverter.SingleToUInt32Bits(word.GetSingle())));
    return new Material(entry.GetProperty("id").GetInt32(), entry.GetProperty("name").GetString()!, color,
        entry.GetProperty("doubleSided").GetBoolean(), image.Width, image.Height, Digest(image.Data));
}).OrderBy(row => row.Id).ToArray();

static bool Same(JsonElement a, JsonElement b) => a.ValueKind == b.ValueKind && a.ValueKind switch
{
    JsonValueKind.Number => a.GetDouble() == b.GetDouble(),
    JsonValueKind.Array => a.GetArrayLength() == b.GetArrayLength() && a.EnumerateArray().Zip(b.EnumerateArray())
        .All(pair => Same(pair.First, pair.Second)),
    JsonValueKind.Object => a.EnumerateObject().Count() == b.EnumerateObject().Count() && a.EnumerateObject()
        .All(field => b.TryGetProperty(field.Name, out var found) && Same(field.Value, found)),
    _ => a.GetRawText() == b.GetRawText(),
};

static string[] Rows(ImportedContentInventory98 inventory) => inventory.Rows
    .Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
void Report(object fact, bool pass) { checks.Add(fact); passed &= pass; }
static string Hash(string path) => Digest(File.ReadAllBytes(path));
static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static string[] Snapshot(string path) => File.Exists(path) ? [Hash(path)] : !Directory.Exists(path) ? [] :
    Directory.GetFiles(path, "*", SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(path, file) + ":" + Hash(file)).Order(StringComparer.Ordinal).ToArray();

sealed record Material(int Id, string Name, string ColorWords, bool DoubleSided, int Width, int Height, string Digest);
