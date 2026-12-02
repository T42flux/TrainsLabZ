using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;

if (args.Length < 2 || args.Length > 3 || args.Length == 3 && args[2] != "--strict-owner-check")
    throw new ArgumentException("Expected the original/prepared host receipt, fresh output and optional --strict-owner-check.");
var output = Path.GetFullPath(args[1]);
var map = Path.Combine(output, "maps", "fixedtrack-check");
var native = Path.Combine(map, "native-source", "route");
Directory.CreateDirectory(native);
byte[] obs = File.ReadAllBytes(Path.Combine(args[0], "mapfile.obs"));
byte[] trk = File.ReadAllBytes(Path.Combine(args[0], "mapfile.trk"));
string sha = Convert.ToHexString(SHA256.HashData(trk)).ToLowerInvariant();
var authored = AuthoredRouteData.Read(trk, sha);
var members = NativeObsPopulation93.ReadBank93("route/mapfile.obs", obs)
    .Where(actor => actor.Tag == 0x6d465854).ToDictionary(actor => actor.Key.Id);
File.WriteAllBytes(Path.Combine(native, "mapfile.obs"), obs);

// The native OBS and TRK remain complete. Scope the prepared scene to the
// fixed-track owners so this readback can run independently of crossing meshes.
var ledger = JsonNode.Parse(File.ReadAllText(Path.Combine(args[0], "source_scenery.json")))!;
var special = JsonNode.Parse(File.ReadAllText(Path.Combine(args[0], "special_records.json")))!.AsArray();
ledger["records"] = OnlyFixed(ledger["records"]!.AsArray());
var fixedTracks = OnlyFixed(special);
File.WriteAllText(Path.Combine(map, "source_scenery.json"), ledger.ToJsonString());
File.WriteAllText(Path.Combine(map, "source_attachments.json"), "{\"instances\":[]}");
File.WriteAllText(Path.Combine(map, "crossing_data.json"), "{\"instances\":[]}");
string specialPath = Path.Combine(map, "special_records.json");
File.WriteAllText(specialPath, fixedTracks.ToJsonString());
var owners = NativeRouteResourceAcquisition.ReadSceneOwners(Assets());
var expected = fixedTracks.ToDictionary(row => row!["offset"]!.GetValue<int>());
var handleCount = 0;
foreach (var owner in owners)
{
    var row = expected[owner.Offset]!;
    var original = members[row["recordId"]!.GetValue<uint>()];
    var handles = row["outlets"]!.AsArray().Select(outlet => outlet!["handle"]!.GetValue<uint>());
    if (owner.Tag != "TXFm" || owner.Bank98 != "route" || owner.Offset != original.IdOffset + 4 ||
        owner.Kuid != row["kuid"]!.GetValue<string>() || !owner.Handles.SequenceEqual(handles))
        throw new InvalidDataException("Driver fixed-track membership differs from the prepared source.");
    handleCount += owner.Handles.Count;
}
if (owners.Count != members.Count || owners.Count != expected.Count)
    throw new InvalidDataException("Driver fixed-track ownership lost an original actor.");
var acquisition = NativeRouteResourceAcquisition.Initialize(new NativeRouteResourceOwner(authored), Assets());
if (acquisition.Unacquired != handleCount || acquisition.MissingKuids.Count != owners.Count)
    throw new InvalidDataException("The uncovered model was treated as a ready route shape.");

Refuse("sourceKuid", track => track["sourceKuid"] = "1:0:0");
Refuse("outlet handle", track => track["outlets"]![0]!["handle"] = uint.MaxValue);
Refuse("ordered endpoint", track => track["outlets"]![0]!["knots"]![0] = uint.MaxValue);
Refuse("knot use", track => track["knotStates"]![0]![1] = 0);
Refuse("source bank", track => track["bank"] = "session");
File.WriteAllText(specialPath, fixedTracks.ToJsonString());
Console.WriteLine($"Driver joined {owners.Count} native fixed-track owners to {handleCount} exact TRK stretches.");
Console.WriteLine("Missing original shapes remained unacquired. Five corrupted identity/ownership cases refused.");
if (args.Length == 3) CheckStrictIdentity();
string modelRoot = Path.Combine(args[0], "shape");
if (Directory.Exists(modelRoot)) CheckShape(modelRoot);
string productionRoot = Path.Combine(args[0], "production");
if (Directory.Exists(productionRoot)) CheckProductionShape(productionRoot);

void Refuse(string name, Action<JsonNode> change)
{
    var changed = fixedTracks.DeepClone();
    change(changed[0]!);
    File.WriteAllText(specialPath, changed.ToJsonString());
    try { _ = NativeRouteResourceAcquisition.ReadSceneOwners(Assets()); }
    catch (InvalidDataException) { return; }
    throw new InvalidDataException("Driver admitted altered fixed-track " + name);
}

static JsonArray OnlyFixed(JsonArray rows) =>
    new(rows.Where(row => row!["tag"]!.GetValue<string>() == "TXFm").Select(row => row!.DeepClone()).ToArray());

void CheckStrictIdentity()
{
    var altered = ledger.DeepClone();
    altered["records"]![0]!["sourceKuid"] = "351022:25082:99";
    string ledgerPath = Path.Combine(map, "source_scenery.json");
    File.WriteAllText(ledgerPath, altered.ToJsonString());
    try { _ = NativeRouteResourceAcquisition.ReadSceneOwners(Assets()); }
    catch (InvalidDataException)
    {
        File.WriteAllText(ledgerPath, ledger.ToJsonString());
        Console.WriteLine("The second scene ledger refused the correct KUID family with the wrong revision.");
        return;
    }
    throw new InvalidDataException("Driver admitted a fixed track with the wrong scene-ledger revision.");
}

void CheckShape(string root)
{
    using var model = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "receipt.json")));
    var proof = model.RootElement;
    var meshes = new List<MeshData>();
    var materials = new List<MaterialData>();
    var textures = new Dictionary<string, TextureImage>();
    var placements = new List<SceneryPlacementData>();
    var load = typeof(AssetLoader).GetMethod("LoadPortableCatalogueGeometry98",
        BindingFlags.Static | BindingFlags.NonPublic) ?? throw new MissingMethodException("Portable catalogue geometry");
    object?[] input = [root, root, materials, meshes, textures, 0];
    int meshStart = (int)load.Invoke(null, input)!;
    int count = (int)input[5]!;
    if (count != proof.GetProperty("parts").GetInt32() || count <= 0 ||
        fixedTracks.Any(row => row!["sourceKuid"]!.GetValue<string>() != proof.GetProperty("kuid").GetString()))
        throw new InvalidDataException("Fixed-track model provider differs from original saved actor resource.");
    foreach (var source in ledger["records"]!.AsArray())
    {
        var row = expected[source!["recordOffset"]!.GetValue<int>()]!;
        var position = row["position"]!.AsArray();
        int first = placements.Count;
        for (int i = 0; i < count; i++)
            placements.Add(new()
            {
                MeshId = meshStart + i, Name = proof.GetProperty("name").GetString()!,
                Position = new Vector3(position[0]!.GetValue<float>(), position[1]!.GetValue<float>(),
                    position[2]!.GetValue<float>()),
                YawDeg = row["yawDeg"]!.GetValue<float>()
            });
        source["placementIndices"] = new JsonArray(Enumerable.Range(first, count).Select(i => (JsonNode?)i).ToArray());
    }
    File.WriteAllText(Path.Combine(map, "source_scenery.json"), ledger.ToJsonString());
    var loaded = NativeRouteResourceAcquisition.Initialize(new NativeRouteResourceOwner(authored),
        Assets(meshes, placements, materials, textures));
    if (!loaded.Complete || loaded.MissingKuids.Count != 0)
        throw new InvalidDataException("The original placed model failed to initialize the saved fixed stretches.");
    Console.WriteLine($"The compiled portable loader read {count} source mesh parts. Their {placements.Count} supplied occurrences stabilized all {handleCount} fixed stretches.");
}

void CheckProductionShape(string root)
{
    foreach (string source in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
    {
        string target = Path.Combine(map, Path.GetRelativePath(root, source));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.Copy(source, target, overwrite: true);
    }
    using var mapIdentity = JsonDocument.Parse("{\"sourceRoute\":{\"kuid\":\"323914:100132:0\"}}");
    if (RouteCatalogues98.Register(output, "fixedtrack-check")?.Catalogues.ContainsKey("classicFixedTrackShapes") != true)
        throw new InvalidDataException("The production fixed-track bank did not register.");
    var load = typeof(AssetLoader).GetMethod("AppendClassicFixedTrackShapes98",
        BindingFlags.Static | BindingFlags.NonPublic) ?? throw new MissingMethodException("Fixed-track route model placement");
    var meshes = new List<MeshData>();
    var materials = new List<MaterialData>();
    var textures = new Dictionary<string, TextureImage>();
    var placements = new List<SceneryPlacementData>();
    load.Invoke(null, ["fixedtrack-check", map, map, mapIdentity.RootElement, authored, materials, meshes, textures, placements]);
    if (placements.Count != 96 || meshes.Count != 3 || textures.Count != 2)
        throw new InvalidDataException("The production fixed-track bank omitted an original draw or material.");
    string bank = Path.Combine(map, "catalogues", "classic-fixed-track-shapes", "0");
    using var materialOracle = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(bank, "materials.json")));
    foreach (var row in materialOracle.RootElement.EnumerateArray())
    {
        var material = materials[row.GetProperty("id").GetInt32()];
        var lighting = typeof(MaterialData).GetProperty("ClassicLighting98",
            BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(material);
        var wanted = row.GetProperty("classicLighting");
        if (lighting is null || !SameColor("Ambient", "ambient") || !SameColor("Specular", "specular") ||
            !SameColor("Emissive", "emissive") ||
            Bits((float)lighting.GetType().GetProperty("Shininess")!.GetValue(lighting)!) != Bits(wanted.GetProperty("shininess").GetSingle()))
            throw new InvalidDataException("Production fixed-track MATL differs from the original geometry.");

        bool SameColor(string field, string source)
        {
            Vector3 actual = (Vector3)lighting!.GetType().GetProperty(field)!.GetValue(lighting)!;
            var expectedColor = wanted.GetProperty(source);
            return Bits(actual.X) == Bits(expectedColor[0].GetSingle()) &&
                Bits(actual.Y) == Bits(expectedColor[1].GetSingle()) &&
                Bits(actual.Z) == Bits(expectedColor[2].GetSingle());
        }
    }
    var preparedLedger = JsonNode.Parse(File.ReadAllText(Path.Combine(map, "source_scenery.json")))!;
    foreach (var owner in OnlyFixed(preparedLedger["records"]!.AsArray()))
    {
        var row = expected[owner!["recordOffset"]!.GetValue<int>()]!;
        var positions = row["position"]!.AsArray().Select(axis => axis!.GetValue<float>()).ToArray();
        foreach (int index in owner["placementIndices"]!.AsArray().Select(place => place!.GetValue<int>()))
            if ((placements[index].Position - new Vector3(positions[0], positions[1], positions[2])).Length > 0.001f)
                throw new InvalidDataException("Production fixed-track position differs from the original OBS pose.");
    }
    preparedLedger["records"] = OnlyFixed(preparedLedger["records"]!.AsArray());
    File.WriteAllText(Path.Combine(map, "source_scenery.json"), preparedLedger.ToJsonString());
    File.WriteAllText(specialPath, fixedTracks.ToJsonString());
    var acquired = NativeRouteResourceAcquisition.Initialize(new NativeRouteResourceOwner(authored),
        Assets(meshes, placements, materials, textures));
    if (!acquired.Complete) throw new InvalidDataException("Driver failed to initialize the production fixed-track placements.");
    Console.WriteLine("The opt-in route catalogue mounted 96 source-pose placements with their authored MATL and initialized every carried stretch.");

    // Restore the published ledger before isolating a changed geometry member.
    File.Copy(Path.Combine(root, "source_scenery.json"), Path.Combine(map, "source_scenery.json"), overwrite: true);
    File.Copy(Path.Combine(root, "special_records.json"), specialPath, overwrite: true);
    string alteredPath = Path.Combine(bank, "meshes.bin");
    byte[] alteredMesh = File.ReadAllBytes(alteredPath);
    alteredMesh[^1] ^= 1;
    File.WriteAllBytes(alteredPath, alteredMesh);
    try
    {
        load.Invoke(null, ["fixedtrack-check", map, map, mapIdentity.RootElement, authored,
            new List<MaterialData>(), new List<MeshData>(), new Dictionary<string, TextureImage>(), new List<SceneryPlacementData>()]);
    }
    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException)
    {
        File.Copy(Path.Combine(root, "catalogues", "classic-fixed-track-shapes", "0", "meshes.bin"), alteredPath, overwrite: true);
        Console.WriteLine("The production catalogue refused a physically altered mesh member.");
        return;
    }
    throw new InvalidDataException("The production catalogue admitted geometry with changed source bytes.");
}

static uint Bits(float value) => BitConverter.SingleToUInt32Bits(value);

SceneAssets Assets(List<MeshData>? meshes = null, List<SceneryPlacementData>? placements = null,
    List<MaterialData>? materials = null, Dictionary<string, TextureImage>? textures = null) => new()
{
    MapId = "fixedtrack-check", MapName = "Classic fixed track readback", AssetsDir = output,
    AuthoredRoute = authored, Track = null!, Terrain = null!, TrackStyles = [], RoadStyles = [], FenceStyles = [],
    WireStyles = [], TreeStyles = [], Meshes = meshes ?? [], Placements = placements ?? [], Consists = [],
    Materials = materials ?? [], Textures = textures ?? [],
    Bridges2 = null!, LegacyBridges = null!, SplineAssets = [], TrackMaterials = null!, Portals = [], Counts = null!
};
