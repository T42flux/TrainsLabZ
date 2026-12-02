using System;
using System.Collections;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

if (args.Length != 3) throw new ArgumentException("Expected cases.json, TrainzResources and output directory.");
using var cases = JsonDocument.Parse(File.ReadAllBytes(args[0]));
var loader = typeof(AssetLoader).GetMethod("LoadLocalAddons98", BindingFlags.Static | BindingFlags.NonPublic)!;
const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
int failures = 0;
foreach (var test in cases.RootElement.EnumerateArray())
{
    try { Check(test); }
    catch (Exception error) when (error is InvalidDataException or IOException or InvalidOperationException or
        NotSupportedException or TargetInvocationException)
    {
        failures++;
        Console.Error.WriteLine($"{test.GetProperty("user")}:{test.GetProperty("content")}:{test.GetProperty("revision")} {error.GetBaseException().Message}");
    }
}
return failures == 0 ? 0 : 1;

void Check(JsonElement test)
{
    int user = test.GetProperty("user").GetInt32();
    uint content = test.GetProperty("content").GetUInt32();
    uint revision = test.GetProperty("revision").GetUInt32();
    bool ambientOnly = test.GetProperty("ambientOnly").GetBoolean();
    bool surveyorOnly = test.GetProperty("surveyorOnly").GetBoolean();
    var speed = test.GetProperty("speedWord");
    var expectedMaterials = test.GetProperty("materialLighting");
    string identity = $"{user}:{content}:{revision}";
    string folder = test.GetProperty("original").GetString()!;
    string state = Path.Combine(args[2], $"{user}-{content}-{revision}", "UserData");
    if (Directory.Exists(state)) throw new IOException("Use fresh output state: " + state);
    if (ambientOnly)
    {
        using var cdp = File.OpenRead(test.GetProperty("archive").GetString()!);
        Require(ClassicSourceImports98.TryQueue(state, cdp), "Expected the original CDP envelope.");
    }
    else
    {
        var members = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(path => (Path.GetRelativePath(folder, path).Replace('\\', '/'), (Func<Stream>)(() => File.OpenRead(path))));
        ClassicSourceImports98.QueueFolder(state, Path.GetFileName(folder), members);
    }

    string archive = Directory.GetFiles(Path.Combine(state, "editing", "kuid-inbox"), "*.tlkuid").Single();
    using (var pack = ZipFile.OpenRead(archive))
    {
        using var index = JsonDocument.Parse(Member(pack, "package.json"));
        var entry = index.RootElement.GetProperty("assets").EnumerateArray().Single();
        string converted = entry.GetProperty("converted").GetString()!;
        string original = entry.GetProperty("folder").GetString()!;
        using var descriptor = JsonDocument.Parse(Member(pack, converted + "/asset.json"));
        var trackside = descriptor.RootElement.GetProperty("trackside");
        var materials = descriptor.RootElement.GetProperty("materials");
        Require(Flag(trackside, "ambientOnly") == ambientOnly, "Trackside light switch differs from the host source readback.");
        Require(Flag(trackside, "surveyorOnly") == surveyorOnly, "Surveyor-only flag differs from source readback.");
        Require(Word(trackside.GetProperty("offset")) == test.GetProperty("offsetWord").GetUInt32(), "Offset word changed.");
        bool hasSpeed = trackside.TryGetProperty("speedMps", out var convertedSpeed);
        Require(speed.ValueKind == JsonValueKind.Null ? !hasSpeed : hasSpeed && Word(convertedSpeed) == speed.GetUInt32(),
            "Authored speed word or passive absence differs from source readback.");
        Require(Digest(Member(pack, original + "/config.chump")) == test.GetProperty("configSha256").GetString(),
            "Original config changed.");
        Require(Digest(Member(pack, converted + "/meshes.bin")) == test.GetProperty("meshSha256").GetString(),
            "Converted mesh differs from the host bank.");
        Require(materials.GetArrayLength() == expectedMaterials.GetArrayLength(), "Material count differs from the host.");
        for (int i = 0; i < materials.GetArrayLength(); i++)
        {
            var expected = expectedMaterials[i];
            bool hasLighting = materials[i].TryGetProperty("classicLighting", out var lighting);
            Require(expected.ValueKind == JsonValueKind.Null ? !hasLighting : hasLighting && SameLighting(expected, lighting),
                $"Independent MATL lighting differs from the host in material {i}.");
        }
    }

    var parameters = loader.GetParameters();
    var invoke = parameters.Select(parameter => parameter.Name switch
    {
        "assets" => (object?)args[1],
        "stateDir" => state,
        "ground" => null,
        _ => Activator.CreateInstance(parameter.ParameterType)
    }).ToArray();
    object loaded = loader.Invoke(null, invoke)!;
    var catalogue = (IDictionary)loaded.GetType().GetField("Trackside", Instance)!.GetValue(loaded)!;
    var key = new SurveyorNativeKuid(content, (unchecked((uint)user) & 0x1FFFFFF) | (revision << 25));
    Require(catalogue[key] is { }, "Startup did not publish " + identity + ".");
    object installed = catalogue[key]!;
    Require((bool)Property(installed, "SurveyorOnly98")! == surveyorOnly, "Startup visibility flag changed.");
    Require((Property(installed, "Speedboard98") is null) == (speed.ValueKind == JsonValueKind.Null), "Startup speed owner differs.");
    var installedMaterials = (IList)invoke[Array.FindIndex(parameters, parameter => parameter.Name == "materials")]!;
    Require(installedMaterials.Count > 0 && installedMaterials.Cast<object>().Any(mat => (bool)Property(mat, "AmbientOnly98")!) == ambientOnly,
        "Startup material bank did not retain light=0.");
    Console.WriteLine($"{identity} passed CDP/folder conversion, exact source and mesh bank, and startup trackside admission.");
}

static object? Property(object instance, string name) => instance.GetType().GetProperty(name,
    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(instance);
static void Require(bool passes, string message) { if (!passes) throw new InvalidDataException(message); }
static uint Word(JsonElement number) => BitConverter.SingleToUInt32Bits(number.GetSingle());
static bool Flag(JsonElement row, string name) => row.TryGetProperty(name, out var flag) && flag.GetBoolean();
static bool SameLighting(JsonElement expected, JsonElement actual)
{
    foreach (var color in new[] { "ambient", "specular", "emissive" })
        if (!expected.GetProperty(color).EnumerateArray().Select(Word)
            .SequenceEqual(actual.GetProperty(color).EnumerateArray().Select(Word))) return false;
    return Word(expected.GetProperty("shininess")) == Word(actual.GetProperty("shininess"));
}
static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static byte[] Member(ZipArchive archive, string path)
{
    using var stream = archive.GetEntry(path)!.Open();
    using var bytes = new MemoryStream();
    stream.CopyTo(bytes);
    return bytes.ToArray();
}
