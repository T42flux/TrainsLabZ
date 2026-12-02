using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

string assets = args[0], fixture = args[1], output = args[2];
bool baseline = args[3] == "baseline";
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98",
    BindingFlags.NonPublic | BindingFlags.Static)!;
var checks = new List<object>();
bool passed = true;
foreach (string name in new[] { "paired", "malformed" })
{
    string file = Path.Combine(fixture, name + ".cdp2");
    string state = Path.Combine(output, name, "UserData");
    string inbox = Path.Combine(state, "editing", "kuid-inbox");
    Directory.CreateDirectory(inbox);
    string staged = Path.Combine(inbox, Path.GetFileName(file));
    byte[] raw = File.ReadAllBytes(file);
    File.WriteAllBytes(staged, raw);
    startup.Invoke(null, [assets, state]);

    bool accepted = name == "paired" && !baseline;
    string[] installed = ImportedContentInventory98.Read(assets, state).Rows
        .Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
    string local = Path.Combine(state, "local");
    if (accepted)
    {
        bool published = installed.SequenceEqual(["8123456:197171:2", "8123456:197172:2", "8123456:197173:2", "8123456:197174:2"]) &&
            !File.Exists(staged);
        Record(name, published, new { installed });
        foreach (var (key, visibleOnlyInSurveyor, speed) in new[] { (197172, true, 0x40f00003u), (197174, false, 0x40e00001u) })
        {
            string path = Path.Combine(local, "converted", $"8123456-{key}-2", "asset.json");
            using var portable = JsonDocument.Parse(File.ReadAllBytes(path));
            var trackside = portable.RootElement.GetProperty("trackside");
            bool flag = trackside.TryGetProperty("surveyorOnly", out var field);
            bool visibility = visibleOnlyInSurveyor ? flag && field.ValueKind == JsonValueKind.True : !flag;
            string FindConfig(string root) => Directory.EnumerateFiles(root, "config.chump", SearchOption.AllDirectories)
                .Single(candidate => Path.GetFileName(Path.GetDirectoryName(candidate)!).Contains(key.ToString(), StringComparison.Ordinal));
            byte[] retained = File.ReadAllBytes(FindConfig(local));
            bool unchanged = retained.SequenceEqual(File.ReadAllBytes(FindConfig(Path.Combine(fixture, name))));
            uint storedSpeed = BitConverter.SingleToUInt32Bits(trackside.GetProperty("speedMps").GetSingle());
            Record($"exact-board-{key}", visibility && unchanged && storedSpeed == speed,
                new { flag, visibleOnlyInSurveyor, storedSpeed = storedSpeed.ToString("x8"), configSha256 = Convert.ToHexString(SHA256.HashData(retained)) });
        }
    }
    else
    {
        string? refusal = null;
        try
        {
            using var stream = File.OpenRead(file);
            _ = ClassicSourceImports98.TryQueue(Path.Combine(output, name, "diagnostic-UserData"), stream);
        }
        catch (InvalidDataException error) { refusal = error.Message; }
        string expected = baseline ? "runtime support: surveyor-only" : "surveyor-only must be 0 or 1";
        bool intact = installed.Length == 0 && File.Exists(staged) && raw.SequenceEqual(File.ReadAllBytes(staged)) &&
            (!Directory.Exists(local) || !Directory.EnumerateFiles(local, "asset.json", SearchOption.AllDirectories).Any());
        Record(name, intact && refusal?.Contains(expected, StringComparison.Ordinal) == true, new { refusal, intact });
    }
}
File.WriteAllText(Path.Combine(output, "visibility-inbox.json"), JsonSerializer.Serialize(new { baseline, passed, checks },
    new JsonSerializerOptions { WriteIndented = true }));
return passed ? 0 : 1;

void Record(string name, bool ok, object detail)
{
    checks.Add(new { name, ok, detail });
    passed &= ok;
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {name} {detail}");
}
