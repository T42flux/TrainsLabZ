using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;

const string Car = "58422:100083";
const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
string assets = Environment.GetEnvironmentVariable("B98_HIGHLAND_DRIVER_RESOURCES")
    ?? throw new InvalidOperationException("Provide the isolated Highland fixture with its retained roster extension.");
var scene = AssetLoader.Load(assets, "highland-valley-industries-trs22", routeQuickDrive115: false,
    addonStateDir: Path.Combine(args[1], "addon-state"));
var templates = QuickDriveVehicleTemplates.Load(scene, Path.Combine(assets, "catalog", "quickdrive_vehicle_templates.json"));
var template = templates[Car];
Require(Property(template, "PreparedResource98").ToString() == "58422:100083:1" &&
    template.Spec.MassKg == 51868 && !template.Spec.Powered && template.Spec.Engine?.Kuid == "-1:42004201",
    "The normal loader lost the exact baggage car identity or passive physics.");
var owner = ((IEnumerable)Property(scene, "PreparedVehicles98")).Cast<object>()
    .Single(row => ((QuickDriveVehicleTemplate)Property(row, "Template")).Kuid == Car);
var body = ((IEnumerable)Property(owner, "Lod")).Cast<object>().ToArray();
Require(body.Select(level => (float)Property(level, "Threshold")).SequenceEqual([.1f, .4f, 1f]) &&
    body.Select(level => ((int[])Property(level, "Meshes")).Length).SequenceEqual([2, 3, 3]),
    "The baggage car lost its original body levels.");
var truck = ((IEnumerable)Property(owner, "BogieLod98")).Cast<object>().ToArray();
Require(truck.Length == 4, "The source wheel and frame slots did not reach both mounts.");
for (int i = 0; i < 4; i++)
{
    var levels = ((IEnumerable)Property(truck[i], "Levels")).Cast<object>().ToArray();
    float[] thresholds = i % 2 == 0 ? [.05f, .5f, 1f] : [.05f, .5f, .8f, 1f];
    int[] populations = i % 2 == 0 ? [1, 1, 3] : [1, 1, 1, 1];
    Require(levels.Select(level => (float)Property(level, "Threshold")).SequenceEqual(thresholds) &&
        levels.Select(level => ((int[])Property(level, "Meshes")).Length).SequenceEqual(populations),
        "A wheel or frame level differs from its source declaration.");
    var anchor = template.Parts[(int)Property(truck[i], "Anchor")];
    Require(anchor.IsBogey && anchor.BoneBinding is null && anchor.YawDeg == 0,
        "A rigid lower-detail occurrence acquired a moving or reversed anchor.");
}
var catalog = (VehicleAnimationCatalogue)typeof(VehicleAnimationCatalogue).GetMethod("LoadForScene98", Static)!
    .Invoke(null, [scene])!;
var definition = catalog.Find(Car)!;
catalog.ValidateParts(definition, template.Parts, scene.Meshes);
Require(template.Parts.Count == 11 && definition.Bogies.Count == 2 && definition.Bogies.All(bogie =>
    bogie.SourceAsset == "58422:100068:5" && bogie.Parts.Count == 4 && bogie.AnimationDistance == 3.2f),
    "The exact three body and eight high-detail truck draw occurrences differ.");
Require(template.Parts[3].Offset != template.Parts[7].Offset &&
    template.Parts.Skip(3).Take(4).Select(part => part.MeshId).SequenceEqual(template.Parts.Skip(7).Select(part => part.MeshId)),
    "The two physical mounts lost their shared authored geometry or distinct attachment.");
var ground = (IDictionary)Property(owner, "GroundAttachments");
Require(ground.Count == 9 && ground.Values.Cast<Array>().All(row => row.Length == 0),
    "A truck mesh lost its verified ground profile.");
var surfaces = ((IEnumerable)Property(owner, "BumpParts98")).Cast<object>().ToArray();
Require(surfaces.Length == 14 && surfaces.Count(surface => Property(surface, "PullmanParameters98") is TextureImage) == 9,
    "A baggage body bump input or PBR truck map was lost.");
foreach (var surface in surfaces)
{
    var tangent = (ReadOnlyMemory<byte>)Property(surface, "Tangents");
    int mesh = (int)Property(surface, "MeshId");
    Require(tangent.Length == scene.Meshes[mesh].Vertices.Length / MeshData.VertexStrideFloats * 12,
        "The tangent owner lost its exact source vertex population.");
}
var pose = new NativeVehicleAnimationModel(catalog, definition, null, template.Parts);
pose.AdmitResources();
foreach (var bogie in definition.Bogies)
{
    var clock = pose.Bogies[bogie.Ordinal];
    Require(clock.Resource is { Version: 257, FrameCount: 29, FramesPerSecond: 30 } && clock.Animation is not null,
        "A physical Pullman bogie lost its affine source clock.");
    clock.Animation!.FrameA = clock.Animation.FrameB = 0;
    pose.PublishPose();
    Matrix4?[] first = bogie.Parts.Select(pose.PartPose).ToArray();
    clock.Animation.FrameA = clock.Animation.FrameB = 10;
    pose.PublishPose();
    Matrix4?[] next = bogie.Parts.Select(pose.PartPose).ToArray();
    Require(first.Take(3).All(value => value is not null) && next.Take(3).All(value => value is not null) &&
        !first.SequenceEqual(next) && first[3] is null && next[3] is null,
        "The three wheel matrices and independent static frame did not follow the source skeleton.");
}
var authored = AuthoredSessionPopulation.Apply(scene, "852338-100185");
int[] groups = authored.Consists.Select(train => train.Vehicles.Count).ToArray();
Require(authored.AuthoredSession?.Kuid == "852338:100185:0" && groups.Length == 5 && groups.Sum() == 45 &&
    authored.Consists.SelectMany(train => train.Vehicles).All(car => car.AuthoredSeed is not null) &&
    authored.Consists.SelectMany(train => train.Vehicles).Count(car => car.TraincarKuid == Car) == 1,
    "The full authored Steaming Chips fleet did not bind through the normal population reader.");
File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true, backings = surfaces.Length, bodyLevels = body.Length, truckSlots = truck.Length,
    authoredGroups = groups, authoredVehicles = groups.Sum(),
    assembly = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location))).ToLowerInvariant(),
}));

static object Property(object instance, string name) => instance.GetType().GetProperty(name, Instance)!.GetValue(instance)!;
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
