using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using StbImageSharp;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

string fixture = Path.GetFullPath(args.Single());
string host = Path.Combine(fixture, "prepared-folder");
var expectation = JsonNode.Parse(File.ReadAllText(Path.Combine(fixture, "fixture.json")))!;
var hostManifest = JsonNode.Parse(File.ReadAllText(Path.Combine(host, "package.json")))!;
int checks = 0;

foreach (JsonNode expected in expectation["assets"]!.AsArray().Select(item => item!))
{
    string identifier = expected["kuid"]!.GetValue<string>();
    uint content = uint.Parse(identifier.Split(':')[1], CultureInfo.InvariantCulture);
    JsonNode registration = hostManifest["assets"]!.AsArray().Single(row => row!["content"]!.GetValue<uint>() == content)!;
    string original = registration["folder"]!.GetValue<string>();
    string converted = registration["converted"]!.GetValue<string>();
    string directory = Path.Combine(fixture, content == 193002 ? "loose-text" : "loose-chump", original);
    var source = ReadMembers(directory);
    string config = source.Keys.First(name => name.StartsWith("config.", StringComparison.Ordinal));
    var identity = ClassicStaticScenery98.ValidateOwnerMetadata(config, source[config]);
    Require(identity.ToString() == identifier, identifier + " original KUID");
    var package = ClassicStaticScenery98.ConvertOwner(source, identity, null, default);
    var manifest = JsonNode.Parse(package.Members["package.json"])!;
    Require(JsonNode.DeepEquals(manifest["assets"]![0], registration), identifier + " host registration");
    foreach (var (path, bytes) in source)
        Require(package.Members[original + "/" + path].AsSpan().SequenceEqual(bytes), identifier + " retains " + path);
    foreach (var (path, metadata) in manifest["members"]!.AsObject())
    {
        var bytes = package.Members[path];
        Require(metadata!["size"]!.GetValue<int>() == bytes.Length && metadata["sha256"]!.GetValue<string>() == Sha(bytes),
            "manifest pins " + path);
    }
    var mesh = package.Members[converted + "/meshes.bin"];
    Require(mesh.AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(host, converted, "meshes.bin"))) &&
        Sha(mesh) == expected["hostMeshSha256"]!.GetValue<string>(), identifier + " TLCM byte identity");

    var asset = JsonNode.Parse(package.Members[converted + "/asset.json"])!;
    var hostAsset = JsonNode.Parse(File.ReadAllText(Path.Combine(host, converted, "asset.json")))!;
    Require(asset["kind"]!.GetValue<string>() == "scenery" &&
        asset["name"]!.GetValue<string>() == expected["name"]!.GetValue<string>() &&
        asset["rotationRadians"]!.GetValue<double>() == expected["rotationRadians"]!.GetValue<double>(),
        identifier + " host asset metadata and authored rotation");
    var actualMaterials = asset["materials"]!.AsArray();
    var expectedMaterials = hostAsset["materials"]!.AsArray();
    Require(actualMaterials.Count == expectedMaterials.Count, identifier + " material count");
    for (int i = 0; i < actualMaterials.Count; i++)
    {
        var actual = actualMaterials[i]!;
        var golden = expectedMaterials[i]!;
        Require(actual["name"]!.GetValue<string>() == golden["name"]!.GetValue<string>() &&
            actual["id"]!.GetValue<int>() == golden["id"]!.GetValue<int>() &&
            ColorValues(actual["baseColor"]!).SequenceEqual(ColorValues(golden["baseColor"]!)) &&
            actual["doubleSided"]!.GetValue<bool>() == golden["doubleSided"]!.GetValue<bool>(),
            identifier + " ordered material " + i);
        string png = actual["texture"]!.GetValue<string>();
        Require(png.StartsWith("addons/textures/", StringComparison.Ordinal) &&
            png == "addons/textures/" + Sha(package.Members[png["addons/".Length..]]) + ".png",
            identifier + " content-addressed PNG " + i);
        var image = ImageResult.FromMemory(package.Members[png["addons/".Length..]], ColorComponents.RedGreenBlueAlpha);
        var expectedImage = expected["meshes"]![i]!;
        Require(image.Width == expectedImage["width"]!.GetValue<int>() && image.Height == expectedImage["height"]!.GetValue<int>() &&
            Sha(image.Data) == expectedImage["rgbaSha256"]!.GetValue<string>(),
            identifier + " decoded input contract " + i);
    }
    if (config == "config.txt")
    {
        string text = Encoding.UTF8.GetString(source[config]);
        var dut = ClassicStaticScenery98.ConvertOwner(source, identity, "31415:26", default);
        JsonNode dsid = JsonNode.Parse(dut.Members[converted + "/asset.json"])!;
        Require(dsid["downloadStationId"]!.GetValue<string>() == "31415:26", "archive provenance retained");
        Refuses(() => ClassicStaticScenery98.ConvertOwner(source, new SurveyorNativeKuid(content + 1, identity.PackedUser), null, default),
            "differs from");
        Refuses(() => Validate(text + "\nlicense \"requires purchase\""), "restricted");
        Refuses(() => Validate(text + "\nusername-es \"payware\""), "restricted");
        Refuses(() => Validate(text + "\ndrm 1"), "rights-restricted");
        Refuses(() => Validate(text + "\nscript \"sample.gs\""), "requires its own port");
        Refuses(() => Validate(text + "\ntrackside 0"), "requires its own runtime");
        Refuses(() => Validate(text + "\nnightmode enabled"), "requires its own runtime");
        Refuses(() => Validate(text + "\nsmoke0 {}"), "requires its own runtime");
        Refuses(() => Validate(text + "\nrotstep -1"), "rotation increment");
        Refuses(() => Validate(text.Replace("local.im", "../local.im", StringComparison.Ordinal)), "member name");
        Refuses(() => Validate(text.Replace("auto-create 1", "auto-create 0", StringComparison.Ordinal)), "no authored auto-created");
        Refuses(() => Validate(text.Replace("auto-create 1", "auto-create 1\nanim \"local.kin\"", StringComparison.Ordinal)),
            "attachment or animation");

        int table = text.IndexOf("mesh-table", StringComparison.Ordinal);
        string heading = text[..table];
        source[config] = Encoding.UTF8.GetBytes(heading + "asset-filename \"models/local\"\nrotstep 2.5\n");
        byte[] originalIm = source["local.im"];
        source.Remove("local.im");
        source["models/local/local.im"] = originalIm;
        var nested = ClassicStaticScenery98.ConvertOwner(source, identity, null, default);
        var nestedDescription = JsonNode.Parse(nested.Members[converted + "/asset.json"])!;
        Require(nestedDescription["rotationRadians"]!.GetValue<double>() == 2.5 * (Math.PI / 180),
            "legacy folder mesh fallback and fractional text rotation");
        source["models/local/local.pm"] = originalIm;
        Refuses(() => ClassicStaticScenery98.ConvertOwner(source, identity, null, default), "Expected one authored");
        source.Remove("models/local/local.pm");
        source.Remove("models/local/local.im");
        Refuses(() => ClassicStaticScenery98.ConvertOwner(source, identity, null, default), "Expected one authored");
    }
}

Console.WriteLine($"Passed {checks} native static scenery package checks.");

void Require(bool condition, string name)
{
    if (!condition) throw new InvalidDataException("Failed: " + name);
    checks++;
}

void Refuses(Action action, string diagnostic)
{
    try { action(); }
    catch (InvalidDataException error)
    {
        Require(error.Message.Contains(diagnostic, StringComparison.Ordinal), "refusal " + diagnostic + ": " + error.Message);
        return;
    }
    throw new InvalidDataException("Expected refusal: " + diagnostic);
}

static void Validate(string config) =>
    ClassicStaticScenery98.ValidateOwnerMetadata("config.txt", Encoding.UTF8.GetBytes(config));

static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

static IEnumerable<float> ColorValues(JsonNode node) => node.AsArray().Select(value => value!.GetValue<float>());

static Dictionary<string, byte[]> ReadMembers(string root) => Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
    .ToDictionary(path => Path.GetRelativePath(root, path).Replace('\\', '/'), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
