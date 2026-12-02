using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

const BindingFlags Internal = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static | BindingFlags.Instance;
var game = typeof(AssetLoader).Assembly;
var owner = Assembly.GetExecutingAssembly().GetType("TrainzLab.Assets.ClassicStaticScenery98") ??
    game.GetType("TrainzLab.Assets.ClassicStaticScenery98", true)!;
var convert = owner.GetMethod("ConvertOwner", Internal)!;
var checks = new List<string>();
var root = args[0];
using var fixture = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "oracle.json")));
var expected = fixture.RootElement.GetProperty("worldName");
const string Folder = "fixed-plate-signal/hash-FB/kuid2 8123456 197173 2";
if (args.Length > 2 && args[2] == "baseline")
    Refuse(Folder, "world text renderer");
else
    Verify();
File.WriteAllText(args[1], JsonSerializer.Serialize(new
{
    passed = true, checks, nativeAssembly = game.Location,
    nativeSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(game.Location))).ToLowerInvariant(),
    sourceAssembly = owner.Assembly.Location,
}, new JsonSerializerOptions { WriteIndented = true }));

void Verify()
{
    var package = ConvertOwner(Folder);
    using var manifest = JsonDocument.Parse(Bytes(package, "package.json"));
    var registration = manifest.RootElement.GetProperty("assets")[0];
    string original = registration.GetProperty("folder").GetString()!;
    Check(expected.GetProperty("originals").EnumerateObject().All(pair =>
        Convert.ToHexString(SHA256.HashData(Bytes(package, original + "/" + pair.Name)))
            .Equals(pair.Value.GetString(), StringComparison.OrdinalIgnoreCase)), "all original authored source member bytes survive");
    using var descriptor = JsonDocument.Parse(Bytes(package, registration.GetProperty("converted").GetString()! + "/asset.json"));
    var signal = descriptor.RootElement.GetProperty("trackside").GetProperty("signal");
    Check(signal.GetProperty("aspects").GetProperty("0").EnumerateArray().Select(word => word.GetInt32())
        .SequenceEqual(new[] { 9, 2 }), "steady lamps keep their authored aspect order");
    var effect = signal.GetProperty("nameEffect");
    Check(effect.GetProperty("binding").GetString() == "name" && effect.GetProperty("font").GetString() == "trainzlab-block" &&
        effect.GetProperty("size").GetSingle() == expected.GetProperty("size").GetSingle() &&
        Words(effect.GetProperty("color")).SequenceEqual(Words(expected.GetProperty("color"))), "name effect retains exact binding, draw size and RGB values");
    Check(effect.GetProperty("anchors").EnumerateArray().Zip(expected.GetProperty("anchors").EnumerateArray()).Count(pair =>
        pair.First.GetProperty("name").GetString() == pair.Second.GetProperty("name").GetString() &&
        Words(pair.First.GetProperty("position")).SequenceEqual(Words(pair.Second.GetProperty("position"))) &&
        Words(pair.First.GetProperty("orientation")).SequenceEqual(Words(pair.Second.GetProperty("orientation")))) == 2,
        "both source axes and translated positions survive in serial anchor order");

    var draw = owner.Assembly.GetType("TrainzLab.Assets.TracksideWorldName98", true)!;
    var style = Invoke(draw.GetMethod("Read", Internal)!, null, effect)!;
    var anchors = (Array)draw.GetProperty("Anchors", Internal)!.GetValue(style)!;
    var body = Matrix4.CreateRotationY(.375f) * Matrix4.CreateTranslation(11f, 2f, -15f);
    var model = (Matrix4)Invoke(draw.GetMethod("Model", Internal)!, style, anchors.GetValue(0)!, body)!;
    var origin = Vector3.TransformPosition(Vector3.Zero, model);
    var axis = Vector3.TransformPosition(Vector3.UnitX, model) - origin;
    Check((origin - Vector3.TransformPosition(new(.25f, 1.15f, .625f), body)).Length < .00001f &&
        (axis - Vector3.TransformNormal(new Vector3(.015625f, 0, 0), body)).Length < .00001f,
        "model uses the facing authored frame, half-turn and original float multiplication");
    var glyphs = draw.GetMethod("Geometry", Internal)!;
    var a = ((float[], uint[], Vector2, Vector2))Invoke(glyphs, null, "P42")!;
    var b = ((float[], uint[], Vector2, Vector2))Invoke(glyphs, null, "R17")!;
    Check(a.Item2.Length == 6 * expected.GetProperty("glyphQuads")[0].GetInt32() &&
        b.Item2.Length == 6 * expected.GetProperty("glyphQuads")[1].GetInt32() &&
        a.Item3.X == -27f && a.Item4.X == 27f && a.Item3.Y == 0 && a.Item4.Y == 21f &&
        !a.Item1.SequenceEqual(b.Item1), "the authored block face centers its measured width and rebuilds changed glyphs");
    var longName = (string)Invoke(draw.GetMethod("Display", Internal)!, null, new string('A', 1024))!;
    Check(longName.Length == 128 && longName.EndsWith('…'), "oversize draw text is bounded and visibly marked");
    Refuse("no-alias", "no alias");
    Refuse("unknown-face", "custom-historic");
    Refuse("duplicate", "uniquely numbered");
    Refuse("noncontiguous", "uniquely numbered");
    Refuse("mirrored", "right-handed");
    if (Directory.Exists(Path.Combine(root, "dormant")))
    {
        var dormant = ConvertOwner("dormant");
        using var neutral = JsonDocument.Parse(Bytes(dormant, registration.GetProperty("converted").GetString()! + "/asset.json"));
        Check(!neutral.RootElement.GetProperty("trackside").GetProperty("signal").TryGetProperty("nameEffect", out _),
            "r728 dormant font metadata continues to emit no active name descriptor");
        Refuse("unrelated-anchor", "unique a.light attachment");
    }
}

ClassicSourceGroundTextures98.Package ConvertOwner(string folder)
{
    string directory = Path.Combine(root, folder);
    var members = Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories).ToDictionary(
        name => Path.GetRelativePath(directory, name).Replace('\\', '/'), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
    return (ClassicSourceGroundTextures98.Package)Invoke(convert, null, members, new SurveyorNativeKuid(197173, (2u << 25) | 8123456u), null,
        CancellationToken.None)!;
}

void Refuse(string folder, string detail)
{
    try { _ = ConvertOwner(folder); }
    catch (InvalidDataException error) when (error.Message.Contains(detail, StringComparison.Ordinal))
    { Check(true, folder + " refusal: " + error.Message); return; }
    throw new InvalidDataException("Missing refusal for " + folder);
}

void Check(bool ok, string text)
{
    if (!ok) throw new InvalidDataException(text);
    checks.Add(text);
    Console.WriteLine("PASS " + text);
}

static float[] Words(JsonElement array) => array.EnumerateArray().Select(value => value.GetSingle()).ToArray();
static byte[] Bytes(ClassicSourceGroundTextures98.Package value, string file)
{
    using var stream = value.OpenMember(file) ?? throw new InvalidDataException(file);
    using var data = new MemoryStream();
    stream.CopyTo(data);
    return data.ToArray();
}

static object? Invoke(MethodInfo method, object? target, params object?[] parameters)
{
    try { return method.Invoke(target, parameters); }
    catch (TargetInvocationException error) when (error.InnerException is not null)
    { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
}
