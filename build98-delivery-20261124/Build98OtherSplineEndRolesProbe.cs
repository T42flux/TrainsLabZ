using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;

string resources = args[0], output = args[1];
const string style = "-1:100301";
const string map = "highland-valley-industries-legacy";
const BindingFlags staticPrivate = BindingFlags.Static | BindingFlags.NonPublic;
const BindingFlags instancePrivate = BindingFlags.Instance | BindingFlags.NonPublic;
var assets = AssetLoader.Load(resources, map, routeQuickDrive115: true);
var spline = assets.SplineAssets[style];
var bank = assets.Other!;
var links = assets.LinkHandles.Where(link => link.Class == "other" && link.Kuid == style)
    .ToDictionary(link => link.Handle);
const int startMaterial = 40000, endMaterial = 40001;
var replaced = new HashSet<int>();
Label("initiator", startMaterial);
Label("terminator", endMaterial);

void Label(string role, int material)
{
    foreach (var part in spline.Roles[role])
    {
        if (!replaced.Add(part.MeshId) || spline.Roles["body"].Any(body => body.MeshId == part.MeshId))
            throw new InvalidDataException("Role separation requires distinct input meshes.");
        var mesh = assets.Meshes[part.MeshId];
        assets.Meshes[part.MeshId] = new MeshData
        {
            Name = mesh.Name, Vertices = mesh.Vertices, Indices = mesh.Indices,
            AabbMin = mesh.AabbMin, AabbMax = mesh.AabbMax, MaterialId = material,
        };
    }
}

var method = typeof(SplineBuilder).GetMethod("BuildOtherSplines", staticPrivate)!;
SplineBuildStats Draw()
{
    var result = new SplineBuildStats();
    object[] parameters = method.GetParameters().Length == 3
        ? [assets, new List<SplinePlacement>(), result]
        : [assets, new List<SplinePlacement>(), result, true, true];
    method.Invoke(null, parameters);
    typeof(SplineBuildStats).GetMethod("FinishBentMeshes", instancePrivate)!.Invoke(result, null);
    return result;
}
var stats = Draw();

var checks = new List<object>();
bool passed = true;
void Check(string label, bool success, object? evidence = null)
{
    checks.Add(new { label, passed = success, evidence });
    passed &= success;
    Console.WriteLine((success ? "PASS " : "FAIL ") + label);
}

static Vector3 V(float[] values) => new(values[0], values[1], values[2]);
static float Distance(Vector3 a, Vector3 b) => (a.Xz - b.Xz).Length;
static IEnumerable<Vector3> Positions(float[] vertices) =>
    Enumerable.Range(0, vertices.Length / 8)
        .Select(i => new Vector3(vertices[8*i], vertices[8*i+1], vertices[8*i+2]));
float Nearest(int material, Vector3 point) => stats.BentMeshes.Where(mesh => mesh.MaterialId == material)
    .SelectMany(mesh => Positions(mesh.Vertices)).Min(vertex => Distance(vertex, point));

var west = V(links[811].B);
var east = V(links[808].A);
var single = links[733];
var starts = new[] { east, V(single.A) };
var ends = new[] { west, V(single.B) };
// Classify the cap drawing at each physical end by distance to its exact separate
// source mesh. No color, shading, material name or camera coordinate is an oracle.
foreach (var (points, cap, opposite, label) in new[]
    { (starts, startMaterial, endMaterial, "initiator"), (ends, endMaterial, startMaterial, "terminator") })
{
    for (int i = 0; i < points.Length; i++)
    {
        float expected = Nearest(cap, points[i]), other = Nearest(opposite, points[i]);
        Check((i == 0 ? "Welded platform" : "Single platform") + " " + label + " at its source end",
            expected < other, new { expected, other });
    }
}

foreach (uint id in new uint[] { 808, 809, 810 })
{
    var point = V(links[id].B);
    float start = Nearest(startMaterial, point), end = Nearest(endMaterial, point);
    Check($"Welded platform omits caps at interior handle {id}", Math.Min(start, end) > 3,
        new { start, end });
}

int[] pathOrder = assets.SourceLinkPaths[808];
Check("Actual bank stores the east source path in reverse",
    bank.Vertex(pathOrder[^1]) == east && bank.Vertex(pathOrder[0]) == V(links[808].B));
// Give the two spans at knot 850 the same native side. The original selector
// returns no successor on either side even though the projected vertex is shared.
string mapPath = Path.Combine(resources, "maps", map);
var sameSide = File.ReadAllBytes(Path.Combine(mapPath, "authored_route.trk"));
int changedBytes = 0;
for (int offset = 16; offset + 57 < sameSide.Length; offset++)
{
    if (!sameSide.AsSpan(offset, 4).SequenceEqual("xVkt"u8) ||
        BinaryPrimitives.ReadUInt32LittleEndian(sameSide.AsSpan(offset - 4, 4)) != 850)
        continue;
    int groupOffset = offset + 45;
    if (sameSide[groupOffset] != 1 ||
        BinaryPrimitives.ReadUInt32LittleEndian(sameSide.AsSpan(offset + 41, 4)) != 809)
        throw new InvalidDataException("Selected seam differs from the replay input.");
    sameSide[groupOffset] = 0;
    changedBytes++;
}
if (changedBytes != 1) throw new InvalidDataException("Expected one independently varied port group.");
string sameSideSha = Convert.ToHexString(SHA256.HashData(sameSide)).ToLowerInvariant();
var varied = AuthoredRouteData.Read(sameSide, sameSideSha);
typeof(SceneAssets).GetProperty(nameof(SceneAssets.AuthoredRoute))!.SetValue(assets, varied);
stats = Draw();
var seam = V(links[808].B);
float seamStart = Nearest(startMaterial, seam), seamEnd = Nearest(endMaterial, seam);
Check("Native same-side seam keeps both spans' end pieces even on a welded projection",
    seamStart < 3 && seamEnd < 5, new { seamStart, seamEnd, sameSideSha });
var sourceInput = new[] { "link_handles.json", "authored_route.trk", "curve_geometry.json", "other.bin" }
    .ToDictionary(file => file, file => Hash(Path.Combine(mapPath, file)));
Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed, assembly = Hash(typeof(AssetLoader).Assembly.Location), sourceInput, checks,
}, new JsonSerializerOptions { WriteIndented = true }));
return passed ? 0 : 1;

static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
