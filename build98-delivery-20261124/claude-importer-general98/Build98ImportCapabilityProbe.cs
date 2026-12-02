// Claude, 2 Dec 2026: runs the game's own Classic CDP intake (ClassicSourceImports98.TryQueue, the Windows inbox and
// Android picker path) over real downloaded CDPs, then the normal startup admission and local add-on loader
// (AssetLoader.LoadLocalAddons98, reached by reflection because it is private), and records per case the prepared
// night parts and SoundScript groups, whether the loader bound the night owner and the sound definition, or the
// refusal. Inputs: B98_IMPORT_CASES (cdps.json: case, asset, path) and B98_IMPORT_ASSETS (the stage's TrainzResources);
// output folder B98_IMPORT_OUT. The Python side (probe_inputs.py) records the Windows host's own conversion.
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
using TrainzLab.Engine.Surveyor.Native;

string casesPath = Environment.GetEnvironmentVariable("B98_IMPORT_CASES")!;
string output = Environment.GetEnvironmentVariable("B98_IMPORT_OUT")!;
string assets = Environment.GetEnvironmentVariable("B98_IMPORT_ASSETS")!;
Directory.CreateDirectory(output);
var loader = typeof(AssetLoader).GetMethod("LoadLocalAddons98", BindingFlags.NonPublic | BindingFlags.Static)
    ?? throw new MissingMethodException("AssetLoader.LoadLocalAddons98");
using var cases = JsonDocument.Parse(File.ReadAllBytes(casesPath));
var results = new JsonArray();
foreach (var item in cases.RootElement.EnumerateArray())
{
    string name = item.GetProperty("case").GetString()!, asset = item.GetProperty("asset").GetString()!;
    string path = item.GetProperty("path").GetString()!;
    var parts = asset.Split(':').Select(int.Parse).ToArray();
    var row = new JsonObject { ["case"] = name, ["asset"] = asset };
    string state = Path.Combine(output, "state", string.Join('-', parts.Select(part => part.ToString())), "UserData");
    if (Directory.Exists(state)) Directory.Delete(state, recursive: true);
    Directory.CreateDirectory(state);
    try
    {
        using (var input = File.OpenRead(path))
            if (!ClassicSourceImports98.TryQueue(state, input))
                throw new InvalidDataException("not an ACS$ source");
        string queued = Directory.GetFiles(Path.Combine(state, "editing", "kuid-inbox"), "*.tlkuid").Single();
        using (var archive = ZipFile.OpenRead(queued))
            Prepared(archive, parts, row);
        row["result"] = "prepared";
    }
    catch (Exception error) when (error is InvalidDataException or NotSupportedException or IOException)
    {
        row["result"] = "refused";
        row["reason"] = error.Message;
    }
    if (row["result"]!.GetValue<string>() == "prepared")
        Loaded(row, parts, state);
    Console.WriteLine(row.ToJsonString());
    results.Add(row);
}
// The staged runtime has no reflection serializer, so write through a writer without serializer options.
using (var file = File.Create(Path.Combine(output, "ingame.json")))
using (var writer = new Utf8JsonWriter(file, new JsonWriterOptions { Indented = true }))
    results.WriteTo(writer);

// What the intake wrote: the case asset's descriptor in the queued package and its retained sample members.
static void Prepared(ZipArchive archive, int[] parts, JsonObject row)
{
    using var manifest = JsonDocument.Parse(Member(archive, "package.json"));
    var entry = manifest.RootElement.GetProperty("assets").EnumerateArray().FirstOrDefault(a =>
        a.GetProperty("user").GetInt32() == parts[0] && a.GetProperty("content").GetInt32() == parts[1]);
    if (entry.ValueKind != JsonValueKind.Object) throw new InvalidDataException("case asset absent from the prepared package");
    string target = entry.GetProperty("converted").GetString()!, folder = entry.GetProperty("folder").GetString()!;
    using var descriptor = JsonDocument.Parse(Member(archive, target + "/asset.json"));
    var body = descriptor.RootElement;
    row["kind"] = body.GetProperty("kind").GetString();
    if (body.TryGetProperty("nightMeshes", out var night))
    {
        row["nightMode"] = body.GetProperty("nightMode").GetString();
        row["nightMeshes"] = night.GetArrayLength();
    }
    if (!body.TryGetProperty("sound", out var sound)) return;
    var groups = new JsonObject();
    foreach (var group in sound.GetProperty("groups").EnumerateObject())
        groups[group.Name] = new JsonArray(group.Value.GetProperty("samples").EnumerateArray()
            .Select(sample => (JsonNode?)sample.GetString()).ToArray());
    row["sound"] = groups;
    row["missing"] = new JsonArray(sound.GetProperty("missingSamples").EnumerateArray()
        .Select(sample => (JsonNode?)sample.GetProperty("sample").GetString()).ToArray());
    // Every file row must name a retained original member with the recorded digest (the runtime reads it).
    var files = new JsonArray();
    foreach (var file in sound.GetProperty("files").EnumerateObject())
    {
        var source = file.Value.GetProperty("source");
        byte[] bytes = Member(archive, folder + "/" + source.GetProperty("member").GetString());
        if (Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() != source.GetProperty("sha256").GetString())
            throw new InvalidDataException("retained sample digest differs: " + file.Name);
        files.Add(file.Name);
    }
    row["files"] = files;
}

// The normal startup admission and loader over the same UserData: did the scenery, its night owner and its
// SoundScript bind, and does every bound sample still read back with its digest?
void Loaded(JsonObject row, int[] parts, string state)
{
    var parameters = loader.GetParameters();
    var arguments = parameters.Select(parameter => parameter.Name switch
    {
        "assets" => (object?)assets,
        "stateDir" => state,
        "ground" => null,
        _ => Activator.CreateInstance(parameter.ParameterType),
    }).ToArray();
    object loaded = loader.Invoke(null, arguments)!;
    object Field(string field) => loaded.GetType().GetField(field, BindingFlags.NonPublic | BindingFlags.Public |
        BindingFlags.Instance)?.GetValue(loaded) ?? throw new MissingFieldException(field);
    var scenery = (IDictionary)Field("Scenery");
    var key = scenery.Keys.Cast<SurveyorNativeKuid>().Where(kuid => kuid.User == parts[0] && kuid.Content == parts[1])
        .Cast<SurveyorNativeKuid?>().FirstOrDefault();
    row["loaded"] = key is not null;
    row["loadedNight"] = key is { } night && ((IDictionary)Field("NightScenery98")).Contains(night);
    var sounds = (IDictionary)Field("Sounds98");
    if (sounds[$"{parts[0]}:{parts[1]}"] is { } sound)
    {
        var samples = new JsonArray();
        foreach (object sample in (IEnumerable)sound.GetType().GetProperty("Samples")!.GetValue(sound)!)
        {
            var type = sample.GetType();
            string sampleName = (string)type.GetField("Item1")!.GetValue(sample)!;
            string file = (string)type.GetField("Item2")!.GetValue(sample)!;
            string sha = (string)type.GetField("Item3")!.GetValue(sample)!;
            bool intact = File.Exists(file) &&
                Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant() == sha;
            samples.Add(new JsonObject { ["sample"] = sampleName, ["intact"] = intact });
        }
        row["loadedSound"] = samples;
    }
    row["failures"] = new JsonArray(((IEnumerable)Field("Failures")).Cast<object>()
        .Select(failure => (JsonNode?)(string)failure.GetType().GetField("Item2")!.GetValue(failure)!).ToArray());
    row["inboxLeft"] = Directory.Exists(Path.Combine(state, "editing", "kuid-inbox")) ?
        Directory.GetFiles(Path.Combine(state, "editing", "kuid-inbox"), "*.tlkuid").Length : 0;
}

static byte[] Member(ZipArchive archive, string name)
{
    var entry = archive.GetEntry(name) ?? throw new InvalidDataException("missing package member " + name);
    using var source = entry.Open();
    using var bytes = new MemoryStream();
    source.CopyTo(bytes);
    return bytes.ToArray();
}
