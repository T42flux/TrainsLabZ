using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;

const string mapId = "highland-valley-industries-trs22";
const string sourceSha = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
const BindingFlags internalInstance = BindingFlags.Instance | BindingFlags.NonPublic;
string output = Path.GetFullPath(args[1]);
string evidence = Path.Combine(Path.GetDirectoryName(output)!, "r582-highland-pointer-window");
string resources = Environment.GetEnvironmentVariable("B98_HIGHLAND_DRIVER_RESOURCES")!;
string map = Path.Combine(resources, "maps", mapId);
string bundle = Path.Combine(map, "surveyor", "bundles", "852338-100185");
string route = Path.Combine(map, "authored_route.trk");
byte[] original = File.ReadAllBytes(route);
string envelope = Path.Combine(evidence, "highland-surveyor-saved-review");
var doc = SurveyorAuthoringStore93.Open(envelope);
var stock = AuthoredSessionPopulation.Apply(AssetLoader.Load(resources, mapId, routeQuickDrive115: false), "852338-100185");
var before = stock.AuthoredRoute!;
// This reader verifies physical source, separately from the rule catalogue
// fingerprint needed to publish a session. No session is published here.
var basis = new UserSessionBase93("", "", doc.SourceSha256, mapId, "852338-100185", doc.RouteId, doc.SessionId);
var review = UserNativeEnvelopeAdmission93.Assess(resources, basis, envelope);
Require(review.CanPrepareDriverSource, "The recorded native save refused review: " +
    string.Join("; ", review.Differences.Select(row => row.Member + " " + row.Reason)));
var planConstructor = typeof(UserSessionLoadPlan93).GetConstructors(internalInstance).Single();
var published = new UserSessionPublishedRow93("fixture", new ShellSession { Id = "fixture", RouteId = mapId }, basis, doc, null!);
var plan = (UserSessionLoadPlan93)planConstructor.Invoke([output, published, review, null, null, null, false]);
var roadOnly = plan.PrepareTopologySource93(stock);
Require(!ReferenceEquals(roadOnly, stock) && roadOnly.AuthoredRoute!.Knots[1068].Point != before.Knots[1068].Point,
    "The actual saved-source load plan did not project the recorded edit.");
using var captured = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(evidence, "highland-driver.json")));
var gesture = captured.RootElement.GetProperty("checks").EnumerateArray().Single(row =>
    row.GetProperty("name").GetString() == "Highland touch moves the selected knot with the normal Move tool before release")
    .GetProperty("detail");
var final = gesture.GetProperty("moved");
uint point = gesture.GetProperty("point").GetUInt32();
float Word(string name) => BitConverter.UInt32BitsToSingle(final.GetProperty(name).GetUInt32());
var realPosition = new NativeSectorPoint((uint)final.GetProperty("SectorX").GetInt32(),
    new Vector3(Word("XBits"), Word("YBits"), Word("ZBits")));
var rail = (SurveyorHighlandEndpointMove98)typeof(AuthoredRouteData).GetMethod("CreateHighlandEndpointMove98", internalInstance)!
    .Invoke(before, [original, point, realPosition])!;
Require(rail.AffectedHandles.SequenceEqual(new uint[] { 164, 171, 342, 343 }), "The live rail gesture left its exact known span closure.");
doc = doc with { HighlandEndpoints98 = doc.HighlandEndpoints98!.Append(rail).OrderBy(edit => edit.Knot).ToArray() };
var apply = typeof(SceneAssets).GetMethod("WithHighlandSavedDriverSource98", internalInstance)!;
var prepared = (SceneAssets)apply.Invoke(stock, [doc, bundle])!;
Require(!ReferenceEquals(prepared, stock) && prepared.AuthoredRoute!.Sha256 == sourceSha &&
    prepared.AuthoredRoute.Knots[point].Point == realPosition && ReferenceEquals(prepared.SourceLinkPaths, stock.SourceLinkPaths),
    "The edited Driver source lost its pinned HPT1 or canonical knot/path identity.");
CheckTrack(stock.Track, prepared.Track, 509, "862201e763c2481f6deb7d821d69b0ba76c89323accee6e36bc9b1e4a6882017",
    "551dbf762fc6e86b2835b6f4a9243584c62d1392ffdc6a6b33ec8304b4534291");
CheckTrack(stock.Roads!, prepared.Roads!, 637, "4045458fce40f098fce3bbdd763b78221dbd85eda9c1ebb05ca89dbf58643066",
    "1ace3957d0cebba2ef6dbe5a7eeac18ee1c971fd4b2d7b957a01c945850e6f5c");
var freshNetwork = TrackNetwork.CreateSimNetwork(prepared);
Require(ReferenceEquals(freshNetwork.AuthoredRoute, prepared.AuthoredRoute), "Driver network did not consume the saved Highland track.");
var moved = prepared.Consists.SelectMany(train => train.Vehicles).Where(car =>
    car.AuthoredSeed!.DistanceBits != car.AuthoredSeed.ResolvedDistanceBits).ToArray();
Require(prepared.Consists.Count == 5 && prepared.Consists.Sum(train => train.Vehicles.Count) == 45 && moved.Length == 3,
    "Edited Driver population must preserve the 45 authored cars and move only the saved three.");
var world = TrainSim.Build(freshNetwork, ConsistLayout.Resolve(prepared.Consists, prepared.Meshes));
world.BindIdentityPool(new NativeObjectIdentityAllocator(NativeMapNameSource.Load(prepared).Records.Keys.Max() + 1));
using var driver = NativeNormalSession.Start(new() { Assets = prepared, World = world, Host = new() { Paused = () => false } });
Require(ReferenceEquals(driver.Route.Source, prepared.AuthoredRoute) && world.AuthoredGeometry!.VehicleCount == 45 && !driver.Suspended,
    "Native Driver did not adopt the edited source and roster.");
foreach (var car in world.Trains.SelectMany(train => train.Vehicles))
{
    var seed = car.AuthoredSeed!;
    var coordinate = car.SourceGeometry!.Coordinate;
    Require(coordinate.Edge == seed.ResolvedHandle && coordinate.Flipped == seed.ResolvedForward &&
        BitConverter.SingleToUInt32Bits(coordinate.Distance) == seed.ResolvedDistanceBits,
        "Driver adopted the old train coordinate.");
}
Require(Hash(File.ReadAllBytes(route)) == sourceSha, "Driver rewrote the original route file.");
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, point, nativeRailHandles = rail.AffectedHandles,
    changedRailVertices = 509, changedRoadVertices = 637, vehicles = 45, movedVehicles = moved.Length,
    nativeReview = true,
    assembly = Hash(File.ReadAllBytes(typeof(SceneAssets).Assembly.Location)),
    scope = "Original saved journal and real Driver graph and world consumers. No authored session rule startup or F2 publication."
}));

static void CheckTrack(TrackData original, TrackData edited, int changed, string expectedBase, string expectedEdit)
{
    Require(original.VertexCount == edited.VertexCount && !ReferenceEquals(original.Vertices, edited.Vertices) &&
        ReferenceEquals(original.Edges, edited.Edges) && ReferenceEquals(original.Junctions, edited.Junctions),
        "The refit altered canonical topology or reused the mutable source vertices.");
    Require(Enumerable.Range(0, original.VertexCount).Count(index => original.Vertex(index) != edited.Vertex(index)) == changed &&
        TrackHash(original) == expectedBase && TrackHash(edited) == expectedEdit,
        "The saved Driver projection differs from the independent exact TLTR comparison: " + TrackHash(edited));
}

static string TrackHash(TrackData track)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write("TLTR"u8);
    writer.Write(4);
    writer.Write(track.VertexCount);
    foreach (float word in track.Vertices) writer.Write(word);
    writer.Write(track.EdgeCount);
    foreach (uint word in track.Edges) writer.Write(word);
    writer.Write(track.Junctions.Length);
    foreach (uint word in track.Junctions) writer.Write(word);
    return Hash(stream.ToArray());
}

static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static void Require(bool ok, string message)
{
    if (!ok) throw new InvalidDataException(message);
}
