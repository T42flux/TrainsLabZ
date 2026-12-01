using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

const BindingFlags Methods = BindingFlags.Static | BindingFlags.NonPublic;
var assembly = typeof(AssetLoader).Assembly;
var owner = assembly.GetType("TrainzLab.Engine.HighlandFreightProductTextures98", throwOnError: true)!;
var select = owner.GetMethod("ProductFor", Methods)!;
var load = owner.GetMethod("Load", Methods)!;
string? Select(string car, string mesh, string? product, uint quantity) =>
    (string?)select.Invoke(null, [car, mesh, product, quantity]);

(string Car, string Mesh, string Product)[] cases =
[
    ("-25:30", "profile4/-25:30:127/load/*load*27599CF0*woodchips*m.onetex", "-3:10002"),
    ("-25:64", "profile4/-25:64:127/load/coal.m.onetex", "44179:60013"),
    ("44179:60006", "profile4/44179:60006:1/load/*load*49473371*load_map*m.onetex", "44179:60013"),
    ("44179:60006", "profile4/44179:60006:1/load/*load*21ACEDCB*load_map*m.onetex", "44179:60013"),
];
foreach (var (car, mesh, product) in cases)
{
    Require(Select(car, mesh, product, 1) == product, "Loaded wagon lost its authored product replacement.");
    Require(Select(car, mesh, product, 0) is null, "An empty occurrence borrowed the loaded wagon's replacement.");
    Require(Select("-1:100828", mesh, product, 1) is null, "A stock wagon borrowed the Highland replacement.");
    Require(Select(car, "body", product, 1) is null, "The load replacement altered the shared body appearance.");
    try
    {
        _ = Select(car, mesh, "foreign:product", 1);
        throw new InvalidOperationException("Foreign freight appearance was admitted.");
    }
    catch (TargetInvocationException error) when (error.InnerException is InvalidDataException) { }
}

var pixels = new List<object>();
if (Environment.GetEnvironmentVariable("B98_HIGHLAND_DRIVER_RESOURCES") is { } assets)
{
    foreach (var (product, size, sha) in new[]
    {
        ("-3:10002", 128, "9447eeae06f0a142755d47383a26eeb8fabe82d73a4797439797bba309c6b40a"),
        ("44179:60013", 512, "36d9a4bb63d8f6e99ab4923d3ed1c7f69f9e16ebc3d7b6935a1b743044e5ebbc"),
    })
    {
        var image = (TextureImage)load.Invoke(null, [assets, product])!;
        Require(image.Width == size && image.Height == size && image.Rgba.Length == size * size * 4 &&
            Convert.ToHexString(SHA256.HashData(image.Rgba)).Equals(sha, StringComparison.OrdinalIgnoreCase),
            "The CPU draw texture differs from the original product.");
        pixels.Add(new { product, size, sha });
    }
}
File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true, uniqueMeshNames = cases.Length, selectorChecks = cases.Length * 5, pixels,
    assembly = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))).ToLowerInvariant(),
}));

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
