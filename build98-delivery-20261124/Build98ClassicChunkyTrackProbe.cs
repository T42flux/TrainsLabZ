using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using OpenTK.Mathematics;
using StbImageSharp;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
const string ReceiverType = "TrainzLab.Assets.ClassicSourceGroundTextures98";
const string ConverterType = "TrainzLab.Assets.ClassicSourceSplines98";
var game = typeof(AssetLoader).Assembly;
var owner = Assembly.GetExecutingAssembly().GetType(ConverterType) ?? game.GetType(ConverterType, true)!;
var boundReader = owner.Assembly.GetType(ReceiverType, true)!.GetMethod("ReadPackagedChunky98", Hidden)!;
var convert = owner.GetMethod("ConvertOwner", Hidden)!;
string fixture = args[0], output = args[1];
Directory.CreateDirectory(output);
string originalConfig = Directory.EnumerateFiles(Path.Combine(fixture, "rail-loose"), "config.txt", SearchOption.AllDirectories).Single();
string originalFolder = Path.GetDirectoryName(originalConfig)!;
var files = Directory.EnumerateFiles(originalFolder, "*", SearchOption.AllDirectories).ToDictionary(path =>
    Path.GetRelativePath(originalFolder, path).Replace('\\', '/'), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
const uint user = 8123456, content = 196491, version = 3;
var key = new SurveyorNativeKuid(content, user | (version << 25));
const string configMember = "CONFIG.txt";
const string atlasDeclaration = "AtlasDir/aTLASdIR.texture.txt";
const string atlasImage = "AtlasDir/rgb.png";
float[] profile = [-.125f, 1.875f, .875f, .1875f, .90625f, .34375f, .8125f];
string config = """
    kuid <kuid2:8123456:196491:3>
    kind "track"
    username "Fixture Amber Profile Rail"
    istrack 1
    length 6.25
    asset-filename "rail"
    """ + "\nchunky_mesh \"atlasdir\"\nchunky_info -0.125,1.875,0.875,0.1875,0.90625,0.34375,0.8125\n";
files.Remove("config.txt");
files.Add(configMember, Encoding.UTF8.GetBytes(config));
files.Add(atlasDeclaration, "Primary=rgb.png\nTile=st\n"u8.ToArray());
const int W = 8, H = 11;
byte[] pixels = new byte[W * H * 4];
for (int y = 0; y < H; y++)
    for (int x = 0; x < W; x++)
    {
        int p = (y * W + x) * 4;
        pixels[p] = (byte)(15 + x * 20);
        pixels[p + 1] = (byte)(31 + y * 13);
        pixels[p + 2] = 47;
        pixels[p + 3] = 255;
    }
using (var buffer = new MemoryStream())
{
    new StbImageWriteSharp.ImageWriter().WritePng(pixels, W, H, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, buffer);
    files.Add(atlasImage, buffer.ToArray());
}

var checks = new List<string>();
var result = Prepare(files);
string stage = Path.Combine(output, "private-source");
foreach (string name in result.Names)
{
    string path = Path.Combine(stage, name);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllBytes(path, Member(name));
}
using var manifest = JsonDocument.Parse(Member("package.json"));
var registration = manifest.RootElement.GetProperty("assets").EnumerateArray().Single();
string originals = registration.GetProperty("folder").GetString()!;
string converted = registration.GetProperty("converted").GetString()!;
using var descriptor = JsonDocument.Parse(Member(converted + "/asset.json"));
var spline = descriptor.RootElement.GetProperty("spline");
var stamp = spline.GetProperty("chunkyTrack");
var rows = descriptor.RootElement.GetProperty("materials");
string texture = rows[stamp.GetProperty("railMaterialId").GetInt32()].GetProperty("texture").GetString()!;
var atlas = ImageResult.FromMemory(Member(texture["addons/".Length..]), ColorComponents.RedGreenBlueAlpha);
Check(atlas.Width == W && atlas.Height == H && atlas.Data.AsSpan().SequenceEqual(pixels), "authored atlas path and all decoded pixels");
Check(stamp.GetProperty("atlas").GetString() == atlasDeclaration && stamp.GetProperty("config").GetString() == configMember &&
    files.All(row => row.Value.AsSpan().SequenceEqual(Member(originals + "/" + row.Key))), "exact source bytes and case-preserved atlas and config");
Check(spline.GetProperty("roles").GetProperty("body").GetArrayLength() == 3 && Member(converted + "/meshes.bin").Length > 16,
    "the authored preview model remains independently available");
List<MaterialData> materials = rows.EnumerateArray().Select(row => new MaterialData
{
    Id = row.GetProperty("id").GetInt32(), Name = row.GetProperty("name").GetString()!,
    Texture = row.GetProperty("texture").GetString(),
    BaseColor = Vector4.One,
}).ToList();
const int materialOffset = 17;
string directory = Path.Combine(stage, originals);
var bound = Read(stamp, rows);
Check(bound.Period == 6.25f && bound.Profile.Select(BitConverter.SingleToInt32Bits).SequenceEqual(profile.Select(BitConverter.SingleToInt32Bits)) &&
    bound.BallastMaterialId != bound.RailMaterialId && bound.BallastMaterialId >= materialOffset && bound.RailMaterialId >= materialOffset,
    "portable readback binds distinct installed material IDs and retains the exact source period and seven words");
if (owner.Assembly == game)
{
    var intakeState = Path.Combine(output, "private-intake");
    ClassicSourceImports98.QueueFolder(intakeState, "kuid2 8123456 196491 3",
        files.Select(member => (member.Key, (Func<Stream>)(() => new MemoryStream(member.Value, writable: false)))));
    using var queued = ZipFile.OpenRead(Directory.EnumerateFiles(intakeState, "*.tlkuid", SearchOption.AllDirectories).Single());
    var entry = queued.GetEntry(converted + "/asset.json") ?? throw new InvalidDataException("No matching queued descriptor.");
    using (var packed = entry.Open())
    using (var descriptorBytes = new MemoryStream())
    {
        packed.CopyTo(descriptorBytes);
        Check(descriptorBytes.ToArray().AsSpan().SequenceEqual(Member(converted + "/asset.json")),
            "the shared loose folder dispatcher queues the authored ChunkyTrack descriptor");
    }
    var addon = game.GetType("TrainzLab.Assets.LocalKuidAddons98", true)!;
    var installedMaterials = new List<MaterialData>();
    var installedMeshes = new List<MeshData>();
    var installedTextures = new Dictionary<string, TextureImage>();
    var installedSplines = new Dictionary<string, SplineAssetInfo>();
    Invoke(typeof(AssetLoader).GetMethod("LoadLocalAddon98", Hidden)!, stage, Path.Combine(stage, converted), key,
        installedMaterials, installedMeshes, installedTextures, installedSplines, null,
        Activator.CreateInstance(addon, nonPublic: true)!, true);
    var installed = installedSplines.Values.Single();
    var profileOwner = installed.ChunkyTrack ?? throw new InvalidDataException("No installed ChunkyTrack profile.");
    Check(profileOwner.Profile.AsSpan().SequenceEqual(profile) && profileOwner.Period == bound.Period &&
        profileOwner.BallastMaterialId != profileOwner.RailMaterialId && installedMeshes.Count == 3 &&
        installedMaterials[profileOwner.RailMaterialId].Texture == texture &&
        installedMaterials[profileOwner.BallastMaterialId].Texture == texture && installedTextures.ContainsKey(texture),
        "numbered startup asset receiver owns the live geometry profile, separate material entries, atlas and preview");
}

var curve = NativeRailCurve.FromHermite(Vector3.Zero, new(24, 15, 3), new(22, 2, 0), new(1, 22, 0));
var straight = NativeRailCurve.FromHermite(Vector3.Zero, new(20, 0, 0), new(20, 0, 0), new(20, 0, 0));
var generated = NativeChunkyTrack.Generate(curve, curve.Length, bound.Period, bound.Profile);
var expected = NativeChunkyTrack.Generate(curve, curve.Length, 6.25f, profile);
var section = NativeChunkyTrack.Generate(straight, straight.Length, bound.Period, bound.Profile);
Check(generated.Rails.Vertices.AsSpan().SequenceEqual(expected.Rails.Vertices) &&
    generated.Ballast.Vertices.AsSpan().SequenceEqual(expected.Ballast.Vertices) &&
    generated.Rails.Indices.AsSpan().SequenceEqual(expected.Rails.Indices) &&
    generated.Ballast.Indices.AsSpan().SequenceEqual(expected.Ballast.Indices) &&
    section.Ballast.Vertices[1] == -profile[1] && section.Ballast.Vertices[2] == profile[0] &&
    section.Rails.Vertices[10] == profile[5], "native curve generator and independent straight cross-section coordinates");
var signed = Copy();
signed[configMember] = Encoding.UTF8.GetBytes(config.Replace("1.875,0.875", "-1.875,-0.875", StringComparison.Ordinal));
Check(Prepare(signed).Names.Count == result.Names.Count, "authored negative lateral profile remains eligible");
var binary = Copy();
binary.Remove(configMember);
binary.Add("config.chump", BinaryConfig());
var compiled = Prepare(binary);
byte[] bytes = GetMember(compiled, originals + "/config.chump");
File.WriteAllBytes(Path.Combine(directory, "config.chump"), bytes);
using var binaryDescriptor = JsonDocument.Parse(GetMember(compiled, converted + "/asset.json"));
var binaryStamp = binaryDescriptor.RootElement.GetProperty("spline").GetProperty("chunkyTrack");
var binaryProfile = Read(binaryStamp, binaryDescriptor.RootElement.GetProperty("materials"));
Check(bytes.AsSpan().SequenceEqual(binary["config.chump"]) && binaryProfile.Period == 6.25f &&
    BitConverter.SingleToInt32Bits(binaryProfile.Profile[0]) == unchecked((int)0x80000000) &&
    binaryProfile.Profile.Skip(1).SequenceEqual(profile.Skip(1)), "original seven-word binary profile preserves exact IEEE words and signed zero");
Reject("partial profile", () => Prepare(new(Copy()) { [configMember] = Encoding.UTF8.GetBytes(config.Replace(",0.8125", "", StringComparison.Ordinal)) }),
    "seven");
Reject("singular lateral denominator", () => Prepare(new(Copy()) { [configMember] = Encoding.UTF8.GetBytes(config.Replace("1.875", "0", StringComparison.Ordinal)) }),
    "finite");
var noAtlas = Copy();
noAtlas.Remove(atlasDeclaration);
Reject("missing source atlas", () => Prepare(noAtlas), "atlas");
var wrong = JsonNode.Parse(stamp.GetRawText())!.AsObject();
wrong["railMaterialId"] = wrong["ballastMaterialId"]!.GetValue<int>();
Reject("one material cannot stand for both owners", () => Read(JsonSerializer.SerializeToElement(wrong), rows), "distinct");
File.AppendAllText(Path.Combine(directory, configMember), "\n// modified\n");
Reject("tampered prepared source config", () => Read(stamp, rows), "receipt");
File.WriteAllBytes(Path.Combine(directory, configMember), files[configMember]);
TextureImage? importedBallastNormal = null;
if (Environment.GetEnvironmentVariable("B98_CHUNKY_BUMP_FOLDER") is { Length: > 0 } bumpFolder)
    importedBallastNormal = CheckGeneratedBump(bumpFolder);
if (Environment.GetEnvironmentVariable("B98_CHUNKY_BRITISH_LOOKUP_ASSETS") is { Length: > 0 } assetsRoot)
    CheckBritishLookup(assetsRoot, importedBallastNormal);
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, checks, sourceAssembly = owner.Assembly.Location, assembly = game.Location,
    profile = bound.Profile.Select(BitConverter.SingleToInt32Bits), bound.Period, atlas = texture,
    configSha256 = Convert.ToHexString(SHA256.HashData(files[configMember])).ToLowerInvariant(),
}, new JsonSerializerOptions { WriteIndented = true }));

TextureImage CheckGeneratedBump(string folder)
{
    var bumpKey = new SurveyorNativeKuid(208, unchecked((uint)-25));
    var source = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(
        path => Path.GetRelativePath(folder, path).Replace('\\', '/'), File.ReadAllBytes,
        StringComparer.OrdinalIgnoreCase);
    string intake = Path.Combine(output, "bump-intake");
    ClassicSourceImports98.QueueFolder(intake, "kuid2 -25 208 127",
        source.Select(member => (member.Key, (Func<Stream>)(() => new MemoryStream(member.Value, writable: false)))));
    string stagePath = Path.Combine(output, "bump-install");
    ZipFile.ExtractToDirectory(Directory.EnumerateFiles(intake, "*.tlkuid", SearchOption.AllDirectories).Single(), stagePath);
    using var package = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(stagePath, "package.json")));
    var entry = package.RootElement.GetProperty("assets").EnumerateArray().Single();
    string convertedPath = Path.Combine(stagePath, entry.GetProperty("converted").GetString()!);
    using var description = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(convertedPath, "asset.json")));
    var splineRow = description.RootElement.GetProperty("spline");
    var profileRow = splineRow.GetProperty("chunkyTrack");
    const string diffuseSource = "mstand_tex_bump/mstand_tex_bump.texture.txt";
    const string normalSource = "mstand_tex_bump/mstand_tex_bump_bump.texture.txt";
    Check(profileRow.GetProperty("atlas").GetString() == diffuseSource &&
        profileRow.GetProperty("normalAtlas").GetString() == normalSource &&
        splineRow.GetProperty("roles").GetProperty("body").GetArrayLength() == 2, "exact bump source keeps independent atlas roles and both preview materials");

    var addon = game.GetType("TrainzLab.Assets.LocalKuidAddons98", true)!;
    var bumpMaterials = new List<MaterialData>();
    var bumpMeshes = new List<MeshData>();
    var bumpTextures = new Dictionary<string, TextureImage>();
    var bumpSplines = new Dictionary<string, SplineAssetInfo>();
    Invoke(typeof(AssetLoader).GetMethod("LoadLocalAddon98", Hidden)!, stagePath, convertedPath, bumpKey,
        bumpMaterials, bumpMeshes, bumpTextures, bumpSplines, null,
        Activator.CreateInstance(addon, nonPublic: true)!, true);
    var active = bumpSplines.Values.Single().ChunkyTrack!;
    var ballast = bumpMaterials[active.BallastMaterialId];
    var rail = bumpMaterials[active.RailMaterialId];
    string normalPath = profileRow.GetProperty("normalTexture").GetString()!;
    const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
    Check(active.Period == 4f && active.Profile.SequenceEqual(new[] { 0f, 2f, 1.2f, .2f, .85f, .3f, .7f }) &&
        ballast.Texture == rail.Texture && normalPath != rail.Texture &&
        (string?)typeof(MaterialData).GetProperty("GeneratedBallastNormal98", instance)!.GetValue(ballast) == normalPath &&
        (bool)typeof(MaterialData).GetProperty("GeneratedBumpRail98", instance)!.GetValue(rail)!,
        "startup binds both generated material owners and keeps their opacity modes distinct");
    Check(PixelSha(bumpTextures[ballast.Texture!]) == "897c799697fa670a82b3006601c1b03ea180a0f0747c1219b7a10f8d623428ab" &&
        PixelSha(bumpTextures[normalPath]) == "a290443dd7d2841ea12cec6721308ea4083f18cc559a7a76dccef16d94d94543",
        "both runtime atlas level-zero RGBA buffers match the retained native upload hashes");

    var generateBump = typeof(NativeChunkyTrack).GetMethod("Generate", Hidden)!;
    var graded = NativeRailCurve.FromHermite(Vector3.Zero, new(20, 0, 3), new(20, 0, 2), new(20, 0, 4));
    var data = (NativeChunkyTrack.Geometry)Invoke(generateBump, graded, graded.Length, active.Period, active.Profile, null, true)!;
    var plain = NativeChunkyTrack.Generate(graded, graded.Length, active.Period, active.Profile);
    var attribute = typeof(NativeChunkyTrack.Surface).GetProperty("NativeTangents98", instance)!;
    var tangent = (float[])attribute.GetValue(data.Ballast)!;
    Check(data.Ballast.Vertices.SequenceEqual(plain.Ballast.Vertices) && data.Ballast.Indices.SequenceEqual(plain.Ballast.Indices) &&
        data.Rails.Vertices.SequenceEqual(plain.Rails.Vertices) && data.Rails.Indices.SequenceEqual(plain.Rails.Indices) &&
        tangent.Length == data.Ballast.Vertices.Length / 8 * 3 && attribute.GetValue(data.Rails) is null,
        "graded ballast adds three floats per vertex while both ordinary streams and rail indices survive");
    for (int i = 0; i < tangent.Length / 3; ++i)
    {
        int p = i * 8, t = i * 3;
        var expectedTangent = Vector3.Cross(new(data.Ballast.Vertices[p + 3], data.Ballast.Vertices[p + 4],
            data.Ballast.Vertices[p + 5]), Vector3.UnitX);
        if (new Vector3(tangent[t], tangent[t + 1], tangent[t + 2]) != expectedTangent)
            throw new InvalidDataException("Generated tangent does not use the horizontal derivative over grade.");
    }
    Check(true, "every ballast tangent uses the horizontal derivative across grades");

    var world = (float[])typeof(NativeChunkyTrack.Surface).GetMethod("WorldTangents98", instance)!.Invoke(data.Ballast, null)!;
    var pack = typeof(Mesh).GetMethod("CreateDeferredSplineSurface98", Hidden)!;
    // The headless test never creates GPU buffers. Mesh.Dispose requires a current GL context.
    var mesh = (Mesh)Invoke(pack, data.Ballast.Vertices, data.Ballast.Indices, world)!;
    var railMesh = (Mesh)Invoke(pack, data.Rails.Vertices, data.Rails.Indices, null)!;
    string cache = Path.Combine(output, "bump-world-cache");
    using (var writer = new BinaryWriter(File.Create(cache)))
        typeof(Mesh).GetMethod("WritePreparedWorld97f11", instance)!.Invoke(mesh, new object[] { writer });
    using var reader = new BinaryReader(File.OpenRead(cache));
    var restored = (Mesh)Invoke(typeof(Mesh).GetMethod("ReadPreparedWorld97f11", Hidden)!, reader, cache)!;
    var stride = typeof(Mesh).GetProperty("WorldFloatsPerVertex98", instance)!;
    var decoded = ((float[] Vertices, uint[] Indices))typeof(Mesh).GetMethod("BorrowDeferredGeometry97f11", instance)!
        .Invoke(restored, null)!;
    try
    {
        Check((int)stride.GetValue(restored)! == 11 && (int)stride.GetValue(railMesh)! == 8 &&
            decoded.Vertices.AsSpan(0, 8).SequenceEqual(data.Ballast.Vertices.AsSpan(0, 8)) &&
            decoded.Vertices.AsSpan(8, 3).SequenceEqual(world.AsSpan(0, 3)) &&
            decoded.Indices.AsSpan(0, data.Ballast.Indices.Length).SequenceEqual(data.Ballast.Indices),
            "deferred world packing and cold readback preserve attributed ballast and ordinary rail layouts");
    }
    finally { Invoke(typeof(Mesh).GetMethod("ReturnDeferredGeometry97f11", Hidden)!, decoded); }

    var noNormal = new Dictionary<string, byte[]>(source, StringComparer.OrdinalIgnoreCase);
    noNormal.Remove(normalSource);
    Reject("bump profile missing its authored normal atlas",
        () => Invoke(convert, noNormal, bumpKey, null, CancellationToken.None), "atlas");
    var masked = new Dictionary<string, byte[]>(source, StringComparer.OrdinalIgnoreCase);
    masked[diffuseSource] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(masked[diffuseSource])
        .Replace("semitransparent", "masked", StringComparison.Ordinal));
    Reject("bump profile with an unproved rail atlas mode",
        () => Invoke(convert, masked, bumpKey, null, CancellationToken.None), "semitransparent");

    return bumpTextures[normalPath];

    static string PixelSha(TextureImage image) => image.Width == 128 && image.Height == 128
        ? Convert.ToHexString(SHA256.HashData(image.Rgba)).ToLowerInvariant() : "";
}

void CheckBritishLookup(string installationRoot, TextureImage? importedNormal)
{
    const BindingFlags instance = BindingFlags.NonPublic | BindingFlags.Instance;
    const string originalLookupSha = "348f8a58448a0655701b913bae73bbaa16ef64189729ec94d4bc7870619d5bfe";
    string british = Path.Combine(installationRoot, "surveyor-contexts", "british-builtin");
    string shared = Path.Combine(installationRoot, "catalog", "bump-materials98");
    using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(shared, "manifest.json")));
    var catalogue = manifest.RootElement;
    byte[] expectedLookup = File.ReadAllBytes(Path.Combine(shared, "specpow16.bin"));
    Check(!File.Exists(Path.Combine(british, "catalog", "bump-materials98", "manifest.json")) &&
        catalogue.GetProperty("schema").GetString() == "trainzlab-original-bump-materials/1" &&
        catalogue.GetProperty("specPow16Sha256").GetString() == originalLookupSha &&
        expectedLookup.Length == 512 && Digest(expectedLookup) == originalLookupSha,
        "the British context has no local bump catalogue and the parent installation carries the exact original specular lookup");

    var receiver = game.GetType("TrainzLab.Engine.StockBumpMaterials98", true)!;
    var load = receiver.GetMethod("Load", Hidden)!;
    var decode = typeof(AssetLoader).GetMethod("LoadCatalogMeshes", Hidden)!;
    using var main = LoadBump(installationRoot);
    Check(Bytes(main, "_lookup").SequenceEqual(expectedLookup) &&
        Digest(Bytes(main, "_tangents")) == catalogue.GetProperty("tangentStreamSha256").GetString() &&
        Count(main, "_meshes") == catalogue.GetProperty("parts").GetArrayLength() &&
        Count(main, "_meshes") > 0 && Count(main, "_materials") > 0,
        "the main stock material owner keeps all of its checked mesh mappings, tangent bank and original lookup");

    using var context = LoadBump(british);
    Check(Bytes(context, "_lookup").SequenceEqual(expectedLookup) && Bytes(context, "_tangents").Length == 0 &&
        Count(context, "_meshes") == 0 && Count(context, "_materials") == 0,
        "the British stock material owner reuses the validated lookup with empty stock mesh, material and tangent mappings");

    if (importedNormal is not null)
    {
        using var normalTexture = new Texture(importedNormal, deferGpuUpload: true);
        object surface = receiver.GetMethod("ResolveGeneratedBallast98", instance)!.Invoke(context, [normalTexture])!;
        var signature = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        Check(ReferenceEquals(surface.GetType().GetProperty("Normal", signature)!.GetValue(surface), normalTexture) &&
            ReferenceEquals(surface.GetType().GetProperty("Owner", signature)!.GetValue(surface), context) &&
            normalTexture.Path == importedNormal.Path && normalTexture.Width == 128 && normalTexture.Height == 128 &&
            Count(context, "_meshes") == 0 && Count(context, "_materials") == 0,
            "the British generated ballast receiver binds the imported -25:208:127 normal to its own lookup");
    }

    IDisposable LoadBump(string root)
    {
        using var assets = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "manifest.json")));
        string cataloguePath = Path.Combine(root, assets.RootElement.GetProperty("catalog").GetString()!);
        using var catalog = JsonDocument.Parse(File.ReadAllBytes(cataloguePath));
        var (meshes, _) = ((List<MeshData>, List<string>))Invoke(decode, Path.GetDirectoryName(cataloguePath)!,
            catalog.RootElement.GetProperty("meshes").GetString()!, false)!;
        return (IDisposable)(Invoke(load, root, meshes, null) ??
            throw new InvalidDataException("Missing bump lookup for " + root));
    }

    byte[] Bytes(object materialOwner, string name) => (byte[])receiver.GetField(name, instance)!.GetValue(materialOwner)!;
    int Count(object materialOwner, string name) => ((IDictionary)receiver.GetField(name, instance)!.GetValue(materialOwner)!).Count;
    static string Digest(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}

Dictionary<string, byte[]> Copy() => new(files, StringComparer.OrdinalIgnoreCase);
ClassicSourceGroundTextures98.Package Prepare(Dictionary<string, byte[]> members) =>
    (ClassicSourceGroundTextures98.Package)Invoke(convert, members, key, null, CancellationToken.None)!;
SourceChunkyTrackProfile Read(JsonElement fields, JsonElement originalRows) =>
    (SourceChunkyTrackProfile)Invoke(boundReader, directory, key, fields, originalRows, materials, materialOffset)!;
byte[] Member(string name) => GetMember(result, name);
static byte[] GetMember(ClassicSourceGroundTextures98.Package package, string name)
{
    using var input = package.OpenMember(name) ?? throw new InvalidDataException("Missing " + name);
    using var output = new MemoryStream();
    input.CopyTo(output);
    return output.ToArray();
}
void Check(bool passed, string label)
{
    if (!passed) throw new InvalidDataException(label);
    checks.Add(label);
    Console.WriteLine("PASS " + label);
}
void Reject(string label, Action action, string diagnostic)
{
    try { action(); }
    catch (InvalidDataException error) when (error.Message.Contains(diagnostic, StringComparison.OrdinalIgnoreCase))
    { Check(true, label + " [" + error.Message + "]"); return; }
    throw new InvalidDataException("Unexpected acceptance or diagnostic at " + label);
}
byte[] BinaryConfig()
{
    using var stream = new MemoryStream();
    using var writer = new BinaryWriter(stream);
    writer.Write("ACS$"u8);
    writer.Write(1);
    writer.Write(0);
    writer.Write(0);
    using var payload = new MemoryStream();
    using var fields = new BinaryWriter(payload);
    fields.Write(key.PackedUser);
    fields.Write(key.Content);
    Write("kuid", 13);
    fields.Write("track\0"u8);
    Write("kind", 3);
    fields.Write("Fixture Amber Profile Rail\0"u8);
    Write("username", 3);
    fields.Write(1);
    Write("istrack", 1);
    fields.Write(6.25f);
    Write("length", 2);
    fields.Write("rail\0"u8);
    Write("asset-filename", 3);
    fields.Write("atlasdir\0"u8);
    Write("chunky_mesh", 3);
    fields.Write(unchecked((int)0x80000000));
    foreach (float word in profile.Skip(1)) fields.Write(word);
    Write("chunky_info", 2);
    stream.Position = 12;
    writer.Write(checked((int)stream.Length - 16));
    return stream.ToArray();
    void Write(string name, byte type)
    {
        byte[] tag = Encoding.UTF8.GetBytes(name + '\0');
        writer.Write(tag.Length + 2 + checked((int)payload.Length));
        writer.Write((byte)tag.Length);
        writer.Write(tag);
        writer.Write(type);
        writer.Write(payload.ToArray());
        payload.SetLength(0);
    }
}
static object? Invoke(MethodInfo method, params object?[] args)
{
    try { return method.Invoke(null, args); }
    catch (TargetInvocationException error) when (error.InnerException is not null)
    { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
}
