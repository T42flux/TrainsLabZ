using System.Collections;
using System.Reflection;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

string delivery = Path.GetDirectoryName(Path.GetFullPath(args[1]))!;
string root = Environment.GetEnvironmentVariable("B98_HIGHLAND_DRIVER_RESOURCES") ?? Path.Combine(args[0], "TrainzResources");
string profile = Path.Combine(delivery, "trainz22-route-dependencies-live98", "highland-steaming-chips-session-source");
using var replayProof = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(delivery, "r563-highland-surveyor-scene-readback.json")));
var expected = replayProof.RootElement;
var assets = AssetLoader.Load(root, "highland-valley-industries-trs22", routeQuickDrive115: true);
const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
Type type = typeof(AssetLoader).Assembly.GetType("TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorHighlandObsEditor98", true)!;
var constructor = type.GetConstructor(Internal, null, [typeof(SceneAssets), typeof(string)], null)!;
object editor = constructor.Invoke([assets, profile]);
var bindings = (SurveyorSceneBindings)type.GetProperty("SceneBindings98", Internal)!.GetValue(editor)!;
var permitted = (IReadOnlySet<uint>)type.GetProperty("MovableActorIds98", Internal)!.GetValue(editor)!;
var labels = (IReadOnlyDictionary<SurveyorNativeKuid, string>)type.GetProperty("SceneResourceNames98", Internal)!.GetValue(editor)!;
int Size(string name) => ((IEnumerable)type.GetProperty(name, Internal)!.GetValue(editor)!).Cast<object>().Count();
Require(bindings.Actors.Count == 89 && bindings.LayerOccurrences26.Sum(row => row.PlacementIndices.Length) == 315 &&
    bindings.Unsupported.Count == 0 && labels.Count == 50 && permitted.Count == 36 && assets.Placements.Count == 1149 &&
    Size("RouteActorIds") == 2885 && Size("ProfileReferences") == 397 && Size("TracksideActors") == 392,
    "Installed editor or opaque route ownership differs.");
foreach (var row in bindings.Actors)
    Require(row.PlacementIndices.All(index => bindings.TryActor(index, out var owner) && owner == row.Key),
        "The actual SurveyorSceneBindings resolves a different live actor ID.");

var view = type.GetMethod("SceneProjection", Internal)!;
byte[] original = (byte[])view.Invoke(editor, [false])!;
byte[] session = (byte[])view.Invoke(editor, [true])!;
var capture = type.GetMethod("CaptureMoves", Internal)!;
var replay = type.GetMethod("ReplayMoves", Internal)!;
var members = (IReadOnlyDictionary<string, byte[]>)type.GetMethod("CaptureOriginalMembers", Internal)!.Invoke(editor, null)!;
Require(SurveyorAuthoring93.Hash(original) == expected.GetProperty("sourceViewSha256").GetString() && members.Count == 18 &&
    !((IEnumerable)capture.Invoke(editor, [original, session])!).Cast<object>().Any(), "No-op view differs from its raw scene owners.");

var changed = new SurveyorNativeRecords(original, 0, 9);
foreach (var row in expected.GetProperty("moves").EnumerateArray())
{
    uint actor = row.GetProperty("id").GetUInt32();
    var opening = changed.ReadActor(actor);
    Require(permitted.Contains(actor) && opening.Position.X == row.GetProperty("originalX").GetSingle(), "Lost original writable pose baseline.");
    changed.SetActorPose(actor, opening.Position with { XBits = BitConverter.SingleToUInt32Bits(opening.Position.X + 1f) });
}
byte[] moved = changed.Encode();
bindings.ValidateCompatiblePoseObjects(changed);
var moves = capture.Invoke(editor, [moved, session])!;
Require(((IEnumerable)moves).Cast<object>().Count() == 2 && SurveyorAuthoring93.Hash(moved) == expected.GetProperty("movedViewSha256").GetString() &&
    ((byte[])replay.Invoke(editor, [moves])!).SequenceEqual(moved), "Named and compact moves differ from the independent original byte replay.");

foreach (var row in expected.GetProperty("moves").EnumerateArray())
{
    uint actor = row.GetProperty("id").GetUInt32();
    changed.SetActorPose(actor, bindings.Actor(new(false, actor)).Actor.Position);
}
Require(changed.Encode().SequenceEqual(original), "Clearing two position edits did not recreate the exact starting view.");
_ = type.GetMethod("RequireOriginalMembers", Internal)!.Invoke(editor, [members]);

var sound = new SurveyorNativeRecords(original, 0, 9);
var soundActor = sound.ReadActor(46);
Require(!permitted.Contains(46), "Authored sound actor has no dependent editor movement owner.");
sound.SetActorPose(46, soundActor.Position with { XBits = BitConverter.SingleToUInt32Bits(soundActor.Position.X + 1f) });
try
{
    _ = capture.Invoke(editor, [sound.Encode(), session]);
    throw new InvalidDataException("An unbound authored sound position was accepted.");
}
catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { }

File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true, placedParts = assets.Placements.Count, bindings = bindings.Actors.Count, models = labels.Count,
    positionWriters = permitted.Count, moves = 2, originalMembers = members.Count, exactNoOp = true, attachedSoundRefused = true,
    assembly = SurveyorAuthoring93.Hash(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location)),
}));

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
