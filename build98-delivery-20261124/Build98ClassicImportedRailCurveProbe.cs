using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

string root = args[0], output = args[1];
bool baseline = args.Length > 2 && args[2] == "baseline";
using var before = args.Length > 2 && !baseline ? JsonDocument.Parse(File.ReadAllBytes(args[2])) : null;
bool baseOnly = args.Length > 3 && args[3] == "base-only";
const int owner = 197541, user = 8123456;
const uint handle = 47;
Vector3[] vertices = [new(101, 3, 64), new(101, 3, 76), new(110, 3, 76), new(110, 3, 85)];
var assembly = typeof(AssetLoader).Assembly;
var materials = new List<MaterialData>();
var sourceMeshes = new List<MeshData>();
var textures = new Dictionary<string, TextureImage>();
var styles = new Dictionary<string, SplineAssetInfo>();
var checks = new List<string>();
var cases = new List<object>();
Type addons = assembly.GetType("TrainzLab.Assets.LocalKuidAddons98", true)!;
typeof(AssetLoader).GetMethod("LoadLocalAddon98", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null,
    [root, Path.Combine(root, "converted", "8123456-197541-2"), new SurveyorNativeKuid(owner, user | (2u << 25)),
        materials, sourceMeshes, textures, styles, null, Activator.CreateInstance(addons, true)!, false]);
var style = styles.Values.Single();
string baseStyle = $"{user}:{owner}";
var materialNames = materials.Select(m => m.Name.Split('*')[0]).ToArray();

uint[] endpoints = [0, 1, 2, 1, 2, 3];
var smooth = SmoothRailPath.Build(vertices, endpoints, sourceSample: (edge, t) =>
{
    Vector3 a = vertices[endpoints[edge * 2]], b = vertices[endpoints[edge * 2 + 1]];
    float bow = 2f * MathF.Sin(MathF.PI * t);
    return (Vector3.Lerp(a, b, t) + new Vector3(0, 1f + bow * bow, 0),
        b - a + new Vector3(0, 4f * MathF.PI * MathF.Sin(2f * MathF.PI * t), 0));
});
foreach (bool reverse in new[] { false, true })
foreach (bool storedReverse in new[] { false, true })
foreach (bool exact in new[] { false, true })
{
    if (baseOnly && exact) continue;
    if (exact) styles.Remove(baseStyle);
    else styles[baseStyle] = style;
    int[] authored = reverse ? [3, 2, 1, 0] : [0, 1, 2, 3];
    Vector3 start = vertices[authored[0]], end = vertices[authored[^1]];
    var scene = new SceneAssets
    {
        MapId = "classic-role-fit-driver-curve", MapName = "Independent Driver rail curve",
        NativeSplineIdentities = true,
        Terrain = new() { Vertices = [], Indices = [], Sections = [] },
        Track = new() { Vertices = vertices.SelectMany(Components).ToArray(), Edges = endpoints, Junctions = [] },
        TrackStyles = [new() { VertexStart = 0, VertexCount = vertices.Length, KuidUser = user, KuidContent = owner }],
        RoadStyles = [], FenceStyles = [], WireStyles = [], TreeStyles = [],
        SourceLinkPaths = new() { [handle] = storedReverse ? authored.Reverse().ToArray() : authored },
        LinkHandles = [new() { Handle = handle, Kind = "tSkt", Class = "rail", Kuid = exact ? style.Kuid : baseStyle,
            KnotA = authored[0], KnotB = authored[^1], A = Components(start), B = Components(end), LengthM = 30f }],
        Bridges2 = [], LegacyBridges = [], SplineAssets = styles, TrackMaterials = new() { Rail = 0, Sleeper = 0, Ballast = 0 },
        Portals = [], Consists = [], Counts = new(), Materials = materials, Textures = textures,
        Meshes = sourceMeshes, Placements = [],
    };
    string label = $"reverse={reverse}, storedReverse={storedReverse}, exact={exact}";
    List<BentSplineMesh> outputMeshes;
    try { outputMeshes = SplineBuilder.Build(scene, [], smooth, true, false).BentMeshes; }
    catch (InvalidDataException ex) when (baseline && exact && ex.Message.Contains("authored path style mismatch"))
    {
        checks.Add(label + " captures r724 exact-role source style refusal");
        cases.Add(new { reverse, storedReverse, exact, error = ex.Message });
        continue;
    }
    var groups = outputMeshes.GroupBy(mesh => materialNames[mesh.MaterialId]).ToDictionary(g => g.Key, g => g.ToArray());
    var first = Samples(groups["amber"], 0);
    var last = Samples(groups["indigo"], 1);
    var middle = Samples(groups["jade"], 0);
    float totalLength = Enumerable.Range(0, 3).Sum(smooth.EdgeLength);
    var expectedFirst = Expected(0, 1.5f);
    var expectedLast = Expected(totalLength, 3.5f);
    var expectedMiddle = Enumerable.Range(1, (int)MathF.Ceiling(totalLength / 6f) - 1)
        .Select(n => Expected(n * 6f - .25f, 2.5f)).ToArray();
    string bodyHash = Hash(groups["ribbon"].Concat(groups["inlay"]));
    if (baseline)
    {
        Require(first.Length == 1 && last.Length == 1 && middle.Length == 4, label + " captures r724 rail role counts");
        Require(!Close(first[0], expectedFirst) && !Close(last[0], expectedLast), label + " exposes distinct old cap positions");
        Require(expectedMiddle.Length != middle.Length, label + " exposes old divider count following polyline length");
    }
    else
    {
        Require(first.Length == 1 && Close(first[0], expectedFirst), label + " places initiator on the active authored start");
        Require(last.Length == 1 && Close(last[0], expectedLast), label + " places terminator on the active authored end");
        Require(middle.Length == expectedMiddle.Length && middle.Zip(expectedMiddle).All(p => Close(p.First, p.Second)),
            label + " places each divider on the active interior rail samples");
        if (before is not null)
        {
            var row = before.RootElement.GetProperty("cases").EnumerateArray().Single(row =>
                row.GetProperty("reverse").GetBoolean() == reverse &&
                row.GetProperty("storedReverse").GetBoolean() == storedReverse && !row.GetProperty("exact").GetBoolean());
            Require(bodyHash == row.GetProperty("bodyHash").GetString(), label + " keeps exact rail body vertices, normals and indices");
        }
        if (exact && !reverse && !storedReverse)
        {
            var run = scene.TrackStyles[0];
            scene.TrackStyles[0] = new() { VertexStart = 0, VertexCount = vertices.Length, KuidUser = user, KuidContent = owner + 1 };
            Require(RefusesStyle(scene), "exact role cannot bind a different base style run");
            scene.TrackStyles[0] = run;
            styles.Remove(style.Kuid);
            Require(RefusesStyle(scene), "versioned geometry requires the exact admitted asset owner");
            styles[style.Kuid] = style;
        }
    }
    cases.Add(new { reverse, storedReverse, exact, bodyHash, first = first.Select(Components), last = last.Select(Components),
        middle = middle.Select(Components), expectedFirst = Components(expectedFirst), expectedLast = Components(expectedLast),
        expectedMiddle = expectedMiddle.Select(Components), totalLength });

    Vector3 Expected(float distance, float modelHeight)
    {
        float arcFromFirst = reverse ? totalLength - distance : distance;
        for (int edge = 0; edge < 3; edge++)
        {
            float length = smooth.EdgeLength(edge);
            if (arcFromFirst > length && edge < 2)
            {
                arcFromFirst -= length;
                continue;
            }
            float edgeArc = edge == 1 ? length - arcFromFirst : arcFromFirst;
            Vector3 forward = smooth.TangentAt(edge, edgeArc) * (edge == 1 ? -1f : 1f);
            if (reverse) forward = -forward;
            Vector3 right = Vector3.Cross(Vector3.UnitY, forward).Normalized();
            return smooth.PositionAt(edge, edgeArc) + new Vector3(0, .05f, 0) +
                modelHeight * Vector3.Cross(forward, right);
        }
        throw new InvalidDataException("Expected a rail sample");
    }
}

Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    baseline, dllSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))), checks, cases,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {checks.Count} legacy Driver rail curve checks");

void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
    checks.Add(message);
}

static bool Close(Vector3 a, Vector3 b) => (a - b).Length < .003f;
static bool RefusesStyle(SceneAssets scene)
{
    try { TrackNetwork.ResolveHandleSourceEdges(scene, scene.LinkHandles[0].Handle, out _); }
    catch (InvalidDataException ex) when (ex.Message.Contains("authored path style mismatch")) { return true; }
    return false;
}
static float[] Components(Vector3 v) => [v.X, v.Y, v.Z];
static Vector3[] Samples(IEnumerable<BentSplineMesh> meshes, float u) => meshes.SelectMany(mesh =>
    Enumerable.Range(0, mesh.Vertices.Length / 8).Select(v => v * 8)
        .Where(offset => mesh.Vertices[offset + 6] == u && mesh.Vertices[offset + 7] == 0)
        .Select(offset => new Vector3(mesh.Vertices[offset], mesh.Vertices[offset + 1], mesh.Vertices[offset + 2]))).Distinct().ToArray();

static string Hash(IEnumerable<BentSplineMesh> meshes)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    foreach (var mesh in meshes)
    {
        writer.Write(mesh.MaterialId);
        foreach (float value in mesh.Vertices) writer.Write(value);
        foreach (uint value in mesh.Indices) writer.Write(value);
    }
    return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
}
