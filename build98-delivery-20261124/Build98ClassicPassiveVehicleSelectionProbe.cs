using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

string fixture = Path.GetFullPath(args[0]);
string output = Path.GetFullPath(args[1]);
using var config = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, "fixture.json")));
string key = config.RootElement.GetProperty("wagon").GetString()!;
string engine = config.RootElement.GetProperty("engine").GetString()!;
string bogey = config.RootElement.GetProperty("bogey").GetString()!;
string expectedPath = config.RootElement.GetProperty("hostVehicle").GetString()!;
var checks = new List<object>();
string? stock = Environment.GetEnvironmentVariable("B98_WAGON_VALIDATE_ASSETS");

void Require(bool check, string description)
{
    if (!check) throw new InvalidDataException(description);
}

void Queue(string name, string state)
{
    string source = Path.GetFullPath(name, fixture);
    if (File.Exists(source))
    {
        using var stream = File.OpenRead(source);
        Require(ClassicSourceImports98.TryQueue(state, stream), "CDP signature was not recognized");
    }
    else
        ClassicSourceImports98.QueueFolder(state, Path.GetFileName(source), Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories)
            .Select(file => (Path.GetRelativePath(source, file), (Func<Stream>)(() => File.OpenRead(file)))));
}

string FileHash(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

Dictionary<string, byte[]> Members(string archive)
{
    using var zip = ZipFile.OpenRead(archive);
    return zip.Entries.ToDictionary(entry => entry.FullName, entry =>
    {
        using var input = entry.Open();
        using var bytes = new MemoryStream();
        input.CopyTo(bytes);
        return bytes.ToArray();
    }, StringComparer.Ordinal);
}

Dictionary<string, byte[]> ReadQueue(string state) =>
    Members(Directory.GetFiles(state, "*.tlkuid", SearchOption.AllDirectories).Single());

void CheckPins(string name, string ownerPath, Dictionary<string, byte[]> members, params string[] roles)
{
    using var manifest = JsonDocument.Parse(members[ownerPath + "/vehicle.json"]);
    foreach (var material in manifest.RootElement.GetProperty("materials").EnumerateArray())
    {
        string path = material.GetProperty("texture").GetString()!;
        Require(path.StartsWith("addons/textures/", StringComparison.Ordinal), "unexpected prepared vehicle texture path: " + path);
        byte[] texture = members[ownerPath + "/" + path["addons/".Length..]];
        Require(path == "addons/textures/" + FileHash(texture) + ".png", "prepared vehicle texture is not content-addressed");
    }
    var sources = manifest.RootElement.GetProperty("sources");
    Require(sources.EnumerateObject().Select(row => row.Name).SequenceEqual(roles), "unexpected source roles");
    foreach (string role in roles)
    {
        var source = sources.GetProperty(role);
        string id = string.Join(':', source.GetProperty("kuid").EnumerateArray().Select(value => value.GetInt64()));
        string wanted = role == "engine" ? engine : role == "body" ? name : bogey;
        Require(id == wanted, $"source {role} has {id} instead of {wanted}");
        foreach (var member in source.GetProperty("members").EnumerateObject())
        {
            byte[] retained = members[$"{ownerPath}/original/{role}/{member.Name}"];
            Require(retained.Length == member.Value.GetProperty("bytes").GetInt32() &&
                FileHash(retained) == member.Value.GetProperty("sha256").GetString(), $"source pin mismatch {role}/{member.Name}");
        }
    }
}

void VerifyReceiver(string state, params string[] expected)
{
    if (stock is null) return;
    var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!;
    string[] wanted = expected.Order(StringComparer.Ordinal).ToArray();
    for (int restart = 0; restart < 2; restart++)
    {
        startup.Invoke(null, [stock, state]);
        var actual = ImportedContentInventory98.Read(stock, state).Rows.Select(row => row.Kuid).Order(StringComparer.Ordinal).ToArray();
        Require(actual.SequenceEqual(wanted), "the prepared vehicle receiver reported " + string.Join(", ", actual));
    }
}

foreach (string name in new[] { "wagon-owners", "wagon.cdp2" })
{
    string state = Path.Combine(output, name, "UserData");
    Queue(name, state);
    var queued = ReadQueue(state);
    var expected = Path.Combine(fixture, "host-folder", expectedPath);
    Require(FileHash(queued[expectedPath + "/meshes.bin"]) == FileHash(File.ReadAllBytes(Path.Combine(expected, "meshes.bin"))),
        "mesh bank bytes differ from the Python host");
    CheckPins(key, expectedPath, queued, "body", "engine", "bogey-0", "bogey-1");
    VerifyReceiver(state, key);
    checks.Add(new { name, mesh = FileHash(queued[expectedPath + "/meshes.bin"]), members = queued.Count });
}

foreach (var (name, sourceKind, unavailable) in new[]
{
    ("missing-engine", "engine", engine), ("missing-engine.cdp2", "engine", engine),
    ("older-bogey", "bogey", bogey), ("older-bogey.cdp2", "bogey", bogey),
})
{
    string state = Path.Combine(output, name, "UserData");
    string detail = "";
    try { Queue(name, state); }
    catch (InvalidDataException error) { detail = error.Message; }
    Require(detail.Contains($"{key} needs exact {sourceKind} {unavailable}", StringComparison.Ordinal), $"missing typed diagnostic for {name}: {detail}");
    Require(!Directory.Exists(state) || !Directory.EnumerateFiles(state, "*.tlkuid", SearchOption.AllDirectories).Any(),
        $"partial queue for {name}");
    checks.Add(new { name, detail });
}

foreach (string shared in args.Skip(2))
{
    string state = Path.Combine(output, Path.GetFileName(shared), "UserData");
    Queue(Path.GetFullPath(shared), state);
    var queued = ReadQueue(state);
    using var receipt = JsonDocument.Parse(queued["package.json"]);
    var owners = receipt.RootElement.GetProperty("assets").EnumerateArray().ToArray();
    Require(owners.Length == 2 && owners.All(row => row.GetProperty("kind").GetString() == "traincar"),
        "shared providers should appear only as each vehicle's pinned input");
    var identities = new List<string>();
    foreach (var owner in owners)
    {
        string path = owner.GetProperty("folder").GetString()!;
        string id = string.Join(':', new[] { "user", "content", "version" }.Select(field => owner.GetProperty(field).GetInt64()));
        CheckPins(id, path, queued, "body", "engine", "bogey-0", "bogey-1");
        identities.Add(id);
    }
    VerifyReceiver(state, identities.ToArray());
    checks.Add(new { name = Path.GetFileName(shared), owners = owners.Length });
}

File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new { passed = true, cases = checks.Count,
    dll = typeof(AssetLoader).Assembly.Location, dllSha256 = FileHash(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location)),
    verifiedReceiver = stock is not null, checks },
    new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {checks.Count} direct Classic vehicle selection cases");
