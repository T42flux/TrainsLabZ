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
const uint routed = 47, user = 8123456;
const int revision = 2;
Vector3[] forward = [new(101, 3, 64), new(101, 3, 76), new(110, 3, 76), new(110, 3, 85)];
uint[] edges = [0, 1, 1, 2, 2, 3];
var assembly = typeof(AssetLoader).Assembly;
var addon = assembly.GetType("TrainzLab.Assets.LocalKuidAddons98", true)!;
var checks = new List<string>();
var evidence = new List<object>();

foreach (uint content in new uint[] { 197542, 197543 })
{
    var materials = new List<MaterialData>();
    var sourceMeshes = new List<MeshData>();
    var textures = new Dictionary<string, TextureImage>();
    var splines = new Dictionary<string, SplineAssetInfo>();
    var key = new SurveyorNativeKuid(content, user | ((uint)revision << 25));
    typeof(AssetLoader).GetMethod("LoadLocalAddon98", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null,
        [root, Path.Combine(root, "converted", $"{user}-{content}-{revision}"), key,
            materials, sourceMeshes, textures, splines, null, Activator.CreateInstance(addon, true)!, false]);
    var asset = splines.Values.Single();
    foreach (bool reverse in new[] { false, true })
    {
        var points = reverse ? forward.Reverse().ToArray() : forward;
        var packed = Render(points, unchecked((int)key.PackedUser), (int)content, false);
        var projected = Render(points, key.User, (int)content, false);
        var backwards = Render(points, key.User, (int)content, true);
        var otherStyle = Render(points, key.User, (int)content + 1, false);
        var label = $"{asset.Class} reverse={reverse}";
        Require(packed.Count == 5 && Endpoints(packed, points), label + " packed style control draws all role groups at expected endpoints");
        Require(otherStyle.Count == 0, label + " refuses to alias another content ID");
        if (baseline)
        {
            Require(projected.Count == 0 && backwards.Count == 0, label + " captures earlier projected-style geometry omission");
        }
        else
        {
            Require(projected.Count == 5 && Endpoints(projected, points), label + " exact asset draws from its base style run");
            Require(backwards.Count == 5 && Endpoints(backwards, points), label + " respects source direction when its stored path is reversed");
            Require(Hash(packed) == Hash(projected) && Hash(packed) == Hash(backwards),
                label + " retains the control's complete fitted geometry bytes");
        }
        evidence.Add(new { asset.Class, reverse, packed = Hash(packed), projected = Hash(projected), backwards = Hash(backwards) });
    }

    List<BentSplineMesh> Render(Vector3[] points, int styleUser, int styleContent, bool reversedPath)
    {
        var bank = new TrackData { Vertices = points.SelectMany(Coordinates).ToArray(), Edges = edges, Junctions = [] };
        var run = new SplineStyleRun { VertexStart = 0, VertexCount = points.Length, KuidUser = styleUser, KuidContent = styleContent };
        var scene = new SceneAssets
        {
            MapId = "classic-legacy-road-fence-style", MapName = "Independent road and fence style",
            Terrain = new() { Vertices = [], Indices = [], Sections = [] },
            NativeSplineIdentities = true, Track = new() { Vertices = [], Edges = [], Junctions = [] },
            Roads = asset.Class == "road" ? bank : null, Fences = asset.Class == "fence" ? bank : null,
            TrackStyles = [], RoadStyles = asset.Class == "road" ? [run] : [],
            FenceStyles = asset.Class == "fence" ? [run] : [], WireStyles = [], TreeStyles = [],
            SourceLinkPaths = new() { [routed] = reversedPath ? [3, 2, 1, 0] : [0, 1, 2, 3] },
            LinkHandles = [new() { Handle = routed, Kind = "tSkt", Class = asset.Class, Kuid = asset.Kuid,
                KnotA = 0, KnotB = 3, A = Coordinates(points[0]), B = Coordinates(points[^1]), LengthM = 30 }],
            Bridges2 = [], LegacyBridges = [], SplineAssets = splines, TrackMaterials = new() { Rail = 0, Sleeper = 0, Ballast = 0 },
            Portals = [], Consists = [], Counts = new(), Materials = materials, Textures = textures, Meshes = sourceMeshes, Placements = [],
        };
        return SplineBuilder.Build(scene, [], null, true, true).BentMeshes;
    }

    bool Endpoints(List<BentSplineMesh> parts, Vector3[] points) =>
        AtEndpoint(parts, "amber*m.notex", 0, points[0]) && AtEndpoint(parts, "indigo*m.notex", 1, points[^1]);

    bool AtEndpoint(List<BentSplineMesh> parts, string material, float u, Vector3 point)
    {
        var rows = parts.Where(row => materials[row.MaterialId].Name == material).ToArray();
        if (rows.Length != 1) return false;
        float[] vertices = rows[0].Vertices;
        return Enumerable.Range(0, vertices.Length / 8).Select(i => i * 8).Any(i => vertices[i + 6] == u &&
            vertices[i + 7] == 0f && (new Vector2(vertices[i], vertices[i + 2]) - point.Xz).Length < .003f);
    }
}

Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    baseline, dllSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))), checks, evidence,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {checks.Count} legacy Driver road and fence style checks");

void Require(bool value, string message)
{
    if (!value) throw new InvalidDataException(message);
    checks.Add(message);
}
static float[] Coordinates(Vector3 position) => [position.X, position.Y, position.Z];
static string Hash(IEnumerable<BentSplineMesh> parts)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    foreach (var row in parts)
    {
        writer.Write(row.MaterialId);
        foreach (float value in row.Vertices) writer.Write(value);
        foreach (uint index in row.Indices) writer.Write(index);
    }
    return Convert.ToHexString(SHA256.HashData(stream.ToArray()));
}
