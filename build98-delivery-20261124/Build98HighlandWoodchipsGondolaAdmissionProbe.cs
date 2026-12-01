using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

const string Map = "highland-valley-industries-trs22";
const string Car = "-25:30";
const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
string assets = Environment.GetEnvironmentVariable("B98_HIGHLAND_DRIVER_RESOURCES")
    ?? throw new InvalidOperationException("Provide the isolated Highland stage with the roster extension and original product textures.");
var scene = AssetLoader.Load(assets, Map, routeQuickDrive115: false, addonStateDir: Path.Combine(args[1], "addon-state"));
var models = QuickDriveVehicleTemplates.Load(scene, Path.Combine(assets, "catalog", "quickdrive_vehicle_templates.json"));
var template = models[Car];
Require(template.Spec.Traincar == Car && template.Spec.Source == "prepared-highland-profile4" &&
    template.Spec.MassKg == 20000 && !template.Spec.Powered && template.Spec.Engine?.Kuid == "-1:42004201",
    "The normal Woodchips body did not keep its original passive physics.");
Require(typeof(QuickDriveVehicleTemplate).GetProperty("PreparedResource98", Instance)!.GetValue(template)!.ToString() == "-25:30:127",
    "The normal Woodchips template lost its exact authored model revision.");

var prepared = (IEnumerable)typeof(SceneAssets).GetProperty("PreparedVehicles98", Instance)!.GetValue(scene)!;
var owner = prepared.Cast<object>().Single(row => ((QuickDriveVehicleTemplate)Property(row, "Template")).Kuid == Car);
var inventory = (NativeProductInventory.Snapshot)Property(owner, "PreparedProducts98");
Require(inventory.Queues.Single() is { Name: "load0", ProductKuid: "-3:10002", Capacity: 60500,
    Quantity: 0, MassPerUnit: .4f }, "The empty Woodchips queue lost its original accepted product.");
var lod = ((IEnumerable)Property(owner, "Lod")).Cast<object>().ToArray();
Require(lod.Select(row => (float)Property(row, "Threshold")).SequenceEqual([.25f, 1f]) &&
    lod.Select(row => ((int[])Property(row, "Meshes")).Length).SequenceEqual([4, 6]),
    "The original Woodchips low and high body levels differ.");
var ground = (IDictionary)Property(owner, "GroundAttachments");
var truckDraws = template.Parts.Where(part => part.IsBogey).ToArray();
Require(truckDraws.Length == 10 && truckDraws.Select(part => part.MeshId).Distinct().Count() == 5 &&
    truckDraws.All(part => part.YawDeg == 0 && ground[scene.Meshes[part.MeshId].Name] is Array { Length: 0 }),
    "The two original nonreversed Woodchips bogies lost a mesh or a known empty ground profile.");

var catalogue = (VehicleAnimationCatalogue)typeof(VehicleAnimationCatalogue).GetMethod("LoadForScene98", Static)!.Invoke(null, [scene])!;
var definition = catalogue.Find(Car)!;
catalogue.ValidateParts(definition, template.Parts, scene.Meshes);
var load = catalogue.MeshSlots.Find(Car).Single();
Require(load is { Name: "load", AutoCreate: true } && load.Queues.SequenceEqual(["load0"]) && load.Parts.Count == 1 &&
    scene.Meshes[template.Parts[load.Parts[0]].MeshId].Name == "profile4/-25:30:127/load/*load*27599CF0*woodchips*m.onetex",
    "The original Woodchips load slot lost its exact mesh occurrence.");
Require(definition.Bogies.Count == 2 && definition.Bogies.All(bogie => bogie.SourceAsset == "60723:40000:1" &&
    bogie.AnimationDistance == 2.9f && bogie.Parts.Count == 5), "The two original Woodchips truck clocks were not admitted.");
var animation = new NativeVehicleAnimationModel(catalogue, definition, null, template.Parts);
var products = NativeProductInventory.Restore(inventory);
animation.BindProducts(products);
animation.AdmitResources();
animation.Advance(0, 0);
animation.Advance(1, 1);
var empty = animation.PartPose(load.Parts[0]);
products.Queues.Single().Quantity = 60500;
animation.Advance(2, 1);
var full = animation.PartPose(load.Parts[0]);
Require(empty is not null && full is not null && empty != full,
    "The actual source load slot did not animate when the physical Woodchips queue filled.");
foreach (var bogie in definition.Bogies)
{
    var clock = animation.Bogies[bogie.Ordinal];
    Require(clock.Resource is { FrameCount: 30, FramesPerSecond: 30 } && clock.Animation is not null,
        "A Woodchips truck does not have its pinned 30-frame animation.");
    clock.Animation!.FrameA = clock.Animation.FrameB = 0;
    animation.PublishPose();
    var start = bogie.Parts.Select(animation.PartPose).ToArray();
    clock.Animation!.FrameA = clock.Animation.FrameB = 9;
    animation.PublishPose();
    Require(!start.SequenceEqual(bogie.Parts.Select(animation.PartPose)), "A Woodchips truck did not move under its source KIN.");
}

string assembly = typeof(AssetLoader).Assembly.Location;
File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true, resource = "-25:30:127", lod = new[] { .25f, 1f }, truckParts = truckDraws.Length,
    initialLoad = inventory.Queues[0].Quantity, loaded = products.Queues[0].Quantity,
    assembly = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly))).ToLowerInvariant(),
}));

static object Property(object owner, string name) => owner.GetType().GetProperty(name, Instance)!.GetValue(owner)!;
static void Require(bool condition, string reason)
{
    if (!condition) throw new InvalidDataException(reason);
}
