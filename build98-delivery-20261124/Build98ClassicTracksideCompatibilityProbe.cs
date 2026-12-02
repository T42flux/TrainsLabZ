using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

string assets = Path.GetFullPath(args[0]);
string fixture = Path.GetFullPath(args[1]);
string output = Path.GetFullPath(args[2]);
bool baseline = args[3] == "baseline";
const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
var reader = typeof(ClassicSourceGroundTextures98).GetMethod("OwnerKuid", Hidden)!;
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", Hidden)!;
const uint content = 197172, user = 8123456;
var exact = new SurveyorNativeKuid(content, user);
var control = new SurveyorNativeKuid(content, user | (2u << 25));
var negative = new SurveyorNativeKuid(content, 0xffffffff);
var checks = new List<object>();
bool passed = true;
void Check(string label, bool ok, object? evidence)
{
    checks.Add(new { label, ok, evidence });
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {label}");
    passed &= ok;
}

foreach (var (name, declaration, containing, expected) in new (string, object, SurveyorNativeKuid?, SurveyorNativeKuid?)[] {
    ("bare positive base", "8123456:197172", exact, baseline ? null : exact),
    ("bare negative legacy", "-1:197172", negative, baseline ? null : negative),
    ("bare negative namespace limit", "-16777216:197172", new(content, 0xff000000), baseline ? null : new(content, 0xff000000)),
    ("missing containing owner", "8123456:197172", null, null),
    ("positive revision conflict", "8123456:197172", control, null),
    ("content conflict", "8123456:197171", exact, null),
    ("author conflict", "8123455:197172", exact, null),
    ("negative namespace overflow", "-16777217:197172", negative, null),
    ("negative zero refused", "-0:197172", new(content, 0), null),
    ("ambiguous zero padding refused", "08123456:197172", exact, null),
    ("bare explicit revision refused", "8123456:197172:2", control, null),
    ("malformed delimiter refused", "8123456;197172", exact, null),
    ("decorated revision preserved", "<kuid2:8123456:197172:2>", control, control),
    ("legacy integer content preserved", (int)content, control, control),
})
{
    SurveyorNativeKuid? result = null;
    string? error = null;
    try { result = (SurveyorNativeKuid)reader.Invoke(null, [declaration, containing])!; }
    catch (TargetInvocationException refusal) when (refusal.InnerException is InvalidDataException)
    {
        error = refusal.InnerException.Message;
    }
    Check(name, result == expected, new { declaration, containing = containing?.ToString(), result = result?.ToString(), error });
}

foreach (string name in new[] { "exact", "author-conflict", "revision-conflict" })
{
    string source = Path.Combine(fixture, name + ".cdp2");
    string state = Path.Combine(output, name, "UserData");
    string editing = Path.Combine(state, "editing");
    string inbox = Path.Combine(editing, "kuid-inbox");
    string delivered = Path.Combine(inbox, Path.GetFileName(source));
    Directory.CreateDirectory(inbox);
    File.Copy(source, delivered);
    startup.Invoke(null, [assets, state]);
    var rows = ImportedContentInventory98.Read(assets, state).Rows.Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
    bool accept = name == "exact" && !baseline;
    string? error = null;
    if (!accept)
    {
        try
        {
            using var stream = File.OpenRead(source);
            _ = ClassicSourceImports98.TryQueue(Path.Combine(output, name, "diagnostic-UserData"), stream);
        }
        catch (InvalidDataException refusal) { error = refusal.Message; }
        bool exactRefusal = baseline ? error?.Contains("field requires its own runtime support: speedlimit") == true :
            error == "Classic bare asset identity requires its exact containing KUID.";
        Check(name + " remains intact and publishes no model", exactRefusal && rows.Length == 0 &&
            File.ReadAllBytes(source).SequenceEqual(File.ReadAllBytes(delivered)) &&
            !Directory.Exists(Path.Combine(state, "local", "converted")), new { rows, error });
        continue;
    }

    string[] expected = ["8123456:197171:2", "8123456:197172:0", "8123456:197173:2"];
    string converted = Path.Combine(state, "local", "converted", "8123456-197172-0");
    using var config = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(converted, "asset.json")));
    var trackside = config.RootElement.GetProperty("trackside");
    uint speedWord = BitConverter.SingleToUInt32Bits(trackside.GetProperty("speedMps").GetSingle());
    uint offsetWord = BitConverter.SingleToUInt32Bits(trackside.GetProperty("offset").GetSingle());
    var raw = new SurveyorNativeConfig(Directory.GetFiles(Path.Combine(state, "local"), "config.chump", SearchOption.AllDirectories)
        .Where(file => Path.GetFileName(Path.GetDirectoryName(file)!).Contains("197172", StringComparison.Ordinal))
        .Select(File.ReadAllBytes).Single());
    var originalKind = raw.ReadText("kind");
    var bareKuid = raw.ReadText("kuid");
    Check("exact containing rev0 and source scenery speed publish together",
        rows.SequenceEqual(expected) && !File.Exists(delivered) && originalKind == "scenery" &&
        bareKuid == "8123456:197172" && speedWord == 0x40f00003u && offsetWord == 0x3ed00001u,
        new { rows, originalKind, bareKuid, speed = speedWord.ToString("x8"), offset = offsetWord.ToString("x8") });
}

File.WriteAllText(Path.Combine(output, "compatibility-result.json"), JsonSerializer.Serialize(
    new { passed, baseline, dll = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location))), checks },
    new JsonSerializerOptions { WriteIndented = true }));
return passed ? 0 : 1;
