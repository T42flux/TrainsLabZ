using System.Security.Cryptography;
using System.Text.Json.Nodes;
using StbImageSharp;
using TrainzLab.Assets;

string fixture = Path.GetFullPath(args.Single());
var oracle = JsonNode.Parse(File.ReadAllText(Path.Combine(fixture, "fixture.json")))!;
int checks = 0;

foreach (var (name, expected) in oracle["positive"]!.AsObject())
{
    byte[] bytes = File.ReadAllBytes(Path.Combine(fixture, "positive", name));
    Require(Hash(bytes) == expected!["sourceSha256"]!.GetValue<string>(), $"{name} source identity");
    var members = new Dictionary<string, byte[]> { [name] = bytes };
    var png = ClassicSourceGroundTextures98.PrepareSceneryTexture(members, name);
    CheckPixels(png, expected, name);
}

foreach (var (name, expected) in oracle["refusal"]!.AsObject())
{
    byte[] bytes = File.ReadAllBytes(Path.Combine(fixture, "refusal", name));
    var members = new Dictionary<string, byte[]> { [name] = bytes };
    try
    {
        _ = ClassicSourceGroundTextures98.PrepareSceneryTexture(members, name);
    }
    catch (InvalidDataException error)
    {
        Require(error.Message.Contains("Baked Classic .texture " + name, StringComparison.Ordinal) &&
            error.Message.Contains(expected!.GetValue<string>(), StringComparison.Ordinal),
            name + " explicit refusal: " + error.Message);
        continue;
    }
    throw new InvalidDataException("Malformed texture was decoded: " + name);
}

var groundFiles = ReadMembers("ground");
var ground = ClassicSourceGroundTextures98.ConvertOwner(groundFiles, null, null, default);
CheckAsset(ground, groundFiles, "groundtexture", oracle["ground"]!.AsArray(), "8123456:196446:2");
var sceneryFiles = ReadMembers("scenery");
var scenery = ClassicStaticScenery98.ConvertOwner(sceneryFiles, null, null, default);
CheckAsset(scenery, sceneryFiles, "scenery", oracle["scenery"]!.AsArray(), "8123456:196445:2");

using (var cancel = new CancellationTokenSource())
{
    cancel.Cancel();
    try
    {
        _ = ClassicSourceGroundTextures98.PrepareSceneryTexture(groundFiles, "sand.texture", cancel.Token);
        throw new InvalidDataException("Cancelled baked decode returned pixels.");
    }
    catch (OperationCanceledException)
    {
        checks++;
    }
}

Console.WriteLine($"Passed {checks} Classic baked texture checks.");

void CheckAsset(ClassicSourceGroundTextures98.Package package, Dictionary<string, byte[]> original,
    string kind, JsonArray textureOracle, string kuid)
{
    var row = package.Rows.Single();
    Require(row.Kind == kind && $"{row.User}:{row.Content}:{row.Version}" == kuid, $"{kind} registration {kuid}");
    var manifest = JsonNode.Parse(package.Members["package.json"])!;
    foreach (var (name, bytes) in original)
    {
        string path = row.Folder + "/" + name;
        Require(package.Members[path].AsSpan().SequenceEqual(bytes) &&
            manifest["members"]![path]!["sha256"]!.GetValue<string>() == Hash(bytes),
            $"{kind} retained exact original and manifest hash for {name}");
    }
    string converted = row.Converted + "/asset.json";
    var asset = JsonNode.Parse(package.Members[converted])!;
    var materials = asset["materials"]!.AsArray();
    Require(materials.Count == textureOracle.Count, $"{kind} converted material count");
    for (int i = 0; i < materials.Count; i++)
    {
        string texture = materials[i]!["texture"]!.GetValue<string>();
        var png = package.Members[texture["addons/".Length..]];
        Require(texture == "addons/textures/" + Hash(png) + ".png", $"{kind} prepared PNG address");
        CheckPixels(png, oracle["positive"]![textureOracle[i]!.GetValue<string>()]!, $"{kind} material {i}");
    }
    if (kind == "scenery")
        Require(package.Members[row.Converted + "/meshes.bin"].AsSpan().StartsWith("TLCM"u8),
            "ordinary scenery package includes its mesh bank");
}

void CheckPixels(byte[] png, JsonNode expected, string label)
{
    var image = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
    Require(image.Width == expected["width"]!.GetValue<int>() && image.Height == expected["height"]!.GetValue<int>(),
        label + " decoded extent");
    Require(Hash(image.Data) == expected["rgbaSha256"]!.GetValue<string>(), label + " host RGBA parity");
    int transparent = 0, partial = 0, opaque = 0;
    for (int offset = 3; offset < image.Data.Length; offset += 4)
        switch (image.Data[offset])
        {
            case 0: transparent++; break;
            case 255: opaque++; break;
            default: partial++; break;
        }
    Require(transparent == expected["transparent"]!.GetValue<int>() && partial == expected["partial"]!.GetValue<int>() &&
        opaque == expected["opaque"]!.GetValue<int>(), label + " authored alpha coverage");
}

Dictionary<string, byte[]> ReadMembers(string owner)
{
    string root = Path.Combine(fixture, "owners", owner);
    return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToDictionary(
        path => Path.GetRelativePath(root, path).Replace('\\', '/'), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
}

void Require(bool condition, string check)
{
    if (!condition) throw new InvalidDataException("Failed: " + check);
    checks++;
}

static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
