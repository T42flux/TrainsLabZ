using System.Reflection;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;

const string mapId = "highland-valley-industries-trs22", profileKuid = "852338:100185:0", routeKuid = "852338:100184:0";
const string trackHash = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
const string profileHash = "6b8c7917c7f1402bb3fcd7f86c2d2dd59c341581ab22b379cff9b87e1311d9e2";
const uint actor = 2, knotId = 90;
string resources = Environment.GetEnvironmentVariable("B98_HIGHLAND_DRIVER_RESOURCES") ?? Path.Combine(args[0], "TrainzResources");
string map = Path.Combine(resources, "maps", mapId);
string profile = Path.Combine(map, "sessions", "steaming-chips");
byte[] track = File.ReadAllBytes(Path.Combine(map, "authored_route.trk"));
var original = AuthoredRouteData.Read(track, trackHash);
string[] profileFiles = ["profile.dat", "profile_index.vtx", "profile_0_0.vtx", "profile_1_0.vtx", "profile_2_0.vtx", "profile_3_0.vtx"];
var nativeProfile = profileFiles.ToDictionary(file => file, file => File.ReadAllBytes(Path.Combine(profile, file)));

const BindingFlags internalInstance = BindingFlags.Instance | BindingFlags.NonPublic;
Type bank = typeof(AuthoredRouteData).Assembly.GetType("TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorHighlandJunctionBank98", true)!;
ConstructorInfo constructor = bank.GetConstructor(internalInstance, null, [typeof(byte[]), typeof(string), typeof(SurveyorAuthoring93)], null)!;
MethodInfo cycle = bank.GetMethod("Cycle", internalInstance)!, read = bank.GetMethod("Read", internalInstance)!;
MethodInfo openGraph = bank.GetMethod("OpenGraph", internalInstance)!;
var document = new SurveyorAuthoringDocument93(SurveyorAuthoring93.Schema, routeKuid, profileKuid, profileHash,
    new("Highland Valley Industries", ""), new("Steaming Chips", ""), null, null, [], []);
var authoring = new SurveyorAuthoring93(document, allowRoute: true, allowSession: true);
var live = Open(authoring);
Require(Read(live, SurveyorScope93.Route) == 0 && Read(live, SurveyorScope93.Session) == 0, "Original selected branches differ.");

const SurveyorScope93 Route = SurveyorScope93.Route, Session = SurveyorScope93.Session;
Require(Cycle(live, Route) && Read(live, Route) == 1 && Read(live, Session) == 0, "Route edit leaked into authored session selectors.");
uint initialExit = Exit(live, Session), changedExit = Exit(live, Route);
Require(initialExit == 86 && changedExit == 89 && Cycle(live, Session) && Exit(live, Session) == changedExit,
    "Profile edit did not change the exact native continuation from span 86 to span 89.");
var edits = authoring.Snapshot().HighlandJunctions98!;
Require(edits.Route.Single().Actor == actor && edits.Route.Single().Knot == knotId &&
    edits.Profile.Single().Actor == actor && edits.Profile.Single().Knot == knotId &&
    edits.Route.Single().SourceRecordSha256 != edits.Profile.Single().SourceRecordSha256 && edits.ProfileSha256 == profileHash,
    "Route and authored profile edits lack their distinct physical source receipts.");
authoring.Undo();
Require(Read(live, Route) == 1 && Exit(live, Session) == initialExit, "Profile Undo altered the route state.");
authoring.Undo();
Require(Exit(live, Route) == initialExit && authoring.Snapshot().HighlandJunctions98 is null, "Route Undo left an authored change.");
authoring.Redo();
authoring.Redo();
Require(Exit(live, Route) == changedExit && Exit(live, Session) == changedExit, "Ordered redo lost one of the branch scopes.");

string saved = SurveyorAuthoringStore93.SaveNew(Path.Combine(args[1], "highland-junction-envelope"), authoring, native =>
{
    string routeDir = Path.Combine(native, "route"), profileDir = Path.Combine(native, "session");
    Directory.CreateDirectory(routeDir);
    Directory.CreateDirectory(profileDir);
    File.WriteAllBytes(Path.Combine(routeDir, "mapfile.trk"), track);
    foreach (var (name, bytes) in nativeProfile) File.WriteAllBytes(Path.Combine(profileDir, name), bytes);
});
Require(!authoring.HasUnsavedChanges && File.ReadAllBytes(Path.Combine(saved, "native", "route", "mapfile.trk")).SequenceEqual(track) &&
    nativeProfile.All(row => File.ReadAllBytes(Path.Combine(saved, "native", "session", row.Key)).SequenceEqual(row.Value)),
    "Junction Save altered the original route or profile members.");
var reopened = new SurveyorAuthoring93(SurveyorAuthoringStore93.Open(saved), allowRoute: true, allowSession: true);
var restored = Open(reopened);
Require(Read(restored, Route) == 1 && Exit(restored, Session) == changedExit && Exit(restored, Route) == changedExit,
    "Cold reopen did not recover both saved branch scopes.");
bool driverReceivedBranches = false;
if (Environment.GetEnvironmentVariable("B98_VERIFY_HIGHLAND_DRIVER_JUNCTIONS") == "1")
{
    var branches = (IReadOnlyDictionary<uint, sbyte>)bank.GetMethod("EffectiveBranches", internalInstance)!
        .Invoke(restored, [Session])!;
    var scene = AssetLoader.Load(resources, mapId, routeQuickDrive115: true,
        addonStateDir: Path.Combine(args[1], "driver-state"));
    typeof(SceneAssets).GetMethod("BindHighlandSavedJunctions98", internalInstance)!.Invoke(scene, [branches]);
    var world = TrainSim.Build(TrackNetwork.CreateSimNetwork(scene), Array.Empty<ResolvedConsist>());
    world.BindIdentityPool(new NativeObjectIdentityAllocator(NativeMapNameSource.Load(scene).Records.Keys.Max() + 1));
    using var driver = NativeNormalSession.Start(new() { Assets = scene, World = world, Host = new() { Paused = () => false } });
    var activeBranch = driver.Junctions!.CaptureState().Branches.Single(branch => branch.Knot == knotId);
    Require(activeBranch.Branch == 1 && NativeExit(driver.Route.Route) == changedExit,
        "Fresh Driver did not use the saved branch for native continuation.");
    driverReceivedBranches = true;
}
Require(Cycle(restored, Session) && Exit(restored, Session) == initialExit && Exit(restored, Route) == changedExit &&
    reopened.Snapshot().HighlandJunctions98 is { Profile.Length: 0, ProfileSha256: null },
    "Clearing the saved profile direction changed the route or lost the authored profile default.");

var invalid = document with { HighlandJunctions98 = edits with { Route = [edits.Route[0] with { SourceRecordSha256 = new string('0', 64) }] } };
Reject(() => Open(new SurveyorAuthoring93(invalid, true, true)), typeof(InvalidDataException));
var sessionOnly = Open(new SurveyorAuthoring93(document, allowRoute: false, allowSession: true));
Reject(() => Cycle(sessionOnly, Route), typeof(InvalidOperationException));

File.WriteAllText(Path.Combine(args[1], "result.json"), System.Text.Json.JsonSerializer.Serialize(new
{
    passed = true, actor, knotId, initialExit, changedExit,
    nativeFilesCompared = nativeProfile.Count + 1,
    scopeCount = 2, undoRedo = true, scopeGuard = true, forgedRecordRefused = true, driverReceivedBranches,
    assembly = SurveyorAuthoring93.Hash(File.ReadAllBytes(typeof(AuthoredRouteData).Assembly.Location)),
}));

object Open(SurveyorAuthoring93 journal) => constructor.Invoke([track, map, journal]);
bool Cycle(object value, SurveyorScope93 scope) => (bool)cycle.Invoke(value, [actor, scope])!;
sbyte Read(object value, SurveyorScope93 scope) => (sbyte)read.Invoke(value, [actor, scope])!;

uint Exit(object value, SurveyorScope93 scope)
    => NativeExit((NativeAuthoredTrackRoute)openGraph.Invoke(value, [scope])!);

uint NativeExit(NativeAuthoredTrackRoute graph)
{
    var knot = original.Knots[knotId];
    uint stem = Enumerable.Range(0, knot.Handles.Count).Where(i => knot.Handles[i] != uint.MaxValue)
        .GroupBy(i => knot.Groups[i]).Single(ports => ports.Count() == 1).Select(i => knot.Handles[i]).Single();
    Require(graph.TryLength((int)stem, out float length), "Missing original incoming junction route.");
    var coordinate = new NativeTrackCoordinate((int)stem, length, original.Links[stem].End == knotId);
    Require(graph.TryContinue(coordinate, true, out int next, out _), "Missing current junction continuation.");
    return checked((uint)next);
}

static void Reject(Action action, Type exception)
{
    try { action(); }
    catch (TargetInvocationException error) when (error.InnerException?.GetType() == exception) { return; }
    throw new InvalidDataException("A Highland junction owner accepted an invalid edit or authority.");
}

static void Require(bool value, string reason)
{
    if (!value) throw new InvalidDataException(reason);
}
