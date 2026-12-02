using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

string fixture = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]), assets = Path.GetFullPath(args[2]);
bool baseline = args.Contains("--baseline");
bool receiverIncludesReversal = args.Contains("--receiver-includes-reversal");
Directory.CreateDirectory(output);
using var specification = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
string wagon = specification.RootElement.GetProperty("wagon").GetString()!;
string leaf = wagon.Replace(':', '-');
const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", PrivateStatic)!;
var loader = typeof(AssetLoader).GetMethod("LoadPreparedVehicles98", PrivateStatic)!;
var include = typeof(VehicleAnimationCatalogue).GetMethod("IncludePrepared98", PrivateStatic)!;
var results = new List<object>();
TrainPhysicsCatalog.Load(assets);

foreach (var test in specification.RootElement.GetProperty("cases").EnumerateObject())
foreach (bool archive in new[] { false, true })
{
    string name = test.Name, transport = archive ? "cdp2" : "folder";
    string input = Path.Combine(fixture, name), folder = Path.Combine(input, "owners"), card = Path.Combine(input, "owners.cdp2");
    string state = Path.Combine(output, name + "-" + transport, "UserData");
    var originals = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Append(card)
        .ToDictionary(path => path, path => Hash(File.ReadAllBytes(path)), StringComparer.Ordinal);
    Require(originals[card] == test.Value.GetProperty("archiveSha256").GetString(), "Wrong sealed authored transport.");
    string? detail = null;
    try
    {
        if (archive)
        {
            using var stream = File.OpenRead(card);
            Require(ClassicSourceImports98.TryQueue(state, stream), "The source transport is unrecognized.");
        }
        else ClassicSourceImports98.QueueFolder(state, "owners", originals.Keys.Where(path => path != card)
            .Select(path => (Path.GetRelativePath(folder, path), (Func<Stream>)(() => File.OpenRead(path)))));
    }
    catch (InvalidDataException error) { detail = error.Message; }
    string[] queued = Directory.Exists(state) ? Directory.GetFiles(state, "*.tlkuid", SearchOption.AllDirectories) : [];
    Require(originals.All(pair => Hash(File.ReadAllBytes(pair.Key)) == pair.Value), "Raw folder or CDP bytes changed during intake.");
    string? expected = name switch
    {
        "missing-kin" => "Missing original anim.kin",
        "unbound-channel" => "channels differ from the original SKEL hierarchy",
        "corrupt-kin" => "KIN chunk exceeds its resource",
        _ => null,
    };
    if (baseline || expected is not null)
    {
        if (baseline) expected = name.EndsWith("declared-reverse", StringComparison.Ordinal) ? "unreversed raw Classic bogey" : "Unsupported raw Classic vehicle payload: anim.kin";
        Require(detail?.Contains(expected!, StringComparison.Ordinal) == true && queued.Length == 0, $"{name}/{transport}: {detail}");
        results.Add(new { name, transport, detail, queued = 0, unchanged = originals.Count });
        Console.WriteLine($"PASS {name}/{transport} {detail}");
        continue;
    }
    Require(detail is null && queued.Length == 1, $"{name}/{transport}: {detail}");
    for (int restart = 0; restart < 2; restart++)
    {
        startup.Invoke(null, [assets, state]);
        Require(ImportedContentInventory98.Read(assets, state).Rows.Select(row => row.Kuid).SequenceEqual([wagon]),
            "The prepared receiver failed to register the admitted animation on restart.");
    }
    string installed = Path.GetDirectoryName(Directory.GetFiles(Path.Combine(state, "local", "vehicles"), "vehicle.json", SearchOption.AllDirectories).Single())!;
    using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(installed, "vehicle.json")));
    var produced = manifest.RootElement;
    foreach (string role in new[] { "body", "engine", "bogey-0", "bogey-1" })
    {
        var pinned = produced.GetProperty("sources").GetProperty(role);
        string key = string.Join(' ', pinned.GetProperty("kuid").EnumerateArray().Select(value => value.GetInt64()));
        string source = Directory.EnumerateDirectories(folder, "kuid2 " + key, SearchOption.AllDirectories).Single();
        foreach (string path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string member = Path.GetRelativePath(source, path).Replace('\\', '/');
            string saved = Path.Combine(installed, "original", role, member);
            Require(File.ReadAllBytes(path).AsSpan().SequenceEqual(File.ReadAllBytes(saved)) &&
                Hash(File.ReadAllBytes(path)) == pinned.GetProperty("members").GetProperty(member).GetProperty("sha256").GetString(),
                "Installed original member or provenance differs: " + member);
        }
    }
    if (test.Value.TryGetProperty("host", out var expectedHost))
    {
        string host = Path.Combine(fixture, expectedHost.GetString()!, "vehicles", leaf);
        Require(File.ReadAllBytes(Path.Combine(installed, "meshes.bin")).AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(host, "meshes.bin"))),
            "Prepared meshes differ byte for byte from the independent host conversion.");
        using var hostDoc = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(host, "vehicle.json")));
        foreach (var (actual, oracle) in produced.GetProperty("bogeys").EnumerateArray().Zip(hostDoc.RootElement.GetProperty("bogeys").EnumerateArray()))
            foreach (string field in new[] { "animationSha256", "animationFrames", "animationDistanceM", "bones", "orientationTrainz", "parts" })
                Require(Same(actual.GetProperty(field), oracle.GetProperty(field)), "Portable rig differs from host in " + field);
    }
    object list = loader.Invoke(null, [null, assets, new List<MeshData>(), new List<MaterialData>(), new Dictionary<string, TextureImage>(), installed])!;
    object vehicle = ((IEnumerable)list).Cast<object>().Single();
    var template = (QuickDriveVehicleTemplate)Get(vehicle, "Template");
    var rig = (VehicleAnimationCatalogue.Vehicle)Get(vehicle, "Animation");
    var catalogue = (VehicleAnimationCatalogue)include.Invoke(null, [null, list])!;
    catalogue.BindOriginalParts(rig, template.Parts);
    var model = new NativeVehicleAnimationModel(catalogue, rig, null, template.Parts);
    model.AdmitResources();
    var before = rig.Bogies.Select(bogie => model.PartPose(bogie.Parts.Single())!.Value).ToArray();
    const float Speed = 1.25f, Step = .375f;
    model.PublishControls(0, 0, Speed);
    model.Advance(Step, Step);
    var measures = new List<object>();
    foreach (var (expectedTruck, bogie) in test.Value.GetProperty("trucks").EnumerateArray().Zip(rig.Bogies))
    {
        var part = template.Parts[bogie.Parts.Single()];
        var live = model.Bogies[bogie.Ordinal];
        var animation = live.Animation!;
        bool reversed = bogie.Ordinal == 1 && (name == "forward-and-turned" || receiverIncludesReversal);
        float distance = expectedTruck.GetProperty("distance").GetSingle();
        float travel = expectedTruck.GetProperty("displacement").GetSingle();
        Vector3 translation = FromJson(expectedTruck.GetProperty("translation"));
        var binding = part.BoneBinding!;
        var clip = live.Resource!;
        Vector3 animated = model.PartPose(bogie.Parts.Single())!.Value.ExtractTranslation();
        float unsignedPhase = Speed * Step / distance;
        float phase = reversed ? 1 - unsignedPhase : unsignedPhase;
        float sample = phase * (clip.FrameCount - 1);
        float[] displacements = [0, travel, -travel / 2, 0];
        int frame = (int)sample;
        float expectedY = translation.Z + displacements[frame] + (sample - frame) * (displacements[frame + 1] - displacements[frame]);
        Require(bogie.SourceAsset == expectedTruck.GetProperty("kuid").GetString() && bogie.AnimationDistance == distance &&
            part.YawDeg == (reversed ? 180f : 0f) && binding.Parent == expectedTruck.GetProperty("parent").GetString() &&
            binding.NativeTranslation == translation && before[bogie.Ordinal].ExtractTranslation() == new Vector3(translation.X, translation.Z, -translation.Y) &&
            clip.Sha256 == expectedTruck.GetProperty("kinSha256").GetString() && clip.FrameCount == 4 && clip.FramesPerSecond == 12 &&
            Math.Abs(animation.Phase - phase) < .0001f && Math.Abs(animated.Y - expectedY) < .0001f,
            $"{name}/{transport}/{bogie.Ordinal} rig phase or pose differs: yaw {part.YawDeg}, phase {animation.Phase} expected {phase}, Y {animated.Y} expected {expectedY}.");
        if (name.EndsWith("declared-reverse", StringComparison.Ordinal) && bogie.Ordinal == 1)
            Require(produced.GetProperty("bogeys")[1].GetProperty("reversed").GetByte() == 1, "Explicit source reverse declaration was lost in preparation.");
        measures.Add(new { bogie.SourceAsset, part.YawDeg, distance, clip.Sha256, phase = animation.Phase, expectedPhase = phase, y = animated.Y, expectedY });
    }
    Require(originals.All(pair => Hash(File.ReadAllBytes(pair.Key)) == pair.Value), "Published intake changed source bytes.");
    results.Add(new { name, transport, installed = true, unchanged = originals.Count, measures });
    Console.WriteLine($"PASS {name}/{transport} installed and animated");
}

string runtime = typeof(AssetLoader).Assembly.Location;
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, checks = results.Count, baseline, receiverIncludesReversal, runtime, runtimeSha256 = Hash(File.ReadAllBytes(runtime)),
    producer = typeof(ClassicSourceImports98).Assembly.Location, results,
}, new JsonSerializerOptions { WriteIndented = true }));

static object Get(object target, string name) => target.GetType().GetProperty(name, AnyInstance)!.GetValue(target)!;
static Vector3 FromJson(JsonElement row) => new(row[0].GetSingle(), row[1].GetSingle(), row[2].GetSingle());
static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static void Require(bool condition, string detail) { if (!condition) throw new InvalidDataException(detail); }
static bool Same(JsonElement a, JsonElement b) => a.ValueKind == b.ValueKind && a.ValueKind switch
{
    JsonValueKind.Number => Math.Abs(a.GetDouble() - b.GetDouble()) < .000001,
    JsonValueKind.Object => a.EnumerateObject().Count() == b.EnumerateObject().Count() &&
        a.EnumerateObject().All(field => b.TryGetProperty(field.Name, out var other) && Same(field.Value, other)),
    JsonValueKind.Array => a.GetArrayLength() == b.GetArrayLength() && a.EnumerateArray().Zip(b.EnumerateArray()).All(pair => Same(pair.First, pair.Second)),
    _ => a.ToString() == b.ToString(),
};
