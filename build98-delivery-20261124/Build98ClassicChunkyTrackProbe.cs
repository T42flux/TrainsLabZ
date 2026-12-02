using System;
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
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, checks, sourceAssembly = owner.Assembly.Location, assembly = game.Location,
    profile = bound.Profile.Select(BitConverter.SingleToInt32Bits), bound.Period, atlas = texture,
    configSha256 = Convert.ToHexString(SHA256.HashData(files[configMember])).ToLowerInvariant(),
}, new JsonSerializerOptions { WriteIndented = true }));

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
