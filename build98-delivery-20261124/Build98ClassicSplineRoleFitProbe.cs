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
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Native;

string root = args[0], output = args[1];
bool baseline = args.Length > 2 && args[2] == "baseline";
using var previous = !baseline && args.Length > 2 ? JsonDocument.Parse(File.ReadAllBytes(args[2])) : null;
const uint routeHandle = 47;
const uint user = 8123456u | (2u << 25);
const float epsilon = .003f;
var game = typeof(AssetLoader).Assembly;
var loader = typeof(AssetLoader).GetMethod("LoadLocalAddon98", BindingFlags.NonPublic | BindingFlags.Static)!;
var addon = game.GetType("TrainzLab.Assets.LocalKuidAddons98", true)!;
var marker = typeof(SplineAssetInfo).GetProperty("UsesImportedSplineRoles98", BindingFlags.NonPublic | BindingFlags.Instance);
var checks = new List<string>();
var results = new List<object>();
Vector3[] ordered = [new(101, 3, 64), new(101, 3, 76), new(110, 3, 76), new(110, 3, 85)];

foreach (uint content in new uint[] { 197541, 197542, 197543 })
{
    var materials = new List<MaterialData>();
    var sourceMeshes = new List<MeshData>();
    var textures = new Dictionary<string, TextureImage>();
    var splines = new Dictionary<string, SplineAssetInfo>();
    loader.Invoke(null, [root, Path.Combine(root, "converted", $"8123456-{content}-2"), new SurveyorNativeKuid(content, user),
        materials, sourceMeshes, textures, splines, null, Activator.CreateInstance(addon, nonPublic: true)!, false]);
    var spline = splines.Values.Single();
    Check(spline.Roles.Count == 4 && spline.Roles.Values.SelectMany(g => g).All(row => Path.GetFileName(row.File) == "band.im"),
        spline.Class + " uses exact roles with identical basenames");
    Check((marker?.GetValue(spline) is true) != baseline, spline.Class + " expected compiled role marker");

    foreach (bool reverse in new[] { false, true })
    {
        Vector3[] authored = reverse ? ordered.Reverse().ToArray() : ordered;
        var link = new AuthoredRouteLink(routeHandle, 0, 3, 0, "tSkt", spline.Kuid, 0, []);
        var scene = View(spline, authored, materials, sourceMeshes, textures, splines);
        var meshes = SplineBuilder.BuildSurveyorSource20(scene, link, authored.ToList(), true);
        var groups = meshes.GroupBy(m => materials[m.Material].Name.Split('*')[0]).ToDictionary(g => g.Key, g => g.ToArray());
        string direction = reverse ? "reverse" : "forward";
        string label = spline.Class + " " + direction;
        var counts = groups.ToDictionary(row => row.Key, row => row.Value.Sum(mesh => mesh.Indices.Length));
        var first = AxisSamples(groups.GetValueOrDefault("amber") ?? [], 0);
        var last = AxisSamples(groups.GetValueOrDefault("indigo") ?? [], 1);
        var middle = AxisSamples(groups.GetValueOrDefault("jade") ?? [], 0);
        if (!baseline)
        {
            Check(first.Length == 1 && Close(first[0], authored[0]), label + " seats exactly one initiator at the authored start");
            Check(last.Length == 1 && Close(last[0], authored[^1]), label + " seats exactly one terminator at the authored end");
            float step = spline.Class == "rail" ? 6f : 5.1f;
            float head = spline.Class == "rail" ? 0f : 2f;
            Check(middle.Length == 4 && middle.Zip(Enumerable.Range(1, 4))
                .All(row => Close(row.First, At(authored, head + row.Second * step - .25f))), label + " seats dividers on interior body joins");
            if (spline.Class != "rail")
            {
                var bodyStarts = AxisSamples(groups["ribbon"], 0);
                var insetStarts = AxisSamples(groups["inlay"], 0);
                Check(bodyStarts.Length == 5 && insetStarts.Length == 5 && Enumerable.Range(0, 5).All(index =>
                    Close(bodyStarts[index], At(authored, 2f + step * index)) &&
                    Close(insetStarts[index], At(authored, 2f + step * (index + .25f)))), label + " preserves body seam and multipart inset");
            }
            if (spline.Class == "road")
                Check(MathF.Abs(first[0].Y - 4.875f) < epsilon && MathF.Abs(last[0].Y - 6.875f) < epsilon,
                    label + " preserves elevated authored curve and grounded offset");
        }
        results.Add(new { spline.Class, direction, counts, first = Coordinates(first), last = Coordinates(last),
            middle = Coordinates(middle), digest = MeshHash(meshes) });
    }

    if (!baseline)
    {
        // Compare the exact same shape with its receiver provenance cleared to the previous heuristic.
        marker!.SetValue(spline, false);
        var link = new AuthoredRouteLink(routeHandle, 0, 3, 0, "tSkt", spline.Kuid, 0, []);
        var scene = View(spline, ordered, materials, sourceMeshes, textures, splines);
        var meshes = SplineBuilder.BuildSurveyorSource20(scene, link, ordered.ToList(), true);
        string digest = MeshHash(meshes);
        if (previous is not null)
        {
            var old = previous.RootElement.GetProperty("results").EnumerateArray().Single(row =>
                row.GetProperty("Class").GetString() == spline.Class && row.GetProperty("direction").GetString() == "forward");
            Check(digest == old.GetProperty("digest").GetString(), spline.Class + " existing name fallback keeps exact geometry bytes");
        }
        results.Add(new { spline.Class, direction = "stock-style-fallback", digest });
        marker.SetValue(spline, true);
        if (spline.Class == "fence")
        {
            var reversedGraph = View(spline, ordered, materials, sourceMeshes, textures, splines, reverseStorage: true);
            var outputMesh = SplineBuilder.BuildSurveyorSource20(reversedGraph, link, ordered.ToList(), true);
            var amber = AxisSamples(outputMesh.Where(m => materials[m.Material].Name == "amber*m.notex"), 0);
            var indigo = AxisSamples(outputMesh.Where(m => materials[m.Material].Name == "indigo*m.notex"), 1);
            Check(amber.Length == 1 && indigo.Length == 1 && Close(amber[0], ordered[0]) && Close(indigo[0], ordered[^1]),
                "fence preserves source direction when storage traversal runs backward");
        }
    }
}

Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    baseline, dllSha256 = Hash(File.ReadAllBytes(game.Location)), checks, results,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {checks.Count} Classic spline fitting checks");

SceneAssets View(SplineAssetInfo spline, Vector3[] path, List<MaterialData> materials, List<MeshData> meshes,
    Dictionary<string, TextureImage> textures, Dictionary<string, SplineAssetInfo> splines, bool reverseStorage = false)
{
    var stored = reverseStorage ? path.Reverse() : path;
    var sampleVertices = stored.SelectMany(v => new[] { v.X, v.Y, v.Z }).ToArray();
    var edges = Enumerable.Range(0, path.Length - 1).SelectMany(i => new[] { (uint)i, (uint)i + 1 }).ToArray();
    var track = new TrackData { Vertices = sampleVertices, Edges = edges, Junctions = [] };
    var empty = new TrackData { Vertices = [], Edges = [], Junctions = [] };
    var key = spline.Kuid.Split(':');
    var style = new SplineStyleRun { VertexStart = 0, VertexCount = path.Length, KuidUser = int.Parse(key[0]), KuidContent = int.Parse(key[1]) };
    var terrain = new TerrainData
    {
        Vertices = new[] { (0f, 0f), (720f, 0f), (0f, 720f), (720f, 720f) }
            .SelectMany(v => new[] { v.Item1, 1f, v.Item2, 0f, 1f, 0f, 1f, 1f, 1f }).ToArray(),
        Indices = [0, 2, 1, 1, 2, 3], Sections = [new() { VertexCount = 4, HeightMin = 1f, HeightMax = 1f }],
    };
    return new SceneAssets
    {
        MapId = "independent-classic-spline-role-fit", MapName = "Independent role fit", Terrain = terrain,
        NativeSplineIdentities = true, Track = spline.Class == "rail" ? track : empty,
        Roads = spline.Class == "road" ? track : null, Fences = spline.Class == "fence" ? track : null,
        TrackStyles = spline.Class == "rail" ? [style] : [], RoadStyles = spline.Class == "road" ? [style] : [],
        FenceStyles = spline.Class == "fence" ? [style] : [], WireStyles = [], TreeStyles = [],
        SourceLinkPaths = new() { [routeHandle] = (reverseStorage ? Enumerable.Range(0, path.Length).Reverse() : Enumerable.Range(0, path.Length)).ToArray() },
        LinkHandles = [new() { Handle = routeHandle, Kind = "tSkt", Class = spline.Class, Kuid = spline.Kuid,
            KnotA = 0, KnotB = path.Length - 1, A = [path[0].X, path[0].Y, path[0].Z], B = [path[^1].X, path[^1].Y, path[^1].Z] }],
        Bridges2 = [], LegacyBridges = [], SplineAssets = splines, TrackMaterials = new() { Rail = 0, Sleeper = 0, Ballast = 0 },
        Portals = [], Consists = [], Counts = new(), Materials = materials, Textures = textures, Meshes = meshes, Placements = [],
    };
}

void Check(bool pass, string label)
{
    if (!pass) throw new InvalidDataException(label);
    checks.Add(label);
}
static Vector3 At(Vector3[] path, float arc)
{
    for (int i = 0; i + 1 < path.Length; i++)
    {
        float length = (path[i + 1] - path[i]).Length;
        if (arc <= length) return Vector3.Lerp(path[i], path[i + 1], arc / length);
        arc -= length;
    }
    return path[^1];
}
static Vector3[] AxisSamples(IEnumerable<SurveyorSourceMesh20> meshes, float u) => meshes.SelectMany(part =>
    Enumerable.Range(0, part.Vertices.Length / 8).Select(i => i * 8).Where(i => part.Vertices[i + 6] == u && part.Vertices[i + 7] == 0)
        .Select(i => new Vector3(part.Vertices[i], part.Vertices[i + 1], part.Vertices[i + 2]))).Distinct().ToArray();
static bool Close(Vector3 a, Vector3 b) => (a.Xz - b.Xz).Length < epsilon;
static float[][] Coordinates(IEnumerable<Vector3> values) => values.Select(v => new[] { v.X, v.Y, v.Z }).ToArray();
static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static string MeshHash(IEnumerable<SurveyorSourceMesh20> meshes)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    foreach (var part in meshes)
    {
        writer.Write(part.Material);
        foreach (float value in part.Vertices) writer.Write(value);
        foreach (uint value in part.Indices) writer.Write(value);
    }
    return Hash(stream.ToArray());
}
