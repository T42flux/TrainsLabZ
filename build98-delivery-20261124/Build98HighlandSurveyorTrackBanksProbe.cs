using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Backend21;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

const string mapId = "highland-valley-industries-trs22";
const string trackSha = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
const string emptySha = "4c9ae78837116f31db12ac3a15dfdbc195b90ef3365746787c398f443c897d7b";
string delivery = Path.GetDirectoryName(Path.GetFullPath(args[1]))!;
string resources = Environment.GetEnvironmentVariable("B98_HIGHLAND_DRIVER_RESOURCES") ??
    Environment.GetEnvironmentVariable("B98_HIGHLAND_SURVEYOR_ASSETS") ?? Path.Combine(args[0], "TrainzResources");
string stock = Path.Combine(resources, "maps", "usa-city-and-country", "surveyor", "bundles", "447264-100002");
byte[] original = File.ReadAllBytes(Path.Combine(resources, "maps", mapId, "authored_route.trk"));
byte[] session = File.ReadAllBytes(Path.Combine(stock, "session", "profile.trk"));
Require(SurveyorAuthoring93.Hash(original) == trackSha && SurveyorAuthoring93.Hash(session) == emptySha,
    "The test did not receive the proven Highland source and canonical empty session track.");

var bank = new SurveyorTrackBanks20(original, session);
var graph = bank.Graph;
var codec = new SurveyorNativeTrack(original);
var routeCheckpoint = new NativeTrackBank93(original, original, session: false);
var sessionCheckpoint = new NativeTrackBank93(session, session, session: true);
var driverComposition = new NativeTrackComposition93(routeCheckpoint, sessionCheckpoint);
Require(routeCheckpoint.Current.IsPartitioned && !sessionCheckpoint.Current.IsPartitioned &&
    routeCheckpoint.AddedLinks.Count == 0 && routeCheckpoint.RetiredKnots.Count == 0 &&
    driverComposition.RouteSha256 == trackSha && driverComposition.SessionSha256 == emptySha &&
    driverComposition.GraphSha256 == trackSha && driverComposition.CaptureGraphBytes().SequenceEqual(original),
    "The Driver checkpoint did not keep both track banks or reused the wrong source graph.");
Reject<InvalidDataException>(() => new NativeTrackBank93(original, original, session: true));
byte[] changedOriginal = (byte[])original.Clone();
changedOriginal[^1] ^= 1;
Reject<InvalidDataException>(() => new NativeTrackBank93(original, changedOriginal, session: false));
Require(graph.Sha256 == trackSha && bank.SnapshotCombined().AsSpan().SequenceEqual(original), "Combined Highland graph changed source identity.");
foreach (var row in codec.RawKnots)
{
    var point = codec.ReadKnot(row.Id);
    var ports = Enumerable.Range(0, point.Ports.Length).Where(slot => point.Ports[slot] != uint.MaxValue)
        .Select(slot => (slot, point.Ports[slot], point.Groups[slot]));
    Require(point.Position == graph.PointPosition20(row.Id) && graph.PointPorts20(row.Id).SequenceEqual(ports) &&
        graph.ReadJunctionBranch27(row.Id) == original[row.PayloadOffset + 156] && !bank.PointSession20(row.Id),
        "A Highland point, selector, port order or route owner changed.");
}
var layers = bank.LayerReferences();
Require(layers.Count == 1067 && layers.All(r => r.RelativeFile == "route/mapfile.trk" && r.Layer == 0) &&
    layers.Select(r => r.Id).ToHashSet().SetEquals(codec.RawLinks.Select(row => row.Id)) &&
    layers.Count(r => (r.Id & 1) == 1) == 527 &&
    codec.RawKnots.Select(r=>r.Id).Intersect(layers.Select(r => r.Id)).Count() == 512,
    "Track layers lost original route ownership or distinct ID domains.");

var source = AuthoredRouteData.Read(original, trackSha);
var bridge = source.Links.Values.First(row => row.Children.Count > 1);
uint[] expectedAssembly = bridge.Children.Select(child => child.Link).Append(bridge.Id).OrderBy(id => id).ToArray();
Require(graph.AssemblyHandles20(bridge.Children[0].Link).SequenceEqual(expectedAssembly) &&
    expectedAssembly.All(graph.PointDependencyHandles20(bridge.Start).Contains),
    "Modern point dependencies lost a carried curve or its typed parent.");

var assets = AssetLoader.Load(resources, mapId, routeQuickDrive115: true);
var ground = new SurveyorNativeGround(File.ReadAllBytes(Path.Combine(delivery, "r549-highland-surveyor-ground-r2", "mapfile.gnd")));
var owner = new SurveyorSourceGeometry20(assets, ground, assets.Terrain, new HashSet<uint>());
graph.BindSource20(owner);
var packet = graph.CurrentSource20!;
var publication = SurveyorPublicationIdentity21.Validate(assets, original, original, session, packet);
Require(publication.DesiredRouteSha256 == trackSha && publication.DesiredSessionSha256 == emptySha &&
    publication.DesiredCombinedSha256 == trackSha && packet.Points.Count == 1149 && packet.NativeCurves.Count == 1067 &&
    packet.ExternallyRendered.SetEquals(new uint[] { 1142 }), "Prepared Highland packet or separate publication identities differ.");
foreach (var row in codec.RawLinks)
{
    int payload = row.PayloadOffset + (source.Links[row.Id].Kind == "rBkt" ? 4 : 0);
    uint Word(int offset) => BinaryPrimitives.ReadUInt32LittleEndian(original.AsSpan(payload + offset, 4));
    uint[] words = new[] { Word(122), Word(114) }.Concat(Enumerable.Range(0, 12).Select(i => Word(66 + i * 4))).ToArray();
    Require(packet.CurveWords[row.Id].SequenceEqual(words) && source.Links[row.Id].Flags == Word(20),
        "The shared geometry packet changed a Highland stored curve or flag.");
}

var snapshot = bank.Snapshot();
snapshot.Route[50] ^= 1;
snapshot.Session[50] ^= 1;
var encoded = bank.Encode();
Require(encoded.Route.AsSpan().SequenceEqual(original) && encoded.Session.AsSpan().SequenceEqual(session), "Capture leaked mutable original bytes.");
bank.ValidateSave(original, session, encoded.Route, encoded.Session);
graph.RestoreSnapshot20(original);
graph.DiscardRedo20();
graph.ClearHistory20();
Require(graph.Revision == 0 && ReferenceEquals(graph.CurrentSource20, packet) && !graph.InStroke,
    "No-op capture or history changed the Highland generation.");
Reject<InvalidDataException>(() => bank.ValidateSave(original, session, snapshot.Route, encoded.Session));
Reject<InvalidDataException>(() => new SurveyorTrackBanks20(original, snapshot.Session));
Reject<InvalidDataException>(() => new SurveyorTrackBanks20(snapshot.Route, session));
Reject<InvalidDataException>(() => graph.RestoreSnapshot20(snapshot.Route));
Reject<NotSupportedException>(graph.BeginStroke);
Reject<NotSupportedException>(() => graph.WriteJunctionBranch27(90, 1));
Require(graph.Revision == 0 && !graph.InStroke && bank.SnapshotCombined().AsSpan().SequenceEqual(original),
    "Rejected edits changed the existing Highland owner.");

byte[] legacyRoute = File.ReadAllBytes(Path.Combine(stock, "route", "mapfile.trk"));
var legacy = new SurveyorTrackBanks20(legacyRoute, session);
var untouched = legacy.Encode();
legacy.ValidateSave(legacyRoute, session, untouched.Route, untouched.Session);
Require(untouched.Route.AsSpan().SequenceEqual(legacyRoute) && untouched.Session.AsSpan().SequenceEqual(session),
    "The ordinary legacy dual-bank writer changed its existing no-op behavior.");

File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true, trackSha, emptySha, points = codec.RawKnots.Count, stretches = layers.Count,
    nativeCurves = packet.NativeCurves.Count, emittedMeshes = packet.Meshes.Count, overlappingIdentities = 512,
    oddRouteStretches = 527, refused = 8, legacyCapture = true, driverComposition = true,
    assembly = SurveyorAuthoring93.Hash(File.ReadAllBytes(typeof(AuthoredRouteData).Assembly.Location)),
}));

static void Reject<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { return; }
    throw new InvalidDataException("Expected Highland track guard did not refuse the request.");
}

static void Require(bool check, string reason)
{
    if (!check) throw new InvalidDataException(reason);
}
