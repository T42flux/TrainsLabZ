using System.Reflection;
using System.Reflection.Emit;
using System.Security.Cryptography;
using System.Text.Json;
using StbImageSharp;

if (args.Length is < 3 or > 4) throw new ArgumentException("Provide candidate assembly, fixture root, result path and optional ground mode.");
string fixture = Path.GetFullPath(args[1]);
var candidate = Assembly.LoadFrom(Path.GetFullPath(args[0]));
if (args.Length == 4)
{
    if (args[3] != "ground") throw new ArgumentException("Unknown proof mode.");
    GroundBytes(candidate, fixture, args[2]);
    return 0;
}

var type = candidate.GetType("TrainzLab.Assets.ClassicSourceSceneryMaterials98", throwOnError: true)!;
const BindingFlags instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
var constructor = type.GetConstructor(instance, null, [typeof(Dictionary<string, byte[]>), typeof(CancellationToken)], null)!;
var rows = type.GetProperty("Rows", instance)!;
var textures = type.GetProperty("Textures", instance)!;
var method = new DynamicMethod("AddAuthoredMaterial", typeof((int, string)), [typeof(object), typeof(byte[]), typeof(string)], restrictedSkipVisibility: true);
var il = method.GetILGenerator();
il.Emit(OpCodes.Ldarg_0);
il.Emit(OpCodes.Castclass, type);
il.Emit(OpCodes.Ldarg_1);
il.Emit(OpCodes.Newobj, typeof(ReadOnlySpan<byte>).GetConstructor([typeof(byte[])])!);
il.Emit(OpCodes.Ldarg_2);
il.Emit(OpCodes.Callvirt, type.GetMethod("Add", instance)!);
il.Emit(OpCodes.Ret);
var add = method.CreateDelegate<Func<object, byte[], string, (int Id, string Name)>>();

string sources = Path.Combine(fixture, "source");
var members = Directory.EnumerateFiles(sources, "*", SearchOption.AllDirectories).ToDictionary(
    path => Path.GetRelativePath(sources, path).Replace('\\', '/'), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
using var oracle = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "oracle.json")));
var expected = oracle.RootElement;
var facts = new List<object>();
bool success = true;
var builder = constructor.Invoke([members, CancellationToken.None]);
foreach (var check in expected.GetProperty("checks").EnumerateArray())
{
    string label = check.GetProperty("label").GetString()!;
    byte[] body = File.ReadAllBytes(Path.Combine(fixture, "matl", label + ".matl"));
    if (check.TryGetProperty("error", out var expectedError))
    {
        var isolated = constructor.Invoke([members, CancellationToken.None]);
        string? error = null;
        try { add(isolated, body, "parts/fixture.im"); }
        catch (InvalidDataException failure) { error = failure.Message; }
        int preparedRows = JsonSerializer.SerializeToElement(rows.GetValue(isolated)).GetArrayLength();
        int preparedTextures = TextureMembers(isolated).Count;
        bool passed = error?.Contains(expectedError.GetString()!, StringComparison.OrdinalIgnoreCase) == true &&
            preparedRows == 0 && preparedTextures == 0;
        facts.Add(new { label, passed, error, preparedRows, preparedTextures });
        success &= passed;
        continue;
    }

    var entry = add(builder, body, "parts/fixture.im");
    JsonElement material = JsonSerializer.SerializeToElement(rows.GetValue(builder))[entry.Id];
    string path = material.GetProperty("texture").GetString()!;
    byte[] png = TextureMembers(builder)[path["addons/".Length..]];
    var image = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha);
    string materialName = check.GetProperty("name").GetString()!;
    string rgbaSha256 = Sha(image.Data);
    string pngSha256 = Sha(png);
    var dimensions = new[] { image.Width, image.Height };
    var color = material.GetProperty("baseColor").EnumerateArray().Select(n => n.GetSingle()).ToArray();
    bool matching = material.GetProperty("id").GetInt32() == entry.Id && entry.Id == check.GetProperty("index").GetInt32() &&
        entry.Name == materialName && material.GetProperty("name").GetString() == materialName &&
        material.GetProperty("doubleSided").GetBoolean() == check.GetProperty("doubleSided").GetBoolean() &&
        color.SequenceEqual(check.GetProperty("baseColor").EnumerateArray().Select(n => n.GetSingle())) &&
        path == "addons/textures/" + pngSha256 + ".png" &&
        rgbaSha256 == check.GetProperty("rgbaSha256").GetString() &&
        dimensions.SequenceEqual(check.GetProperty("dimensions").EnumerateArray().Select(n => n.GetInt32()));
    facts.Add(new { label, passed = matching, entry.Id, entry.Name, color, dimensions, pngSha256, rgbaSha256,
        hostPngSha256 = check.GetProperty("hostPngSha256").GetString() });
    success &= matching;
}

bool originalMembers = expected.GetProperty("members").EnumerateObject().Count() == members.Count &&
    expected.GetProperty("members").EnumerateObject().All(pair => pair.Value.GetString() == Sha(members[pair.Name]));
facts.Add(new { label = "original member SHA-256 after reads and refusals", passed = originalMembers });
success &= originalMembers;
using var cancellation = new CancellationTokenSource();
cancellation.Cancel();
var cancelled = constructor.Invoke([members, cancellation.Token]);
bool cancelledBeforeRead = false;
try { add(cancelled, [], "parts/fixture.im"); }
catch (OperationCanceledException) { cancelledBeforeRead = true; }
facts.Add(new { label = "cancellation before MATL read", passed = cancelledBeforeRead });
success &= cancelledBeforeRead;

File.WriteAllText(args[2], JsonSerializer.Serialize(new { success, candidate = candidate.Location,
    assemblySha256 = Sha(File.ReadAllBytes(candidate.Location)), fixture, facts }, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"{facts.Count} static material assertions, success={success}");
return success ? 0 : 1;

IReadOnlyDictionary<string, byte[]> TextureMembers(object builder) => (IReadOnlyDictionary<string, byte[]>)textures.GetValue(builder)!;
static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

static void GroundBytes(Assembly candidate, string fixture, string result)
{
    const BindingFlags owner = BindingFlags.Static | BindingFlags.NonPublic;
    var ground = candidate.GetType("TrainzLab.Assets.ClassicSourceGroundTextures98", throwOnError: true)!;
    var validate = ground.GetMethod("ValidateOwnerMetadata", owner)!;
    var convert = ground.GetMethod("ConvertOwner", owner)!;
    var owners = new List<object>();
    foreach (string root in Directory.EnumerateDirectories(fixture, "kuid*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
    {
        var files = Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories).ToDictionary(
            path => Path.GetRelativePath(root, path).Replace('\\', '/'), File.ReadAllBytes, StringComparer.OrdinalIgnoreCase);
        string config = files.ContainsKey("config.chump") ? "config.chump" : "config.txt";
        var key = validate.Invoke(null, [config, files[config]])!;
        var package = convert.Invoke(null, [files, key, null, CancellationToken.None])!;
        var members = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (string name in (IReadOnlyList<string>)package.GetType().GetProperty("Names")!.GetValue(package)!)
        {
            using var member = (Stream)package.GetType().GetMethod("OpenMember")!.Invoke(package, [name])!;
            members.Add(name, Convert.ToHexString(SHA256.HashData(member)).ToLowerInvariant());
        }
        owners.Add(new { key = key.ToString(), members });
    }
    if (owners.Count == 0) throw new InvalidDataException("Ground fixture contains no owner folders.");
    File.WriteAllText(result, JsonSerializer.Serialize(new { candidate = candidate.Location,
        assemblySha256 = Sha(File.ReadAllBytes(candidate.Location)), owners }, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"{owners.Count} native ground owner packages hashed");
}
