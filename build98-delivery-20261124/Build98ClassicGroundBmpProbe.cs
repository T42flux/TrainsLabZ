using System.Collections;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using StbImageSharp;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

string fixture = Setting("B98_CLASSIC_BMP_FIXTURE");
string stock = Setting("B98_CLASSIC_BMP_ASSETS");
string evidence = args[1];
bool baseline = Environment.GetEnvironmentVariable("B98_CLASSIC_BMP_BASELINE") == "1";
using var definition = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
var checks = new List<string>();
var rows = new List<object>();
const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
var desktop = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", Hidden)!;
string? controlArchiveSha256 = null;

foreach (var row in definition.RootElement.GetProperty("positive").EnumerateArray())
{
    string label = row.GetProperty("name").GetString()!;
    string folder = Source(row);
    if (baseline && label != "rgb24-control")
    {
        Refused(label, State("baseline-" + label), folder, "Unsupported Classic ground image encoding");
        continue;
    }

    foreach (string transport in baseline ? new[] { "desktop" } : new[] { "desktop", "android" })
    {
        string id = transport + "-" + label;
        string state = State(id);
        Queue(state, folder);
        string package = Pending(state).Single();
        string archiveSha = Hash(File.ReadAllBytes(package));
        string description = row.GetProperty("converted").GetString()!;
        string nativeTexture;
        string rgba;
        using (var archive = ZipFile.OpenRead(package))
        {
            var raw = Members(folder).ToArray();
            string prefix = row.GetProperty("original").GetString()! + "/";
            Check(id + " preserves all original source members exactly", archive.Entries.Count(entry =>
                entry.FullName.StartsWith(prefix, StringComparison.Ordinal)) == raw.Length && raw.All(entry =>
            {
                using var input = entry.Open();
                using var oracle = new MemoryStream();
                input.CopyTo(oracle);
                return Read(archive.GetEntry(prefix + entry.Name)!).AsSpan().SequenceEqual(oracle.ToArray());
            }));
            var native = JsonNode.Parse(Read(archive.GetEntry(description)!))!;
            var oracleDescription = JsonNode.Parse(File.ReadAllBytes(Path.Combine(fixture, "python-package", description)))!;
            nativeTexture = DetachTexture(native);
            string pythonTexture = DetachTexture(oracleDescription);
            Check(id + " matches the Python material and dimensions", JsonNode.DeepEquals(native, oracleDescription));
            var decoded = ImageResult.FromMemory(Read(archive.GetEntry(nativeTexture)!), ColorComponents.RedGreenBlueAlpha);
            rgba = Hash(decoded.Data);
            var python = ImageResult.FromMemory(File.ReadAllBytes(Path.Combine(fixture, "python-package", pythonTexture)),
                ColorComponents.RedGreenBlueAlpha);
            Check(id + " matches both the authored pixels and Python RGBA", decoded.Width == 7 && decoded.Height == 5 &&
                rgba == row.GetProperty("rgbaSha256").GetString() && decoded.Data.AsSpan().SequenceEqual(python.Data));
        }

        if (transport == "android") AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, state);
        else desktop.Invoke(null, [stock, state]);
        string local = Path.Combine(state, "local");
        string converted = Path.GetDirectoryName(Path.Combine(local, description))!;
        Check(id + " publishes via the normal receiver", Pending(state).Length == 0 &&
            File.Exists(Path.Combine(local, nativeTexture)) && Directory.Exists(converted));
        var owner = typeof(AssetLoader).Assembly.GetType("TrainzLab.Assets.LocalKuidAddons98", throwOnError: true)!;
        object loaded = Activator.CreateInstance(owner, nonPublic: true)!;
        var materials = new List<MaterialData>();
        var images = new Dictionary<string, TextureImage>();
        var ground = new GroundData { Palette = ["authored-fixture-baseline"], PaletteMaterials = [0], Indices = [], Layers = [] };
        var key = new SurveyorNativeKuid(row.GetProperty("key").GetUInt32(), 8123456u | (2u << 25));
        typeof(AssetLoader).GetMethod("LoadLocalAddon98", Hidden)!.Invoke(null,
            [local, converted, key, materials, new List<MeshData>(), images, new Dictionary<string, SplineAssetInfo>(), ground, loaded, false]);
        var found = (IDictionary)owner.GetField("Ground", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(loaded)!;
        Check(id + " cold binds the exact paint KUID and pixels", found.Contains(key) && materials.Count == 1 &&
            materials[0].Texture is { } reference && images.TryGetValue(reference, out var texture) && Hash(texture.Rgba) == rgba);

        if (label == "rgb24-control") controlArchiveSha256 = archiveSha;
        rows.Add(new { label, transport, rgbaSha256 = rgba, archiveSha256 = archiveSha });
    }
}

if (!baseline)
{
    using var prior = JsonDocument.Parse(File.ReadAllBytes(Setting("B98_CLASSIC_BMP_BEFORE_RECEIPT")));
    Check("the existing RGB24 control produces its exact r715 ZIP bytes", controlArchiveSha256 ==
        prior.RootElement.GetProperty("controlArchiveSha256").GetString());
    foreach (var row in definition.RootElement.GetProperty("negative").EnumerateArray())
    {
        string label = row.GetProperty("name").GetString()!;
        Refused(label, State("refused-" + label), Source(row), row.GetProperty("expected").GetString()!);
    }
}

string dll = typeof(AssetLoader).Assembly.Location;
File.WriteAllText(Path.Combine(evidence, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, baseline, dll, dllSha256 = Hash(File.ReadAllBytes(dll)), controlArchiveSha256, rows, checks,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"{checks.Count} authored Classic ground BMP checks passed.");

void Refused(string label, string state, string source, string reason)
{
    string original = Path.Combine(source, "source.bmp");
    string before = Hash(File.ReadAllBytes(original));
    try { Queue(state, source); }
    catch (InvalidDataException error)
    {
        string inbox = Path.Combine(state, "editing", "kuid-inbox");
        Check(label + " refuses before publication and retains source: " + error.Message,
            error.Message.Contains(reason, StringComparison.OrdinalIgnoreCase) && before == Hash(File.ReadAllBytes(original)) &&
            Pending(state).Length == 0 && (!Directory.Exists(inbox) || !Directory.EnumerateFiles(inbox, "*.copying").Any()));
        return;
    }
    throw new InvalidOperationException(label + " did not refuse the input.");
}

void Check(string description, bool condition)
{
    if (!condition) throw new InvalidOperationException(description);
    checks.Add(description);
}

string Source(JsonElement entry) => Path.Combine(fixture, entry.GetProperty("source").GetString()!);
string State(string tag) => Path.Combine(evidence, tag, "UserData");
static string Setting(string key) => Environment.GetEnvironmentVariable(key) ?? throw new InvalidOperationException(key);
static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
static string[] Pending(string state)
{
    string inbox = Path.Combine(state, "editing", "kuid-inbox");
    return Directory.Exists(inbox) ? Directory.GetFiles(inbox, "*.tlkuid") : [];
}
static void Queue(string state, string folder) => ClassicSourceImports98.QueueFolder(state, Path.GetFileName(folder), Members(folder));
static IEnumerable<(string Name, Func<Stream> Open)> Members(string folder) => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
    .Select(path => (Path.GetRelativePath(folder, path).Replace('\\', '/'), (Func<Stream>)(() => File.OpenRead(path))));
static byte[] Read(ZipArchiveEntry row)
{
    using var input = row.Open();
    using var data = new MemoryStream();
    input.CopyTo(data);
    return data.ToArray();
}
static string DetachTexture(JsonNode asset)
{
    var material = (JsonObject)asset["materials"]![0]!;
    string name = material["texture"]!.GetValue<string>()["addons/".Length..];
    material.Remove("texture");
    return name;
}
