using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using OpenTK.Mathematics;
using StbImageSharp;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

const BindingFlags Hidden = BindingFlags.NonPublic;
string evidence = args[1];
string assets = Environment.GetEnvironmentVariable("B98_CLASSIC_GROUND_FIELDS_ASSETS") ??
    Path.Combine(Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!, "TrainzResources");
string fixture = Environment.GetEnvironmentVariable("B98_CLASSIC_GROUND_FIELDS_RECEIPT") ??
    throw new InvalidOperationException("Set B98_CLASSIC_GROUND_FIELDS_RECEIPT.");
using var definition = JsonDocument.Parse(File.ReadAllBytes(fixture));
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", Hidden | BindingFlags.Static)!;
var checks = new JsonArray();
var results = new JsonArray();

foreach (var item in definition.RootElement.GetProperty("cases").EnumerateArray())
{
    string provider = Text(item, "provider");
    var (user, content, version) = ParseKey(provider);
    var key = new SurveyorNativeKuid(content, ((uint)user & 0x1ffffff) | version << 25);
    string state = Path.Combine(evidence, provider.Replace(':', '-'), "UserData");
    using var original = File.OpenRead(Text(item, "archive"));
    Check(Hash(SHA256.HashData(original), isDigest: true) == Text(item, "archiveSha256"), provider + " exact original CDP");
    original.Position = 0;
    Check(ClassicSourceImports98.TryQueue(state, original), provider + " recognized original source");
    string inbox = Path.Combine(state, "editing", "kuid-inbox");
    string package = Directory.GetFiles(inbox, "*.tlkuid").Single();
    string converted;
    string rgba = Text(item, "imageRgbaSha256");
    bool ground = item.TryGetProperty("classicGround", out var expectedGround);
    using (var zip = ZipFile.OpenRead(package))
    {
        using var manifest = JsonDocument.Parse(Read(zip, "package.json"));
        var row = manifest.RootElement.GetProperty("assets").EnumerateArray().Single();
        Check(IsKey(row, user, content, version), provider + " exact prepared identity");
        converted = Text(row, "converted");
        using var description = JsonDocument.Parse(Read(zip, converted + "/asset.json"));
        if (ground)
            Check(JsonNode.DeepEquals(JsonNode.Parse(description.RootElement.GetProperty("classicGround").GetRawText()),
                JsonNode.Parse(expectedGround.GetRawText())), provider + " exact prepared region and RGB");
        var boundTexture = description.RootElement.GetProperty("materials").EnumerateArray()
            .Select(material => Text(material, "texture")["addons/".Length..]).Distinct().ToArray();
        Check(boundTexture.Any(member => PixelHash(Read(zip, member)) == rgba), provider + " bound RGBA matches host and source");
    }

    startup.Invoke(null, new object[] { assets, state });
    string index = Path.Combine(state, "assets-index.json");
    bool published = false;
    if (File.Exists(index))
    {
        using var installed = JsonDocument.Parse(File.ReadAllBytes(index));
        published = installed.RootElement.GetProperty("assets").EnumerateArray().Any(row => IsKey(row, user, content, version));
    }

    if (ground)
    {
        Check(published && !File.Exists(package), provider + " normal desktop startup publishes ground");
        string local = Path.Combine(state, "local");
        var loader = typeof(AssetLoader);
        var groundAttributes = new GroundData { Palette = ["baseline"], PaletteMaterials = [0], Indices = [], Layers = [] };
        var addonsType = loader.Assembly.GetType("TrainzLab.Assets.LocalKuidAddons98", true)!;
        object addons = Activator.CreateInstance(addonsType, nonPublic: true)!;
        loader.GetMethod("LoadLocalAddon98", Hidden | BindingFlags.Static)!.Invoke(null,
            new object[] { local, Path.Combine(local, converted), key, new List<MaterialData>(), new List<MeshData>(),
                new Dictionary<string, TextureImage>(), new Dictionary<string, SplineAssetInfo>(), groundAttributes, addons, false });

        // Exercise the normal read-side consumers with the freshly loaded packaged data.
        var sceneAssets = (SceneAssets)RuntimeHelpers.GetUninitializedObject(typeof(SceneAssets));
        typeof(SceneAssets).GetProperty("LocalAddons98", Hidden | BindingFlags.Instance)!.SetValue(sceneAssets, addons);
        var scene = (Scene)RuntimeHelpers.GetUninitializedObject(typeof(Scene));
        SetField(scene, "<Assets>k__BackingField", sceneAssets);
        var window = (TrainzLabWindow)RuntimeHelpers.GetUninitializedObject(typeof(TrainzLabWindow));
        SetField(window, "_scene", scene);
        float[] channels = expectedGround.GetProperty("minimapRgb").EnumerateArray().Select(channel => channel.GetSingle()).ToArray();
        var rgb = (Vector3)typeof(TrainzLabWindow).GetMethod("SurveyorGroundColour96", Hidden | BindingFlags.Instance)!
            .Invoke(window, new object[] { key })!;
        Check(rgb == new Vector3(channels[0], channels[1], channels[2]) / 255f, provider + " uses authored minimap colour");

        var session = (SurveyorEditorSession)RuntimeHelpers.GetUninitializedObject(typeof(SurveyorEditorSession));
        SetField(session, "_actualScene18", scene);
        var drawer = (SurveyorEditorDesktop)RuntimeHelpers.GetUninitializedObject(typeof(SurveyorEditorDesktop));
        SetField(drawer, "_editor", session);
        var paintFilter = typeof(SurveyorEditorDesktop).GetMethod("PaintTextMatches98", Hidden | BindingFlags.Instance)!;
        Check((bool)paintFilter.Invoke(drawer, new object[] { key, Text(expectedGround, "region").ToUpperInvariant() })! &&
            !(bool)paintFilter.Invoke(drawer, new object[] { key, "unmatched region" })!, provider + " searchable by authored region");
    }
    results.Add(new JsonObject { ["provider"] = provider, ["published"] = published, ["rgbaSha256"] = rgba });
}

var textures = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) {
    ["threshold.texture.txt"] = "Primary=primary.bmp\nAlpha=mask.bmp\nAlphaHint=MaSkEd\n"u8.ToArray(),
    ["primary.bmp"] = Bitmap(new byte[] { 140, 80, 20, 140, 80, 20, 140, 80, 20, 140, 80, 20 }),
    ["mask.bmp"] = Bitmap(new byte[] { 0, 0, 0, 127, 127, 127, 128, 128, 128, 255, 255, 255 })
};
var preparation = typeof(ClassicSourceGroundTextures98).GetMethod("PrepareSceneryTexture", Hidden | BindingFlags.Static)!;
byte[] threshold = (byte[])preparation.Invoke(null, new object[] { textures, "threshold.texture.txt", CancellationToken.None })!;
Check(PixelHash(threshold) == Text(definition.RootElement.GetProperty("threshold"), "rgbaSha256"),
    "127 and 128 match the checked mask threshold with unchanged RGB");

var validation = typeof(ClassicSourceGroundTextures98).GetMethod("ValidateOwnerMetadata", Hidden | BindingFlags.Static)!;
byte[] config = "kind groundtexture\nkuid <kuid2:12345:21012:1>\nregion \"Great Britain\"\nrgb 0, 127.5, 255"u8.ToArray();
validation.Invoke(null, new object?[] { "config.txt", config, null });
Check(true, "Legacy ground text accepts an authored comma list and a quoted region");
foreach (string rgb in new[] { "0, 2", "0, 1, 256", "0, NaN, 4" })
{
    byte[] bad = System.Text.Encoding.UTF8.GetBytes("kind groundtexture\nkuid <kuid2:12345:21012:1>\nrgb " + rgb);
    try { validation.Invoke(null, new object?[] { "config.txt", bad, null }); }
    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException { Message: var message } && message.Contains("ground texture rgb"))
    { Check(true, "Refused invalid legacy ground RGB " + rgb); continue; }
    throw new InvalidDataException("Expected invalid Classic ground RGB refusal: " + rgb);
}

File.WriteAllText(Path.Combine(evidence, "classic-ground-metadata-masked-alpha.json"), new JsonObject {
    ["assemblySha256"] = Hash(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location)), ["cases"] = results, ["checks"] = checks
}.ToJsonString());
Console.WriteLine($"{checks.Count} Classic ground metadata and masked alpha checks passed.");

void Check(bool passed, string description)
{
    if (!passed) throw new InvalidDataException(description);
    checks.Add(description);
    Console.WriteLine(description);
}

static string Text(JsonElement row, string name) => row.GetProperty(name).GetString()!;
static string Hash(byte[] bytes, bool isDigest = false) => Convert.ToHexString(isDigest ? bytes : SHA256.HashData(bytes)).ToLowerInvariant();
static string PixelHash(byte[] png) => Hash(ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha).Data);
static byte[] Read(ZipArchive archive, string member)
{
    using var input = archive.GetEntry(member)!.Open();
    using var content = new MemoryStream();
    input.CopyTo(content);
    return content.ToArray();
}
static (int, uint, uint) ParseKey(string value)
{
    string[] parts = value.Split(':');
    return (int.Parse(parts[0]), uint.Parse(parts[1]), uint.Parse(parts[2]));
}
static bool IsKey(JsonElement row, int user, uint content, uint version) => row.GetProperty("user").GetInt32() == user &&
    row.GetProperty("content").GetUInt32() == content && row.GetProperty("version").GetUInt32() == version;
static void SetField(object owner, string name, object value) => owner.GetType().GetField(name, Hidden | BindingFlags.Instance)!.SetValue(owner, value);
static byte[] Bitmap(byte[] bgr)
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write("BM"u8);
    writer.Write(54 + bgr.Length);
    writer.Write(0);
    writer.Write(54);
    writer.Write(40);
    writer.Write(4);
    writer.Write(1);
    writer.Write((ushort)1);
    writer.Write((ushort)24);
    writer.Write(0);
    writer.Write(bgr.Length);
    writer.Write(0L);
    writer.Write(0L);
    writer.Write(bgr);
    return stream.ToArray();
}
