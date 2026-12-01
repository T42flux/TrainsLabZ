using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

const string Map = "highland-valley-industries-trs22";
const string Car = "44179:60006";
const BindingFlags Instance = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
const BindingFlags Static = BindingFlags.NonPublic | BindingFlags.Static;
string assets = Environment.GetEnvironmentVariable("B98_HIGHLAND_DRIVER_RESOURCES")
    ?? throw new InvalidOperationException("Provide the isolated Highland stage that retains the coal hopper and original product texture.");
var scene = AssetLoader.Load(assets, Map, routeQuickDrive115: false, addonStateDir: Path.Combine(args[1], "addon-state"));
var templates = QuickDriveVehicleTemplates.Load(scene, Path.Combine(assets, "catalog", "quickdrive_vehicle_templates.json"));
var template = templates[Car];
Require(Property(template, "PreparedResource98").ToString() == "44179:60006:1" && template.Spec.MassKg == 15000 &&
    template.Spec.Source == "prepared-highland-profile4" && !template.Spec.Powered, "The normal loader lost the exact legacy coal hopper.");
var owners = ((IEnumerable)Property(scene, "PreparedVehicles98")).Cast<object>();
var prepared = owners.Single(row => ((QuickDriveVehicleTemplate)Property(row, "Template")).Kuid == Car);
var inventory = (NativeProductInventory.Snapshot)Property(prepared, "PreparedProducts98");
Require(inventory.Queues.Single() is { Name: "load0", ProductKuid: "44179:60013", Capacity: 54300,
    Quantity: 0, MassPerUnit: .86f }, "The original empty coal inventory differs.");
var lod = ((IEnumerable)Property(prepared, "Lod")).Cast<object>().ToArray();
Require(lod.Select(level => (float)Property(level, "Threshold")).SequenceEqual([.25f, 1f]) &&
    lod.Select(level => ((int[])Property(level, "Meshes")).Length).SequenceEqual([2, 1]), "The two original coal-hopper body levels differ.");
var ground = (IDictionary)Property(prepared, "GroundAttachments");
var mounts = (IDictionary)Property(template.Spec, "PreparedBodyAttachments98");
Require(new[] { "a.unload_left_pfx0", "a.unload_left_pfx1", "a.unload_right_pfx0", "a.unload_right_pfx1" }.All(mounts.Contains),
    "An original unload emitter lost its body mount.");
var wheels = template.Parts.Where(part => part.IsBogey).ToArray();
Require(wheels.Length == 4 && wheels.Select(part => part.MeshId).Distinct().Count() == 2 &&
    wheels.All(part => part.YawDeg == 0 && part.BoneBinding is null &&
        ground[scene.Meshes[part.MeshId].Name] is Array { Length: 0 }),
    "The exact static bogies gained a reversal, rig or ground attachment.");

var catalogue = (VehicleAnimationCatalogue)typeof(VehicleAnimationCatalogue).GetMethod("LoadForScene98", Static)!.Invoke(null, [scene])!;
var definition = catalogue.Find(Car)!;
catalogue.ValidateParts(definition, template.Parts, scene.Meshes);
Require(definition.Bogies.Count == 2 && definition.Bogies.All(bogie => bogie.SourceAsset == "-1:100063:127" &&
    bogie.Animation is null && bogie.Parts.Count == 2), "The two physical bogies do not use the original static wheel bank.");
var slots = catalogue.MeshSlots.Find(Car);
Require(slots.Select(slot => slot.Name).SequenceEqual(["load", "left-door", "right-door"]) &&
    slots.Select(slot => slot.Parts.Count).SequenceEqual([2, 1, 1]) &&
    slots[0].Queues.SequenceEqual(["load0"]) && slots.Skip(1).All(slot => slot.Queues.Count == 0),
    "The original load and door occurrences were merged or lost.");
var model = new NativeVehicleAnimationModel(catalogue, definition, null, template.Parts);
var products = NativeProductInventory.Restore(inventory);
model.BindProducts(products);
model.AdmitResources();
model.Advance(0, 0);
model.Advance(1, 1);
var empty = slots[0].Parts.Select(model.PartPose).ToArray();
products.Queues.Single().Quantity = 54300;
model.Advance(2, 1);
var full = slots[0].Parts.Select(model.PartPose).ToArray();
Require(empty.All(pose => pose is not null) && full.All(pose => pose is not null) && !empty.SequenceEqual(full),
    "The two original coal load parts did not follow the physical queue.");
foreach (var door in slots.Skip(1))
{
    var holder = model.MeshSlots[door.Name].Holder;
    var clip = catalogue.Animations[door.Animation];
    Require(clip is { FrameCount: 141, FramesPerSecond: 30 } &&
        clip.Events.Single() is { Name: "door_close", Frame: 139, Type: 0 }, "The source door clock or close event differs.");
    holder.SetFrame(0, 0);
    model.PublishPose();
    var closed = model.PartPose(door.Parts[0]);
    holder.SetFrame(30, 0);
    model.PublishPose();
    Require(closed is not null && model.PartPose(door.Parts[0]) is { } open && closed != open,
        "The original door did not publish an independent pose.");
}
File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true, resource = "44179:60006:1", wheels = wheels.Length, slots = slots.Count, loaded = products.Queues[0].Quantity,
    assembly = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location))).ToLowerInvariant(),
}));

static object Property(object owner, string name) => owner.GetType().GetProperty(name, Instance)!.GetValue(owner)!;
static void Require(bool condition, string reason)
{
    if (!condition) throw new InvalidDataException(reason);
}
