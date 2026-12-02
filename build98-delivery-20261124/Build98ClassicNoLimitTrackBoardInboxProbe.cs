using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

string assets = args[0], fixture = args[1], output = args[2];
bool baseline = args[3] == "baseline";
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98",
    BindingFlags.NonPublic | BindingFlags.Static)!;
var checks = new List<object>();
bool passed = true;
foreach (var (name, current, earlier) in new (string, string?, string)[] {
    ("plain", null, "finite authored speedlimit number"),
    ("old-separator", null, "runtime support: ___"),
    ("active-trigger", "crossing trigger needs its own runtime receiver", "runtime support: ___"),
    ("nonempty-separator", "runtime support: ___", "runtime support: ___"),
    ("wrong-separator-kind", "runtime support: ___", "runtime support: ___"),
    ("surveyor-only", "runtime support: surveyor-only", "runtime support: surveyor-only"),
})
{
    string file = Path.Combine(fixture, name + ".cdp2");
    string state = Path.Combine(output, name, "UserData");
    string inbox = Path.Combine(state, "editing", "kuid-inbox");
    Directory.CreateDirectory(inbox);
    string staged = Path.Combine(inbox, Path.GetFileName(file));
    byte[] bytes = File.ReadAllBytes(file);
    File.WriteAllBytes(staged, bytes);
    startup.Invoke(null, [assets, state]);

    bool accepted = !baseline && current is null;
    bool ok;
    string? refusal = null;
    string[] installed = ImportedContentInventory98.Read(assets, state).Rows
        .Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
    string converted = Path.Combine(state, "local", "converted", "8123456-197172-2", "asset.json");
    if (accepted)
    {
        using var data = JsonDocument.Parse(File.ReadAllBytes(converted));
        var row = data.RootElement;
        var trackside = row.GetProperty("trackside");
        var original = Directory.EnumerateFiles(Path.Combine(state, "local"), "config.chump", SearchOption.AllDirectories)
            .Single(path => Path.GetFileName(Path.GetDirectoryName(path)!).Contains("197172", StringComparison.Ordinal));
        var authored = Directory.EnumerateFiles(Path.Combine(fixture, name), "config.chump", SearchOption.AllDirectories)
            .Single(path => Path.GetFileName(Path.GetDirectoryName(path)!).Contains("197172", StringComparison.Ordinal));
        var config = new SurveyorNativeConfig(File.ReadAllBytes(original));
        bool exactSeparator = name == "plain" ? !config.Fields.Any(field => field.Name == "___") :
            config.Fields.Any(field => field.Name == "___" && field.Kind == 5 && field.Value.Length == 0);
        ok = installed.SequenceEqual(["8123456:197171:2", "8123456:197172:2", "8123456:197173:2"]) &&
            !File.Exists(staged) && row.GetProperty("kind").GetString() == "trackside" &&
            row.GetProperty("name").GetString() == "Authored Crossing Board" &&
            BitConverter.SingleToUInt32Bits(trackside.GetProperty("offset").GetSingle()) == 0x3ed00001u &&
            !trackside.TryGetProperty("speedMps", out _) && !trackside.TryGetProperty("signal", out _) &&
            config.ReadText("kind") == "mospeedboard" && exactSeparator &&
            File.ReadAllBytes(original).SequenceEqual(File.ReadAllBytes(authored));
    }
    else
    {
        try
        {
            using var stream = File.OpenRead(file);
            _ = ClassicSourceImports98.TryQueue(Path.Combine(output, name, "diagnostic-UserData"), stream);
        }
        catch (InvalidDataException error) { refusal = error.Message; }
        ok = installed.Length == 0 && File.Exists(staged) && bytes.SequenceEqual(File.ReadAllBytes(staged)) &&
            !File.Exists(converted) && refusal?.Contains(baseline ? earlier : current!, StringComparison.Ordinal) == true;
    }
    checks.Add(new { name, accepted, installed, refusal, ok });
    passed &= ok;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name} {refusal}");
}
File.WriteAllText(Path.Combine(output, "no-limit-inbox.json"), JsonSerializer.Serialize(new { baseline, passed, checks },
    new JsonSerializerOptions { WriteIndented = true }));
return passed ? 0 : 1;
