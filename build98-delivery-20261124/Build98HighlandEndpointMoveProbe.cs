using System.Buffers.Binary;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;

const string sourceHash = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
const string receiptHash = "e7a8dff0ba2adef37f84ed8fbca08db7f25c1f115ec09bbd0f969ade3770062f";
const BindingFlags internalInstance = BindingFlags.Instance | BindingFlags.NonPublic;
string output = Path.GetFullPath(args[1]);
string delivery = Path.GetDirectoryName(output)!;
string rawPath = Path.Combine(delivery, "trainz22-route-dependencies-live98", "highland-trs22-track-graph-r1", "authored_route.trk");
byte[] raw = File.ReadAllBytes(rawPath);
var source = AuthoredRouteData.Read(raw, sourceHash);
byte[] receiptBytes = File.ReadAllBytes(Path.Combine(delivery, "r574-highland-endpoint-refit-source-r3.json"));
Require(Hash(receiptBytes) == receiptHash, "Foreign saved-geometry replay receipt.");
using var receipt = JsonDocument.Parse(receiptBytes);
var root = receipt.RootElement;
var create = typeof(AuthoredRouteData).GetMethod("CreateHighlandEndpointMove98", internalInstance)!;
var canMove = typeof(AuthoredRouteData).GetMethod("CanMoveHighlandEndpoint98", internalInstance)!;
var one = typeof(AuthoredRouteData).GetMethod("WithHighlandEndpointMove98", internalInstance)!;
var many = typeof(AuthoredRouteData).GetMethod("WithHighlandEndpointMoves98", internalInstance)!;
var openGraph = typeof(AuthoredRouteData).GetMethod("OpenHighlandDriverGraph98", internalInstance)!;
var curves = typeof(AuthoredRouteData).GetProperty("HighlandCurves98", internalInstance)!;
var baseline = curves.GetValue(source)!;
var row = baseline.GetType().GetProperty("Item")!;
var eligible = root.GetProperty("eligibleKnots").EnumerateObject().Select(item => uint.Parse(item.Name)).ToHashSet();
Require(eligible.Count == 350 && source.Knots.Keys.All(id => (bool)canMove.Invoke(source, [id])! == eligible.Contains(id)),
    "Managed eligibility differs from the complete original ownership census.");
int samples = 0, changedSpans = 0, rejected = 0;
var editedJournals = new List<SurveyorHighlandEndpointMove98[]>();
foreach (var item in root.GetProperty("proposedGeometry").EnumerateArray()) Replay(item, [item]);
var overlapping = root.GetProperty("overlappingMoves");
Replay(overlapping, overlapping.GetProperty("moves").EnumerateArray().ToArray());
bool checkHeight = Environment.GetEnvironmentVariable("B98_HIGHLAND_ENDPOINT_XYZ") == "1";
if (checkHeight)
{
    byte[] bytes = File.ReadAllBytes(Path.Combine(delivery, "r578-highland-endpoint-xyz-proof.json"));
    Require(Hash(bytes) == "afb5b980efefa35170b20bb16d2b717266d04c2092101550808c545c397c4b0b",
        "Foreign original terminal height proof.");
    using var xyz = JsonDocument.Parse(bytes);
    var terminal = xyz.RootElement.GetProperty("proposedHighland")[0];
    Replay(terminal, [terminal]);
}
foreach (var guard in root.GetProperty("rejectedKnots").EnumerateObject())
{
    uint id = Word(guard.Value, "point");
    var point = source.Knots[id].Point;
    Reject(() => create.Invoke(source, [raw, id, new NativeSectorPoint(point.Sector, point.Position + new Vector3(1f, .5f, 0f))]));
}

var first = editedJournals[0][0];
Reject(() => one.Invoke(source, [raw, first with { TrackIndexSha256 = new string('0', 64) }]));
Reject(() => one.Invoke(source, [raw, first with { VertexIndexSha256 = new string('0', 64) }]));
Reject(() => one.Invoke(source, [raw, first with { SourcePointSha256 = new string('0', 64) }]));
Reject(() => one.Invoke(source, [raw, first with { Sector = first.Sector + 1 }]));
Reject(() => one.Invoke(source, [raw, first with { XBits = BitConverter.SingleToUInt32Bits(720f) }]));
var heightRestricted = checkHeight ? editedJournals[1][0] : first;
Reject(() => one.Invoke(source, [raw, heightRestricted with { ZBits = BitConverter.SingleToUInt32Bits(1f) }]));
Reject(() => one.Invoke(source, [raw, first with { XBits = BitConverter.SingleToUInt32Bits(float.NaN) }]));
Reject(() => many.Invoke(source, [raw, new[] { first, first }]));
Reject(() => many.Invoke(ResetOrReopen([first]), [raw, new[] { first }]));
byte[] stale = raw.ToArray();
stale[^1] ^= 1;
Reject(() => one.Invoke(source, [stale, first]));
Require(ReferenceEquals(ResetOrReopen([]), source), "Undo did not return the exact authored base view.");
Require(Hash(raw) == sourceHash && File.ReadAllBytes(rawPath).AsSpan().SequenceEqual(raw), "Original HPT1 bank was modified.");
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, source = sourceHash, receipt = receiptHash, eligible = eligible.Count, samples, changedSpans, rejected,
    exactUndo = true, overlappingJournalReplay = true, checkHeight
}, new JsonSerializerOptions { WriteIndented = true }));

void Replay(JsonElement fixture, JsonElement[] moves)
{
    var journal = moves.Select(item =>
    {
        uint id = Word(item, "point"), sector = Word(item, "sector");
        var prior = source.Knots[id];
        Require(prior.Point.Sector == sector && Hex(prior.Point.Position) == Text(item, "originalCoordinate"), "Original selected point words differ.");
        var delta = (SurveyorHighlandEndpointMove98)create.Invoke(source, [raw, id, new NativeSectorPoint(sector, Decode(Text(item, "proposedCoordinate")))])!;
        Require(delta.SourcePointSha256 == Text(item, "sourcePointSha256") && delta.AffectedHandles.SequenceEqual(Ids(item, "affected")),
            "Selected point lost its original frame fingerprint or affected handles.");
        return delta;
    }).ToArray();
    var direct = journal.Length == 1 ? (AuthoredRouteData)one.Invoke(source, [raw, journal[0]])! : ResetOrReopen(journal);
    var payload = JsonSerializer.SerializeToUtf8Bytes(journal);
    File.WriteAllBytes(Path.Combine(output, $"endpoint-{samples + 1}.json"), payload);
    var coldJournal = JsonSerializer.Deserialize<SurveyorHighlandEndpointMove98[]>(payload)!;
    Require(journal.SequenceEqual(coldJournal), "Cold journal did not preserve all identity or destination words.");
    var changed = ResetOrReopen(coldJournal);
    var reordered = ResetOrReopen(coldJournal.Reverse().ToArray());
    var graph = (NativeAuthoredTrackRoute)openGraph.Invoke(changed, null)!;
    var overlay = curves.GetValue(changed)!;
    var wanted = Ids(fixture, "affected").ToHashSet();
    var moved = journal.ToDictionary(delta => delta.Knot);
    foreach (var (id, knot) in changed.Knots)
    {
        var before = source.Knots[id];
        if (moved.TryGetValue(id, out var delta))
            Require(knot.Point.Sector == delta.Sector && Bits(knot.Point.Position).SequenceEqual(new[] { delta.XBits, delta.YBits, delta.ZBits }) &&
                ReferenceEquals(knot.Handles, before.Handles) && ReferenceEquals(knot.Groups, before.Groups), "Point overlay changed native topology or point words.");
        else Require(knot == before, "An unrelated knot moved.");
    }
    foreach (var far in fixture.GetProperty("unchangedFarPoints").EnumerateArray())
    {
        var point = changed.Knots[Word(far, "point")].Point;
        Require(point.Sector == Word(far, "sector") && Hex(point.Position) == Text(far, "coordinate"), "A fixed far endpoint changed its coordinate words.");
    }
    Require(ReferenceEquals(changed.Links, source.Links) && ReferenceEquals(changed.SerializedLinks98, source.SerializedLinks98), "Native link ownership changed.");
    foreach (uint id in source.Links.Keys.Where(id => !wanted.Contains(id)))
        Require(ReferenceEquals(row.GetValue(baseline, [id]), row.GetValue(overlay, [id])), "An unaffected source curve was replaced.");
    foreach (var control in fixture.GetProperty("edits").EnumerateArray())
    {
        uint id = Word(control, "span");
        Require(wanted.Remove(id), "Unexpected edited curve identity.");
        string[] original = Geometry(source, id), after = Geometry(changed, id);
        Require(original.SequenceEqual(Hexes(control, "before")) && after.SequenceEqual(Hexes(control, "proposed")) &&
            after.SequenceEqual(Geometry(direct, id)) && after.SequenceEqual(Geometry(reordered, id)),
            $"Native cubic, directions or 128-interval length mismatch at {id}.");
        Require(graph.TryLength((int)id, out float length) && HexWords([BitConverter.SingleToUInt32Bits(length)]) == after[2],
            "The runtime graph did not adopt the refitted arc.");
        changedSpans++;
    }
    Require(wanted.Count == 0, "Incomplete dependency geometry.");
    editedJournals.Add(journal);
    samples++;
}

string[] Geometry(AuthoredRouteData data, uint id)
{
    var fit = row.GetValue(curves.GetValue(data), [id])!;
    var firstDirection = (Vector3)fit.GetType().GetProperty("StartDirection")!.GetValue(fit)!;
    var lastDirection = (Vector3)fit.GetType().GetProperty("EndDirection")!.GetValue(fit)!;
    var cubic = (NativeRailCurve)fit.GetType().GetProperty("Curve")!.GetValue(fit)!;
    Require(cubic.ArcSamples.Count == 129, "The geometry uses a foreign arc sampler.");
    return [HexWords(Bits(firstDirection).Concat(Bits(lastDirection))), HexWords(cubic.Coefficients.Select(BitConverter.SingleToUInt32Bits)),
        HexWords([BitConverter.SingleToUInt32Bits(cubic.Length)])];
}

AuthoredRouteData ResetOrReopen(SurveyorHighlandEndpointMove98[] edits) => (AuthoredRouteData)many.Invoke(source, [raw, edits])!;
void Reject(Action run)
{
    try { run(); }
    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { rejected++; return; }
    throw new InvalidDataException("The endpoint overlay admitted an unsupported identity or geometry.");
}

static string Text(JsonElement item, string field) => item.GetProperty(field).GetString()!;
static uint Word(JsonElement item, string field) => item.GetProperty(field).GetUInt32();
static uint[] Ids(JsonElement item, string field) => item.GetProperty(field).EnumerateArray().Select(value => value.GetUInt32()).ToArray();
static IEnumerable<string> Hexes(JsonElement item, string field) => item.GetProperty(field).EnumerateArray().Select(value => value.GetString()!);
static string Hash(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
static uint[] Bits(Vector3 vector) => [BitConverter.SingleToUInt32Bits(vector.X), BitConverter.SingleToUInt32Bits(vector.Y), BitConverter.SingleToUInt32Bits(vector.Z)];
static string Hex(Vector3 vector) => HexWords(Bits(vector));
static string HexWords(IEnumerable<uint> words)
{
    var values = words.ToArray();
    var buffer = new byte[values.Length * 4];
    for (int i = 0; i < values.Length; i++) BinaryPrimitives.WriteUInt32LittleEndian(buffer.AsSpan(i * 4, 4), values[i]);
    return Convert.ToHexString(buffer).ToLowerInvariant();
}
static Vector3 Decode(string text)
{
    byte[] words = Convert.FromHexString(text);
    float Read(int at) => BitConverter.UInt32BitsToSingle(BinaryPrimitives.ReadUInt32LittleEndian(words.AsSpan(at, 4)));
    return new(Read(0), Read(4), Read(8));
}
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
