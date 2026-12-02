using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using StbImageSharp;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Static;
const string OwnerName = "TrainzLab.Assets.ClassicStaticScenery98";
var game = typeof(AssetLoader).Assembly;
var owner = Assembly.GetExecutingAssembly().GetType(OwnerName) ?? game.GetType(OwnerName, true)!;
var validate = owner.GetMethod("ValidateOwnerMetadata", Hidden)!;
var convert = owner.GetMethod("ConvertOwner", Hidden)!;
string fixture = args[0], output = args[1];
var checks = new List<string>();
using var oracle = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
var original = Members("fixed-plate");
if (args.Length == 3 && args[2] == "baseline")
{
    foreach (string branch in new[] { "fixed-plate", "active-name", "invalid-style" })
    {
        var members = Members(branch);
        Reject(() => Invoke(validate, "config.chump", members["config.chump"], null), "fontsize",
               "r727 refuses " + branch + " before reading model and texture");
    }
    File.WriteAllText(Path.Combine(output, "fixed-plate.json"), JsonSerializer.Serialize(new
    {
        passed = true, checks, sourceAssembly = owner.Assembly.Location,
        assemblySha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(game.Location))).ToLowerInvariant(),
    }, new JsonSerializerOptions { WriteIndented = true }));
    return;
}
var key = (SurveyorNativeKuid)Invoke(validate, "config.chump", original["config.chump"], null)!;
var package = (ClassicSourceGroundTextures98.Package)Invoke(convert, original, key, null, CancellationToken.None)!;
using var manifest = JsonDocument.Parse(Read(package, "package.json"));
var row = manifest.RootElement.GetProperty("assets").EnumerateArray().Single();
string folder = row.GetProperty("folder").GetString()!, target = row.GetProperty("converted").GetString()!;
Check(original.All(member => Read(package, folder + "/" + member.Key).AsSpan().SequenceEqual(member.Value)),
    "authored font metadata, mesh and texture source bytes are retained exactly");
using var descriptor = JsonDocument.Parse(Read(package, target + "/asset.json"));
var body = descriptor.RootElement.GetProperty("materials")[0].GetProperty("texture").GetString()!;
var image = ImageResult.FromMemory(Read(package, body["addons/".Length..]), ColorComponents.RedGreenBlueAlpha);
var expected = oracle.RootElement;
string hash = Convert.ToHexString(SHA256.HashData(image.Data)).ToLowerInvariant();
Check(image.Width == expected.GetProperty("width").GetInt32() && image.Height == expected.GetProperty("height").GetInt32() &&
    hash == expected.GetProperty("rgbaSha256").GetString(), "the independent fixed sign glyph pixels survive the shared rigid renderer input");
var signal = descriptor.RootElement.GetProperty("trackside").GetProperty("signal");
Check(signal.GetProperty("lights").EnumerateArray().Select(light => light.GetProperty("index").GetInt32()).SequenceEqual(new[] { 9, 2 }) &&
    signal.GetProperty("aspects").GetProperty("0").EnumerateArray().Select(i => i.GetInt32()).SequenceEqual(new[] { 9, 2 }),
    "a fixed sign remains a steady native signal with its authored lamp and aspect owners");
var active = Members("active-name");
_ = Invoke(validate, "config.chump", active["config.chump"], key);
Reject(() => Invoke(convert, active, key, null, CancellationToken.None), "world text renderer", "live a.name attachment receives its precise refusal");
if (Directory.Exists(Path.Combine(fixture, "unrelated-anchor")))
{
    var unrelated = Members("unrelated-anchor");
    Reject(() => Invoke(convert, unrelated, key, null, CancellationToken.None), "unique a.light attachment",
        "a nonindexed nameplate anchor retains ordinary attachment validation");
}
var invalid = Members("invalid-style");
Reject(() => Invoke(validate, "config.chump", invalid["config.chump"], key), "three finite RGB", "out-of-domain RGB refuses before geometry");
string published = Path.Combine(output, "prepared-fixed-plate");
foreach (string name in package.Names)
{
    string path = Path.Combine(published, name);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllBytes(path, Read(package, name));
}
File.WriteAllText(Path.Combine(output, "fixed-plate.json"), JsonSerializer.Serialize(new
{
    passed = true, checks, sourceAssembly = owner.Assembly.Location, assembly = game.Location,
    rgbaSha256 = hash,
}, new JsonSerializerOptions { WriteIndented = true }));

Dictionary<string, byte[]> Members(string branch)
{
    string root = Path.Combine(fixture, branch);
    return Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToDictionary(
        name => Path.GetRelativePath(root, name).Replace('\\', '/'), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
}
static byte[] Read(ClassicSourceGroundTextures98.Package prepared, string name)
{
    using var source = prepared.OpenMember(name) ?? throw new InvalidDataException(name);
    using var bytes = new MemoryStream();
    source.CopyTo(bytes);
    return bytes.ToArray();
}
void Check(bool valid, string detail)
{
    if (!valid) throw new InvalidDataException(detail);
    checks.Add(detail);
    Console.WriteLine("PASS " + detail);
}
void Reject(Action action, string diagnostic, string detail)
{
    try { action(); }
    catch (InvalidDataException error) when (error.Message.Contains(diagnostic, StringComparison.Ordinal))
    { Check(true, detail + " [" + error.Message + "]"); return; }
    throw new InvalidDataException(detail);
}
static object? Invoke(MethodInfo method, params object?[] arguments)
{
    try { return method.Invoke(null, arguments); }
    catch (TargetInvocationException error) when (error.InnerException is not null)
    { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
}
