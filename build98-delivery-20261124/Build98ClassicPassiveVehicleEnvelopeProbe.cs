using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

string fixture = Path.GetFullPath(args[0]), output = Path.GetFullPath(args[1]);
bool expectEarlierEnvelopeDiagnostic = args.Contains("--baseline");
var results = new List<object>();
const string Missing = "Classic vehicle dependencies must accompany the traincar:";
const string WrongRefs = "The Classic CDP declares package-only dependencies outside the asset configs.";
const string WrongContents = "The Classic CDP contents table differs from the included configs.";
foreach (var (name, expected) in new[]
{
    ("wagon.cdp2", ""),
    ("missing-engine-with-refs.cdp2", expectEarlierEnvelopeDiagnostic ? WrongRefs : Missing),
    ("wrong-contents.cdp2", WrongContents),
    ("unknown-dependency.cdp2", WrongRefs),
})
{
    string state = Path.Combine(output, name);
    string detail = "";
    bool recognized = false;
    try
    {
        using var source = File.OpenRead(Path.Combine(fixture, name));
        recognized = ClassicSourceImports98.TryQueue(state, source);
    }
    catch (InvalidDataException error) { detail = error.Message; }
    string[] queued = Directory.Exists(state) ? Directory.GetFiles(state, "*.tlkuid", SearchOption.AllDirectories) : [];
    bool passed = expected.Length == 0 ? recognized && detail.Length == 0 && queued.Length == 1 :
        detail.StartsWith(expected, StringComparison.Ordinal) && queued.Length == 0;
    results.Add(new { name, expected, detail, queued = queued.Length, passed });
    if (!passed) throw new InvalidDataException($"Unexpected Classic wagon envelope result in {name}: {detail}");
}
string library = typeof(AssetLoader).Assembly.Location;
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = true, cases = results.Count, expectEarlierEnvelopeDiagnostic, library,
    dllSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(library))).ToLowerInvariant(), results,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {results.Count} Classic wagon envelope cases");
