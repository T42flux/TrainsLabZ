using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

string stock = Environment.GetEnvironmentVariable("B98_LIGHTING_STOCK")!;
string fixture = Environment.GetEnvironmentVariable("B98_LIGHTING_FIXTURE")!;
string output = args[1];
bool baseline = Environment.GetEnvironmentVariable("B98_LIGHTING_CASE") == "baseline";
const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", Hidden)!;
var wrapper = typeof(AssetLoader).Assembly.GetType("TrainzLab.Assets.ClassicStaticScenery98", true)!;
var convert = wrapper.GetMethod("ConvertOwner", Hidden)!;
using var spec = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
var owners = spec.RootElement.GetProperty("assets").EnumerateArray().ToArray();
var facts = new List<object>();
bool passed = true;

foreach (var (source, identities) in new (string Name, JsonElement[] Owners)[]
{
    ("default-loose", [owners[0]]), ("lighting-loose", [owners[1]]), ("scenery.cdp2", owners),
})
{
    bool shouldRefuse = baseline && source != "default-loose";
    string state = Path.Combine(output, source + "-state", "UserData");
    string sourcePath = Path.Combine(fixture, source);
    string delivered = Path.Combine(state, "editing", "kuid-inbox", source);
    string archive = Path.Combine(state, "editing", "classic-source-imports");
    string index = Path.Combine(state, "assets-index.json");
    string[] before = Snapshot(sourcePath);
    Directory.CreateDirectory(Path.GetDirectoryName(delivered)!);
    if (File.Exists(sourcePath))
        File.Copy(sourcePath, delivered);
    else
        foreach (string path in Directory.GetFiles(sourcePath, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(delivered, Path.GetRelativePath(sourcePath, path));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(path, target);
        }
    startup.Invoke(null, [stock, state]);
    string? firstIndex = File.Exists(index) ? Hash(index) : null;
    string[] rows = Rows(state);
    string[] expectedRows = shouldRefuse ? [] : identities.Select(Identity).Order(StringComparer.Ordinal).ToArray();
    string[] retained = Directory.Exists(archive) ? Directory.GetDirectories(archive)
        .SelectMany(folder => Directory.GetFileSystemEntries(folder, source)).ToArray() : [];
    bool exactBytes = shouldRefuse ? retained.Length == 0 && Snapshot(delivered).SequenceEqual(before) :
        retained.Length == 1 && Snapshot(retained.Single()).SequenceEqual(before) && Snapshot(delivered).Length == 0;
    startup.Invoke(null, [stock, state]);
    bool stable = Rows(state).SequenceEqual(rows) && firstIndex == (File.Exists(index) ? Hash(index) : null);
    bool noPending = Directory.GetFiles(Path.GetDirectoryName(delivered)!, "*.tlkuid").Length == 0;
    bool pass = rows.SequenceEqual(expectedRows) && exactBytes && stable && noPending;
    Report(new { source, shouldRefuse, expectedRows, rows, retained, exactBytes, stable, noPending, pass }, pass);
}

foreach (var (source, owner) in new[] { ("default-loose", owners[0]), ("lighting-loose", owners[1]) })
{
    string directory = Directory.GetDirectories(Path.Combine(fixture, source), "kuid*", SearchOption.AllDirectories).Single();
    var members = Directory.GetFiles(directory).ToDictionary(path => Path.GetFileName(path), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
    ClassicSourceGroundTextures98.Package? package = null;
    string? reason = null;
    try
    {
        package = (ClassicSourceGroundTextures98.Package)convert.Invoke(null, [members, null, null, default(System.Threading.CancellationToken)])!;
    }
    catch (TargetInvocationException failure) when (failure.InnerException is InvalidDataException format)
    {
        reason = format.Message;
    }
    if (package is null)
    {
        bool refused = baseline && source == "lighting-loose" && reason?.Contains(
            "independent ambient, specular or emissive MATL terms require their own renderer support", StringComparison.Ordinal) == true;
        Report(new { source, reason, pass = refused }, refused);
        continue;
    }

    string description = package.Names.Single(path => path.EndsWith("/asset.json", StringComparison.Ordinal));
    string mesh = package.Names.Single(path => path.EndsWith("/meshes.bin", StringComparison.Ordinal));
    using var descriptionStream = package.OpenMember(description)!;
    using var encoded = JsonDocument.Parse(descriptionStream);
    var observed = encoded.RootElement.GetProperty("materials").EnumerateArray().ToArray();
    var expected = owner.GetProperty("meshes").EnumerateArray().ToArray();
    bool materialsMatch = observed.Length == expected.Length && expected.All(row => observed
        .Where(material => material.GetProperty("name").GetString() == row.GetProperty("material").GetString())
        .Any(material => MatchMaterial(material, row)));
    string original = Path.GetRelativePath(Path.Combine(fixture, source), directory).Replace('\\', '/');
    var originals = members.Select(pair =>
    {
        string path = original + "/" + pair.Key;
        string? sha256 = package.Names.Contains(path, StringComparer.Ordinal) ? HashMember(package, path) : null;
        return new { path, sha256, exact = sha256 == Digest(pair.Value) };
    }).ToArray();
    string meshSha256 = HashMember(package, mesh);
    bool geometryMatches = meshSha256 == owner.GetProperty("hostMeshSha256").GetString();
    bool pass = (!baseline || source == "default-loose") && materialsMatch && geometryMatches && originals.All(row => row.exact);
    Report(new { source, materialsMatch, geometryMatches, meshSha256, originals, observed = observed.Select(row => row.Clone()).ToArray(), pass }, pass);
}

string dllSha256 = Hash(typeof(AssetLoader).Assembly.Location);
string fixtureSha256 = Hash(Path.Combine(fixture, "fixture.json"));
File.WriteAllText(Path.Combine(output, "lighting-inbox.json"), JsonSerializer.Serialize(new
{
    passed, baseline, dllSha256, fixtureSha256, stock, fixture, facts,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"{facts.Count} authored scenery lighting intake and preparation checks, passed={passed}");
return passed ? 0 : 1;

string[] Rows(string state) => ImportedContentInventory98.Read(stock, state).Rows
    .Select(row => row.Kuid + "/" + row.Kind + "/" + row.Name).Order(StringComparer.Ordinal).ToArray();
void Report(object fact, bool pass) { facts.Add(fact); passed &= pass; }
static string Identity(JsonElement row) => row.GetProperty("kuid").GetString() + "/scenery/" + row.GetProperty("name").GetString();
static string Hash(string path) => Digest(File.ReadAllBytes(path));
static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static string HashMember(ClassicSourceGroundTextures98.Package package, string path)
{
    using var stream = package.OpenMember(path)!;
    return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
}
static string[] Snapshot(string path) => File.Exists(path) ? [Hash(path)] : !Directory.Exists(path) ? [] :
    Directory.GetFiles(path, "*", SearchOption.AllDirectories)
        .Select(file => Path.GetRelativePath(path, file) + ":" + Hash(file)).Order(StringComparer.Ordinal).ToArray();
static bool MatchMaterial(JsonElement material, JsonElement expected)
{
    static IEnumerable<float> Values(JsonElement value) => value.EnumerateArray().Select(word => word.GetSingle());
    if (!Values(material.GetProperty("baseColor")).SequenceEqual(Values(expected.GetProperty("color")))) return false;
    bool authored = material.TryGetProperty("classicLighting", out JsonElement lighting) && lighting.ValueKind == JsonValueKind.Object;
    if (expected.GetProperty("defaultLighting").GetBoolean()) return !authored;
    return authored && new[] { "ambient", "specular", "emissive" }
        .All(name => Values(lighting.GetProperty(name)).SequenceEqual(Values(expected.GetProperty(name)))) &&
        lighting.GetProperty("shininess").GetSingle() == expected.GetProperty("shininess").GetSingle();
}
