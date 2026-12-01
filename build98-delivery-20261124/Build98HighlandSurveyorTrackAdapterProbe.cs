using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Native;

string delivery = Path.GetDirectoryName(Path.GetFullPath(args[1]))!;
string graphPath = Path.Combine(delivery, "trainz22-route-dependencies-live98", "highland-trs22-track-graph-r1", "authored_route.trk");
byte[] original = File.ReadAllBytes(graphPath);
using var projection = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(delivery, "r551-highland-surveyor-track-source.json")));
string trackHash = projection.RootElement.GetProperty("sourceTrackSha256").GetString()!;
var source = AuthoredRouteData.Read(original, trackHash);
var nativeBank = new SurveyorNativeTrack(original);
Require(nativeBank.IsPartitioned && nativeBank.RawLinks.Count == 1067 && nativeBank.RawKnots.Count == 1149 &&
    nativeBank.GraphDiagnostics().Count == 0 && nativeBank.Encode().AsSpan().SequenceEqual(original),
    "The Surveyor native bundle codec did not retain the exact Highland Track/VTX bank.");
const BindingFlags InternalInstance = BindingFlags.Instance | BindingFlags.NonPublic;
MethodInfo read = typeof(AuthoredRouteData).GetMethod("ReadHighlandSurveyorTrack98", InternalInstance)!;
MethodInfo open = typeof(AuthoredRouteData).GetMethod("OpenHighlandDriverGraph98", InternalInstance)!;
MethodInfo edit = typeof(AuthoredRouteData).GetMethod("OpenHighlandGraphWithJunctionDelta98", InternalInstance)!;
var (points, assets) = ((Dictionary<uint, SurveyorNativeCoordinate>, IReadOnlyDictionary<uint, SurveyorNativeKuid>))
    read.Invoke(source, new object[] { original })!;
var originalGraph = (NativeAuthoredTrackRoute)open.Invoke(source, null)!;
var originalCatalog = Catalog(originalGraph);
Require(points.Count == 1149 && assets.Count == 1067 && points.Keys.Intersect(assets.Keys).Count() == 512,
    "Native knot and stretch domains were merged.");

foreach (var row in projection.RootElement.GetProperty("knots").EnumerateArray())
{
    uint id = row.GetProperty("id").GetUInt32();
    uint[] words = row.GetProperty("coordinateWords").EnumerateArray().Select(word => word.GetUInt32()).ToArray();
    var point = points[id];
    var nativeKnot = nativeBank.ReadKnot(id);
    Require(nativeKnot.Position == point && nativeKnot.Ports.SequenceEqual(source.Knots[id].Handles) &&
        nativeKnot.Groups.SequenceEqual(source.Knots[id].Groups), "The native bundle codec changed a knot record.");
    uint sector = (uint)(ushort)point.SectorX | ((uint)(ushort)point.SectorY << 16);
    Require(words.SequenceEqual(new[] { sector, point.XBits, point.YBits, point.ZBits }), "A Highland knot coordinate changed.");
    Require(originalCatalog.Branch(id) == row.GetProperty("branch").GetInt32(), "A source junction state changed before replay.");
}

int coefficients = 0, children = 0, reversed = 0;
foreach (var row in projection.RootElement.GetProperty("stretches").EnumerateArray())
{
    uint id = row.GetProperty("id").GetUInt32();
    var stretch = source.SerializedLinks98[id];
    var resource = assets[id];
    var nativeLink = nativeBank.ReadLink(id);
    Require(nativeLink.Asset == resource && nativeLink.Start == stretch.Start && nativeLink.End == stretch.End &&
        nativeLink.Flags == stretch.Flags, "The native bundle codec changed a stretch record.");
    Require(resource.ToString() == row.GetProperty("kuid").GetString() && stretch.Flags == row.GetProperty("flags").GetUInt32() &&
        stretch.Kind == row.GetProperty("tag").GetString() && stretch.RecordOffset == row.GetProperty("hptOffset").GetInt32() + 4,
        "A Highland stretch source locator, flag or exact packed KUID changed.");
    var state = originalCatalog.Build(id);
    var curve = state.Curve!;
    var expected = row.GetProperty("coefficientWords").EnumerateArray().Select(word => word.GetUInt32());
    Require(curve.ArcSamples.Count == 129 && expected.SequenceEqual(curve.Coefficients.Select(BitConverter.SingleToUInt32Bits)) &&
        state.Sector == row.GetProperty("curveSector").GetUInt32() &&
        BitConverter.SingleToUInt32Bits(state.TraversalLength) == row.GetProperty("lengthBits").GetUInt32(),
        "A Highland stretch lost its authored sector, cubic or arc length.");
    coefficients += curve.Coefficients.Count;
    if (!row.TryGetProperty("children", out var owned)) continue;
    Require(owned.GetArrayLength() == stretch.Children.Count, "A Highland bridge lost carried stretches.");
    int index = 0;
    foreach (var child in owned.EnumerateArray())
    {
        var member = stretch.Children[index++];
        Require(member == new AuthoredRouteChild(child.GetProperty("start").GetUInt32(), child.GetProperty("end").GetUInt32(),
            child.GetProperty("id").GetUInt32()) && source.CompositeParents[member.Link] == id,
            "A carried stretch lost its exact bridge owner or direction.");
        children++;
        if (child.GetProperty("reversed").GetBoolean()) reversed++;
    }
}
Require(coefficients == 12804 && children == 137 && reversed == 43, "Incomplete original curve or composite population.");

var retained = JsonNode.Parse(File.ReadAllBytes(Path.Combine(delivery, "r551-highland-surveyor-track-readback.json")))!;
var delta = new JsonObject
{
    ["schema"] = "trainzlab-highland-route-junction-delta/1",
    ["routeKuid"] = "852338:100184:0",
    ["sourceTrackSha256"] = trackHash,
    ["junctions"] = retained["junctionEdits"]!.DeepClone(),
};
var editedGraph = Apply(original, delta);
var editedCatalog = Catalog(editedGraph);
var edits = delta["junctions"]!.AsArray().ToDictionary(row => row!["knot"]!.GetValue<uint>());
foreach (var knot in source.Knots.Values)
{
    if (!edits.TryGetValue(knot.Id, out var change))
    {
        Require(originalCatalog.Branch(knot.Id) == editedCatalog.Branch(knot.Id), "Replay changed an unrelated branch.");
        continue;
    }
    int before = change!["before"]!.GetValue<int>(), after = change["after"]!.GetValue<int>();
    var group = Enumerable.Range(0, knot.Handles.Count).Where(index => knot.Handles[index] != uint.MaxValue)
        .GroupBy(index => knot.Groups[index]).Single(ports => ports.Count() == 1);
    uint incoming = knot.Handles[group.Single()];
    uint[] next = Enumerable.Range(0, knot.Handles.Count).Where(index => knot.Handles[index] != uint.MaxValue &&
        knot.Groups[index] != group.Key).Select(index => knot.Handles[index]).ToArray();
    Require(originalGraph.TryLength((int)incoming, out float length), "Incoming authored junction stretch was lost.");
    var coordinate = new NativeTrackCoordinate((int)incoming, length, source.Links[incoming].End == knot.Id);
    Require(originalGraph.TryContinue(coordinate, true, out int originalExit, out bool originalFacing) &&
        editedGraph.TryContinue(coordinate, true, out int editedExit, out bool editedFacing) &&
        originalExit == next[before] && editedExit == next[after] && originalExit != editedExit &&
        originalFacing == (source.Links[next[before]].Start == knot.Id) && editedFacing == (source.Links[next[after]].Start == knot.Id) &&
        originalCatalog.Branch(knot.Id) == before && editedCatalog.Branch(knot.Id) == after && knot.SelectedBranch == before &&
        ReferenceEquals(originalCatalog.Build(incoming).Curve, editedCatalog.Build(incoming).Curve),
        "A replayed junction changed the original bank, curve or wrong runtime continuation.");
}
Require(edits.Count == 4 && original.SequenceEqual(File.ReadAllBytes(graphPath)), "The branch replay changed raw track bytes.");

var bad = delta.DeepClone();
bad["junctions"]![0]!["sourceRecordSha256"] = new string('0', 64);
Reject(() => Apply(original, bad));
byte[] foreign = (byte[])original.Clone();
foreign[^1] ^= 1;
Reject(() => Apply(foreign, delta));
var repeated = delta.DeepClone();
var rows = repeated["junctions"]!.AsArray();
rows.Add(rows[0]!.DeepClone());
Reject(() => Apply(original, repeated));

int? editorMeshes = null;
bool proceduralRailRetained = false;
if (Environment.GetEnvironmentVariable("B98_HIGHLAND_SURVEYOR_ASSETS") is { Length: > 0 } stage)
{
    string gndPath = Path.Combine(delivery, "r549-highland-surveyor-ground-r2", "mapfile.gnd");
    var assetsScene = AssetLoader.Load(stage, "highland-valley-industries-trs22", routeQuickDrive115: true);
    var editorGeometry = new SurveyorSourceGeometry20(assetsScene,
        new SurveyorNativeGround(File.ReadAllBytes(gndPath)), assetsScene.Terrain, new HashSet<uint>());
    var built = editorGeometry.Build(original);
    Require(built.TrkSha256 == trackHash && built.Points.Count == points.Count &&
        built.NativeCurves.Count == assets.Count && built.Points.All(row => row.Value == points[row.Key]),
        "The actual Surveyor geometry owner changed or skipped authored points and curves.");
    foreach (var row in projection.RootElement.GetProperty("stretches").EnumerateArray())
    {
        uint id = row.GetProperty("id").GetUInt32();
        uint[] words = new[] { row.GetProperty("curveSector").GetUInt32(), row.GetProperty("lengthBits").GetUInt32() }
            .Concat(row.GetProperty("coefficientWords").EnumerateArray().Select(word => word.GetUInt32())).ToArray();
        Require(built.CurveWords[id].SequenceEqual(words), "The editor recomputed original v13 curve words for " + id);
    }
    editorMeshes = built.Meshes.Count;
    Require(editorMeshes > 0, "The Highland editor geometry emitted no meshes.");
    proceduralRailRetained = built.ExternallyRendered.SetEquals(new uint[] { 1142 }) &&
        built.NativeCurves.ContainsKey(1142) && built.Meshes.All(row => row.Handle != 1142) &&
        typeof(SceneAssets).GetProperty("HighlandProceduralTrack98", InternalInstance)!.GetValue(assetsScene) is not null;
    Require(proceduralRailRetained, "The original procedural rail did not retain its single render owner and physical curve.");
}

File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true,
    assembly = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(AuthoredRouteData).Assembly.Location))).ToLowerInvariant(),
    trackHash,
    nativeBankBytes = nativeBank.Encode().Length,
    points = points.Count,
    stretches = assets.Count,
    overlappingIds = points.Keys.Intersect(assets.Keys).Count(),
    coefficients, children, reversed,
    branchContinuations = edits.Count,
    refused = 3, editorMeshes, proceduralRailRetained,
}, new JsonSerializerOptions { WriteIndented = true }));

NativeAuthoredTrackRoute Apply(byte[] track, JsonNode change)
{
    using var document = JsonDocument.Parse(change.ToJsonString());
    return (NativeAuthoredTrackRoute)edit.Invoke(source, new object[] { track, document.RootElement })!;
}

static NativePortCurveCatalog Catalog(NativeAuthoredTrackRoute graph) => (NativePortCurveCatalog)typeof(NativeAuthoredTrackRoute)
    .GetProperty("Catalog97f5", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(graph)!;

static void Reject(Action action)
{
    try { action(); }
    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { return; }
    throw new InvalidDataException("The Highland graph accepted an invalid branch delta.");
}

static void Require(bool value, string reason)
{
    if (!value) throw new InvalidDataException(reason);
}
