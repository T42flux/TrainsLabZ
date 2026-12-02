using System.Collections;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;

const BindingFlags Instance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
const string Wagon = "8123456:403174:2";
const string ConfigHash = "dc7e9e716b3bcf32d80698486726699b19a6b3649c3038c5293a19449d9ceff4";

string assets = Path.Combine(Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!, "TrainzResources");
string providers = Environment.GetEnvironmentVariable("B98_CLASSIC_TEXT_CONSIST_PROVIDERS")!;
string output = args[1];
string extracted = Path.Combine(output, "vehicle");
string NameHash(byte[] contents) => Convert.ToHexString(SHA256.HashData(contents)).ToLowerInvariant();

using var zip = ZipFile.OpenRead(Path.Combine(providers, "8123456-403174-2.tlkuid"));
string configEntry = zip.Entries.Single(entry => entry.FullName.EndsWith("/body/config.chump", StringComparison.Ordinal)).FullName;
if (zip.Entries.Any(entry => entry.Name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)))
    throw new InvalidDataException("This wagon is the independently authored soundless control.");
zip.ExtractToDirectory(extracted);
string installed = Path.Combine(extracted, "vehicles", "8123456-403174-2");
string sourceHash = NameHash(File.ReadAllBytes(Path.Combine(extracted, configEntry)));
if (sourceHash != ConfigHash) throw new InvalidDataException("The passive body config differs from its original hash.");

TrainPhysicsCatalog.Load(assets);
var open = typeof(AssetLoader).GetMethod("LoadPreparedVehicles98", BindingFlags.Static | BindingFlags.NonPublic)!;
var stock = (IEnumerable)open.Invoke(null, [null, assets, new List<MeshData>(), new List<MaterialData>(),
    new Dictionary<string, TextureImage>(StringComparer.Ordinal), installed])!;
object item = stock.Cast<object>().Single();
var model = (QuickDriveVehicleTemplate)item.GetType().GetProperty("Template", Instance)!.GetValue(item)!;
bool powered = model.Spec.Powered;
bool absence = (bool)typeof(VehiclePhysicsSpec).GetProperty("VerifiedNoEngineSoundSpec98", Instance)!.GetValue(model.Spec)!;

var sound = new NativeEngineSound();
var wagon = new TrainVehicle { Name = model.Spec.Name, Length = 10, Reversed = false, Spec = model.Spec };
string? updateFailure = null;
try { sound.Update(4, 25, 0, 0, null, wagon); }
catch (NotSupportedException error) { updateFailure = error.Message; }

bool passed = !powered && absence && updateFailure is null && !sound.Active && sound.Created == 0;
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed, wagon = Wagon, sourceHash, powered, absence, updateFailure, sound.Active, sound.Created,
    dllSha256 = NameHash(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location))
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine(passed ? "The authenticated passive wagon needs no engine voice." : $"Passive wagon sound update: {updateFailure}");
return passed ? 0 : 1;
