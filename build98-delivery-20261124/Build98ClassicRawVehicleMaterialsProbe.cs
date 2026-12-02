using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using StbImageSharp;
using TrainzLab.Assets;

string fixtures = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]), stock = Path.GetFullPath(args[2]);
bool baseline = args.Contains("--baseline");
using var fixture = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixtures, "fixture.json")));
var results = new List<object>();
foreach (var test in fixture.RootElement.EnumerateObject())
{
    foreach (bool document in new[] { false, true })
    {
        string mode = document ? "cdp2" : "folder";
        string state = Path.Combine(output, test.Name + "-" + mode, "UserData");
        string caseDirectory = Path.Combine(fixtures, test.Name);
        string expected = baseline && test.Name != "ordinary" ? test.Name is "bump-only"
            ? "GEOM vertex tangents require their own receiver" : "unsupported MATL type" : test.Name switch
        {
            "drawable" => "Drawable bump-mapped triangle has nonfinite original tangents",
            "truncated" => "normal or tangent extent",
            "missing-tangents" => "lacks vertex tangents",
            "bad-reflect-alias" => "invalid Classic vehicle diffuse/map bindings",
            _ => "",
        };
        string detail = "";
        try
        {
            if (document)
            {
                using var source = File.OpenRead(Path.Combine(caseDirectory, "owners.cdp2"));
                Require(ClassicSourceImports98.TryQueue(state, source), "CDP2 was not recognized");
            }
            else
            {
                string root = Path.Combine(caseDirectory, "owners");
                ClassicSourceImports98.QueueFolder(state, "owners", Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                    .Select(path => (Path.GetRelativePath(root, path), (Func<Stream>)(() => File.OpenRead(path)))));
            }
        }
        catch (InvalidDataException error) { detail = error.Message; }
        string[] queued = Directory.Exists(state) ? Directory.GetFiles(state, "*.tlkuid", SearchOption.AllDirectories) : [];
        if (expected.Length != 0)
        {
            Require(detail.Contains(expected, StringComparison.Ordinal) && queued.Length == 0, $"{test.Name} {mode}: {detail}");
            results.Add(new { test = test.Name, mode, detail, queued = 0 });
            continue;
        }
        Require(detail.Length == 0 && queued.Length == 1, $"{test.Name} {mode}: {detail}");
        string host = Path.Combine(fixtures, test.Value.GetProperty("host").GetString()!);
        VerifyReceiver(state, Compare(host, queued.Single()));
        results.Add(new { test = test.Name, mode, compared = true, admitted = true });
    }
}

var meshReader = typeof(ClassicSourceImports98).Assembly.GetType("TrainzLab.Assets.ClassicStaticIm98", throwOnError: true)!;
var read = meshReader.GetMethods(BindingFlags.NonPublic | BindingFlags.Static)
    .Single(method => method.Name == "Read" && method.GetParameters().Length == 3);
string bumpOwner = Directory.EnumerateFiles(Path.Combine(fixtures, "bump-only", "owners"), "normal.png", SearchOption.AllDirectories).Single();
byte[] bumpedModel = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(bumpOwner)!, "local.im"));
string refusal = "";
try { _ = read.Invoke(null, [(ReadOnlyMemory<byte>)bumpedModel, "nonvehicle.im", CancellationToken.None]); }
catch (TargetInvocationException error) when (error.InnerException is InvalidDataException invalid) { refusal = invalid.Message; }
Require(refusal.Contains("GEOM vertex tangents require their own receiver", StringComparison.Ordinal), "nonvehicle decoder admitted tangent layout");
results.Add(new { test = "ordinary geometry default", detail = refusal });

string dll = typeof(AssetLoader).Assembly.Location;
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, cases = results.Count, baseline, dll, dllSha256 = Hash(File.ReadAllBytes(dll)),
    producer = typeof(ClassicSourceImports98).Assembly.Location, results,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {results.Count} raw Classic vehicle material cases");

string Compare(string host, string archive)
{
    using var zipper = ZipFile.OpenRead(archive);
    string manifest = zipper.Entries.Single(entry => entry.FullName.EndsWith("/vehicle.json", StringComparison.Ordinal)).FullName;
    string root = manifest[..manifest.LastIndexOf('/')];
    byte[] Read(string path)
    {
        using var input = zipper.GetEntry(root + "/" + path)!.Open();
        using var data = new MemoryStream();
        input.CopyTo(data);
        return data.ToArray();
    }
    using var left = JsonDocument.Parse(Read("vehicle.json"));
    using var right = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(host, "vehicle.json")));
    var emitted = left.RootElement;
    var oracle = right.RootElement;
    foreach (string name in new[] { "meshes.bin", "bump_tangents.bin" })
    {
        string original = Path.Combine(host, name);
        bool exists = File.Exists(original);
        Require((zipper.GetEntry(root + "/" + name) is not null) == exists, "sidecar presence differs: " + name);
        if (exists) Require(Read(name).AsSpan().SequenceEqual(File.ReadAllBytes(original)), "prepared bytes differ: " + name);
    }
    foreach (string path in Directory.EnumerateFiles(Path.Combine(host, "original"), "*", SearchOption.AllDirectories))
        Require(Read(Path.GetRelativePath(host, path).Replace('\\', '/')).AsSpan().SequenceEqual(File.ReadAllBytes(path)), "original asset bytes differ");
    foreach (string field in new[] { "meshesSha256", "bumpTangentsSha256" })
        Require(Optional(emitted, oracle, field), "digest differs: " + field);

    var local = emitted.GetProperty("materials").EnumerateArray().ToArray();
    var source = oracle.GetProperty("materials").EnumerateArray().ToArray();
    Require(local.Length == source.Length, "material count differs");
    for (int i = 0; i < local.Length; i++)
    {
        foreach (string field in new[] { "id", "name", "baseColor", "doubleSided", "sourceBindings" })
            Require(Optional(local[i], source[i], field), "material field differs: " + field);
        CheckTexture(local[i], source[i], "texture");
        CheckTexture(local[i], source[i], "normalTexture");
        bool hasFinish = local[i].TryGetProperty("finish", out var actualFinish);
        Require(hasFinish == source[i].TryGetProperty("finish", out var expectedFinish), "finish presence differs");
        if (hasFinish)
        {
            foreach (string field in new[] { "amount", "specular", "shininess" })
                Require(Optional(actualFinish, expectedFinish, field), "reflected term differs: " + field);
            CheckTexture(actualFinish, expectedFinish, "texture");
        }
    }
    var actualParts = Parts(emitted);
    var expectedParts = Parts(oracle);
    Require(actualParts.Length == expectedParts.Length, "mesh part count differs");
    for (int i = 0; i < actualParts.Length; i++)
        foreach (string field in new[] { "meshId", "mesh", "railyard", "bumpTangents", "sourceZeroAreaTriangles" })
            Require(Optional(actualParts[i], expectedParts[i], field), "mesh metadata differs: " + field);

    return string.Join(':', emitted.GetProperty("kuid").EnumerateArray().Select(word => word.GetInt64()));

    void CheckTexture(JsonElement a, JsonElement b, string field)
    {
        bool hasTexture = a.TryGetProperty(field, out var actual);
        Require(hasTexture == b.TryGetProperty(field, out var expected), "texture binding presence differs: " + field);
        if (!hasTexture) return;
        string path = actual.GetString()!;
        string entry = "textures/" + Path.GetFileName(path);
        byte[] png = Read(entry);
        Require(path == "addons/textures/" + Hash(png) + ".png", "texture reference does not pin its prepared bytes");
        var leftImage = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
        var rightImage = ImageResult.FromMemory(File.ReadAllBytes(Path.Combine(host, "textures", Path.GetFileName(expected.GetString()!))),
            ColorComponents.RedGreenBlueAlpha);
        Require(leftImage.Width == rightImage.Width && leftImage.Height == rightImage.Height &&
            leftImage.Data.AsSpan().SequenceEqual(rightImage.Data), "bound texture pixels differ: " + field);
    }
}

void VerifyReceiver(string state, string key)
{
    var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!;
    for (int run = 0; run < 2; run++)
    {
        startup.Invoke(null, [stock, state]);
        Require(ImportedContentInventory98.Read(stock, state).Rows.Select(row => row.Kuid).SequenceEqual([key]),
            "actual startup receiver did not admit the exact wagon");
    }
}

static JsonElement[] Parts(JsonElement row) => row.GetProperty("bodyLevels").EnumerateArray()
    .Concat(row.GetProperty("bogeys").EnumerateArray()).SelectMany(level => level.GetProperty("parts").EnumerateArray()).ToArray();

static bool Optional(JsonElement a, JsonElement b, string field) =>
    a.TryGetProperty(field, out var left) == b.TryGetProperty(field, out var right) &&
    (left.ValueKind == JsonValueKind.Undefined || Same(left, right));

static bool Same(JsonElement a, JsonElement b) => a.ValueKind == b.ValueKind && a.ValueKind switch
{
    JsonValueKind.Number => a.TryGetInt64(out long x) && b.TryGetInt64(out long y) ? x == y :
        BitConverter.SingleToInt32Bits(a.GetSingle()) == BitConverter.SingleToInt32Bits(b.GetSingle()),
    JsonValueKind.Array => a.GetArrayLength() == b.GetArrayLength() && a.EnumerateArray().Zip(b.EnumerateArray())
        .All(pair => Same(pair.First, pair.Second)),
    JsonValueKind.Object => a.EnumerateObject().Count() == b.EnumerateObject().Count() &&
        a.EnumerateObject().All(property => Optional(a, b, property.Name)),
    _ => a.GetRawText() == b.GetRawText(),
};

static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

static void Require(bool check, string message)
{
    if (!check) throw new InvalidDataException(message);
}
