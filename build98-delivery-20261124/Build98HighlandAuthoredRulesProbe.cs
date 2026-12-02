using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;

const BindingFlags Static = BindingFlags.Static | BindingFlags.NonPublic;
string root = Environment.GetEnvironmentVariable("B98_HIGHLAND_AUTHORED_RULES")
    ?? throw new InvalidOperationException("Provide the exact private Highland rule review.");
var catalogue = CompiledSessionCatalog83.Load(Path.Combine(root, "compiled-sessions.review.json"));
var session = catalogue.SessionMap["852338-100185"];
string[] assets = ["-25:1534:127", "-16:2030:127", "-25:889:127", "-25:960:127", "-3:10057:127"];
Require(session.Kuid == "852338:100185:0" && session.RouteKuid == "852338:100184:0" &&
    session.Rules.Select(rule => rule.ResolvedScriptAsset).SequenceEqual(assets) &&
    session.Rules.Select(rule => rule.RecordId).SequenceEqual([0, 1, 2, 3, 4]) &&
    session.CompiledRules == 4 && session.BlockedRules == 1 && session.Roots.SequenceEqual([0, 1, 2, 3, 4]),
    "A saved Steaming Chips rule identity or order has changed.");
Require(session.Rules[0].ProgramKey is null && session.Rules[0].Refusal == "HIGHLAND-EXACT-DRIVER-SETUP-SOURCE-MISSING" &&
    session.Rules[0].Properties!["drivers"].GetProperty("0").GetProperty("name").GetString() == "Alastair",
    "The exact unresolved Driver Setup record was replaced or removed.");
var direct = typeof(CompiledSessionRuntime83).GetMethod("HasAuthoredDirectSource98", Static)!;
for (int i = 1; i <= 3; i++)
    Require(direct.Invoke(null, [session.Rules[i]]) is true, "A typed Highland source rule failed its actual admission guard.");
Require(direct.Invoke(null, [new CompiledSessionRuleDescriptor83 { ScriptClass = "TimeRateRule",
    ResolvedScriptAsset = "-25:889:0", LibrarySha256 = session.Rules[2].LibrarySha256, LibraryScript = "timeraterule.gs" }]) is false,
    "A foreign rule revision passed the exact source identity check.");
var commands = session.Rules[4];
Require(commands.Properties!["commands"].EnumerateObject().Count() == 12 &&
    catalogue.ProgramMap[commands.ProgramKey!].ContentSha256 == commands.ProgramSha256,
    "The original Driver Command program or an authored selection was lost.");
var assembly = typeof(CompiledSessionRuntime83).Assembly;
var source = assembly.GetType("TrainzLab.Engine.HighlandAuthoredRules98", true)!;
var time = source.GetMethod("TimeFraction", Static)!;
Require(BitConverter.SingleToUInt32Bits((float)time.Invoke(null, [7, 26])!) == 0x3f4f49f4,
    "The original 07:26 binary32 time argument differs.");
var sourceBytes = File.ReadAllBytes(Path.Combine(root, session.DataPath));
Require(Convert.ToHexString(SHA256.HashData(sourceBytes)).Equals(session.DataSha256, StringComparison.OrdinalIgnoreCase),
    "The archived editable rule source digest differs.");
using var editable = JsonDocument.Parse(sourceBytes);
var rows = editable.RootElement.GetProperty("semantics").GetProperty("rules");
for (int i = 0; i < rows.GetArrayLength(); i++)
{
    var original = rows[i].GetProperty("instance").EnumerateObject().ToArray();
    var admitted = session.Rules[i].Properties!;
    Require(rows[i].GetProperty("kuid").GetString() == assets[i] && original.Length == admitted.Count &&
        original.All(field => admitted.TryGetValue(field.Name, out var value) && value.GetRawText() == field.Value.GetRawText()),
        "The editable saved values differ from their runtime descriptor.");
}
File.WriteAllText(Path.Combine(args[1], "result.json"), JsonSerializer.Serialize(new
{
    passed = true, session = session.SessionId, supported = session.CompiledRules, blocked = session.BlockedRules,
    assembly = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(assembly.Location))).ToLowerInvariant()
}));

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
