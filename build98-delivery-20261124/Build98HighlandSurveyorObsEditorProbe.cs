using System.Collections;
using System.Reflection;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

const string mapId = "highland-valley-industries-trs22";
const string trackHash = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
const string profileHash = "6b8c7917c7f1402bb3fcd7f86c2d2dd59c341581ab22b379cff9b87e1311d9e2";
const uint moved = 472, untouched = 474;
string delivery = Path.GetDirectoryName(Path.GetFullPath(args[1]))!;
string resources = Environment.GetEnvironmentVariable("B98_HIGHLAND_DRIVER_RESOURCES") ?? Path.Combine(args[0], "TrainzResources");
string profileOriginal = Environment.GetEnvironmentVariable("B98_HIGHLAND_PROFILE_OBS_SOURCE") ??
    Path.Combine(delivery, "trainz22-route-dependencies-live98", "highland-steaming-chips-session-source");
var scene = AssetLoader.Load(resources, mapId, routeQuickDrive115: true);
Require(scene.AuthoredRoute?.Sha256 == trackHash, "Probe scene did not load the exact Highland route.");
const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
Type retention = typeof(AssetLoader).Assembly.GetType("TrainzLab.Engine.Surveyor.Backend20.SurveyorHighlandProfileRetention98", true)!;
MethodInfo preserve = retention.GetMethod("Preserve", BindingFlags.Static | BindingFlags.NonPublic)!;
var layerFixture = Path.Combine(delivery, "r551-highland-surveyor-layers");
var sourceMap = Path.Combine(resources, "maps", mapId);
var checkpoint = new Dictionary<string, byte[]>
{
    ["route/mapfile.trk"] = File.ReadAllBytes(Path.Combine(sourceMap, "authored_route.trk")),
    ["session/profile.dat"] = File.ReadAllBytes(Path.Combine(sourceMap, "sessions", "steaming-chips", "profile.dat")),
    ["route/mapfile.lyr"] = File.ReadAllBytes(Path.Combine(layerFixture, "mapfile.lyr")),
    ["session/profile.lyr"] = File.ReadAllBytes(Path.Combine(layerFixture, "profile.lyr")),
};
var changedCheckpoint = checkpoint.ToDictionary(row => row.Key, row => row.Value.ToArray());
Require((bool)preserve.Invoke(null, [checkpoint, changedCheckpoint])!, "The exact profile4 checkpoint was refused.");
changedCheckpoint["session/profile.lyr"][^1] ^= 1;
Reject(() => preserve.Invoke(null, [checkpoint, changedCheckpoint]));
changedCheckpoint["session/profile.lyr"][^1] ^= 1;
changedCheckpoint["session/profile.dat"][^1] ^= 1;
Reject(() => preserve.Invoke(null, [checkpoint, changedCheckpoint]));
Type type = typeof(AssetLoader).Assembly.GetType("TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorHighlandObsEditor98", true)!;
var constructor = type.GetConstructor(Internal, null, [typeof(SceneAssets), typeof(string)], null)!;
var capture = type.GetMethod("CaptureMoves", Internal)!;
var replay = type.GetMethod("ReplayMoves", Internal)!;
var sources = type.GetMethod("CaptureOriginalMembers", Internal)!;
var verify = type.GetMethod("RequireOriginalMembers", Internal)!;
var view = type.GetMethod("SceneProjection", Internal)!;
object adapter = constructor.Invoke([scene, profileOriginal]);

var route = (byte[])view.Invoke(adapter, [false])!;
var session = (byte[])view.Invoke(adapter, [true])!;
using var sourceProof = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(delivery, "r562-highland-surveyor-obs-editor-source.json")));
Require(SurveyorAuthoring93.Hash(route) == sourceProof.RootElement.GetProperty("routeViewSha256").GetString() &&
    SurveyorAuthoring93.Hash(session) == sourceProof.RootElement.GetProperty("emptySessionViewSha256").GetString(),
    "The managed actor projections differ from the independently replayed source bytes.");
var members = (IReadOnlyDictionary<string, byte[]>)sources.Invoke(adapter, null)!;
var routeOwners = (IReadOnlySet<uint>)type.GetProperty("RouteActorIds", Internal)!.GetValue(adapter)!;
int Count(string property) => ((IEnumerable)type.GetProperty(property, Internal)!.GetValue(adapter)!).Cast<object>().Count();
Require(members.Count == 18 && routeOwners.Count == 2885 && routeOwners.Contains(moved) && Count("EditableScenery") == 2 &&
    Count("TracksideActors") == 392 && Count("ProfileReferences") == 397, "Original actor or profile reference ownership was lost.");
Require(!((IEnumerable)capture.Invoke(adapter, [route, session])!).Cast<object>().Any(), "No-op reference projection gained an edit.");

string map = Path.Combine(resources, "maps", mapId, "native-source");
foreach (var (name, raw) in members)
{
    string path = name.StartsWith("route/", StringComparison.Ordinal) ? Path.Combine(map, name) : Path.Combine(profileOriginal, Path.GetFileName(name));
    Require(raw.AsSpan().SequenceEqual(File.ReadAllBytes(path)), "An original raw OBS member changed: " + name);
}

var actorView = new SurveyorNativeRecords(route, 0, 9);
var stable = actorView.ReadActor(untouched);
var before = actorView.ReadActor(moved);
var destination = before.Position with { XBits = BitConverter.SingleToUInt32Bits(before.Position.X + 1f) };
actorView.SetActorPose(moved, destination);
byte[] changed = actorView.Encode();
Require(SurveyorAuthoring93.Hash(changed) == sourceProof.RootElement.GetProperty("movedViewSha256").GetString(),
    "The managed position writer differs from the retained one-word source replay.");
var edits = capture.Invoke(adapter, [changed, session])!;
Require(((IEnumerable)edits).Cast<object>().Count() == 1 && ((byte[])replay.Invoke(adapter, [edits])!).SequenceEqual(changed),
    "The ordinary actor writer did not roundtrip exactly one source-backed position edit.");
Require(actorView.ReadActor(moved).Position == destination && actorView.ReadActor(untouched).Position == stable.Position &&
    actorView.ReadActor(moved).YawBits == before.YawBits, "The scenery move changed a second actor or retained orientation.");

var authoring = new SurveyorAuthoring93(new(SurveyorAuthoring93.Schema, "852338:100184:0", "852338:100185:0", profileHash,
    new("Highland Valley Industries", ""), new("Steaming Chips", ""), null, null, [], []), true, false);
string save = SurveyorAuthoringStore93.SaveNew(Path.Combine(args[1], "highland-obs-position-envelope"), authoring, native =>
{
    foreach (var (name, raw) in members.Append(new("route/mapfile.obs", changed)).Append(new("session/profile.obs", session)))
    {
        string path = Path.Combine(native, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, raw);
    }
});
_ = SurveyorAuthoringStore93.Open(save);
string nativeSave = Path.Combine(save, "native");
var reopenedInputs = members.ToDictionary(row => row.Key, row => File.ReadAllBytes(Path.Combine(nativeSave, row.Key)));
object reopened = constructor.Invoke([scene, Path.Combine(nativeSave, "session")]);
_ = verify.Invoke(reopened, [reopenedInputs]);
byte[] reopenedView = File.ReadAllBytes(Path.Combine(nativeSave, "route", "mapfile.obs"));
var reopenedMoves = capture.Invoke(reopened, [reopenedView, session])!;
Require(((byte[])replay.Invoke(reopened, [reopenedMoves])!).SequenceEqual(changed), "Cold reopen dropped the proven scenery move.");

var yaw = new SurveyorNativeRecords(route, 0, 9);
yaw.SetActorPose(moved, before.Position, 0u);
Reject(() => capture.Invoke(adapter, [yaw.Encode(), session]));
var sector = new SurveyorNativeRecords(route, 0, 9);
sector.SetActorPose(moved, destination with { SectorX = 1 });
Reject(() => capture.Invoke(adapter, [sector.Encode(), session]));
Reject(() => capture.Invoke(adapter, [changed, route]));
reopenedInputs["route/mapfile_index.obs"][20] ^= 1;
Reject(() => verify.Invoke(reopened, [reopenedInputs]));

File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true, actor = moved, originalActors = routeOwners.Count, profileReferences = Count("ProfileReferences"),
    trackside = Count("TracksideActors"), originalMembers = members.Count, movedActors = 1, refused = 6,
    exactProfileRetention = true,
    assembly = SurveyorAuthoring93.Hash(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location)),
}));

static void Reject(Action action)
{
    try { action(); }
    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { return; }
    throw new InvalidDataException("The Highland OBS editor accepted a foreign modification.");
}

static void Require(bool condition, string reason)
{
    if (!condition) throw new InvalidDataException(reason);
}
