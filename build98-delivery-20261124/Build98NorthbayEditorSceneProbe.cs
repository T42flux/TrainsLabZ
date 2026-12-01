using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

const string map = "northbay-county-ts10";
string assets = Environment.GetEnvironmentVariable("B98_NORTHBAY_EDITOR_ASSETS") ?? throw new InvalidOperationException("Provide the staged route.");
string editor = Environment.GetEnvironmentVariable("B98_NORTHBAY_EDITOR_SCENE") ?? throw new InvalidOperationException("Provide the prepared editor banks.");
string output = args[1];
string mapRoot = Path.Combine(assets, "maps", map);
var checks = new List<(string Name, bool Passed)>();
void Check(string name, bool passed) => checks.Add((name, passed));
string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

byte[] objects = File.ReadAllBytes(Path.Combine(editor, "route", "mapfile.obs"));
byte[] mapping = File.ReadAllBytes(Path.Combine(editor, "source_scenery.json"));
using var receipt = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(editor, "receipt.json")));
using var index = JsonDocument.Parse(mapping);
var scene = AssetLoader.Load(assets, map, routeQuickDrive115: true);
var members = receipt.RootElement.GetProperty("members");
Check("Every native route member and editor index matches its receipt",
    members.EnumerateObject().All(pin => Digest(File.ReadAllBytes(Path.Combine(editor, pin.Name))) == pin.Value.GetString()));
Check("The editor and Driver use the same admitted track and ground source",
    scene.AuthoredRoute is { Links.Count: 2017 } track && track.Sha256 == members.GetProperty("route/mapfile.trk").GetString() &&
    scene.AuthoredTerrain is { Grids.Count: 30 } ground && ground.SourceSha256 == members.GetProperty("route/mapfile.gnd").GetString());

var bindings = new SurveyorSceneBindings(objects, mapping, members.GetProperty("route/mapfile.obs").GetString()!,
    members.GetProperty("source_scenery.json").GetString()!);
var geometryOwners = bindings.LayerOccurrences26.ToDictionary(row => row.Key.Id);
var indices = geometryOwners.Values.SelectMany(owner => owner.PlacementIndices).Order().ToArray();
Check("Every ordinary Northbay placement belongs to exactly one saved actor in the editor index",
    indices.SequenceEqual(Enumerable.Range(0, scene.Placements.Count)) && scene.Placements.Count == 27065);
var shifted = index.RootElement.GetProperty("records").EnumerateArray().Single(row => row.GetProperty("recordId").GetUInt32() == 2);
var originalKey = new SurveyorNativeKuid(500694, (2u << 25) | 33404u);
int marker = shifted.GetProperty("placementIndices")[0].GetInt32();
Check("A scenery actor retains the exact revision and its original visible placement",
    bindings.TryActor(marker, out var actorKey) && actorKey.Id == 2 && bindings.Actor(actorKey).Actor.Asset == originalKey);

using var physical = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(mapRoot, "external-northbay-physical-trackside", "placements.json")));
Check("All 51 appended physical trackside models retain their exact source actors and live poses",
    physical.RootElement.GetArrayLength() == 51 && physical.RootElement.EnumerateArray().All(row =>
    {
        var owner = geometryOwners[row.GetProperty("actor").GetUInt32()];
        var placement = scene.Placements[owner.PlacementIndices.Single()];
        var expected = row.GetProperty("savedPos");
        return owner.Tag == 0x74734f32 && placement.SourceAttached &&
            placement.Position == new Vector3(expected[0].GetSingle(), expected[1].GetSingle(), expected[2].GetSingle()) &&
            BitConverter.SingleToUInt32Bits(placement.YawDeg) == BitConverter.SingleToUInt32Bits(row.GetProperty("yaw").GetSingle());
    }));

bool refused = false;
byte[] stockMapping = File.ReadAllBytes(Path.Combine(mapRoot, "source_scenery.json"));
try { _ = new SurveyorSceneBindings(objects, stockMapping, Digest(objects), Digest(stockMapping)); }
catch (InvalidDataException) { refused = true; }
Check("The Driver mapping cannot silently substitute for the editor's original record framing", refused);

bool passed = checks.All(check => check.Passed);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed, checks = checks.Select(check => new { name = check.Name, passed = check.Passed }),
    assemblySha256 = Digest(File.ReadAllBytes(typeof(SurveyorSceneBindings).Assembly.Location)),
    bindings = geometryOwners.Count, editorPoseActors = bindings.Actors.Count, drawPlacements = scene.Placements.Count,
    mappingSha256 = Digest(mapping), objectsSha256 = Digest(objects)
}, new JsonSerializerOptions { WriteIndented = true }));
return passed ? 0 : 1;
