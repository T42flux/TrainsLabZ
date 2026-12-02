using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

string fixture = Path.GetFullPath(Environment.GetEnvironmentVariable("B98_RAW_QUEUE_FIXTURE") ?? args[0]);
string output = Path.GetFullPath(args[1]);
string assets = Path.GetFullPath(Environment.GetEnvironmentVariable("B98_RAW_QUEUE_ASSETS") ?? args[2]);
bool baseline = args.Contains("--baseline") || Environment.GetEnvironmentVariable("B98_RAW_QUEUE_BASELINE") == "1";
string? windowReceipt = Environment.GetEnvironmentVariable("B98_RAW_QUEUE_COLD_WINDOW_RECEIPT");
bool coldReplay = args.Contains("--cold-replay") || !string.IsNullOrEmpty(windowReceipt);
string manifest = Environment.GetEnvironmentVariable("B98_RAW_QUEUE_MANIFEST") ?? "fixture.json";
using var specification = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(fixture, manifest)));
var spec = specification.RootElement;
string wagon = spec.GetProperty("wagon").GetString()!, defaultProduct = spec.GetProperty("product").GetString()!,
    category = spec.GetProperty("category").GetString()!;
string leaf = wagon.Replace(':', '-');
float defaultMass = spec.GetProperty("unitMass").GetSingle();
const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
const BindingFlags AnyInstance = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
var startup = typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", PrivateStatic)!;
var loader = typeof(AssetLoader).GetMethod("LoadPreparedVehicles98", PrivateStatic)!;
var results = new List<object>();
TrainPhysicsCatalog.Load(assets);
string? windowState = null, windowProduct = null, savedTrainBank = null, savedTrainHash = null;
if (!string.IsNullOrEmpty(windowReceipt))
{
    using var visible = JsonDocument.Parse(File.ReadAllBytes(windowReceipt));
    var run = visible.RootElement;
    Require(!baseline && run.GetProperty("passed").GetBoolean() &&
        run.GetProperty("assembly").GetString() == Digest(File.ReadAllBytes(typeof(AssetLoader).Assembly.Location)),
        "Cold window replay requires a passing receipt for the exact assembly.");
    windowState = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(windowReceipt))!, "state", "UserData");
    var checks = run.GetProperty("checks").EnumerateArray().ToArray();
    windowProduct = checks.Select(check => check.GetProperty("facts"))
        .First(facts => facts.ValueKind == JsonValueKind.Object && facts.TryGetProperty("product", out _))
        .GetProperty("product").GetString();
    var saved = checks.Select(check => check.GetProperty("facts"))
        .Single(facts => facts.ValueKind == JsonValueKind.Object && facts.TryGetProperty("envelope", out _));
    savedTrainBank = Path.Combine(saved.GetProperty("envelope").GetString()!, "native", "route", "mapfile.trc");
    savedTrainHash = saved.GetProperty("trcSha256").GetString();
}

foreach (var test in spec.GetProperty("cases").EnumerateObject())
foreach (bool archive in new[] { false, true })
{
    if (archive && test.Value.TryGetProperty("folderOnly", out var folderOnly) && folderOnly.GetBoolean()) continue;
    string product = test.Value.TryGetProperty("product", out var caseProduct) ? caseProduct.GetString()! : defaultProduct;
    if (windowState is not null && (archive || caseProduct.ValueKind != JsonValueKind.String || product != windowProduct)) continue;
    float mass = test.Value.TryGetProperty("unitMass", out var caseMass) ? caseMass.GetSingle() : defaultMass;
    string transport = archive ? "cdp2" : "folder";
    string input = Path.Combine(fixture, test.Name);
    string state = windowState ?? Path.Combine(output, test.Name + "-" + transport, "UserData");
    string? expected = test.Name switch
    {
        "missing-category" => "needs exact product-category " + category,
        "wrong-product-revision" => "needs exact product " + product,
        "ambiguous-obsolete-providers" => "has ambiguous obsolete providers",
        "invalid-attachment" => "lacks an original attachment point for TransferTank",
        "overflow" => "an initial count within capacity",
        "multiple-filter" => "one ordinal allowed Product",
        "instance-product" => "resource-only source",
        "powered-queue" => "queues require a passive original TrainCar",
        _ => test.Value.TryGetProperty("refusal", out var configuredRefusal) ? configuredRefusal.GetString() : null,
    };
    if (coldReplay && (baseline || expected is not null)) continue;
    string? detail = null;
    try
    {
        if (coldReplay)
        {
            string inbox = Path.Combine(state, "editing", "kuid-inbox");
            Require(Directory.Exists(state) && (!Directory.Exists(inbox) || !Directory.EnumerateFiles(inbox).Any()),
                "Cold replay needs installed state with an empty queue.");
        }
        else if (archive)
        {
            string path = Path.Combine(input, "owners.cdp2");
            if (test.Value.TryGetProperty("testArchiveSha256", out var archiveHash))
                Require(Digest(File.ReadAllBytes(path)) == archiveHash.GetString(), "Exact test CDP bytes changed.");
            using var stream = File.OpenRead(path);
            Require(ClassicSourceImports98.TryQueue(state, stream), "The CDP2 was unrecognized.");
        }
        else
        {
            string root = Path.Combine(input, "owners");
            ClassicSourceImports98.QueueFolder(state, "owners", Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories)
                .Select(path => (Path.GetRelativePath(root, path), (Func<Stream>)(() => File.OpenRead(path)))));
        }
    }
    catch (InvalidDataException error) { detail = error.Message; }
    string[] queued = Directory.Exists(state) ? Directory.GetFiles(state, "*.tlkuid", SearchOption.AllDirectories) : [];
    if (baseline || expected is not null)
    {
        var reason = baseline && test.Value.TryGetProperty("baselineRefusal", out var configuredBaseline)
            ? configuredBaseline.GetString() : baseline ? null : expected;
        bool valid = reason is not null ? detail?.Contains(reason, StringComparison.Ordinal) == true :
            detail?.Contains("Unsupported authored Classic kind", StringComparison.Ordinal) == true ||
            detail?.Contains("field requires another receiver: queues", StringComparison.Ordinal) == true;
        Require(valid && queued.Length == 0, $"{test.Name}/{transport}: {detail}");
        results.Add(new { test = test.Name, transport, detail, queued = 0 });
        continue;
    }
    Require(detail is null && (coldReplay || queued.Length == 1), $"{test.Name}/{transport}: {detail}");
    string expectedFolder = Path.Combine(fixture, test.Value.GetProperty("host").GetString()!, "vehicles", leaf);
    if (!coldReplay)
    using (var zip = ZipFile.OpenRead(queued.Single()))
    {
        byte[] Read(string member)
        {
            using var entry = zip.GetEntry("vehicles/" + leaf + "/" + member)!.Open();
            using var data = new MemoryStream();
            entry.CopyTo(data);
            return data.ToArray();
        }
        using var prepared = JsonDocument.Parse(Read("vehicle.json"));
        using var host = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(expectedFolder, "vehicle.json")));
        Require(Same(prepared.RootElement.GetProperty("productQueues"), host.RootElement.GetProperty("productQueues")),
            "Queue order, authored configuration or portable fields differ from the host.");
        Require(Read("meshes.bin").AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(expectedFolder, "meshes.bin"))),
            "Vehicle mesh bytes differ from the independent host bytes.");
        foreach (string path in Directory.EnumerateFiles(Path.Combine(expectedFolder, "original"), "*", SearchOption.AllDirectories))
            Require(Read(Path.GetRelativePath(expectedFolder, path).Replace('\\', '/')).AsSpan().SequenceEqual(File.ReadAllBytes(path)),
                "Original Product, Category or TrainCar member differs from its source.");
        if (test.Value.TryGetProperty("retainedProduct", out var productMembers))
            foreach (var member in productMembers.EnumerateObject())
                Require(Digest(Read("original/product-0/" + member.Name)) == member.Value.GetString(),
                    "Queued original Product member differs: " + member.Name);
        using var envelope = JsonDocument.Parse(ReadArchiveMember(zip, "package.json"));
        Require(envelope.RootElement.GetProperty("assets").GetArrayLength() == 1,
            "A dependency was published as an independent imported asset.");
    }

    for (int restart = 0; restart < 2; restart++)
    {
        startup.Invoke(null, [assets, state]);
        var rows = ImportedContentInventory98.Read(assets, state).Rows;
        var vehicleRows = windowState is null ? rows : rows.Where(row => row.Kind == "traincar");
        Require(vehicleRows.Select(row => row.Kuid).SequenceEqual([wagon]),
            "The real prepared receiver did not admit the exact passive wagon after startup.");
    }
    string actual = Directory.GetFiles(Path.Combine(state, "local", "vehicles"), "vehicle.json", SearchOption.AllDirectories)
        .Select(path => Path.GetDirectoryName(path)!).Single(path => Path.GetFileName(path) == leaf);
    if (test.Value.TryGetProperty("retainedProduct", out var installedProductMembers))
    {
        foreach (var member in installedProductMembers.EnumerateObject())
            Require(Digest(File.ReadAllBytes(Path.Combine(actual, "original", "product-0", member.Name))) == member.Value.GetString(),
                "Installed original Product member differs: " + member.Name);
        using var installed = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(actual, "vehicle.json")));
        using var host = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(expectedFolder, "vehicle.json")));
        Require(Same(installed.RootElement.GetProperty("productQueues"), host.RootElement.GetProperty("productQueues")),
            "Installed Product queue differs from the exact requested and physical provider.");
    }
    var (prototype, inventory) = ReadVehicle(actual);
    var (oracle, _) = ReadVehicle(expectedFolder);
    string provider = test.Value.TryGetProperty("productProvider", out var physical) ? physical.GetString()! : product;
    Require(prototype.NativeBytes.AsSpan().SequenceEqual(oracle.NativeBytes), "Prototype train bank, including Queue100 bytes, differs.");
    var queues = test.Value.GetProperty("queues").EnumerateArray().ToArray();
    Require(inventory.Valid() && inventory.Queues.Count == queues.Length, "Invalid normal receiver inventory.");
    for (int i = 0; i < queues.Length; i++)
    {
        var queue = inventory.Queues[i];
        var authored = queues[i];
        string[] points = authored.GetProperty("points").ValueKind == JsonValueKind.Null ? [] :
            authored.GetProperty("points").EnumerateArray().Select(point => point.GetString()!).ToArray();
        Require(queue.Name == authored.GetProperty("name").GetString() &&
            queue.Capacity == authored.GetProperty("capacity").GetUInt32() &&
            queue.Quantity == authored.GetProperty("initialCount").GetUInt32() &&
            queue.ProductKuid == provider[..provider.LastIndexOf(':')] && queue.MassPerUnit == mass &&
            (queue.AttachmentPoints ?? []).SequenceEqual(points) && queue.InstanceVariants is null,
            "Normal inventory differs from the authored resource queue and ordered attachments.");
    }
    results.Add(new { test = test.Name, transport, installed = true, nativeSha256 = Digest(prototype.NativeBytes),
        queues = inventory.Queues.Select(queue => new { queue.Name, queue.Capacity, queue.Quantity, queue.ProductKuid, queue.MassPerUnit }) });
}

string runtime = typeof(AssetLoader).Assembly.Location;
if (savedTrainBank is not null)
    Require(results.Count == 1 && Digest(File.ReadAllBytes(savedTrainBank)) == savedTrainHash,
        "The window state did not reopen with its exact wagon and saved train bank.");
File.WriteAllText(Path.Combine(output, coldReplay ? "cold-result.json" : "result.json"), JsonSerializer.Serialize(new
{
    passed = true, cases = results.Count, baseline, coldReplay, runtime, runtimeSha256 = Digest(File.ReadAllBytes(runtime)),
    producer = typeof(ClassicSourceImports98).Assembly.Location, windowReceipt, savedTrainHash, results,
}, new JsonSerializerOptions { WriteIndented = true }));
Console.WriteLine($"PASS {results.Count} raw Classic resource queue cases");

(NativeTrainStockSource93, NativeProductInventory.Snapshot) ReadVehicle(string folder)
{
    var vehicle = ((System.Collections.IEnumerable)loader.Invoke(null, [null, assets, new List<MeshData>(), new List<MaterialData>(),
        new Dictionary<string, TextureImage>(StringComparer.Ordinal), folder])!).Cast<object>().Single();
    object Get(string property) => vehicle.GetType().GetProperty(property, AnyInstance)!.GetValue(vehicle)!;
    return ((NativeTrainStockSource93)Get("Donor"), (NativeProductInventory.Snapshot)Get("PreparedProducts98"));
}

static byte[] ReadArchiveMember(ZipArchive zip, string path)
{
    using var entry = zip.GetEntry(path)!.Open();
    using var data = new MemoryStream();
    entry.CopyTo(data);
    return data.ToArray();
}

static bool Same(JsonElement a, JsonElement b) => a.ValueKind == b.ValueKind && a.ValueKind switch
{
    JsonValueKind.Number => a.GetInt64() == b.GetInt64(),
    JsonValueKind.Array => a.GetArrayLength() == b.GetArrayLength() && a.EnumerateArray().Zip(b.EnumerateArray())
        .All(pair => Same(pair.First, pair.Second)),
    JsonValueKind.Object => a.EnumerateObject().Count() == b.EnumerateObject().Count() &&
        a.EnumerateObject().All(property => b.TryGetProperty(property.Name, out var other) && Same(property.Value, other)),
    _ => a.GetRawText() == b.GetRawText(),
};

static string Digest(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidDataException(message);
}
