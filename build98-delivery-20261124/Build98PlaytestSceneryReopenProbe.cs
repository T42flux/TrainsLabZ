#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.ManagedS1;
using TrainzLab.Engine.Surveyor.Native;

const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
string output = args[1];
const string artifacts = "D:/moved-from-C/trainsimarchive/TrainsLabZ/artifacts/build93-validation-20261109";
string savedFolder = Path.Combine(artifacts, "r750-classic-route-control", "scenery-withdrawal-r3", "state",
    "UserData", "local", "routes", "surveyor");
string envelope = Directory.GetDirectories(savedFolder).Single();
byte[] saved = File.ReadAllBytes(Path.Combine(envelope, "native", "route", "mapfile.obs"));
byte[] original = File.ReadAllBytes(Path.Combine(artifacts, "stage-r98-750", "TrainzResources", "maps",
    "new-route", "surveyor", "scene", "mapfile.obs"));
var key = new SurveyorNativeKuid(471, unchecked((uint)-25));
var record = new SurveyorNativeRecords(saved, 0, 9).Records.Single(row => row.Asset == key);
if (record.PayloadLength != 44 || record.Tag != 0x6d4f424a)
    throw new InvalidDataException("Use the normal gas station Objects Add and Save fixture.");
var actor = new SurveyorNativeRecords(saved, 0, 9).ReadActor(record.Id);
using var catalogue = new SurveyorS1Catalog(Array.Empty<SurveyorS1Resource>());
typeof(SurveyorS1Catalog).GetMethod("SetRoute97", PrivateInstance)!.Invoke(catalogue,
    [new HashSet<uint>(), Hex(original), new HashSet<uint>()]);
var validate = typeof(SurveyorS1Source).GetMethod("ValidateSceneReference", PrivateInstance)!;
using var loaded = new SurveyorS1Source(saved, catalogue);
var checks = new List<string>();
validate.Invoke(loaded, [original]);
Check(loaded.Encode().SequenceEqual(saved) && loaded.SceneData.Instances.Count == 0,
    "Cold validation keeps exact saved OBS while leaving missing geometry unresolved");

byte[] wrongColor = (byte[])saved.Clone();
wrongColor[record.Offset + 24] ^= 1;
using var changed = new SurveyorS1Source(wrongColor, catalogue);
bool refused = false;
try { validate.Invoke(changed, [original]); }
catch (TargetInvocationException error) when (error.InnerException is InvalidDataException data &&
    data.Message.Contains("constructor/script/name/color", StringComparison.Ordinal)) { refused = true; }
Check(refused, "The missing model does not admit a changed constructor color");

refused = false;
try { loaded.Create(key, actor.Position, actor.YawBits, actor.Layer); }
catch (KeyNotFoundException) { refused = true; }
Check(refused && loaded.Encode().SequenceEqual(saved),
    "Normal Add still requires exact admitted model and leaves existing OBS intact");

using var narrow = new SurveyorS1Catalog(Array.Empty<SurveyorS1Resource>());
using var narrowSource = new SurveyorS1Source(saved, narrow);
refused = false;
try { validate.Invoke(narrowSource, [original]); }
catch (TargetInvocationException error) when (error.InnerException is KeyNotFoundException) { refused = true; }
Check(refused, "Legacy narrow catalogue validation retains its resource requirement");
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    checks, savedObsSha256 = Hex(saved), originalObsSha256 = Hex(original),
    dllSha256 = Hex(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location))
}, new JsonSerializerOptions { WriteIndented = true }));

void Check(bool condition, string name)
{
    if (!condition) throw new InvalidDataException(name);
    checks.Add(name);
    Console.WriteLine("PASS " + name);
}

static string Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
