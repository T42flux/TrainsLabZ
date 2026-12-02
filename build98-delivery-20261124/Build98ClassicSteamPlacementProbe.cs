using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

string assets = Path.GetFullPath(args[0]);
string state = Path.GetFullPath(args[1]);
typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!
    .Invoke(null, [assets, state]);
var root = Path.Combine(state, "UserData", "local", "vehicles");
string vehicle = Directory.EnumerateDirectories(root).Single();
using var fixture = JsonDocument.Parse(File.ReadAllBytes(args[2]));
var expected = fixture.RootElement;
const BindingFlags inner = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Public;
const BindingFlags staticInner = BindingFlags.NonPublic | BindingFlags.Static;
object Read(object instance, string member) => instance.GetType().GetProperty(member, inner)!.GetValue(instance)!;
string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
var meshes = new List<MeshData>();
var materials = new List<MaterialData>();
var textures = new Dictionary<string, TextureImage>();
var assembly = typeof(AssetLoader).Assembly;
var load = typeof(AssetLoader).GetMethod("LoadPreparedVehicles98", staticInner)!;
var result = (System.Collections.IEnumerable)load.Invoke(null, [state, assets, meshes, materials, textures, null])!;
var model = result.Cast<object>().Single();
byte[] bankBytes = File.ReadAllBytes(Path.Combine(vehicle, "original", "placement.trc"));
var bank = new NativeTrainAuthoringBank93(bankBytes, false);
var nativeTrain = bank.Read().Single(train => train.Key.Id == expected.GetProperty("train").GetUInt32());
var nativeVehicle = nativeTrain.Vehicles[expected.GetProperty("ordinal").GetInt32()];
Require(Hash(bankBytes) == expected.GetProperty("bankSha256").GetString() &&
    nativeTrain.Sha256 == expected.GetProperty("recordSha256").GetString() &&
    nativeVehicle.Resource.Equals(Read(model, "Resource")), "Prepared model differs from the complete original source");
var template = Read(model, "Template");
var spec = Read(template, "Spec");
var audio = Read(spec, "NumberedSteamAudio98");
Require(audio is not null && Read(Read(spec, "Engine"), "Kind").Equals("steam-engine"), "Missing exact steam engine or numbered audio");
object? cab = Read(model, "Interior");
object? localAudio = model.GetType().GetProperty("ClassicSteamCabAudio98", inner)?.GetValue(model);
if (cab is not null)
{
    Require((string)Read(cab, "AssetKuid") == "523:55540" && (int)Read(cab, "PartCount") >= 57,
        "The exact cab interior was not admitted");
    using var cabManifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(vehicle, "cab-sidecar", "cab.json")));
    string? disposition = cabManifest.RootElement.GetProperty("controlAudio").GetString();
    Require(disposition == "source-not-supplied" ? localAudio is null : disposition == "source-pinned" &&
        localAudio is not null && ((IReadOnlyDictionary<string, byte[]>)Read(localAudio, "Waves")).Count > 0,
        "Imported cab audio differs from its source declaration");
}
var store = assembly.GetType("TrainzLab.Assets.PreparedLocalVehicleStore98", true)!;
Require(Read(model, "Donor") is null && ((List<NativeTrainStockSource93>)store.GetMethod("Donors", staticInner)!
    .Invoke(null, [state])!).Count == 0, "Retained Vehicle13 was published as a Surveyor donor");
var placement = assembly.GetType("TrainzLab.Assets.PreparedClassicSteamComponent98", true)!
    .GetMethod("ReadPlacement", staticInner)!;
string manifest = Path.Combine(vehicle, "vehicle.json");
var forged = JsonNode.Parse(File.ReadAllBytes(manifest))!;
forged["sourcePlacement"]!["frameSha256"] = new string('0', 64);
using var forgedJson = JsonDocument.Parse(forged.ToJsonString());
try { placement.Invoke(null, [vehicle, forgedJson.RootElement, nativeVehicle.Resource]); throw new Exception("The forged selected frame digest passed"); }
catch (TargetInvocationException failure) when (failure.InnerException is InvalidDataException invalid &&
    invalid.Message.Contains("differs from the complete original vehicle span")) { }
File.WriteAllText(args[3], JsonSerializer.Serialize(new {
    pass = true, vehicle = nativeVehicle.Resource.ToString(), dll = Hash(File.ReadAllBytes(assembly.Location)),
    frameSha = expected.GetProperty("frameSha256").GetString(), nativeTrain.Sha256, nativeTrain.Key.Id, nativeVehicle.Ordinal,
    primaryBytes = nativeVehicle.BodyOffset + nativeVehicle.BodyLength - nativeVehicle.PrefixOffset, meshes = meshes.Count,
    materialCount = materials.Count, textures = textures.Count, provider = Read(audio!, "Provider"),
    cab = cab is null ? null : new { parts = Read(cab, "PartCount"), unresolved = Read(cab, "UnresolvedTextureCount"),
        table = localAudio is null ? null : Read(localAudio, "Digest"),
        samples = localAudio is null ? 0 : ((IReadOnlyDictionary<string, byte[]>)Read(localAudio, "Waves")).Count },
    manifest = Hash(File.ReadAllBytes(manifest)),
    controls = "Altered frame digest refused, original Vehicle13 remains read-only in Surveyor"
}, new JsonSerializerOptions { WriteIndented = true }));
