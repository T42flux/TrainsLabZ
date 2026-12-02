using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

string root = args[0], output = args[1];
bool before = args.Length > 2 && args[2] == "before";
const uint user = 8123456, handle = 47;
var assembly = typeof(AssetLoader).Assembly;
var addons = assembly.GetType("TrainzLab.Assets.LocalKuidAddons98", true)!;
var load = typeof(AssetLoader).GetMethod("LoadLocalAddon98", BindingFlags.NonPublic | BindingFlags.Static)!;
var checks = new List<object>();
int[][] invalid = [[4, 1, 2, 3], [0, -1, 2, 3], [0, 1, 2, 4]];
foreach (uint content in new uint[] { 197541, 197542, 197543 })
{
    var materials = new List<MaterialData>();
    var meshes = new List<MeshData>();
    var textures = new Dictionary<string, TextureImage>();
    var splines = new Dictionary<string, SplineAssetInfo>();
    var key = new SurveyorNativeKuid(content, user | (2u << 25));
    load.Invoke(null, [root, Path.Combine(root, "converted", $"{user}-{content}-2"), key,
        materials, meshes, textures, splines, null, Activator.CreateInstance(addons, true)!, false]);
    var asset = splines.Values.Single();
    var bank = new TrackData
    {
        Vertices = [101, 3, 64, 101, 3, 76, 110, 3, 76, 110, 3, 85],
        Edges = [0, 1, 1, 2, 2, 3], Junctions = [],
    };
    var empty = new TrackData { Vertices = [], Edges = [], Junctions = [] };
    var style = new SplineStyleRun { VertexStart = 0, VertexCount = 4, KuidUser = key.User, KuidContent = (int)content };
    var scene = new SceneAssets
    {
        MapId = "classic-spline-bounds", MapName = "Independent spline path index bounds",
        Terrain = new() { Vertices = [], Indices = [], Sections = [] },
        NativeSplineIdentities = true,
        Track = asset.Class == "rail" ? bank : empty,
        Roads = asset.Class == "road" ? bank : null, Fences = asset.Class == "fence" ? bank : null,
        TrackStyles = asset.Class == "rail" ? [style] : [],
        RoadStyles = asset.Class == "road" ? [style] : [],
        FenceStyles = asset.Class == "fence" ? [style] : [], WireStyles = [], TreeStyles = [],
        SourceLinkPaths = new() { [handle] = [0, 1, 2, 3] },
        LinkHandles = [new() { Handle = handle, Kind = "tSkt", Class = asset.Class, Kuid = asset.Kuid,
            KnotA = 0, KnotB = 3, A = [101, 3, 64], B = [110, 3, 85], LengthM = 30 }],
        Bridges2 = [], LegacyBridges = [], SplineAssets = splines, TrackMaterials = new() { Rail = 0, Sleeper = 0, Ballast = 0 },
        Portals = [], Consists = [], Counts = new(), Materials = materials, Textures = textures, Meshes = meshes, Placements = [],
    };
    var valid = SplineBuilder.Build(scene, [], null, true, true).BentMeshes;
    if (valid.Count == 0) throw new InvalidDataException($"{asset.Class} valid in-range control did not draw.");
    checks.Add(new { asset.Class, validMeshGroups = valid.Count });

    foreach (int[] path in invalid)
    {
        scene.SourceLinkPaths[handle] = path;
        string type, message;
        try
        {
            SplineBuilder.Build(scene, [], null, true, true);
            throw new InvalidOperationException("Invalid source path was accepted.");
        }
        catch (Exception ex) when (ex is IndexOutOfRangeException or InvalidDataException)
        {
            type = ex.GetType().Name;
            message = ex.Message;
        }
        bool passed = before && asset.Class is "road" or "fence"
            ? type == nameof(IndexOutOfRangeException)
            : type == nameof(InvalidDataException) && message == $"handle {handle}: invalid authored source path";
        if (!passed) throw new InvalidDataException($"Unexpected {asset.Class} bounds result: {type}: {message}");
        checks.Add(new { asset.Class, path, type, message });
    }
}
Directory.CreateDirectory(output);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    before, dllSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))), checks,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {checks.Count} imported spline source path bounds checks");
