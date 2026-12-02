#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using global::Android.Content;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

internal static class Build98AndroidClassicGeneralCdpProbe
{
    private const string GasIdentity = "-25:471:127", GasName = "Building_Gas_Station";
    private const string SampleName = "gas_station_2.wav";
    private const string ConfigSha = "9332d5bd8ded03c30a733081097f94df3384047ac4820d870d9f003d8f65afa1";
    private const string SampleSha = "d21765e858845f8df8b3c1dcdbdeda39b39ceaf36c34983fbb499b89a892a196";
    private const BindingFlags InternalStatic = BindingFlags.NonPublic | BindingFlags.Static;

    public static int Main(string[] args)
    {
        string assets = args[0], output = args[3], gas = args[2];
        string carzArchiveGate = args[4] switch
        {
            "smoke-start" => "Classic scenery smoke0: requires 1 value(s) in start",
            "other-attachment" => "Classic scenery smoke: the source mesh declares an attachment with another runtime owner",
            "standalone-mesh" => "Unsupported authored Classic kind: mesh",
            _ => throw new ArgumentException("Unknown full Carz CDP test expectation"),
        };
        bool cold = args.Length == 6 && args[5] == "--cold";
        string gasState = Path.Combine(output, "gas-station");
        var checks = new JsonObject();
        var failures = new JsonArray();

        void Check(string label, Func<JsonNode?> action)
        {
            try
            {
                checks[label] = action();
                Console.WriteLine("PASS " + label);
            }
            catch (Exception error)
            {
                failures.Add(new JsonObject { ["check"] = label, ["error"] = error.ToString() });
                Console.Error.WriteLine(label + ": " + error);
            }
        }

        if (cold)
        {
            Check("fresh process reopens all installed scenery files and runtime owners", () =>
            {
                using var initial = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(output, "result.json")));
                Require(initial.RootElement.GetProperty("processId").GetInt32() != Environment.ProcessId, "Fresh process required");
                var actual = CheckGasStartup(assets, gasState);
                var expected = initial.RootElement.GetProperty("checks").GetProperty("Android startup installs the exact scenery and binds night and sound");
                Require(JsonNode.DeepEquals(actual, JsonNode.Parse(expected.GetRawText())), "Installed asset or source files changed on restart");
                return actual;
            });
        }
        else
        {
            using var audit = JsonDocument.Parse(File.ReadAllBytes(args[1]));
            var cases = new[]
            {
                (Key: "405066:35:1", Gate: "single track-lod-tree mesh leaf", ArchiveGate: "single track-lod-tree mesh leaf"),
                (Key: "86105:60600:2", Gate: "86105:60600:2 field requires another receiver: allows-mixing",
                    ArchiveGate: "86105:60600:2 field requires another receiver: allows-mixing"),
                (Key: "447264:1132:1", Gate: "Classic Track Object field requires its own runtime support: nightmode",
                    ArchiveGate: carzArchiveGate),
            };
            foreach (var fixture in cases)
            {
                string name = fixture.Key.Replace(':', '-');
                var row = audit.RootElement.GetProperty("blocks").EnumerateArray()
                    .Single(item => item.GetProperty("provider").GetString() == fixture.Key);
                string source = row.GetProperty("archive").GetString()!;
                Check(fixture.Key + " exact authored integer privileges and shared rights rule", () =>
                {
                    byte[] archive = File.ReadAllBytes(source);
                    byte[] owner = Owner(archive.AsSpan(16), fixture.Key, out bool many);
                    byte[] config = OwnerConfig(new PrivilegeProbeFrame(owner).Body);
                    Require(Hash(config) == row.GetProperty("configSha256").GetString(), "Exact original config required");
                    var read = typeof(ClassicSourceGroundTextures98).GetMethod("BinaryConfig", InternalStatic)!;
                    var rule = typeof(ClassicSourceGroundTextures98).Assembly.GetType("TrainzLab.Assets.ClassicRightsText98", true)!
                        .GetMethod("IsUnrestrictedFlag", InternalStatic)!;
                    var fields = (Dictionary<string, object>)read.Invoke(null, [config, 0])!;
                    var permits = (Dictionary<string, object>)fields["privileges"];
                    var expected = row.GetProperty("privileges");
                    Require(permits.Count == expected.EnumerateObject().Count() && expected.EnumerateObject().All(field =>
                        permits.TryGetValue(field.Name, out object? value) && value is int flag && flag == field.Value[0].GetInt32()),
                        "Decoded permits differ");
                    Require((bool)rule.Invoke(null, ["privileges", permits])!, "Shared rights decision differs");
                    if (many)
                    {
                        string selected = Path.Combine(output, name + "-owner.cdp");
                        File.WriteAllBytes(selected, Envelope(Chunk("assets", 0, owner)));
                        Require(Owner(File.ReadAllBytes(selected).AsSpan(16), fixture.Key, out bool wasMany).SequenceEqual(owner) && !wasMany,
                            "Isolated source owner changed");
                    }
                    return new JsonObject { ["archiveSha256"] = Hash(archive), ["configSha256"] = Hash(config),
                        ["privileges"] = JsonNode.Parse(expected.GetRawText()), ["multiOwner"] = many };
                });
                string selected = Path.Combine(output, name + "-owner.cdp");
                Check(fixture.Key + " full CDP through the generated document picker", () =>
                    CheckArchive(source, Path.Combine(output, name), fixture.ArchiveGate));
                if (File.Exists(selected))
                    Check(fixture.Key + " isolated exact owner through the generated document picker", () =>
                        CheckArchive(selected, Path.Combine(output, name + "-isolated"), fixture.Gate));
            }

            Check("nested payware refuses and removes all temporary picker files", () =>
            {
                string state = Path.Combine(output, "payware"), source = Path.Combine(output, "payware.chump");
                File.WriteAllBytes(source, BinaryConsist(Chunk("permit-edit", 1, Integer(0)), Chunk("is-payware-content", 1, Integer(1))));
                return CheckArchive(source, state, "rights-restricted");
            });
            Check("unrestricted authored consist document queues exactly one package", () =>
            {
                string state = Path.Combine(output, "permit"), source = Path.Combine(output, "permit.chump");
                File.WriteAllBytes(source, BinaryConsist(Chunk("permit-listing", 1, Integer(0))));
                return CheckArchive(source, state, null);
            });
            Check("generated picker queues the gas station with exact source config and audio", () =>
            {
                var actual = CheckArchive(gas, gasState, null);
                using var package = ZipFile.OpenRead(InboxFiles(gasState).Single());
                using var manifest = JsonDocument.Parse(Member(package, "package.json"));
                var owner = manifest.RootElement.GetProperty("assets").EnumerateArray().Single();
                Require(owner.GetProperty("user").GetInt32() == -25 && owner.GetProperty("content").GetInt32() == 471,
                    "Queued KUID differs");
                string folder = owner.GetProperty("folder").GetString()!, converted = owner.GetProperty("converted").GetString()!;
                Require(Hash(Member(package, folder + "/config.chump")) == ConfigSha, "Original source config differs");
                Require(Hash(Member(package, folder + "/" + SampleName)) == SampleSha, "Original audio bytes differ");
                using var description = JsonDocument.Parse(Member(package, converted + "/asset.json"));
                CheckGasDescription(description.RootElement);
                return actual;
            });
            Check("Android startup installs the exact scenery and binds night and sound", () => CheckGasStartup(assets, gasState));
        }

        var result = new JsonObject { ["processId"] = Environment.ProcessId,
            ["gameAssemblySha256"] = FileHash(typeof(AssetLoader).Assembly.Location), ["checks"] = checks, ["failures"] = failures };
        using var receipt = File.Create(Path.Combine(output, cold ? "cold-result.json" : "result.json"));
        using var writer = new Utf8JsonWriter(receipt, new JsonWriterOptions { Indented = true });
        result.WriteTo(writer);
        return failures.Count == 0 ? 0 : 1;
    }

    private static JsonObject CheckArchive(string source, string state, string? blockedAt)
    {
        string before = FileHash(source);
        string? failure = null;
        try { new PickerActivity(state).Document(source); }
        catch (InvalidDataException denied) { failure = denied.Message; }
        Require(FileHash(source) == before, "Original provider bytes changed");
        var queued = InboxFiles(state);
        if (failure is null)
        {
            Require(blockedAt is null, "Expected refusal at " + blockedAt);
            Require(queued.Length == 1 && queued[0].EndsWith(".tlkuid", StringComparison.Ordinal), "Picker did not leave exactly one prepared package");
        }
        else
        {
            Require(blockedAt is not null && failure.Contains(blockedAt, StringComparison.OrdinalIgnoreCase), failure);
            Require(failure.Contains(ClassicSourceImports98.PreparationHint, StringComparison.Ordinal), "Missing picker preparation hint");
            Require(queued.Length == 0, "Picker refusal left a temporary or published package");
        }
        return new JsonObject { ["archiveSha256"] = before, ["queued"] = queued.Length, ["refused"] = failure };
    }

    private static JsonObject CheckGasStartup(string assets, string state)
    {
        string userData = Path.Combine(state, "UserData"), local = Path.Combine(userData, "local");
        AssetLoader.ApplyAndroidLocalContentAtStartup98(assets, userData);
        Require(InboxFiles(state).Length == 0, "Android startup left a prepared package pending");
        var row = ImportedContentInventory98.Read(assets, userData).Rows.Single();
        Require(row.Kuid == GasIdentity && row.Kind == "scenery" && row.Name == GasName, "Wrong installed scenery row");
        string descriptor = Path.Combine(local, "converted", "-25-471-127", "asset.json");
        using var description = JsonDocument.Parse(File.ReadAllBytes(descriptor));
        CheckGasDescription(description.RootElement);

        var loader = typeof(AssetLoader).GetMethod("LoadLocalAddons98", InternalStatic)!;
        var arguments = loader.GetParameters().Select(parameter => parameter.Name switch
        {
            "assets" => (object?)assets,
            "stateDir" => userData,
            "ground" => null,
            _ => Activator.CreateInstance(parameter.ParameterType),
        }).ToArray();
        var loaded = loader.Invoke(null, arguments)!;
        object Field(string name) => loaded.GetType().GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(loaded)!;
        var key = ((IDictionary)Field("Scenery")).Keys.Cast<SurveyorNativeKuid>()
            .Single(kuid => kuid.User == -25 && kuid.Content == 471);
        Require(((IDictionary)Field("NightScenery98")).Contains(key), "Night scenery did not bind");
        var sound = ((IDictionary)Field("Sounds98"))["-25:471"] ?? throw new InvalidDataException("SoundScript did not bind");
        var sample = ((IEnumerable)sound.GetType().GetProperty("Samples")!.GetValue(sound)!).Cast<object>().Single();
        var type = sample.GetType();
        string Text(string field) => (string)type.GetField(field)!.GetValue(sample)!;
        Require(Text("Item1") == SampleName && Text("Item3") == SampleSha && FileHash(Text("Item2")) == SampleSha,
            "Runtime WAV samples differ");
        Require(!((IEnumerable)Field("Failures")).Cast<object>().Any(), "Runtime add-on failures present");
        string original = Path.GetDirectoryName(Text("Item2"))!;
        Require(FileHash(Path.Combine(original, "config.chump")) == ConfigSha, "Installed source config differs");
        var files = new JsonObject();
        foreach (string file in Directory.GetFiles(local, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            if (Path.GetFileName(file) != "import.lock") files[Path.GetRelativePath(local, file)] = FileHash(file);
        return new JsonObject { ["kuid"] = row.Kuid, ["nightMode"] = "lamp", ["nightParts"] = 5,
            ["sample"] = SampleName, ["sampleSha256"] = SampleSha, ["sourceConfigSha256"] = ConfigSha, ["files"] = files };
    }

    private static void CheckGasDescription(JsonElement description)
    {
        Require(description.GetProperty("nightMode").GetString() == "lamp" &&
            description.GetProperty("nightMeshes").EnumerateArray().Select(part => part.GetInt32()).SequenceEqual([15, 16, 17, 18, 19]),
            "Gas station night part list differs");
        var sound = description.GetProperty("sound");
        Require(sound.GetProperty("groups").GetProperty("daysingle").GetProperty("samples").EnumerateArray().Single().GetString() == SampleName &&
            sound.GetProperty("missingSamples").GetArrayLength() == 0, "Gas station SoundScript differs");
    }

    private static string[] InboxFiles(string state)
    {
        string folder = Path.Combine(state, "UserData", "editing", "kuid-inbox");
        return Directory.Exists(folder) ? Directory.GetFileSystemEntries(folder) : [];
    }

    private static byte[] Member(ZipArchive package, string name)
    {
        using var stream = (package.GetEntry(name) ?? throw new InvalidDataException(name)).Open();
        using var bytes = new MemoryStream();
        stream.CopyTo(bytes);
        return bytes.ToArray();
    }

    private static byte[] BinaryConsist(params byte[][] permits) => Envelope(Join(
        Chunk("kuid", 13, Join(Integer(8123456), Integer(198411))),
        Chunk("kind", 3, "consist\0"u8.ToArray()),
        Chunk("username", 3, "SAF permissions control\0"u8.ToArray()),
        Chunk("privileges", 0, Join(permits)),
        Chunk("consist-list", 0, Chunk("car0", 0, Join(
            Chunk("car-kuid", 13, Join(Integer(8123456), Integer(198412))), Chunk("car-dir", 1, Integer(1)))))));

    private static string FileHash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static void Require(bool pass, string message)
    {
        if (!pass) throw new InvalidDataException(message);
    }

    // GENERATED_PRIVILEGE_READER
    // GENERATED_PROVIDER_ADAPTER
}
