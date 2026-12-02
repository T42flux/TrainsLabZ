using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using OpenTK.Mathematics;
using StbImageSharp;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

string fixture = args[0], output = args[1], oldTlkuid = args[2];
const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
var game = typeof(AssetLoader).Assembly;
string? sourceAssembly = Environment.GetEnvironmentVariable("B98_SPLINE_GEOMETRY_ASSEMBLY");
var geometryAssembly = sourceAssembly is null ? game : Assembly.LoadFrom(sourceAssembly);
var binder = geometryAssembly.GetType("TrainzLab.Assets.ClassicSourceSplineGeometry98", true)!.GetMethod("Prepare", Hidden)!;
var loader = typeof(AssetLoader).GetMethod("LoadLocalAddon98", Hidden)!;
var addon = game.GetType("TrainzLab.Assets.LocalKuidAddons98", true)!;
var finish = typeof(MaterialData).GetProperty("InstalledSceneryFinish98", BindingFlags.Instance | BindingFlags.NonPublic)!;
var checks = new List<string>();
var contentEvidence = new List<object>();
using var cases = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
var inputs = cases.RootElement.EnumerateArray().ToArray();

foreach (var item in inputs)
{
    int content = item.GetProperty("content").GetInt32();
    string?[] references = item.GetProperty("references").EnumerateArray().Select(v => v.GetString()).ToArray();
    bool accept = item.GetProperty("accept").GetBoolean();
    var original = ReadInputs(item);
    string host = Path.Combine(fixture, accept ? "host-prepared" : "old-prepared");
    string relative = $"converted/8123456-{content}-2";
    string hostDesc = File.ReadAllText(Path.Combine(host, relative, "asset.json"));
    string hostGeometry = Path.Combine(host, relative, "meshes.bin");
    var description = JsonNode.Parse(hostDesc)!.AsObject();
    string name = description["name"]!.GetValue<string>();

    if (!accept)
    {
        Refuse("original synthetic role-0 raw", original, name, references, 16_000_000, "requires one full-strength diffuse texture");
        using var archived = ZipFile.OpenRead(oldTlkuid);
        using var legacy = archived.GetEntry(relative + "/meshes.bin")!.Open();
        using var copied = new MemoryStream();
        legacy.CopyTo(copied);
        Check(copied.ToArray().SequenceEqual(File.ReadAllBytes(hostGeometry)), "existing role-0 prepared geometry hash replays unchanged");
        var previous = Load(host, Path.Combine(host, relative), content);
        Check(previous.Materials.Count > 0 && previous.Spline.Class == "road", "existing role-0 prepared control remains admitted");
        continue;
    }

    object result = Convert(original, name, references, 16_000_000);
    JsonNode nativeRoles = JsonSerializer.SerializeToNode(Property(result, "Roles"))!;
    Check(EqualValues(nativeRoles, description["spline"]!["roles"]!), name + " host module source paths, IDs and exact lengths");
    Check(nativeRoles.AsObject().Select(role => role.Key).SequenceEqual(description["spline"]!["roles"]!.AsObject().Select(role => role.Key)),
        name + " source module order");
    byte[] mesh = (byte[])Property(result, "Meshes");
    Check(mesh.AsSpan().SequenceEqual(File.ReadAllBytes(hostGeometry)), name + " exact host TLCM vertex, normal, UV, index and label bytes");
    var native = JsonSerializer.SerializeToNode(Property(result, "Materials"))!.AsArray();
    var hostRows = description["materials"]!.AsArray();
    var pngs = (IReadOnlyDictionary<string, byte[]>)Property(result, "Textures");
    Check(native.Count == hostRows.Count, name + " shared material IDs and deduplication");
    for (int i = 0; i < native.Count; i++)
    {
        JsonObject n = native[i]!.AsObject(), h = hostRows[i]!.AsObject();
        CompareTexture(name, n, h);
        if (n["classicFinish"] is JsonObject nativeFinish)
        {
            var hostFinish = h["classicFinish"]!.AsObject();
            var nativeBindings = nativeFinish["textures"]!.AsArray();
            var hostBindings = hostFinish["textures"]!.AsArray();
            for (int index = 0; index < nativeBindings.Count; index++)
                CompareTexture(name, nativeBindings[index]!.AsObject(), hostBindings[index]!.AsObject());
        }
        Check(EqualValues(WithoutTextureKeys(n), WithoutTextureKeys(h)), name + " exact material metadata row " + i);
    }

    string stage = Path.Combine(output, "receiver", content.ToString()), folder = Path.Combine(stage, relative);
    Directory.CreateDirectory(folder);
    foreach (var (path, png) in pngs)
    {
        string target = Path.Combine(stage, path);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllBytes(target, png);
    }
    description["spline"]!["roles"] = nativeRoles;
    description["materials"] = native;
    File.WriteAllBytes(Path.Combine(folder, "asset.json"), JsonSerializer.SerializeToUtf8Bytes(description));
    File.WriteAllBytes(Path.Combine(folder, "meshes.bin"), mesh);
    var bound = Load(stage, folder, content);
    int activeFinishes = bound.Materials.Count(m => finish.GetValue(m) is not null);
    Check(bound.Spline.Roles!.Count == nativeRoles.AsObject().Count && bound.Spline.Meshes.Count == bound.Meshes.Count &&
        activeFinishes == native.Count(row => row!["classicFinish"] is not null), name + " compiled receiver binds every role and finish");
    var sourceRoles = description["spline"]!["roles"]!.AsObject();
    foreach ((string role, JsonNode? pieces) in sourceRoles)
    {
        var expected = pieces!.AsArray().Select(row => (row!["id"]!.GetValue<int>(), row["length"]!.GetValue<float>(), row["file"]!.GetValue<string>()));
        Check(bound.Spline.Roles[role].Select(piece => (piece.MeshId, piece.LengthM, piece.File)).SequenceEqual(expected), name + " receiver assigns " + role + " slices");
    }
    foreach (var material in bound.Materials)
    {
        if (finish.GetValue(material) is not { } typed) continue;
        var terms = native[material.Id]!["classicFinish"]!;
        var environment = terms["textures"]!.AsArray().Single(row => row!["type"]!.GetValue<int>() == 9)!;
        var rgb = terms["specular"]!.AsArray();
        var expectedTerms = new Vector4(rgb[0]!.GetValue<float>(), rgb[1]!.GetValue<float>(),
            rgb[2]!.GetValue<float>(), terms["shininess"]!.GetValue<float>());
        Check(Property(typed, "Mode").ToString()!.Equals(material.Name.EndsWith("m.gloss", StringComparison.Ordinal) ? "Gloss" : "Reflective", StringComparison.Ordinal) &&
              (float)Property(typed, "Amount") == environment["amount"]!.GetValue<float>() &&
              (Vector4)Property(typed, "SpecularAndPower") == expectedTerms,
            name + " compiled world material keeps finish mode, strength and authored specular terms");
    }
    contentEvidence.Add(new { content, name, meshSha256 = Hash(mesh), roles = nativeRoles, materials = native, activeFinishes });

    void CompareTexture(string asset, JsonObject read, JsonObject authored)
    {
        string nativePath = read["texture"]!.GetValue<string>()["addons/".Length..];
        string hostPath = authored["texture"]!.GetValue<string>()["addons/".Length..];
        var np = ImageResult.FromMemory(pngs[nativePath], ColorComponents.RedGreenBlueAlpha);
        var hp = ImageResult.FromMemory(File.ReadAllBytes(Path.Combine(host, hostPath)), ColorComponents.RedGreenBlueAlpha);
        Check(np.Width == hp.Width && np.Height == hp.Height && np.Data.AsSpan().SequenceEqual(hp.Data), asset + " exact decoded RGBA for " + hostPath);
    }
}

var authored = ReadInputs(inputs[0]);
var refs = inputs[0].GetProperty("references").EnumerateArray().Select(v => v.GetString()).ToArray();
const string probeName = "Fixture Woven Boundary";
Refuse("undersized budget", authored, probeName, refs, 40, "exceeds the portable member limit");
Refuse("missing role", authored, probeName, [refs[0], "caps/absent", refs[2], refs[3]], 8_000_000, "caps/absent");
Refuse("path escapes root", authored, probeName, ["../root", refs[1], refs[2], refs[3]], 8_000_000, "Unsupported Classic member name: ..");
Refuse("missing body", authored, probeName, ["", refs[1], refs[2], refs[3]], 8_000_000, "needs an authored body");
var ambiguous = new Dictionary<string, byte[]>(authored, StringComparer.OrdinalIgnoreCase) { ["caps/start.pm"] = authored["caps/start.im"] };
Refuse("ambiguous extensionless role", ambiguous, probeName, refs, 8_000_000, "caps/start");
var malformed = new Dictionary<string, byte[]>(authored, StringComparer.OrdinalIgnoreCase) { ["caps/end.pm"] = "PRTM\0\0\0\0"u8.ToArray() };
Refuse("unsupported progressive format", malformed, probeName, refs, 8_000_000, "JIRF");
var finishFiles = ReadInputs(inputs[2]);
Refuse("existing river mode has no finish route", finishFiles, "Fixture Glazed Paving", ["road", null, null, null], 8_000_000,
    "unsupported MATL type", false);
var duplicateFinish = Clone(finishFiles, "road.im", bytes =>
{
    int reference = bytes.AsSpan().IndexOf("shine.texture\0"u8);
    BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(reference - 8), 1);
});
Refuse("duplicate finish roles", duplicateFinish, "Fixture Glazed Paving", ["road", null, null, null], 8_000_000,
    "invalid authored diffuse/environment bindings");
var lightingTerms = Clone(authored, "caps/start.im", bytes =>
{
    int name = bytes.AsSpan().IndexOf("post*m.notex\0"u8);
    BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(name + "post*m.notex\0"u8.Length + 12), .25f);
});
object litSpline = Convert(lightingTerms, probeName, refs, 8_000_000);
var litRows = JsonSerializer.SerializeToNode(Property(litSpline, "Materials"))!.AsArray();
Check(litRows.Any(row => row?["classicLighting"]?["ambient"]?[0]?.GetValue<float>() == .25f),
    "lit spline preserves independent authored ambient");
Refuse("unlit river retains its active lighting boundary", lightingTerms, probeName, refs, 8_000_000,
    "independent MATL lighting requires its own spline renderer contract", false);
var longPart = Clone(authored, "caps/end.pm", bytes =>
{
    int vertices = bytes.AsSpan().IndexOf("GEOM"u8) + 8 + 28;
    BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(vertices + 4), -float.MaxValue);
    BinaryPrimitives.WriteSingleLittleEndian(bytes.AsSpan(vertices + 20 + 4), float.MaxValue);
});
Refuse("non-representable longitudinal extent", longPart, probeName, refs, 8_000_000, "longitudinal extent exceeds binary32");
try
{
    _ = Convert(authored, probeName, refs, 8_000_000, new CancellationToken(true));
    throw new InvalidOperationException("Expected cancellation.");
}
catch (TargetInvocationException e) when (e.InnerException is OperationCanceledException)
{
    checks.Add("cancellation before conversion");
}

File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    dllSha256 = Hash(File.ReadAllBytes(game.Location)), geometryAssemblySha256 = Hash(File.ReadAllBytes(geometryAssembly.Location)),
    fixtureSha256 = Hash(File.ReadAllBytes(Path.Combine(fixture, "fixture.json"))),
    contentEvidence, checks,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {checks.Count} native spline geometry, host and receiver checks");

Dictionary<string, byte[]> ReadInputs(JsonElement item)
{
    string input = Path.Combine(fixture, item.GetProperty("root").GetString()!);
    var members = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
    foreach (var source in item.GetProperty("files").EnumerateObject())
    {
        byte[] bytes = File.ReadAllBytes(Path.Combine(input, source.Name));
        if (Hash(bytes) != source.Value.GetString()) throw new InvalidDataException("Fixture changed: " + source.Name);
        members.Add(source.Name, bytes);
    }
    return members;
}
object Convert(Dictionary<string, byte[]> files, string name, string?[] refs, int budget, CancellationToken token = default,
    bool allowFinishes = true) => binder.Invoke(null, [files, name, refs[0], refs[1], refs[2], refs[3], budget, token, allowFinishes])!;
void Refuse(string label, Dictionary<string, byte[]> files, string name, string?[] refs, int budget, string expect, bool allowed = true)
{
    try { _ = Convert(files, name, refs, budget, allowFinishes: allowed); }
    catch (TargetInvocationException failure) when (failure.InnerException is InvalidDataException error)
    {
        Check(error.Message.Contains(expect, StringComparison.OrdinalIgnoreCase), label + " refusal " + error.Message);
        return;
    }
    throw new InvalidDataException("Expected refusal: " + label);
}
(SplineAssetInfo Spline, List<MaterialData> Materials, List<MeshData> Meshes) Load(string root, string folder, int content)
{
    var key = new SurveyorNativeKuid((uint)content, 8123456u | (2u << 25));
    var splines = new Dictionary<string, SplineAssetInfo>();
    var materials = new List<MaterialData>();
    var meshes = new List<MeshData>();
    loader.Invoke(null, [root, folder, key, materials, meshes, new Dictionary<string, TextureImage>(), splines,
        null, Activator.CreateInstance(addon, nonPublic: true)!, false]);
    return (splines.Values.Single(), materials, meshes);
}
void Check(bool valid, string description)
{
    if (!valid) throw new InvalidDataException(description);
    checks.Add(description);
}
static object Property(object source, string name) => source.GetType().GetProperty(name)!.GetValue(source)!;
static string Hash(byte[] bytes) => System.Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
static Dictionary<string, byte[]> Clone(Dictionary<string, byte[]> files, string path, Action<byte[]> edit)
{
    byte[] altered = (byte[])files[path].Clone();
    edit(altered);
    return new Dictionary<string, byte[]>(files, StringComparer.OrdinalIgnoreCase) { [path] = altered };
}
static bool EqualValues(JsonNode native, JsonNode host)
{
    using var left = JsonDocument.Parse(native.ToJsonString());
    using var right = JsonDocument.Parse(host.ToJsonString());
    return Equal(left.RootElement, right.RootElement);

    static bool Equal(JsonElement first, JsonElement second) => first.ValueKind == second.ValueKind && first.ValueKind switch
    {
        JsonValueKind.Object => first.EnumerateObject().Count() == second.EnumerateObject().Count() && first.EnumerateObject().All(
            property => second.TryGetProperty(property.Name, out var value) && Equal(property.Value, value)),
        JsonValueKind.Array => first.GetArrayLength() == second.GetArrayLength() && first.EnumerateArray().Zip(second.EnumerateArray())
            .All(entry => Equal(entry.First, entry.Second)),
        JsonValueKind.Number => first.GetDouble() == second.GetDouble(),
        JsonValueKind.String => first.GetString() == second.GetString(),
        _ => true,
    };
}
static JsonObject WithoutTextureKeys(JsonObject row)
{
    var result = row.DeepClone().AsObject();
    result.Remove("texture");
    if (result["classicFinish"] is JsonObject terms)
        foreach (var binding in terms["textures"]!.AsArray()) binding!.AsObject().Remove("texture");
    return result;
}
