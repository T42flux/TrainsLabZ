#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

const BindingFlags Hidden = BindingFlags.NonPublic;
const BindingFlags Static = Hidden | BindingFlags.Static;
const BindingFlags Instance = Hidden | BindingFlags.Instance;
string delivery = Path.GetFullPath("build98-delivery-20261124");
string output = args[1];
var checks = new List<string>();
var assembly = typeof(AssetLoader).Assembly;
Directory.CreateDirectory(output);

string map = Path.Combine(delivery, "r624-older-highland-scene-r3", "TrainzResources",
    "maps", "highland-valley-industries-legacy");
byte[] source = File.ReadAllBytes(Path.Combine(map, "native-source", "route", "mapfile.obs"));
Check(Hash(source) == "68bac08a2ffefd256d4578838122b23c55aafcda0a75a32fd8119b19d2ccfd38", "Older Highland source OBS9 matches its retained hash");
var records = new SurveyorNativeRecords(source, 0, 9);
Type marker = assembly.GetType("TrainzLab.Engine.MissingSceneryOccurrence98", true)!;
var readMarker = marker.GetMethod("TryRead", Static)!;
var cases = new[]
{
    (Id: 10u, Kuid: new SurveyorNativeKuid(101078, 30501), Position: new Vector3(1374.1561279296875f, 0, -727.6777963638306f)),
    (Id: 46u, Kuid: new SurveyorNativeKuid(314, 4294967284), Position: new Vector3(1870.07421875f, 0, -120.55165100097656f))
};
using var mapped = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(map, "source_scenery.json")));
foreach (var entry in cases)
{
    var row = records.Records.Single(record => record.Id == entry.Id);
    var placement = mapped.RootElement.GetProperty("records").EnumerateArray()
        .Single(record => record.GetProperty("recordId").GetUInt32() == entry.Id);
    object?[] parameters = [source, row, null, null];
    Check(placement.GetProperty("placementIndices").GetArrayLength() == 0 &&
        (bool)readMarker.Invoke(null, parameters)!, $"Unresolved source actor {entry.Id} admits a marker");
    object occurrence = parameters[2]!;
    Check((SurveyorNativeKuid)marker.GetProperty("Resource")!.GetValue(occurrence)! == entry.Kuid &&
        (Vector3)marker.GetProperty("Position")!.GetValue(occurrence)! == entry.Position,
        $"Marker keeps exact KUID and world position for actor {entry.Id}");
}
foreach (uint id in new uint[] { 139, 144 })
{
    var row = records.Records.Single(record => record.Id == id);
    Check(!(bool)readMarker.Invoke(null, [source, row, null, null])!, $"Functional or camera actor {id} does not acquire a scenery marker");
}
var isOrdinary = marker.GetMethod("IsOrdinary", Static)!;
Check(!(bool)isOrdinary.Invoke(null, [0x6d4f424au, new SurveyorNativeKuid(60014, 44179)])! &&
    !(bool)isOrdinary.Invoke(null, [0x6d6f6273u, new SurveyorNativeKuid(uint.MaxValue, uint.MaxValue)])!,
    "World origin and null resource remain invisible");
Check(source.SequenceEqual(records.Encode()), "Marker reads preserve every OBS byte");

string routeReceipt = Path.Combine(delivery, "r750-classic-playtest-checks", "route-save-f2", "result.json");
using var route = JsonDocument.Parse(File.ReadAllBytes(routeReceipt));
string yard = Path.Combine(route.RootElement.GetProperty("assets").GetString()!, "maps", "miniature-import-yard");
byte[] yardObs = File.ReadAllBytes(Path.Combine(yard, "native-source", "route", "mapfile.obs"));
byte[] yardLedger = File.ReadAllBytes(Path.Combine(yard, "source_scenery.json"));
using var yardMapping = JsonDocument.Parse(yardLedger);
var authority = NativeMapNameSource.Load(yard).SourceHashes;
Check(!yardMapping.RootElement.TryGetProperty("sourceObsSha256", out _) &&
    authority["mapfile.obs"] == Hash(yardObs) && authority["source_scenery.json"] == Hash(yardLedger),
    "The generic yard's unembedded hash pair is verified by its existing native map authority");
if (typeof(Scene).GetMethod("ReadOriginalMissingScenery98", Static) is { } readCold)
{
    using var reports = new StringWriter();
    TextWriter previous = Console.Error;
    object[] yardMarkers;
    try
    {
        Console.SetError(reports);
        yardMarkers = ((IEnumerable)readCold.Invoke(null, [yard, "miniature-import-yard"])!).Cast<object>().ToArray();
    }
    finally { Console.SetError(previous); }
    Check(yardMarkers.Length == 0 && reports.ToString().Length == 0,
        "The exact empty generic yard reads without markers or a missing-field warning");
    const string paired = "D:/moved-from-C/trainsimarchive/TrainsLabZ/artifacts/build93-validation-20261109/" +
        "r672-two-classic-routes-local/TrainzResources/maps";
    const string olderMap = "highland-valley-industries-legacy";
    var olderMarkers = ((IEnumerable)readCold.Invoke(null, [Path.Combine(paired, olderMap), olderMap])!)
        .Cast<object>().ToArray();
    Check(cases.All(entry => olderMarkers.Any(occurrence =>
        (SurveyorNativeKuid)marker.GetProperty("Resource")!.GetValue(occurrence)! == entry.Kuid &&
        (Vector3)marker.GetProperty("Position")!.GetValue(occurrence)! == entry.Position)),
        "The authenticated Older Highland ledger reports both real scenery markers");
    const string northbayMap = "northbay-county-ts10";
    var northbayMarkers = ((IEnumerable)readCold.Invoke(null, [Path.Combine(paired, northbayMap), northbayMap])!)
        .Cast<object>().ToArray();
    Check(northbayMarkers.Any(occurrence =>
        (SurveyorNativeKuid)marker.GetProperty("Resource")!.GetValue(occurrence)! == new SurveyorNativeKuid(27979, 44700)),
        "The exact Northbay OBS8 and its embedded ledger hash admit the reported scenery group");
}

const string Name = "8123456-196432-2";
var key = new SurveyorNativeKuid(196432, 8123456u | (2u << 25));
string prepared = Path.Combine(delivery, "r722-classic-scenery-lighting-host-r4", "host-prepared");
string root = Path.Combine(output, "installed");
string folder = Path.Combine(root, "converted", Name);
string textureDir = Path.Combine(root, "textures");
Directory.CreateDirectory(folder);
Directory.CreateDirectory(textureDir);
foreach (string file in Directory.GetFiles(Path.Combine(prepared, "converted", Name)))
    File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
foreach (string file in Directory.GetFiles(Path.Combine(prepared, "textures")))
    File.Copy(file, Path.Combine(textureDir, Path.GetFileName(file)));
string descriptor = Path.Combine(folder, "asset.json");
string descriptorHash = Hash(File.ReadAllBytes(descriptor));
string geometryHash = Hash(File.ReadAllBytes(Path.Combine(folder, "meshes.bin")));
var load = typeof(AssetLoader).GetMethod("LoadLocalAddon98", Static)!;
var ownerType = assembly.GetType("TrainzLab.Assets.LocalKuidAddons98", true)!;
var lighting = typeof(MaterialData).GetProperty("ClassicLighting98", Instance)!;
var baseline = Load();
int changed = baseline.Materials.FindIndex(material => lighting.GetValue(material) is not null);
Check(changed >= 0, "Installed scenery baseline binds authored independent lighting");
string relative = baseline.Materials[changed].Texture!;
string png = Path.Combine(root, relative["addons/".Length..]);
byte[] exact = File.ReadAllBytes(png);
File.Delete(png);
var missing = Load();
Check(missing.Meshes.Count == baseline.Meshes.Count && missing.Meshes.Zip(baseline.Meshes)
    .All(pair => pair.First.Indices.SequenceEqual(pair.Second.Indices) &&
        pair.First.Vertices.SequenceEqual(pair.Second.Vertices)),
    "Absent PNG leaves all installed geometry");
for (int index = 0; index < baseline.Materials.Count; index++)
{
    var expected = baseline.Materials[index];
    var actual = missing.Materials[index];
    Check(expected.Texture == relative
        ? actual.Texture is null && actual.BaseColor == new Vector4(1, 1, 1, expected.BaseColor.W) &&
            lighting.GetValue(actual) is null && actual.DoubleSided == expected.DoubleSided
        : actual.Texture == expected.Texture && actual.BaseColor == expected.BaseColor &&
            Equals(lighting.GetValue(actual), lighting.GetValue(expected)),
        $"Installed material {index} follows its exact missing-image scope");
}
var gaps = (IDictionary)ownerType.GetField("MissingSceneryTextures98", Instance)!.GetValue(missing.Owner)!;
Check(gaps[key] is string[] names && names.SequenceEqual([relative]), "Absent texture evidence identifies its exact KUID and member");
File.WriteAllBytes(png, "not PNG"u8.ToArray());
bool corrupt = false;
try { _ = Load(); }
catch (TargetInvocationException) { corrupt = true; }
Check(corrupt, "Corrupt PNG still refuses");
File.WriteAllBytes(png, exact);
var recovered = Load();
Check(recovered.Materials.Zip(baseline.Materials).All(pair =>
    pair.First.Texture == pair.Second.Texture && pair.First.BaseColor == pair.Second.BaseColor &&
    Equals(lighting.GetValue(pair.First), lighting.GetValue(pair.Second))) &&
    recovered.Textures[relative].Rgba.SequenceEqual(baseline.Textures[relative].Rgba),
    "Restoring exact PNG recovers authored material and pixels on the next load");
Check(Hash(File.ReadAllBytes(descriptor)) == descriptorHash &&
    Hash(File.ReadAllBytes(Path.Combine(folder, "meshes.bin"))) == geometryHash,
    "Missing and recovered loads leave the installed descriptor and meshes byte-identical");
string rawGas = Path.Combine(delivery, "r750-playtest-missing-scenery-raw-input");
string completeRawState = Path.Combine(output, "raw-complete");
string missingRawState = Path.Combine(output, "raw-missing");
using (var originalGas = File.OpenRead(@"D:/for trainz simulator arm64/cache/internet/0cp28pc32188.cdp"))
{
    Check(ClassicSourceImports98.TryQueue(completeRawState, originalGas), "C# raw importer recognizes the retained gas station CDP");
}
ClassicSourceImports98.QueueFolder(missingRawState, "gas-station",
    Directory.EnumerateFiles(rawGas, "*", SearchOption.AllDirectories)
        .Select(file => (Path.GetRelativePath(rawGas, file).Replace('\\', '/'), (Func<Stream>)(() => File.OpenRead(file)))));
using var gasFull = OpenQueued(completeRawState);
using var gasMissing = OpenQueued(missingRawState);
const string Gas = "converted/-25-471-127/";
using var rawFull = JsonDocument.Parse(Read(gasFull, Gas + "asset.json"));
using var rawMissing = JsonDocument.Parse(Read(gasMissing, Gas + "asset.json"));
var rawGaps = rawMissing.RootElement.GetProperty("missingTextures").EnumerateArray().ToArray();
Check(rawGaps.Length == 1 && rawGaps[0].GetProperty("member").GetString()!.EndsWith("wall.tga", StringComparison.OrdinalIgnoreCase),
    "C# raw scenery intake records the exact absent Primary member");
Check(Read(gasFull, Gas + "meshes.bin").SequenceEqual(Read(gasMissing, Gas + "meshes.bin")),
    "C# raw scenery keeps the exact original geometry after image loss");
var rawParts = rawFull.RootElement.GetProperty("materials").EnumerateArray()
    .Zip(rawMissing.RootElement.GetProperty("materials").EnumerateArray()).ToArray();
var changedParts = rawParts.Where(parts => parts.First.GetRawText() != parts.Second.GetRawText()).ToArray();
var whitePart = changedParts.Single();
Check(whitePart.Second.GetProperty("baseColor").EnumerateArray().Select(channel => channel.GetSingle())
    .SequenceEqual([1f, 1f, 1f, whitePart.First.GetProperty("baseColor")[3].GetSingle()]),
    "Only the C# raw gas station wall receives neutral white with its original opacity");
using (var swatch = new MemoryStream(Read(gasMissing, whitePart.Second.GetProperty("texture").GetString()!["addons/".Length..])))
{
    var pixel = StbImageSharp.ImageResult.FromStream(swatch, StbImageSharp.ColorComponents.RedGreenBlueAlpha);
    Check(pixel.Width == 1 && pixel.Height == 1 && pixel.Data.SequenceEqual(new byte[] { 255, 255, 255, 255 }),
        "C# raw fallback PNG is one exact opaque white pixel");
}

File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    checks, sourceObsSha256 = Hash(source), descriptorHash, geometryHash, absentMember = relative,
    assemblySha256 = Hash(File.ReadAllBytes(assembly.Location))
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {checks.Count} missing scenery source and installed receiver checks");

(List<MaterialData> Materials, List<MeshData> Meshes, Dictionary<string, TextureImage> Textures, object Owner) Load()
{
    var materials = new List<MaterialData>();
    var meshes = new List<MeshData>();
    var textures = new Dictionary<string, TextureImage>();
    object owner = Activator.CreateInstance(ownerType, nonPublic: true)!;
    load.Invoke(null, [root, folder, key, materials, meshes, textures, new Dictionary<string, SplineAssetInfo>(), null, owner, false]);
    return (materials, meshes, textures, owner);
}

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidDataException(name);
    checks.Add(name);
    Console.WriteLine("PASS " + name);
}

static ZipArchive OpenQueued(string state) =>
    ZipFile.OpenRead(Directory.GetFiles(Path.Combine(state, "editing", "kuid-inbox"), "*.tlkuid").Single());

static byte[] Read(ZipArchive package, string member)
{
    using var source = package.GetEntry(member)!.Open();
    using var bytes = new MemoryStream();
    source.CopyTo(bytes);
    return bytes.ToArray();
}

static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
