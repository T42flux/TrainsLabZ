using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTK.Audio.OpenAL;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
const BindingFlags Static = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static;
string fixture = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]), assets = Path.GetFullPath(args[2]);
Environment.SetEnvironmentVariable("ALSOFT_DRIVERS", "null");
AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", Path.GetDirectoryName(assets) + Path.DirectorySeparatorChar);
var assembly = typeof(NativeMemberSteamSound).Assembly;
var bankType = assembly.GetType("TrainzLab.Engine.PreparedSteamRpmAudio98", true)!;
var bankRead = bankType.GetMethod("Read", Static)!;
var stateType = assembly.GetType("TrainzLab.Engine.NativeNumberedSteamSound98", true)!;
var stateUpdate = stateType.GetMethod("Update", Instance)!;
var stateRelease = stateType.GetMethod("ReleaseLoop", Instance)!;
var trigger = typeof(NativeMemberSteamSound).GetMethod("TriggerNumbered98", Instance)!;
var bankProperty = typeof(VehiclePhysicsSpec).GetProperty("NumberedSteamAudio98", Instance)!;
var start = typeof(NativeAudioSeam).GetProperty("StartNumberedSteamVoice98", Instance)!;
var checks = new List<string>();

string sparse = Path.Combine(fixture, "sparse"), old = Path.Combine(fixture, "legacy-default");
var sparseManifest = JsonNode.Parse(File.ReadAllText(Path.Combine(sparse, "vehicle.json")))!.AsObject();
object bank = Read(sparse, sparseManifest, Path.Combine(sparse, "body.chump"))!;
object oldBank = Read(old, JsonNode.Parse(File.ReadAllText(Path.Combine(old, "vehicle.json")))!, Path.Combine(old, "body.chump"))!;
Check(Loops(bank).SequenceEqual(new[] { 30, 35, 75, 300 }) && Count(bank, "Variants") == 3 &&
    Count(bank, "Strokes") == 6 && Samples(bank).Count == 6, "Sparse actual names compact in native order and retain only admitted piston slots");
Check(Count(oldBank, "Strokes") == 2 && Count(oldBank, "Variants") == 4, "Pre-2.8 original default stroke count");
Check(File.Exists(Path.Combine(fixture, "wrong-pcm-rate", "refusal.json")) &&
    !Directory.Exists(Path.Combine(fixture, "wrong-pcm-rate", "original/enginesound")), "Sender refuses mismatched PCM without publishing an audio bank");
Check(Read(sparse, new JsonObject(), Path.Combine(sparse, "body.chump")) is null, "Stock or unqualified data retains its existing sound owner");
Refuse(sparse, sparseManifest, edit => edit["steamRpmAudio"]!["requested"]![2] = 2, "authored provider");
Refuse(sparse, sparseManifest, edit => edit["sources"]!["enginesound"]!["kuid"]![2] = 0, "authored provider");
Refuse(sparse, sparseManifest, edit => edit["sources"]!["enginesound"]!["members"]!["steam_loop_30rpm.wav"]!["sha256"] = new string('0', 64), "differs from its digest");
Refuse(sparse, sparseManifest, edit =>
{
    var members = edit["sources"]!["enginesound"]!["members"]!.AsObject();
    foreach (int rpm in Loops(bank)) members.Remove($"steam_loop_{rpm}rpm.wav");
}, "no supported numbered loops");
try { _ = Read(sparse, sparseManifest, Path.Combine(sparse, "body.chump"), false); throw new Exception("Diesel admitted a steam bank."); }
catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { checks.Add("A nonsteam engine cannot claim the numbered bank"); }

var car = new TrainVehicle { Name = "Synthetic audio owner", Length = 12, Reversed = false };
var events = new List<string>();
var seam = new NativeAudioSeam
{
    ResolveHorn = (_, _) => null,
    StartHorn = (_, _) => { },
    StopHorn = _ => { },
    ClearHornPulse = _ => { },
    SetSteamRate = (_, kind, rate) => events.Add($"rate {kind} {rate}"),
    SetSteamPitch = (_, kind, gain) => events.Add(FormattableString.Invariant($"gain {kind} {gain:F2}")),
    ReleaseSteamVoice = (_, kind, fade) => events.Add(FormattableString.Invariant($"stop {kind} {fade}")),
};
start.SetValue(seam, (Action<TrainVehicle, string, string, float, float, bool, uint, float>)((_, kind, clip, reference, maximum, loop, rate, gain) =>
    events.Add(FormattableString.Invariant($"start {kind} {clip.Split("_196520_3_").Last()} {reference}/{maximum} {loop} {rate} {gain:F2}"))));
object state = State(bank);
List<object> frames = [];
Frame(20f, .01f);
Frame(20f, .25f, "start piston piston_stroke1 50/600 False 22050 0.25", "stop piston -1");
Frame(20f, .5f);
Frame(20f, .75f, "start piston piston_stroke3 50/600 False 22050 0.25", "stop piston -1");
Frame(75f, .8f);
Frame(75f, .01f, "start steam steam_loop_30rpm 30/500 True 22050 0.25");
Frame(75f, .02f, "rate steam 36750", "stop steam 1000", "start steam steam_loop_35rpm 50/600 True 22050 0.35",
    "stop steam 1000", "start steam steam_loop_75rpm 50/600 True 22050 0.35", "gain steam 0.35");
Frame(72f, .03f, "rate steam 14112", "gain steam 0.35");
Frame(71f, .03f, "rate steam 13916", "stop steam 1000", "start steam steam_loop_35rpm 50/600 True 22050 0.35", "gain steam 0.35");
Frame(32f, .03f, "rate steam 13440", "gain steam 0.35");
Frame(31f, .03f, "rate steam 13020", "stop steam 1000", "start steam steam_loop_30rpm 50/600 True 22050 0.35", "gain steam 0.35");
Frame(28f, .04f);
Frame(28f, .3f, "stop steam 0", "start piston piston_stroke1 50/600 False 22050 0.25", "stop piston -1");
Frame(30f, .6f, "start steam steam_loop_30rpm 30/500 True 22050 0.25");
Frame(1200f, .6f, "rate steam 588000", "stop steam 1000", "start steam steam_loop_35rpm 50/600 True 22050 0.35",
    "stop steam 1000", "start steam steam_loop_75rpm 50/600 True 22050 0.35", "stop steam 1000",
    "start steam steam_loop_300rpm 50/600 True 22050 0.35", "gain steam 0.35");
Frame(1600f, .6f, "rate steam 78400", "gain steam 0.35");
stateRelease.Invoke(state, [seam, car, 1000f]);
Check(events.SequenceEqual(new[] { "stop steam 1000" }), "Active release detaches the current loop once");
events.Clear();
Frame(80f, .61f);
state = State(bank);
Frame(80f, .61f, "start steam steam_loop_30rpm 30/500 True 22050 0.25");
float Rpm(float speed, float dist, double angular) => (float)stateType.GetMethod("WheelRpm", Static)!.Invoke(null, [speed, dist, angular])!;
Check(Rpm(-5, 6, 500) == 50 && Rpm(5, 6, -500) == 50 && Math.Abs(Rpm(1, 0, -2 * Math.PI) - 60) < .0001,
    "Reverse and forward wheel speeds agree, with angular fallback for absent circumference");
float Exhaust(float cutoff, double chest, double pressure) => (float)stateType.GetMethod("ExhaustStrength", Static)!.Invoke(null, [cutoff, chest, pressure])!;
Check(Math.Abs(Exhaust(-.5f, 550000, 1000) - .76666667f) < .000001 &&
    Exhaust(0, 550000, 1000) == 0 && Exhaust(1, 2000000, 1000) == 1,
    "Original cutoff, chest pressure and safety-valve strength normalize in both directions and clamp");

var source = JsonNode.Parse(File.ReadAllText(Path.Combine(fixture, "original.json")))!;
object actual = Read(source["source"]!.GetValue<string>(), source, source["body"]!.GetValue<string>())!;
Check((string)Get(actual, "Provider") == "126323:53050:2" && Loops(actual).Length == 14 && Loops(actual)[^1] == 300 &&
    Count(actual, "Strokes") == 4 && Count(actual, "Variants") == 4 && Samples(actual).Count == 18,
    "The retained GS-4 provider resolves all 14 loops and four pistons with its source default counts");
var exactPins = source["sources"]!["enginesound"]!["members"]!;
Check(Samples(actual).All(row => Hash(row.Value) == exactPins[row.Key]!["sha256"]!.GetValue<string>()), "Every admitted GS-4 WAV is byte-identical to the retained provider");

TrainPhysicsCatalog.Load(assets);
var stock = TrainPhysicsCatalog.ResolveTraincar("523:10070", "Big Boy");
var steam = new NativeSteamControlOwner(stock.Engine!, stock.MassKg,
    new NativeSteamRuntimeCatalog(assets).WheelDiameter(stock.Traincar));
var engine = NativeSteamRuntimeCatalog.EngineTuple(stock.Engine!);
var compatible = new TrainVehicle { Name = "Private compatible steam control", Length = 18, Reversed = false, Spec = stock };
bankProperty.SetValue(compatible.Spec, actual);
var wheel = new NativeMemberBogeyList.Item { Name = "Direct wheel", SteamChuff = 1, AnimationDistance = 6,
    Animation = new NativeAnimationState { FrameCount = 60, Fps = 30, Duration = 2 } };
var ignoredWheel = new NativeMemberBogeyList.Item { Name = "Non-driving wheel", AnimationDistance = 0.1f,
    Animation = new NativeAnimationState { FrameCount = 60, Fps = 30, Duration = 2 } };
var bogies = new[] { ignoredWheel, wheel };
var network = new TrackNetwork(new TrackData { Vertices = [0, 0, 0, 100, 0, 0], Edges = [0, 1], Junctions = [] });
using var audio = new AudioEngine(assets);
var bind = typeof(AudioEngine).GetMethod("BindPreparedSteamRpm98", Instance)!;
var bindVehicles = typeof(AudioEngine).GetMethod("BindPreparedVehicleAudio98", Instance)!;
if (args.Length > 3 && args[3] != "-")
{
    object component = typeof(AssetLoader).GetMethod("LoadPreparedClassicSteamComponent98", Static)!
        .Invoke(null, [args[3], assets, new List<MeshData>(), new List<MaterialData>(), new Dictionary<string, TextureImage>()])!;
    var model = (QuickDriveVehicleTemplate)Get(component, "Template");
    var componentBank = bankProperty.GetValue(model.Spec)!;
    Check(model.Kuid == "591356:100076" && model.Spec.Engine?.Kind == "steam-engine" &&
        Loops(componentBank).SequenceEqual(Loops(actual)) && Samples(componentBank).All(row => row.Value.SequenceEqual(Samples(actual)[row.Key])),
        "The shared prepared component loader binds the exact GS-4 locomotive and numbered provider together");
    var list = Array.CreateInstance(component.GetType(), 1);
    list.SetValue(component, 0);
    bindVehicles.Invoke(audio, [list]);
    try
    {
        _ = typeof(AssetLoader).GetMethod("LoadPreparedVehicles98", Static)!.Invoke(null,
            [null, assets, new List<MeshData>(), new List<MaterialData>(), new Dictionary<string, TextureImage>(), args[3]]);
        throw new InvalidDataException("A source component acquired ordinary placement.");
    }
    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException failure &&
        failure.ToString().Contains("Unknown prepared vehicle format for this admission path", StringComparison.Ordinal))
    {
        checks.Add("The same GS-4 component still requires original placement evidence for ordinary intake");
    }
}
else bind.Invoke(audio, [actual]);
bind.Invoke(audio, [actual]);
Check(audio.Enabled && Samples(actual).Count == ((Dictionary<string, byte[]>)Field(audio, "_preparedWaves98")).Count,
    "OpenAL null output binds the exact provider once");
using var production = NativeProductionAudio.Bind(new NativeAudioHost
{
    Engine = audio, CarPosition = _ => Vector3.Zero, ResolveHorn = _ => null, ClearHornPulse = _ => { },
}, new TrainSim(network));
var owner = new NativeMemberSteamSound();
void Step(float speed, float phase, double fuel = 1d, byte active = 1)
{
    wheel.AnimationPhase = phase;
    Check((bool)trigger.Invoke(owner, [active, fuel, speed, engine, bogies, production.Seam, compatible, steam])!,
        FormattableString.Invariant($"Compatible steam input {speed:R} m/s, cycle {phase:R}"));
}
Step(-3, .45f, 0d);
Check(production.SteamStarts == 0, "Fuel gate leaves real voices absent");
Step(-3, 0);
Check(production.SteamStarts == 0, "No native voice before a changed beat");
Step(-3, .45f);
var started = production.SteamPlayingTags83.Single();
Check(production.Reports.Last(report => report.Kind == "steam-start").Detail.Contains("steam_loop_30rpm") &&
    VoiceFloat(started, "_sourceReference") == 30f && VoiceFloat(started, "_sourceMaximum") == 500f &&
    Math.Abs(VoiceFloat(started, "_authoredSourceGain93") -
        Exhaust(steam.Mechanical.Cutoff, steam.Thermal.ChestPressure(), steam.Specification[0x288])) < .00001 &&
    Math.Abs(Pitch(started) - 1f) < .00001, "Real starter binds the numbered PCM at unity OpenAL pitch, source gain and 30/500 distances");
Step(-3.5f, .46f);
var second = production.SteamPlayingTags83.Single();
Check(second != started && !audio.IsPlaying(started) && VoiceFloat(second, "_sourceReference") == 50f &&
    VoiceFloat(second, "_sourceMaximum") == 600f && production.Reports.Last(report => report.Kind == "steam-start").Detail.Contains("steam_loop_35rpm"),
    "At 35 RPM the real backend detaches 30 and owns the correct 35 RPM replacement");
Step(-3.5f, .47f);
float expectedPitch = (float)(engine.F1f8 * engine.F1fc - engine.F200) / 4f;
Check(production.SteamPlayingTags83.Single() == second && Math.Abs(Pitch(second) - expectedPitch) < .0001,
    "Repeated speed updates retune the same real loop with the engine-to-sample stroke ratio");
owner.ReleaseLoop(production.Seam, compatible);
Check(production.SteamPlayingTags83.Count == 0 && production.Reports.Last().Detail.Contains("fade 1000 ms"), "Real owner detaches on release with native fade");
production.Dispose();
Check(production.SteamPlayingTags83.Count == 0, "Native audio teardown retires test-owned playback");
bankProperty.SetValue(compatible.Spec, null);
Check(!(bool)trigger.Invoke(new NativeMemberSteamSound(), [(byte)1, 1d, 0f, engine, bogies, production.Seam, compatible, steam])!,
    "Unqualified production steam still falls through to the existing owner");
Check(production.Seam.ResolveSteamClip!(compatible, "steam_loop.wav") == "eng_pb15_steam_loop" &&
    production.Seam.ResolveSteamClip(compatible, "smoke_stack_hiss.wav") == "eng_pb15_smoke_stack_hiss",
    "The stock Big Boy still resolves its legacy PB15 steam and smoke clips");
if (args.Length > 4 && args[4] != "-")
{
    object list = typeof(AssetLoader).GetMethod("LoadPreparedVehicles98", Static)!.Invoke(null,
        [null, assets, new List<MeshData>(), new List<MaterialData>(), new Dictionary<string, TextureImage>(), args[4]])!;
    bindVehicles.Invoke(audio, [list]);
    var row = ((System.Collections.IEnumerable)list).Cast<object>().Single();
    var model = (QuickDriveVehicleTemplate)Get(row, "Template");
    var legacy = new TrainVehicle { Name = model.Kuid, Length = 10, Reversed = false, Spec = model.Spec };
    Check(bankProperty.GetValue(model.Spec) is null && audio.ResolveEngineTagForTraincar(model.Kuid) == "pb15" &&
        production.Seam.ResolveSteamClip(legacy, "steam_loop.wav") == "eng_pb15_steam_loop" &&
        audio.ResolveHornForTraincar(model.Kuid) == "local_horn_44700_8442",
        "The original Garratt keeps PB15 steam and its existing two-part whistle");
}
if (args.Length > 5 && args[5] != "-")
{
    string folder = Path.Combine(args[5], "sessions/steaming-chips/c41");
    var assetLoader = typeof(AssetLoader);
    byte[] manifest = File.ReadAllBytes(Path.Combine(folder, "donors.json"));
    Check(Hash(manifest) == (string)assetLoader.GetField("HighlandC41DonorSha98", Static)!.GetRawConstantValue()!,
        "The C-41 legacy control uses its current pinned source descriptor");
    using var parsed = JsonDocument.Parse(manifest);
    var type = assembly.GetType("TrainzLab.Engine.PreparedHighlandC41Audio98", true)!;
    object sourceAudio = type.GetMethod("Read", Static)!.Invoke(null, [folder, parsed.RootElement.GetProperty("audio")])!;
    typeof(AudioEngine).GetMethod("BindPreparedHighlandC41Audio98", Instance)!.Invoke(audio, [sourceAudio]);
    var legacy = new TrainVehicle { Name = "C-41 audio control", Length = 10, Reversed = false,
        Spec = new VehiclePhysicsSpec { Name = "Original Highland C-41", Traincar = "43955:10150", Source = "test audio control" } };
    Check(bankProperty.GetValue(legacy.Spec) is null && audio.ResolveEngineTagForTraincar(legacy.Spec.Traincar) == "highland_c41" &&
        production.Seam.ResolveSteamClip(legacy, "piston_stroke4.wav") == "eng_highland_c41_piston_stroke4" &&
        production.Seam.ResolveSteamClip(legacy, "smoke_stack_hiss.wav") == "eng_highland_c41_smoke_stack_hiss",
        "The C-41 retains its separately prepared sound provider and original clip IDs");
}

Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, checks, frames, runtime = assembly.Location, runtimeSha256 = Hash(File.ReadAllBytes(assembly.Location)),
    bank = new { provider = Get(actual, "Provider"), loops = Loops(actual), wavs = Samples(actual).Count },
    scope = "Independent source and RPM boundaries; retained GS-4 PCM with a compatible stock steam control and OpenAL null output."
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {checks.Count} assertions including {frames.Count} exact original branch frames");

void Frame(float rpm, float phase, params string[] expected)
{
    stateUpdate.Invoke(state, [rpm, phase, 4, .25f, seam, car]);
    Check(events.SequenceEqual(expected), FormattableString.Invariant($"Wheel {rpm} RPM cycle {phase}: expected [{string.Join(", ", expected)}], got [{string.Join(", ", events)}]"));
    frames.Add(new { rpm, phase, events = events.ToArray() });
    events.Clear();
}
object? Read(string folder, JsonNode manifest, string body, bool steamEngine = true)
{
    using var parsed = JsonDocument.Parse(manifest.ToJsonString());
    return bankRead.Invoke(null, [folder, parsed.RootElement, new SurveyorNativeConfig(File.ReadAllBytes(body)), steamEngine]);
}
void Refuse(string folder, JsonObject manifest, Action<JsonObject> change, string diagnostic)
{
    var altered = manifest.DeepClone().AsObject();
    change(altered);
    try { _ = Read(folder, altered, Path.Combine(folder, "body.chump")); }
    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException ex &&
        ex.Message.Contains(diagnostic, StringComparison.OrdinalIgnoreCase)) { checks.Add("Refused: " + diagnostic); return; }
    throw new Exception("Accepted or misdiagnosed altered provider: " + diagnostic);
}
object State(object spec) => Activator.CreateInstance(stateType, Instance, null, [spec], null)!;
int[] Loops(object owner) => (int[])Get(owner, "Loops");
int Count(object owner, string name) => (int)Get(owner, name);
IReadOnlyDictionary<string, byte[]> Samples(object owner) => (IReadOnlyDictionary<string, byte[]>)Get(owner, "Samples");
object Get(object owner, string name) => owner.GetType().GetProperty(name, Instance)!.GetValue(owner)!;
object Field(object owner, string name) => owner.GetType().GetField(name, Instance)!.GetValue(owner)!;
int Channel(string tag) => Array.IndexOf((string?[])Field(audio, "_sourceTag"), tag);
float VoiceFloat(string tag, string field) => ((float[])Field(audio, field))[Channel(tag)];
float Pitch(string tag)
{
    AL.GetSource(((int[])Field(audio, "_sources"))[Channel(tag)], ALSourcef.Pitch, out float pitch);
    return pitch;
}
void Check(bool passed, string description)
{
    if (!passed) throw new InvalidDataException(description);
    checks.Add(description);
}
static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
