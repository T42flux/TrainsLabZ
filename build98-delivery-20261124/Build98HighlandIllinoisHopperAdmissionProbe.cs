using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

const string Map = "highland-valley-industries-trs22";
const string Car = "-25:64";
const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
string assets = Environment.GetEnvironmentVariable("B98_HIGHLAND_DRIVER_RESOURCES")
    ?? throw new InvalidOperationException("Provide the isolated Highland stage with its roster extension and original product textures.");
var scene = AssetLoader.Load(assets, Map, routeQuickDrive115: false, addonStateDir: Path.Combine(args[1], "addon-state"));
var models = QuickDriveVehicleTemplates.Load(scene, Path.Combine(assets, "catalog", "quickdrive_vehicle_templates.json"));
var template = models[Car];
Require(template.Spec.Traincar == Car && template.Spec.Source == "prepared-highland-profile4" &&
    template.Spec.MassKg == 65000 && !template.Spec.Powered && template.Spec.Engine?.Kuid == "-1:42004201",
    "The actual Highland freight loader lost the Illinois Central hopper physics identity.");
Require(typeof(QuickDriveVehicleTemplate).GetProperty("PreparedResource98", Instance)!.GetValue(template)!.ToString() == "-25:64:127",
    "The ordinary template did not retain the exact wire model revision.");

var prepared = (IEnumerable)typeof(SceneAssets).GetProperty("PreparedVehicles98", Instance)!.GetValue(scene)!;
var owners = prepared.Cast<object>().ToArray();
var car = owners.Single(row => ((QuickDriveVehicleTemplate)row.GetType().GetProperty("Template", Instance)!.GetValue(row)!).Kuid == Car);
var inventory = (NativeProductInventory.Snapshot)car.GetType().GetProperty("PreparedProducts98", Instance)!.GetValue(car)!;
Require(inventory.Queues.Single() is { Name: "load0", ProductKuid: "44179:60013", Capacity: 55750,
    Quantity: 55750, MassPerUnit: .86f }, "The original Illinois Central hopper coal inventory differs.");
var bogieParts = template.Parts.Where(part => part.IsBogey).ToArray();
var bogieMeshIds = bogieParts.Select(part => part.MeshId).Distinct().ToArray();
var bogieNames = bogieMeshIds.Select(id => scene.Meshes[id].Name).Distinct(StringComparer.Ordinal).ToArray();
foreach (string name in bogieNames)
{
    var profiles = owners.Select(row => (IDictionary)row.GetType().GetProperty("GroundAttachments", Instance)!.GetValue(row)!)
        .Where(ground => ground.Contains(name)).ToArray();
    Require(profiles.Length == 1 && profiles[0][name] is Array { Length: 0 },
        "A shared original PRR truck mesh lost its explicit ground profile.");
}
Require(bogieMeshIds.Length == 5 && bogieParts.Length == 10,
    "The Illinois Central hopper did not retain five separate meshes on each original PRR truck.");

var catalogue = (VehicleAnimationCatalogue)typeof(VehicleAnimationCatalogue).GetMethod("LoadForScene98", Static)!.Invoke(null, [scene])!;
var definition = catalogue.Find(Car)!;
catalogue.ValidateParts(definition, template.Parts, scene.Meshes);
var load = catalogue.MeshSlots.Find(Car).Single();
Require(load is { Name: "load", AutoCreate: true } && load.Queues.SequenceEqual(["load0"]) && load.Parts.Count == 2 &&
    load.Parts.All(index => scene.Meshes[template.Parts[index].MeshId].Name == "profile4/-25:64:127/load/coal.m.onetex"),
    "The original load slot does not bind both exact Illinois Central hopper draw occurrences.");
Require(definition.Bogies.Count == 2 && definition.Bogies.All(bogie => bogie.SourceAsset == "46162:50005:12" && bogie.Parts.Count == 5),
    "The Illinois Central hopper did not bind its two original bogie roles.");
var animation = new NativeVehicleAnimationModel(catalogue, definition, null, template.Parts);
var products = NativeProductInventory.Restore(inventory);
animation.BindProducts(products);
animation.AdmitResources();
animation.Advance(0, 0);
animation.Advance(1, 1);
var loaded = load.Parts.Select(animation.PartPose).ToArray();
products.Queues.Single().Quantity = 0;
animation.Advance(2, 1);
var empty = load.Parts.Select(animation.PartPose).ToArray();
Require(loaded.All(pose => pose is not null) && empty.All(pose => pose is not null) && !loaded.SequenceEqual(empty),
    "The exact loaded hopper did not animate both load occurrences after unloading.");

string assembly = typeof(AssetLoader).Assembly.Location;
File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true, resource = "-25:64:127", loadParts = load.Parts.Count, bogieMeshes = bogieMeshIds.Length,
    bogieMeshNames = bogieNames.Length, bogieDrawOccurrences = bogieParts.Length,
    initialCoal = inventory.Queues[0].Quantity, finalCoal = products.Queues[0].Quantity,
    assembly = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly))).ToLowerInvariant(),
}));

static void Require(bool condition, string reason)
{
    if (!condition) throw new InvalidDataException(reason);
}
