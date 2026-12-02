#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using global::Android.Content;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

internal static class Build98AndroidClassicEffectsCdpProbe
{
    public static int Main(string[] args)
    {
        string assets = args[0], output = args[2];
        using var plan = JsonDocument.Parse(File.ReadAllBytes(args[1]));
        bool baseline = args.Length == 4 && args[3] == "--baseline";
        bool cold = args.Length == 4 && args[3] == "--cold";
        var passed = new JsonObject();
        var failures = new JsonObject();
        foreach (var fixture in plan.RootElement.EnumerateArray())
        {
            string key = fixture.GetProperty("key").GetString()!;
            try
            {
                passed[key] = Check(fixture, assets, output, baseline, cold);
                Console.WriteLine($"PASS {key}");
            }
            catch (Exception error)
            {
                failures[key] = error.ToString();
                Console.Error.WriteLine(error);
            }
        }
        var result = new JsonObject { ["processId"] = Environment.ProcessId,
            ["gameAssemblySha256"] = FileHash(typeof(AssetLoader).Assembly.Location), ["passed"] = passed, ["failures"] = failures };
        using var file = File.Create(Path.Combine(output, cold ? "cold-result.json" : "result.json"));
        using var writer = new Utf8JsonWriter(file, new JsonWriterOptions { Indented = true });
        result.WriteTo(writer);
        return failures.Count == 0 ? 0 : 1;
    }

    private static JsonObject Check(JsonElement fixture, string assets, string output, bool baseline, bool cold)
    {
        string key = fixture.GetProperty("key").GetString()!, source = fixture.GetProperty("archive").GetString()!;
        bool smoke = fixture.GetProperty("type").GetString() == "smoke";
        var parts = key.Split(':').Select(int.Parse).ToArray();
        string state = Path.Combine(output, key.Replace(':', '-')), userData = Path.Combine(state, "UserData");
        string inbox = Path.Combine(userData, "editing", "kuid-inbox"), local = Path.Combine(userData, "local");
        string sourceSha = fixture.GetProperty("archiveSha256").GetString()!;
        var members = fixture.GetProperty("members").EnumerateObject().ToArray();
        Require(FileHash(source) == sourceSha, "Wrong original archive");
        string? preparedSha = null;
        if (!cold)
        {
            try { new PickerActivity(state).Document(source); }
            catch (InvalidDataException error) when (baseline)
            {
                Require(error.Message.Contains(fixture.GetProperty("baselineGate").GetString()!, StringComparison.OrdinalIgnoreCase), error.Message);
                Require(!Directory.EnumerateFileSystemEntries(inbox).Any() && !Directory.Exists(local), "Baseline refusal left picker or installed residue");
                Require(FileHash(source) == sourceSha, "Refusal changed original archive");
                return new JsonObject { ["sourceSha256"] = sourceSha, ["refused"] = error.Message };
            }
            Require(!baseline, "Baseline unexpectedly admitted the source");
            string path = Directory.GetFileSystemEntries(inbox).Single();
            Require(Path.GetExtension(path) == ".tlkuid", "Picker did not publish exactly one prepared package");
            preparedSha = FileHash(path);
            using var package = ZipFile.OpenRead(path);
            using var manifestInput = (package.GetEntry("package.json") ?? throw new InvalidDataException("Package manifest missing")).Open();
            using var manifest = JsonDocument.Parse(manifestInput);
            JsonElement owner = manifest.RootElement.GetProperty("assets").EnumerateArray().Single();
            Require(owner.GetProperty("user").GetInt32() == parts[0] && owner.GetProperty("content").GetInt32() == parts[1] &&
                owner.GetProperty("version").GetInt32() == parts[2], "Queued package owner differed");
            string folder = owner.GetProperty("folder").GetString()!;
            foreach (var member in members)
            {
                using var bytes = (package.GetEntry(folder + "/" + member.Name) ?? throw new InvalidDataException(member.Name)).Open();
                Require(Hash(bytes) == member.Value.GetString(), "Prepared source member differed: " + member.Name);
            }
        }

        AssetLoader.ApplyAndroidLocalContentAtStartup98(assets, userData);
        Require(!Directory.EnumerateFileSystemEntries(inbox).Any(), "Startup left packages pending");
        var row = ImportedContentInventory98.Read(assets, userData).Rows.Single();
        Require(row.Kuid == key && row.Kind == "scenery" && row.Name == fixture.GetProperty("name").GetString(), "Installed row differed");
        string original = Directory.GetFiles(local, "config.chump", SearchOption.AllDirectories).Single();
        foreach (var member in members)
            Require(FileHash(Path.Combine(Path.GetDirectoryName(original)!, member.Name)) == member.Value.GetString(), "Installed source member differed: " + member.Name);

        var loader = typeof(AssetLoader).GetMethod("LoadLocalAddons98", BindingFlags.NonPublic | BindingFlags.Static)!;
        var args = loader.GetParameters().Select(parameter => parameter.Name switch
        {
            "assets" => (object?)assets,
            "stateDir" => userData,
            "ground" => null,
            _ => Activator.CreateInstance(parameter.ParameterType),
        }).ToArray();
        var loaded = loader.Invoke(null, args)!;
        object Field(string name) => loaded.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(loaded)!;
        var nativeKey = ((IDictionary)Field("Scenery")).Keys.Cast<SurveyorNativeKuid>()
            .Single(kuid => kuid.User == parts[0] && kuid.Content == parts[1] && kuid.Version == parts[2]);
        Require(!((IEnumerable)Field("Failures")).Cast<object>().Any(), "Scenery loader reported failures");
        JsonObject? emitter = null;
        if (smoke)
        {
            var definition = (PlacedSceneryPfxCatalog27.Resource)((IDictionary)Field("Smoke98"))[nativeKey]!;
            var v = definition.Emitters.Single();
            Require(v.Attachment == "a.smoke0" && v.Mode == "time" && v.Enabled && v.Offset.X == 0 && v.Offset.Y == 46 && v.Offset.Z == 0 &&
                v.Start.SequenceEqual([0f]) && v.Period.SequenceEqual([-1f]) && v.Rate.SequenceEqual([8f]) &&
                v.Velocity.SequenceEqual([3f]) && v.Lifetime.SequenceEqual([7f]) && v.Minimum.SequenceEqual([1f]) && v.Maximum.SequenceEqual([5f]),
                "Bound WS Kamin emitter differs from native parser and source attachment");
            emitter = new JsonObject { ["attachment"] = v.Attachment, ["mode"] = v.Mode, ["height"] = v.Offset.Y,
                ["start"] = v.Start.Single(), ["period"] = v.Period.Single(), ["rate"] = v.Rate.Single(),
                ["velocity"] = v.Velocity.Single(), ["lifetime"] = v.Lifetime.Single(),
                ["minimumSize"] = v.Minimum.Single(), ["maximumSize"] = v.Maximum.Single() };
        }
        Require(FileHash(source) == sourceSha, "Picker or startup changed the original archive");

        var files = new JsonObject();
        foreach (string path in Directory.GetFiles(local, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            if (Path.GetFileName(path) != "import.lock") files[Path.GetRelativePath(local, path)] = FileHash(path);
        var installed = new JsonObject { ["sourceSha256"] = sourceSha, ["installedFiles"] = files, ["emitter"] = emitter };
        if (cold)
        {
            using var receipt = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(output, "result.json")));
            Require(receipt.RootElement.GetProperty("processId").GetInt32() != Environment.ProcessId, "Cold process required");
            var previous = receipt.RootElement.GetProperty("passed").GetProperty(key).GetProperty("installed");
            Require(JsonNode.DeepEquals(installed, JsonNode.Parse(previous.GetRawText())), "Cold installed files or effect data differ");
        }
        return new JsonObject { ["installed"] = installed, ["preparedSha256"] = preparedSha };
    }

    private static string FileHash(string path)
    {
        using var stream = File.OpenRead(path);
        return Hash(stream);
    }

    private static string Hash(Stream data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    private static void Require(bool pass, string message)
    {
        if (!pass) throw new InvalidDataException(message);
    }

    // GENERATED_PROVIDER_ADAPTER
}
