using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

string fixture = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]), assets = Path.GetFullPath(args[2]);
bool baseline = args.Contains("--baseline");
Directory.CreateDirectory(output);
Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", "null");
AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", Path.GetDirectoryName(assets) + Path.DirectorySeparatorChar);
const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", PrivateStatic)!;
var loadVehicle = typeof(AssetLoader).GetMethod("LoadPreparedVehicles98", PrivateStatic)!;
var bind = typeof(AudioEngine).GetMethod("BindPreparedVehicleAudio98", Instance)!;
using var source = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
var cases = source.RootElement.GetProperty("cases");
var diesel = source.RootElement.GetProperty("diesel").GetString()!;
var passive = source.RootElement.GetProperty("passive").GetString()!;
var dieselKey = BaseKey(diesel);
var passiveKey = BaseKey(passive);
var leaf = diesel.Replace(':', '-');
var results = new List<object>();
TrainPhysicsCatalog.Load(assets);
foreach (var test in cases.EnumerateObject())
foreach (bool archive in new[] { false, true })
{
    string transport = archive ? "cdp2" : "folder";
    string input = Path.Combine(fixture, test.Name);
    string state = Path.Combine(output, test.Name + "-" + transport, "UserData");
    var error = test.Value.GetProperty("error");
    string? detail = null;
    try
    {
        if (archive)
        {
            using var stream = File.OpenRead(Path.Combine(input, "owners.cdp2"));
            Require(ClassicSourceImports98.TryQueue(state, stream), "CDP2 was unrecognized.");
        }
        else
        {
            string root = Path.Combine(input, "owners");
            ClassicSourceImports98.QueueFolder(state, "owners", Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Select(path => (Path.GetRelativePath(root, path), (Func<Stream>)(() => File.OpenRead(path)))));
        }
    }
    catch (InvalidDataException ex) { detail = ex.Message; }
    string[] queued = Directory.Exists(state) ? Directory.GetFiles(state, "*.tlkuid", SearchOption.AllDirectories) : [];
    if (baseline || error.ValueKind != JsonValueKind.Null)
    {
        Require(queued.Length == 0 && detail is not null && (baseline ?
            detail.Contains("field requires another receiver: enginesound", StringComparison.Ordinal) ||
            detail.Contains("field requires another receiver: hornsound", StringComparison.Ordinal) :
            error.EnumerateArray().All(item => detail.Contains(item.GetString()!, StringComparison.Ordinal))),
            $"{test.Name}/{transport}: {detail}");
        results.Add(new { name = test.Name, transport, detail, queued = 0 });
        continue;
    }
    Require(detail is null && queued.Length == 1, $"{test.Name}/{transport}: {detail}");
    string host = Path.Combine(fixture, test.Value.GetProperty("host").GetString()!, "vehicles", leaf);
    using var portable = ZipFile.OpenRead(queued.Single());
    using var reference = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(host, "vehicle.json")));
    using var actual = JsonDocument.Parse(ReadPortable("vehicle.json"));
    foreach (string name in new[] { "engineSound", "hornSound" })
    {
        Require(actual.RootElement.TryGetProperty(name, out var row) == reference.RootElement.TryGetProperty(name, out var expected) &&
            (row.ValueKind == JsonValueKind.Undefined || JsonNode.DeepEquals(JsonNode.Parse(row.GetRawText()), JsonNode.Parse(expected.GetRawText()))),
            "Prepared audio descriptor differs from the host: " + name);
    }
    var exactAudioMembers = new Dictionary<string, byte[]>(StringComparer.Ordinal);
    foreach (string role in new[] { "enginesound", "hornsound" })
    {
        string directory = Path.Combine(host, "original", role);
        if (!Directory.Exists(directory)) continue;
        foreach (string file in Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories))
        {
            string member = Path.GetRelativePath(host, file).Replace('\\', '/');
            byte[] original = ReadPortable(member);
            Require(original.AsSpan().SequenceEqual(File.ReadAllBytes(file)), "Original audio payload differs from host: " + member);
            exactAudioMembers.Add(member, original);
        }
    }
    Require(portable.Entries.Count(entry => entry.FullName.StartsWith($"vehicles/{leaf}/original/enginesound/", StringComparison.Ordinal) ||
        entry.FullName.StartsWith($"vehicles/{leaf}/original/hornsound/", StringComparison.Ordinal)) == exactAudioMembers.Count,
        "The managed package contains an unexpected raw audio member.");
    portable.Dispose();
    for (int phase = 0; phase < 2; phase++)
    {
        startup.Invoke(null, [assets, state]);
        var keys = ImportedContentInventory98.Read(assets, state).Rows.Select(row => row.Kuid).ToHashSet(StringComparer.Ordinal);
        Require(keys.SetEquals([diesel, passive]), "Dependency assets entered the palette or the vehicles failed startup/restart.");
    }

    string installed = Installed(leaf);
    var prepared = Load(installed);
    var hostVehicle = Load(host);
    var model = ReadVehicle(prepared);
    var referenceModel = ReadVehicle(hostVehicle);
    Require(model.Template.Spec.Powered && model.Donor.NativeBytes.AsSpan().SequenceEqual(referenceModel.Donor.NativeBytes),
        "Native powered placement differs from the host package.");
    string? engineKey = test.Value.GetProperty("engineAudio").GetString();
    string? hornKey = test.Value.GetProperty("hornAudio").GetString();
    bool twoPart = test.Value.GetProperty("twoPart").GetBoolean();
    var body = new SurveyorNativeConfig(File.ReadAllBytes(Path.Combine(installed, "original", "body", "config.chump")));
    var engine = PreparedDieselAudio98.Read(installed, actual.RootElement, body, dieselKey);
    var horn = PreparedHornAudio98.Read(installed, actual.RootElement, body, dieselKey);
    Require((engineKey is null ? engine is null : engine?.Profile is { Style: 0, IsRamping: true, IsFading: true, Speedup: 1.25f } &&
        engine.Profile.Kuid == engineKey && engine.Samples.Count == 24) &&
        (hornKey is null ? horn is null : horn?.SourceKey == hornKey && horn.TwoPart == twoPart),
        "Authored provider or runtime phase policy differs.");

    using var audio = new AudioEngine(assets);
    bind.Invoke(audio, [prepared]);
    bind.Invoke(audio, [Load(Installed(passive.Replace(':', '-')))]);
    bind.Invoke(audio, [prepared]);
    var waves = (Dictionary<string, byte[]>)typeof(AudioEngine).GetField("_preparedWaves98", Instance)!.GetValue(audio)!;
    Require(audio.ResolveEngineTagForTraincar(passiveKey) is null && audio.ResolveHornForTraincar(passiveKey) is null &&
        audio.ResolveBellForTraincar83(passiveKey) is null, "The passive neighbor acquired an unrelated audio provider.");
    Require(audio.ResolveEngineTagForTraincar(dieselKey) == engine?.EngineTag &&
        audio.ResolveHornForTraincar(dieselKey) == horn?.HornId &&
        audio.ResolveBellForTraincar83(dieselKey) == (twoPart ? horn?.Voice("bell") : null),
        "Audio engine resolved an incorrect provider, horn or bell.");
    string[] activeRoles = twoPart ? ["start", "loop", "bell"] : ["main"];
    int activeCount = (engine?.Samples.Count ?? 0) + (horn is null ? 0 : activeRoles.Length);
    Require(waves.Count == activeCount, "Repeat binding or inactive sound phases altered the prepared clips.");
    if (engine is not null)
        foreach (var (name, bytes) in engine.Samples) Require(waves[engine.Voice(name)].SequenceEqual(bytes), "Engine sample bytes changed: " + name);
    if (horn is not null)
        foreach (string name in activeRoles) Require(waves[horn.Voice(name)].SequenceEqual(horn.Samples[name]), "Horn sample bytes changed: " + name);
    results.Add(new { name = test.Name, transport, engineKey, hornKey, twoPart, originalMembers = exactAudioMembers.Count,
        activeCount, nativeSha256 = Digest(model.Donor.NativeBytes) });

    byte[] ReadPortable(string file)
    {
        using var stream = portable.GetEntry($"vehicles/{leaf}/{file}")!.Open();
        using var data = new MemoryStream();
        stream.CopyTo(data);
        return data.ToArray();
    }

    string Installed(string key) => Directory.EnumerateFiles(Path.Combine(state, "local", "vehicles"), "vehicle.json", SearchOption.AllDirectories)
        .Select(file => Path.GetDirectoryName(file)!).Single(dir => Path.GetFileName(dir) == key);
}

string runtime = typeof(AssetLoader).Assembly.Location;
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, baseline, cases = results.Count, runtime, runtimeSha256 = Digest(File.ReadAllBytes(runtime)),
    producer = typeof(ClassicSourceImports98).Assembly.Location, audioReader = typeof(PreparedDieselAudio98).Assembly.Location, results,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {results.Count} raw Classic diesel audio transport cases");

object Load(string folder) => loadVehicle.Invoke(null, [null, assets, new List<MeshData>(), new List<MaterialData>(),
    new Dictionary<string, TextureImage>(StringComparer.Ordinal), folder])!;

(QuickDriveVehicleTemplate Template, NativeTrainStockSource93 Donor) ReadVehicle(object loaded)
{
    var value = ((IEnumerable)loaded).Cast<object>().Single();
    object Get(string property) => value.GetType().GetProperty(property, Instance)!.GetValue(value)!;
    return ((QuickDriveVehicleTemplate)Get("Template"), (NativeTrainStockSource93)Get("Donor"));
}

static string BaseKey(string key) => key[..key.LastIndexOf(':')];
static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
