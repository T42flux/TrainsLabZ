using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;

string fixture = Environment.GetEnvironmentVariable("B98_CLASSIC_GRID_PAINT")
    ?? throw new InvalidOperationException("Set B98_CLASSIC_GRID_PAINT to the prepared Drehscheibe paint bank.");
string resources = Environment.GetEnvironmentVariable("B98_EXT_GROUND_ASSETS")
    ?? throw new InvalidOperationException("Set B98_EXT_GROUND_ASSETS to the candidate TrainzResources.");
string catalogue = Path.Combine(resources, "catalog");
string manifest = File.ReadAllText(Path.Combine(fixture, "manifest.json"));
using var stock = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(catalogue, "manifest.json")));
var flags = BindingFlags.Static | BindingFlags.NonPublic;
var loader = typeof(AssetLoader).GetMethod("LoadExternalRouteGround98", flags)!;
var parse = typeof(AssetLoader).GetMethod("ParseMaterials", flags)!;
var loadTextures = typeof(AssetLoader).GetMethod("LoadTextures", flags)!;
var materials = (List<MaterialData>)parse.Invoke(null, [stock.RootElement.GetProperty("materials")])!;
var grid = materials.Single(material => material.Name == "ground.6270_grid");
var alternate = materials.First(material => material.Name.StartsWith("ground.", StringComparison.Ordinal)
    && material.Id != grid.Id && material.Texture.StartsWith("textures/", StringComparison.Ordinal));
var textures = (Dictionary<string, TextureImage>)loadTextures.Invoke(null, [catalogue, new List<MaterialData> { grid, alternate }, ""])!;
var paint = ReadPaint(fixture);
Require(paint.PaletteMaterials.SequenceEqual(new[] { grid.Id }) && paint.Palette.SequenceEqual(new[] { grid.Texture }),
    "Classic Grid does not use the installed Grid material.");
Require(paint.Layers.Length == 5329 && paint.Layers.All(layers => layers.Length == 1 &&
    layers[0].TextureIndex == 0 && layers[0].Weight == 255), "Drehscheibe's original Grid layer coverage differs.");

Reject("missing-reason", (_, row) => row.Remove("bindingReason"), "binding reason");
Reject("wrong-target", (_, row) => row["bindingKuid"] = "-1:6271:127", "binding reason");
Reject("nonstock", (_, row) => row.Remove("baseMaterialId"), "installed stock material");
Reject("wrong-stock", (root, row) =>
{
    row["baseMaterialId"] = alternate.Id;
    var image = row["diffuse"]!;
    string path = Path.Combine(catalogue, alternate.Texture);
    image["texture"] = alternate.Texture;
    image["sha256"] = Hash(File.ReadAllBytes(path));
    image["bytes"] = new FileInfo(path).Length;
    image["dimensions"] = new JsonArray(textures[alternate.Texture].Width, textures[alternate.Texture].Height);
    root["ground"]!["palette"]![0] = alternate.Texture;
}, "installed material differs");

File.WriteAllText(Path.Combine(args[1], "result.json"),
    JsonSerializer.Serialize(new { passed = true, paintVertices = paint.Layers.Length, stockMaterial = grid.Id,
        recomputedManifestRefusals = 4 }, new JsonSerializerOptions { WriteIndented = true }));

GroundData ReadPaint(string directory)
{
    var bytes = File.ReadAllBytes(Path.Combine(directory, "manifest.json"));
    using var bank = JsonDocument.Parse(bytes);
    var source = bank.RootElement;
    using var map = JsonDocument.Parse(JsonSerializer.Serialize(new
    {
        sourceRoute = source.GetProperty("routeKuid").GetString(),
        externalGroundCatalogue98 = new
        {
            sourceGndSha256 = source.GetProperty("sourceGndSha256").GetString(),
            manifestSha256 = Hash(bytes)
        }
    }));
    return (GroundData)loader.Invoke(null, [directory, map.RootElement,
        source.GetProperty("vertexCount").GetInt32(), materials, textures])!;
}

void Reject(string name, Action<JsonObject, JsonObject> change, string expected)
{
    string dir = Path.Combine(args[1], name);
    Directory.CreateDirectory(dir);
    foreach (string member in new[] { "ground.bin", "ground_layers.bin" })
        File.Copy(Path.Combine(fixture, member), Path.Combine(dir, member));
    var root = JsonNode.Parse(manifest)!.AsObject();
    change(root, root["entries"]![0]!.AsObject());
    File.WriteAllText(Path.Combine(dir, "manifest.json"), root.ToJsonString());
    try { _ = ReadPaint(dir); }
    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException bad && bad.Message.Contains(expected))
    {
        return;
    }
    throw new InvalidDataException("Classic Grid accepted unexpected paint manifest " + name);
}

static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

static void Require(bool condition, string diagnostic)
{
    if (!condition) throw new InvalidDataException(diagnostic);
}
