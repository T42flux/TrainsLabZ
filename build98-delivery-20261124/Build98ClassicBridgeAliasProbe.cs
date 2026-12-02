using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

string output = args[1];
string assets = Env("B98_BRIDGE_ALIAS_ASSETS");
string map = Environment.GetEnvironmentVariable("B98_BRIDGE_ALIAS_MAP") ?? "rosworth-vale-sp2";
string cdpRoot = Env("B98_CLASSIC_TRACK_CDP_ROOT");
var raw = new[] { "hq708q4d2510.cdp", "vy7vs7ar2416.cdp", "fojpp8l62515.cdp", "mnftysn92381.cdp" }
    .Select(name => Path.Combine(cdpRoot, name)).Prepend(Env("B98_BRIDGE_ALIAS_SOURCE")).ToArray();
var input = new[] { ("raw-cdp", raw), ("prepared", new[]
    { Env("B98_BRIDGE_ALIAS_PACKAGE"), Env("B98_CLASSIC_TRACK_PACKAGE") }) };
var activate = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98",
    BindingFlags.Static | BindingFlags.NonPublic)!;
const string identity = "64819:38044:1";
const string alias = "-1:100516";
var key = new SurveyorNativeKuid(38044, 64819 | (1u << 25));
string wire = FormattableString.Invariant($"{unchecked((int)key.PackedUser)}:{key.Content}");
var roles = new Dictionary<string, string>
{
    ["body"] = "stone_tunnel.im",
    ["initiator"] = "stone_tunnel_start/stone_tunnel_start.im",
    ["terminator"] = "stone_tunnel_end/stone_tunnel_end.im",
};
var rails = new[]
{
    (Kuid: "323914:38002:0", User: 323914u, Version: 0u, Content: 38002u, Mesh: "default.im", Length: 1f, Invisible: true),
    (Kuid: "323914:38005:0", User: 323914u, Version: 0u, Content: 38005u, Mesh: "default.im", Length: 1f, Invisible: true),
    (Kuid: "351022:37111:0", User: 351022u, Version: 0u, Content: 37111u, Mesh: "ws_gleis_2.im", Length: 5f, Invisible: false),
    (Kuid: "351022:37112:1", User: 351022u, Version: 1u, Content: 37112u, Mesh: "bau.im", Length: 5f, Invisible: false),
};
const BindingFlags HiddenInstance = BindingFlags.Instance | BindingFlags.NonPublic;
var results = new List<object>();
int failures = 0;
foreach (var (transport, paths) in input)
{
    string phase = "inbox";
    try
    {
        string state = Path.Combine(output, transport, "UserData");
        string inbox = Path.Combine(state, "editing", "kuid-inbox");
        Directory.CreateDirectory(inbox);
        var sourceHashes = paths.ToDictionary(path => path, Hash, StringComparer.Ordinal);
        foreach (string path in paths)
            File.Copy(path, Path.Combine(inbox, Path.GetFileName(path)));
        activate.Invoke(null, [assets, state]);
        phase = "inventory";
        var inventory = ImportedContentInventory98.Read(assets, state).Rows.ToArray();
        foreach (string owner in rails.Select(rail => rail.Kuid).Prepend(identity))
            Require(inventory.Count(row => row.Kuid == owner) == 1, "Startup did not register " + owner);
        phase = "scene-load";
        var scene = AssetLoader.Load(assets, map, false, state);
        var tunnel = scene.SplineAssets[wire];
        var stock = scene.SplineAssets[alias];
        Require(stock.Class == "bridge" && tunnel.Class == "bridge" && tunnel.SegmentLengthM == 20f,
            "The stock bridge or its 20 m alias was not bound.");
        Require(roles.Count == tunnel.Roles.Count, "The tunnel lost an authored mesh role.");
        foreach (var (role, file) in roles)
        {
            int[] expected = stock.Meshes.Where(part => part.File == file).Select(part => part.MeshId).ToArray();
            Require(expected.Length > 0 && tunnel.Roles[role].Select(part => part.MeshId).SequenceEqual(expected),
                "Tunnel geometry differs from the installed stock role " + role);
        }
        var bridge = typeof(SplineAssetInfo).GetProperty("LocalBridge98", HiddenInstance)!
            .GetValue(tunnel)!;
        Require((float)bridge.GetType().GetProperty("Height")!.GetValue(bridge)! == 12f &&
            (float)bridge.GetType().GetProperty("EndLength")!.GetValue(bridge)! == 20f &&
            ((float[])bridge.GetType().GetProperty("Offsets")!.GetValue(bridge)!).SequenceEqual(new[] { -2f, 2f }) &&
            bridge.GetType().GetProperty("Carried")!.GetValue(bridge)!.ToString() == "9:50003:0",
            "The alias altered the tunnel's own height, caps or carried lanes.");
        bool[] directions = (bool[])typeof(SplineAssetInfo).GetProperty("BridgeLaneDirections98", HiddenInstance)!
            .GetValue(tunnel)!;
        Require(directions.SequenceEqual(new[] { false, true }), "The tunnel altered authored direction words.");
        phase = "Drehscheibe rails";
        var railBindings = rails.Select(row =>
        {
            uint packed = row.User | (row.Version << 25);
            var rail = scene.SplineAssets[FormattableString.Invariant($"{unchecked((int)packed)}:{row.Content}")];
            bool invisible = (bool)typeof(SplineAssetInfo).GetProperty("InvisibleInDriver98", HiddenInstance)!
                .GetValue(rail)!;
            bool? visibleOnMinimap = (bool?)typeof(SplineAssetInfo).GetProperty("VisibleOnMinimap98", HiddenInstance)!
                .GetValue(rail);
            var parts = rail.Roles["body"];
            Require(rail.Class == "rail" && rail.SegmentLengthM == row.Length && parts.Count > 0 &&
                parts.All(part => part.File.Equals(row.Mesh, StringComparison.OrdinalIgnoreCase)) &&
                invisible == row.Invisible && visibleOnMinimap == true, "Rail binding differs for " + row.Kuid);
            return new { row.Kuid, row.Length, invisible, visibleOnMinimap, pieces = parts.Count,
                textures = parts.Select(part => scene.Materials[scene.Meshes[part.MeshId].MaterialId].Texture).Distinct().ToArray() };
        }).ToArray();
        Require(!railBindings[0].textures.SequenceEqual(railBindings[1].textures),
            "The two invisible rails lost their separate authored guide textures.");
        Require(sourceHashes.All(source => Hash(source.Key) == source.Value), "Startup altered a supplied asset archive.");
        results.Add(new { transport, sourceHashes, passed = true, tracks = railBindings,
            tunnelRoles = tunnel.Roles.ToDictionary(row => row.Key, row => row.Value.Select(part => part.MeshId)),
            stockSpans = scene.Bridges2.GroupBy(span => span.Kuid).ToDictionary(group => group.Key, group => group.Count()) });
    }
    catch (Exception error)
    {
        failures++;
        results.Add(new { transport, phase, passed = false, error = error.ToString() });
        Console.Error.WriteLine(error);
    }
}

File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(results,
    new JsonSerializerOptions { WriteIndented = true }));
return failures == 0 ? 0 : 1;

static string Env(string name) => Environment.GetEnvironmentVariable(name) ??
    throw new InvalidDataException("Missing required input " + name);

static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
