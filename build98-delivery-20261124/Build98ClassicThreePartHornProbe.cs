using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;

string assets = args[0], fixture = args[1], output = args[2];
AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", Environment.GetEnvironmentVariable("BUILD93_PAYLOAD") + Path.DirectorySeparatorChar);
bool baseline = args.Contains("--baseline");
const BindingFlags instance = BindingFlags.Instance | BindingFlags.NonPublic;
const BindingFlags statics = BindingFlags.Static | BindingFlags.NonPublic;
using var input = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
string vehicle = input.RootElement.GetProperty("vehicle").GetString()!;
string key = vehicle[..vehicle.LastIndexOf(':')], leaf = vehicle.Replace(':', '-');
string provider = input.RootElement.GetProperty("provider").GetString()!;
string host = Path.Combine(fixture, "host", "vehicles", leaf);
using var expected = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(host, "vehicle.json")));
var checks = new List<string>();
TrainPhysicsCatalog.Load(assets);
foreach (string form in new[] { "folder", "cdp2" })
{
    string state = Path.Combine(output, form);
    string userData = Path.Combine(state, "UserData");
    string owners = Path.Combine(fixture, "owners");
    try
    {
        if (form == "folder")
            ClassicSourceImports98.QueueFolder(userData, "owners", Directory.EnumerateFiles(owners, "*", SearchOption.AllDirectories)
                .Select(file => (Path.GetRelativePath(owners, file), (Func<Stream>)(() => File.OpenRead(file)))));
        else
        {
            using var source = File.OpenRead(Path.Combine(fixture, "owners.cdp2"));
            Check(ClassicSourceImports98.TryQueue(userData, source), "source CDP2 was recognized");
        }
    }
    catch (InvalidDataException failure) when (baseline)
    {
        Check(failure.Message.Contains("HornSoundSpec", StringComparison.OrdinalIgnoreCase) ||
            failure.Message.Contains("field requires another receiver: extensions", StringComparison.Ordinal), form + " prior refusal: " + failure.Message);
        continue;
    }
    Check(!baseline, "Old three-part input was expected to refuse.");
    string archive = Directory.EnumerateFiles(userData, "*.tlkuid", SearchOption.AllDirectories).Single();
    using (var zip = ZipFile.OpenRead(archive))
    {
        byte[] Read(string name)
        {
            using var stream = zip.GetEntry($"vehicles/{leaf}/{name}")!.Open();
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            return bytes.ToArray();
        }
        using var actual = JsonDocument.Parse(Read("vehicle.json"));
        Check(JsonNode.DeepEquals(JsonNode.Parse(actual.RootElement.GetProperty("hornSound").GetRawText()),
            JsonNode.Parse(expected.RootElement.GetProperty("hornSound").GetRawText())), form + " matches prepared host descriptor");
        string horn = Path.Combine(host, "original", "hornsound");
        foreach (string file in Directory.EnumerateFiles(horn, "*", SearchOption.AllDirectories))
        {
            string member = Path.GetRelativePath(host, file).Replace('\\', '/');
            Check(Read(member).SequenceEqual(File.ReadAllBytes(file)), form + " retains exact " + member);
        }
    }

    var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", statics)!;
    startup.Invoke(null, [assets, state]);
    startup.Invoke(null, [assets, state]);
    string installed = Directory.EnumerateFiles(Path.Combine(userData, "local", "vehicles"), "vehicle.json", SearchOption.AllDirectories)
        .Select(file => Path.GetDirectoryName(file)!).Single(dir => Path.GetFileName(dir) == leaf);
    var loaded = typeof(AssetLoader).GetMethod("LoadPreparedVehicles98", statics)!.Invoke(null,
        [null, assets, new List<MeshData>(), new List<MaterialData>(), new Dictionary<string, TextureImage>(), installed]);
    using var audio = new AudioEngine(assets);
    var bind = typeof(AudioEngine).GetMethod("BindPreparedVehicleAudio98", instance)!;
    bind.Invoke(audio, [loaded]);
    bind.Invoke(audio, [loaded]);
    string id = audio.ResolveHornForTraincar(key)!;
    var spec = audio.HornSpecFor(id)!;
    string bell = audio.ResolveBellForTraincar83(key)!;
    Check(audio.Enabled && spec is { NativePlayback: "three-part", SourceEntry: "horn/start.wav", NativeQueued: false,
        ReleaseCrossfadeSeconds: 0, Start: not null, Loop: not null, End: not null } && spec.HornsoundKuid == provider &&
        bell is not null && bell != spec.Loop, form + " restart binds distinct imported horn and root bell");
    var samples = (Dictionary<string, byte[]>)typeof(AudioEngine).GetField("_preparedWaves98", instance)!.GetValue(audio)!;
    Check(samples.Count == 4 && new[] { (spec.Start!, "horn/start.wav"), (spec.Loop!, "horn/idle 1.wav"),
        (spec.End!, "horn/stop.wav"), (bell!, "idle 1.wav") }.All(item => samples[item.Item1].SequenceEqual(
        File.ReadAllBytes(Path.Combine(installed, "original", "hornsound", item.Item2)))), form + " only the exact three phases and root bell are bound");
    const string instanceKey = "horn:fixture";
    bool Live(string part, bool loop, bool gain = false) => audio.LiveVoices().Any(voice =>
        voice.Tag == instanceKey + part && voice.IsPlaying && voice.Looping == loop && (!gain || voice.Gain > 0));
    Check(audio.StartHorn(id, Vector3.Zero, instanceKey: instanceKey) && Live(":start", false) && !Live(":loop", true),
        form + " press plays the distinct original nonlooping attack");
    audio.Tick(.61f);
    Check(Live(":loop", true, gain: true) && !Live(":end", false), form + " hold advances to the exact sustain");
    Check(audio.ReleaseHornWithTail(instanceKey) == instanceKey && Live(":end", false), form + " release plays the distinct original stop");
    audio.Tick(.2f);
    Check(Live(":end", false, gain: true) && audio.UpdateHornPosition(instanceKey, new Vector3(4, 0, 2)),
        form + " stop stays active and follows the moving emitter");
    Check(audio.StartHorn(id, new Vector3(4, 0, 2), instanceKey: instanceKey) && Live(":end", false) && !Live(":start", false),
        form + " retrigger keeps the same native falling phase until it reaches notch zero");
    audio.Tick(.22f);
    audio.Tick(.02f);
    Check(Live(":start", false), form + " queued re-press starts after reaching notch zero");
    Check(audio.ReleaseHornWithTail(instanceKey) == instanceKey && Live(":end", false),
        form + " short tap enters the original reversed-down phase");
    for (int frame = 0; frame < 10; frame++) audio.Tick(.25f);
    Check(!audio.HornPlaybackActive(instanceKey), form + " a released horn's natural tail retires");
    Check(audio.StartHorn(id, instanceKey: instanceKey), form + " a fully released horn starts again");
    audio.ReleaseHorn(instanceKey, immediate: true);
    Check(!audio.HornPlaybackActive(instanceKey) && !audio.LiveVoices().Any(voice => voice.Tag?.StartsWith(instanceKey) == true),
        form + " forced teardown clears attack, sustain, stop and retiring voices");
    Check(audio.PlayHornBlast(id, seconds: .8f) && audio.LiveVoices().Any(voice =>
        voice.Tag == "horn:blast:1:start"), form + " timed blast uses the same authored attack");
    audio.Tick(.62f);
    Check(audio.LiveVoices().Any(voice => voice.Tag == "horn:blast:1:loop" && voice.Looping), form + " timed blast sustains");
    audio.Tick(.2f);
    Check(audio.LiveVoices().Any(voice => voice.Tag == "horn:blast:1:end" && !voice.Looping), form + " timed blast expires into the authored stop");
}

if (!baseline)
{
    string incomplete = Path.Combine(output, "incomplete");
    string owners = Path.Combine(fixture, "owners");
    try
    {
        var members = Directory.EnumerateFiles(owners, "*", SearchOption.AllDirectories)
            .Where(path => !path.EndsWith(Path.Combine("horn", "stop.wav"), StringComparison.OrdinalIgnoreCase))
            .Select(path => (Path.GetRelativePath(owners, path), (Func<Stream>)(() => File.OpenRead(path))));
        ClassicSourceImports98.QueueFolder(incomplete, "owners", members);
        throw new InvalidOperationException("The missing canonical stop was admitted.");
    }
    catch (InvalidDataException refusal)
    {
        Check(refusal.Message.Contains("missing horn/stop.wav", StringComparison.Ordinal) &&
            (!Directory.Exists(incomplete) || !Directory.EnumerateFiles(incomplete, "*.tlkuid", SearchOption.AllDirectories).Any()),
            "Missing canonical stop refuses the complete source without publishing");
    }
}

static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new { passed = true, baseline, checks,
    dllSha256 = Hash(typeof(AssetLoader).Assembly.Location), fixtureSha256 = Hash(Path.Combine(fixture, "fixture.json")) },
    new JsonSerializerOptions { WriteIndented = true }));

void Check(bool ok, string name)
{
    if (!ok) throw new InvalidDataException(name);
    checks.Add(name);
    Console.WriteLine("PASS " + name);
}
