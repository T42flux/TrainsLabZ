using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
const BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic;
string fixture = args[0], output = args[1];
bool baseline = args.Length > 2 && args[2] == "baseline";
var game = typeof(AssetLoader).Assembly;
var validate = game.GetType("TrainzLab.Assets.ClassicSourceSplines98", true)!.GetMethod("ValidateOwnerMetadata", Static)!;
var read = typeof(AssetLoader).GetMethod("ReadLocalSpline98", Static)!;
var show = typeof(TrackNetwork).GetMethod("MapShowsRail98", Instance);
var checks = new List<string>();
var imported = Directory.EnumerateFiles(Path.Combine(fixture, "raw"), "config.txt", SearchOption.AllDirectories)
    .Order().Select(File.ReadAllText).ToArray();
foreach (var (text, flag) in imported.Zip(new bool?[] { false, true, null }))
{
    string? error = Refusal(validate, "config.txt", Encoding.UTF8.GetBytes(text), null);
    Check(error is null ? !baseline || flag is null : baseline && flag is not null && error.Contains("visible-on-minimap"),
        $"ordinary raw {flag?.ToString() ?? "omitted"} flag eligibility");
}
if (!baseline)
{
    Check(Refusal(validate, "config.txt", Encoding.UTF8.GetBytes(imported[2] + "\nvisible-on-minimap 2\n"), null)
        ?.Contains("must be 0 or 1") == true, "raw nonboolean number refuses");
    Check(Refusal(validate, "config.txt", Encoding.UTF8.GetBytes(imported[1].Replace("istrack 1", "istrack 0\ntype fence")), null)
        ?.Contains("nonrail") == true, "explicit visible nonrail overlay requires its own renderer");
    Check(Refusal(read, Descriptor("1"), "1:1", "invalid", 0, 1, null, null)
        ?.Contains("visibility") == true, "prepared numeric surrogate refuses instead of silently changing visibility");

    var profiles = new Dictionary<string, SplineAssetInfo>();
    var handles = new List<LinkHandle>();
    var paths = new Dictionary<uint, int[]>();
    var styles = new List<SplineStyleRun>();
    for (int i = 0; i < 3; i++)
    {
        var wire = $"8123456:{196495 + i}";
        profiles.Add(wire, (SplineAssetInfo)read.Invoke(null,
            [Descriptor(i == 0 ? "false" : i == 1 ? "true" : null), wire, "Minimap control", 0, 1, null, null])!);
        handles.Add(new() { Handle = (uint)i, Kind = "tLnk", Class = "rail", Kuid = wire, KnotA = i * 2,
            KnotB = i * 2 + 1, A = [0, 0, i * 10], B = [20, 0, i * 10], LengthM = 20 });
        paths.Add((uint)i, [i * 2, i * 2 + 1]);
        styles.Add(new() { VertexStart = i * 2, VertexCount = 2, KuidUser = 8123456, KuidContent = 196495 + i });
    }
    var assets = new SceneAssets
    {
        MapId = "test", MapName = "Authored minimap", Terrain = null!,
        Track = new() { Vertices = [0, 0, 0, 20, 0, 0, 0, 0, 10, 20, 0, 10, 0, 0, 20, 20, 0, 20],
            Edges = [0, 1, 2, 3, 4, 5], Junctions = [] },
        TrackStyles = styles, RoadStyles = [], FenceStyles = [], WireStyles = [], TreeStyles = [],
        LinkHandles = handles, SourceLinkPaths = paths, Bridges2 = [], LegacyBridges = [], SplineAssets = profiles,
        TrackMaterials = null!, Portals = [], Meshes = [], Placements = [], Consists = [], Materials = [], Textures = [], Counts = null!,
    };
    var network = TrackNetwork.CreateSimNetwork(assets, smoothSampling: false);
    var visibility = Enumerable.Range(0, 3).Select(i => (bool)show!.Invoke(network, [i])!).ToArray();
    Check(visibility.SequenceEqual(new[] { false, true, true }) && network.EdgeCount == 3 &&
        Enumerable.Range(0, 3).All(i => network.Edge(i).Length == 20 && network.Edge(i).Class == 0),
        "typed legacy Driver handles suppress only the hidden overlay edge, preserving all physical rails");
}
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, baseline, assembly = game.Location, checks,
}, new JsonSerializerOptions { WriteIndented = true }));

void Check(bool valid, string label)
{
    if (!valid) throw new InvalidDataException(label);
    checks.Add(label);
    Console.WriteLine("PASS " + label);
}
static string? Refusal(MethodInfo method, params object?[] arguments)
{
    try { _ = method.Invoke(null, arguments); return null; }
    catch (TargetInvocationException failure) when (failure.InnerException is InvalidDataException error) { return error.Message; }
}
static JsonElement Descriptor(string? visibility)
{
    const string body = """{"class":"rail","length":8,"type":"","upright":0,"silent":false,"grounded":null,"roles":{"body":[{"id":0,"file":"body","length":8}]}""";
    using var doc = JsonDocument.Parse(body + (visibility is null ? "" : ",\"visibleOnMinimap\":" + visibility) + "}");
    return doc.RootElement.Clone();
}
