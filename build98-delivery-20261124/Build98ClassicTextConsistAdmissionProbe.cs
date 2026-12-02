using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Assets;

string output = args[1];
string fixture = Environment.GetEnvironmentVariable("B98_CLASSIC_TEXT_CONSIST_FIXTURE")!;
string providers = Environment.GetEnvironmentVariable("B98_CLASSIC_TEXT_CONSIST_PROVIDERS")!;
string assets = Path.Combine(Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!, "TrainzResources");
string source = Path.Combine(fixture, "formation");
const string target = "8123456:410091:4";
string[] cars = ["8123456:403171:2", "8123456:403174:2", "8123456:403174:2",
    "8123456:403171:2", "8123456:403174:2", "8123456:403171:2"];
bool[] facing = [false, true, false, true, true, false];
var checks = new List<string>();
string? error = null;
try
{
    string windows = State("windows-raw");
    string drop = Path.Combine(Inbox(windows), "formation");
    foreach (string path in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
    {
        string destination = Path.Combine(drop, Path.GetRelativePath(source, path));
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(path, destination);
    }
    StartWindows(windows);
    Check("Windows startup archives the exact source without publishing a missing-dependency consist",
        !Directory.Exists(drop) && Inventory(windows).Count == 0 &&
        Directory.GetFiles(Path.Combine(windows, "editing", "classic-source-imports"), "config.txt", SearchOption.AllDirectories)
            .Any(path => File.ReadAllBytes(path).SequenceEqual(File.ReadAllBytes(Path.Combine(source, "config.txt")))));
    string pending = Directory.GetFiles(Inbox(windows), "*.tlkuid").Single();
    Compare(pending);
    Providers(windows);
    StartWindows(windows);
    VerifyInstalled(windows, "Windows startup");
    StartWindows(windows);
    VerifyInstalled(windows, "Windows repeat startup");

    string android = State("android-folder");
    ClassicSourceImports98.QueueFolder(android, "formation", Members(source));
    Compare(Directory.GetFiles(Inbox(android), "*.tlkuid").Single());
    Providers(android);
    AssetLoader.ApplyAndroidLocalContentAtStartup98(assets, android);
    VerifyInstalled(android, "Android managed folder/restart");

    string zip = State("portable-host-zip");
    Providers(zip);
    File.Copy(Path.Combine(fixture, "host-six-consist.tlkuid"), Path.Combine(Inbox(zip), "host-six-consist.tlkuid"));
    StartWindows(zip);
    VerifyInstalled(zip, "Python portable ZIP");

    string folder = State("portable-host-folder");
    Providers(folder);
    string hostFolder = Path.Combine(fixture, "host-six-consist-folder");
    AssetLoader.QueuePreparedLocalKuidFolder98(folder, member => File.OpenRead(Path.Combine(hostFolder, member)), default);
    AssetLoader.ApplyAndroidLocalContentAtStartup98(assets, folder);
    VerifyInstalled(folder, "Python portable folder");

    string plain = State("config-only");
    Providers(plain);
    ClassicSourceImports98.QueueFolder(plain, "formation", [("config.txt", () => File.OpenRead(Path.Combine(source, "config.txt")))]);
    StartWindows(plain);
    VerifyInstalled(plain, "Source config alone", preview: false);

    foreach (var (name, mutate) in new (string Name, Func<string, string> Mutate)[]
    {
        ("missing-heading", text => text.Replace(" car-dir 0", "", StringComparison.Ordinal)),
        ("misordered-cars", text => text.Replace("car0 ", "car6 ", StringComparison.Ordinal)),
        ("non-boolean-heading", text => text.Replace("car-dir 0", "car-dir 2", StringComparison.Ordinal)),
        ("script", text => text + "\nscript \"not supported\"\n"),
        ("payware", text => text + "\npayware 1\n"),
        ("unsafe-thumbnail", text => text.Replace("art/plate.png", "../plate.png", StringComparison.Ordinal)),
        ("bad-dependency", text => text.Replace("controller <kuid2:8123456:403171:2>", "controller \"invalid\"", StringComparison.Ordinal))
    })
    {
        string reject = State(name);
        string changed = mutate(File.ReadAllText(Path.Combine(source, "config.txt")));
        bool refused = false;
        try { ClassicSourceImports98.QueueFolder(reject, "formation", [("config.txt", () => new MemoryStream(Encoding.UTF8.GetBytes(changed)))]); }
        catch (InvalidDataException) { refused = true; }
        Check("No package for " + name, refused && Directory.GetFiles(Inbox(reject), "*.tlkuid").Length == 0);
    }

    foreach (bool changeFacing in new[] { true, false })
    {
        string reject = State(changeFacing ? "portable-facing" : "portable-source");
        Providers(reject);
        string replacement = Path.Combine(Inbox(reject), "tampered.tlkuid");
        Tampered(replacement, changeFacing);
        StartWindows(reject);
        Check(changeFacing ? "Portable reread refuses altered direction with valid member hashes"
                          : "Portable reread refuses altered original bytes with valid member hashes",
            Inventory(reject).Count == 0 && File.Exists(replacement));
    }
}
catch (Exception failure) { error = failure.ToString(); Console.Error.WriteLine(error); }
File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
{
    passed = error is null, checks, error, assets, fixture, configuration = Hash(File.ReadAllBytes(Path.Combine(source, "config.txt")))
}, new JsonSerializerOptions { WriteIndented = true }));
return error is null ? 0 : 1;

string State(string name)
{
    string state = Path.Combine(output, name, "UserData");
    Directory.CreateDirectory(Inbox(state));
    return state;
}
static string Inbox(string state) => Path.Combine(state, "editing", "kuid-inbox");
void Providers(string state)
{
    foreach (string provider in new[] { "8123456-403171-2.tlkuid", "8123456-403174-2.tlkuid" })
        File.Copy(Path.Combine(providers, provider), Path.Combine(Inbox(state), provider));
}
void StartWindows(string state) => typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!
    .Invoke(null, [assets, state]);
IReadOnlyList<ImportedContentRow98> Inventory(string state) => ImportedContentInventory98.Read(assets, state).Find(target);
void VerifyInstalled(string state, string label, bool preview = true)
{
    var row = Inventory(state).Single();
    Check(label + " admits the exact text consist, dependencies and optional preview",
        row.Name == "Copper Loop Transfer" && row.Author == "Local acceptance fixture" &&
        row.Description == "An independently authored portable formation." && row.Kind == "consist" &&
        row.Dependencies.Select(dep => dep.Kuid).SequenceEqual(cars.Distinct()) &&
        (preview ? row.ThumbnailPath is { } image &&
            File.ReadAllBytes(image).SequenceEqual(File.ReadAllBytes(Path.Combine(source, "art", "plate.png"))) :
            row.ThumbnailPath is null));
    string original = Directory.GetFiles(Path.Combine(state, "local"), "config.txt", SearchOption.AllDirectories)
        .Single(path => Path.GetDirectoryName(path)!.EndsWith("kuid2 8123456 410091 4", StringComparison.Ordinal));
    Check(label + " retains the byte-identical config.txt with no synthetic config.chump",
        File.ReadAllBytes(original).SequenceEqual(File.ReadAllBytes(Path.Combine(source, "config.txt"))) &&
        !File.Exists(Path.Combine(Path.GetDirectoryName(original)!, "config.chump")));
}
void Compare(string package)
{
    using var runtime = ZipFile.OpenRead(package);
    using var host = ZipFile.OpenRead(Path.Combine(fixture, "host-six-consist.tlkuid"));
    var seen = runtime.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal).ToArray();
    Check("Runtime and host publish the same complete portable member list",
        seen.SequenceEqual(host.Entries.Select(entry => entry.FullName).Order(StringComparer.Ordinal)));
    var manifest = JsonNode.Parse(Read(runtime, "package.json"))!;
    var reference = JsonNode.Parse(Read(host, "package.json"))!;
    Check("Runtime and host agree on asset identity, original paths and the exact required dependencies",
        JsonNode.DeepEquals(manifest["assets"], reference["assets"]));
    var entry = manifest["assets"]!.AsArray().Single()!;
    string description = entry["converted"]!.ToString() + "/consist.json";
    var consist = JsonNode.Parse(Read(runtime, description))!;
    Check("Runtime and host agree on all six ordered cars, headings and the source digest",
        JsonNode.DeepEquals(consist, JsonNode.Parse(Read(host, description))) &&
        consist["vehicles"]!.AsArray().Select(car => car!["kuid"]!.ToString()).SequenceEqual(cars) &&
        consist["vehicles"]!.AsArray().Select(car => car!["facing"]!.GetValue<bool>()).SequenceEqual(facing));
    Check("Runtime and host preserve the same source config and thumbnail bytes",
        seen.Where(path => path.EndsWith("/config.txt") || path.EndsWith("/art/plate.png"))
            .All(path => Read(runtime, path).SequenceEqual(Read(host, path))));
}
void Tampered(string path, bool changeFacing)
{
    using var good = ZipFile.OpenRead(Path.Combine(fixture, "host-six-consist.tlkuid"));
    using var bad = ZipFile.Open(path, ZipArchiveMode.Create);
    var manifest = JsonNode.Parse(Read(good, "package.json"))!;
    string changed = good.Entries.Single(entry => entry.FullName.EndsWith(changeFacing ? "/consist.json" : "/config.txt", StringComparison.Ordinal)).FullName;
    byte[] bytes;
    if (changeFacing)
    {
        var json = JsonNode.Parse(Read(good, changed))!;
        json["vehicles"]!.AsArray()[0]!["facing"] = true;
        bytes = Encoding.UTF8.GetBytes(json.ToJsonString());
    }
    else bytes = [..Read(good, changed), .."\r\n// unexpected new bytes\r\n"u8];
    var details = manifest["members"]![changed]!;
    details["size"] = bytes.Length;
    details["sha256"] = Hash(bytes);
    foreach (var entry in good.Entries)
    {
        using var targetStream = bad.CreateEntry(entry.FullName).Open();
        targetStream.Write(entry.FullName == changed ? bytes : entry.FullName == "package.json"
            ? Encoding.UTF8.GetBytes(manifest.ToJsonString()) : Read(good, entry.FullName));
    }
}
void Check(string name, bool result)
{
    if (!result) throw new InvalidDataException(name);
    checks.Add(name);
    Console.WriteLine("PASS " + name);
}
static IEnumerable<(string Name, Func<Stream> Open)> Members(string path) => Directory.GetFiles(path, "*", SearchOption.AllDirectories)
    .Select(file => (Path.GetRelativePath(path, file).Replace('\\', '/'), (Func<Stream>)(() => File.OpenRead(file))));
static byte[] Read(ZipArchive archive, string name)
{
    using var input = archive.GetEntry(name)!.Open();
    using var output = new MemoryStream();
    input.CopyTo(output);
    return output.ToArray();
}
static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
