using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

string fixture = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]), assets = Path.GetFullPath(args[2]);
bool baseline = args.Contains("--baseline");
using var source = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
var cases = source.RootElement.GetProperty("cases");
var engine = source.RootElement.GetProperty("engine").GetString()!;
var bogeys = source.RootElement.GetProperty("bogeys").EnumerateArray().Select(item => item.GetString()!).ToArray();
var physics = source.RootElement.GetProperty("engineFields");
var results = new List<object>();
const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", PrivateStatic)!;
var loadVehicle = typeof(AssetLoader).GetMethod("LoadPreparedVehicles98", PrivateStatic)!;
TrainPhysicsCatalog.Load(assets);
foreach (var test in cases.EnumerateObject())
foreach (bool archive in new[] { false, true })
{
    string transport = archive ? "cdp2" : "folder";
    string input = Path.Combine(fixture, test.Name);
    string state = Path.Combine(output, test.Name + "-" + transport, "UserData");
    string? failure = test.Name switch
    {
        "missing-notch" => baseline ? "unpowered original" : "does not define all nine notches",
        "bad-engine-flag" => baseline ? "unpowered original" : "supported powered diesel flag 1",
        "unsupported-animation" => "Unsupported raw Classic vehicle payload: anim.kin",
        "tagged-static" when baseline => "field requires another receiver: animdist",
        "powered" when baseline => "unpowered original",
        "shared-providers" when baseline => "",
        _ => null,
    };
    string? detail = null;
    try
    {
        if (archive)
        {
            using var stream = File.OpenRead(Path.Combine(input, "owners.cdp2"));
            Require(ClassicSourceImports98.TryQueue(state, stream), "raw CDP2 input was unrecognized");
        }
        else
        {
            string root = Path.Combine(input, "owners");
            ClassicSourceImports98.QueueFolder(state, "owners", Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Select(path => (Path.GetRelativePath(root, path), (Func<Stream>)(() => File.OpenRead(path)))));
        }
    }
    catch (InvalidDataException error) { detail = error.Message; }
    string[] queued = Directory.Exists(state) ? Directory.GetFiles(state, "*.tlkuid", SearchOption.AllDirectories) : [];
    if (failure is not null)
    {
        Require(detail?.Contains(failure, StringComparison.Ordinal) == true && queued.Length == 0, $"{test.Name}/{transport}: {detail}");
        results.Add(new { name = test.Name, transport, detail, queued = 0 });
        continue;
    }
    Require(detail is null && queued.Length == 1, $"{test.Name}/{transport}: {detail}");
    string host = Path.Combine(fixture, test.Value.GetProperty("host").GetString()!);
    var expected = test.Value.GetProperty("owners").EnumerateObject().ToArray();
    var observed = new List<object>();
    using (var zip = ZipFile.OpenRead(queued.Single()))
    {
        Require(zip.Entries.Count(entry => entry.Name == "vehicle.json") == expected.Length, "Unexpected number of prepared vehicles");
        foreach (var row in expected)
            ComparePortable(zip, row.Name, host, row.Value.GetProperty("powered").GetBoolean(), test.Value.GetProperty("tagged").GetBoolean());
    }
    for (int restart = 0; restart < 2; restart++)
    {
        startup.Invoke(null, [assets, state]);
        string[] keys = ImportedContentInventory98.Read(assets, state).Rows.Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
        Require(keys.SequenceEqual(expected.Select(row => row.Name).Order(StringComparer.Ordinal)), "Startup/restart includes the wrong vehicle identities");
    }
    foreach (var row in expected)
    {
        string leaf = row.Name.Replace(':', '-');
        string[] candidates = Directory.GetFiles(Path.Combine(state, "local", "vehicles"), "vehicle.json", SearchOption.AllDirectories);
        string actual = candidates.Select(path => Path.GetDirectoryName(path)!).Single(path => Path.GetFileName(path) == leaf);
        var (model, nativePrototype) = ReadVehicle(actual);
        var (reference, hostPrototype) = ReadVehicle(Path.Combine(host, "vehicles", leaf));
        var spec = model.Spec;
        bool powered = row.Value.GetProperty("powered").GetBoolean();
        Require(spec.Powered == powered && spec.MassKg == row.Value.GetProperty("mass").GetSingle() &&
            reference.Spec.Powered == spec.Powered && nativePrototype.NativeBytes.AsSpan().SequenceEqual(hostPrototype.NativeBytes),
            "Normal receiver disagrees with the authored mass, power or host native placement bytes");
        var loaded = spec.Engine ?? throw new InvalidDataException("Normal receiver has no Engine.");
        Require(loaded.Sha256 == Digest(File.ReadAllBytes(Path.Combine(actual, "original", "engine", "config.chump"))) &&
            loaded.Kuid == engine[..engine.LastIndexOf(':')], "Normal receiver bound the wrong exact Engine");
        foreach (var field in physics.EnumerateObject().Where(field => !field.Name.EndsWith("Midpoint", StringComparison.Ordinal)))
            Require(Convert.ToSingle(loaded.GetType().GetProperty(field.Name, AnyInstance)!.GetValue(loaded)) == field.Value.GetSingle(),
                "Engine scalar differs from its authored value: " + field.Name);
        float traction = NativeForceTable.Sample(loaded.ThrottlePower, 10f, 8f);
        float brake = NativeForceTable.Sample(loaded.DynamicBrake, 10f, 8f);
        Require(traction == physics.GetProperty("Notch8Midpoint").GetSingle() &&
            brake == physics.GetProperty("DynamicBrakeMidpoint").GetSingle(), "Native notch-8 force sample differs");
        observed.Add(new { kuid = row.Name, powered, traction, brake, nativeSha256 = Digest(nativePrototype.NativeBytes) });
    }
    results.Add(new { name = test.Name, transport, admitted = observed });
}

string runtime = typeof(AssetLoader).Assembly.Location;
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, cases = results.Count, baseline, runtime, runtimeSha256 = Digest(File.ReadAllBytes(runtime)),
    producer = typeof(ClassicSourceImports98).Assembly.Location, results,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {results.Count} raw Classic diesel and static bogey cases");

void ComparePortable(ZipArchive package, string kuid, string host, bool powered, bool tagged)
{
    string relative = "vehicles/" + kuid.Replace(':', '-');
    string expectedFolder = Path.Combine(host, relative);
    byte[] Read(string member)
    {
        using var part = package.GetEntry(relative + "/" + member)!.Open();
        using var data = new MemoryStream();
        part.CopyTo(data);
        return data.ToArray();
    }
    using var manifest = JsonDocument.Parse(Read("vehicle.json"));
    using var reference = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(expectedFolder, "vehicle.json")));
    var actual = manifest.RootElement;
    var expected = reference.RootElement;
    foreach (string field in new[] { "kuid", "powered", "engineProvider", "engineConfigSha256", "enginespec", "nativePlacement", "meshesSha256" })
        Require(Optional(actual, expected, field), "Portable field differs from host: " + field);
    Require(actual.TryGetProperty("powered", out _) == powered && !actual.TryGetProperty("donor", out _),
        "Incorrect powered marker or inherited donor");
    var trucks = actual.GetProperty("bogeys").EnumerateArray().ToArray();
    Require(trucks.Length == 2, "Expected two mounted static bogeys");
    for (int i = 0; i < trucks.Length; i++)
    {
        Require(Key(trucks[i].GetProperty("source")) == bogeys[i] && Key(trucks[i].GetProperty("requested")) == bogeys[i] &&
            trucks[i].GetProperty("animation").ValueKind == JsonValueKind.Null &&
            trucks[i].GetProperty("directDrive").GetInt32() == (tagged && i == 1 ? 1 : 0) &&
            trucks[i].GetProperty("animationDistanceM").GetSingle() == 0, "Static source bogey projection differs");
        foreach (string field in new[] { "sourceMeshSha256", "groundTrainz", "attachmentGl", "orientationTrainz" })
            Require(Optional(trucks[i], expected.GetProperty("bogeys")[i], field), "Authored static bogey field differs: " + field);
    }
    Require(Read("meshes.bin").AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(expectedFolder, "meshes.bin"))), "Host geometry bytes differ");
    foreach (string path in Directory.GetFiles(Path.Combine(expectedFolder, "original"), "*", SearchOption.AllDirectories))
        Require(Read(Path.GetRelativePath(expectedFolder, path).Replace('\\', '/')).AsSpan().SequenceEqual(File.ReadAllBytes(path)),
            "Original vehicle member differs from the host source");
}

(QuickDriveVehicleTemplate, NativeTrainStockSource93) ReadVehicle(string folder)
{
    var vehicle = ((IEnumerable)loadVehicle.Invoke(null, [null, assets, new List<MeshData>(), new List<MaterialData>(),
        new Dictionary<string, TextureImage>(StringComparer.Ordinal), folder])!).Cast<object>().Single();
    object Get(string property) => vehicle.GetType().GetProperty(property, AnyInstance)!.GetValue(vehicle)!;
    return ((QuickDriveVehicleTemplate)Get("Template"), (NativeTrainStockSource93)Get("Donor"));
}

static bool Optional(JsonElement a, JsonElement b, string field) =>
    a.TryGetProperty(field, out var left) == b.TryGetProperty(field, out var right) &&
    (left.ValueKind == JsonValueKind.Undefined || Same(left, right));
static bool Same(JsonElement a, JsonElement b) => a.ValueKind == b.ValueKind && a.ValueKind switch
{
    JsonValueKind.Number => a.GetSingle() == b.GetSingle(),
    JsonValueKind.Array => a.GetArrayLength() == b.GetArrayLength() && a.EnumerateArray().Zip(b.EnumerateArray())
        .All(pair => Same(pair.First, pair.Second)),
    _ => a.GetRawText() == b.GetRawText(),
};
static string Key(JsonElement key) => string.Join(':', key.EnumerateArray().Select(value => value.GetInt64()));
static string Digest(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
