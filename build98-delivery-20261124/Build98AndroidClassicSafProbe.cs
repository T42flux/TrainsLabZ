using System.Diagnostics;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using global::Android.Content;

internal static class Build98AndroidClassicSafProbe
{
    private sealed record ColdGroundState(string State, string[] GroundKeys, string[] ConsistKeys,
        Dictionary<string, string> Files);
    private sealed record ColdGroundBatch(string Stock, ColdGroundState[] States);

    public static int Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "--cold-ground")
        {
            var batch = JsonSerializer.Deserialize<ColdGroundBatch>(File.ReadAllBytes(args[1]))!;
            foreach (var state in batch.States) VerifyAndroidStartup(batch.Stock, state);
            Console.WriteLine($"Cold process {Environment.ProcessId} revalidated {batch.States.Length} Android startup states.");
            return 0;
        }
        string output = args[^1];
        string fixture = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_FIXTURE")
            ?? throw new InvalidDataException("B98_ANDROID_CLASSIC_SAF_FIXTURE is required.");
        var checks = new List<string>();
        var failures = new List<string>();
        try
        {
            var expected = JsonNode.Parse(File.ReadAllText(Path.Combine(fixture, "fixture.json")))!["expected"]!.AsArray();
            string loose = Path.Combine(fixture, "loose");
            string bucket = Path.Combine(loose, "hash-69");
            string single = Path.Combine(bucket, "kuid2 8123456 410081 2");
            string archive = Path.Combine(fixture, "two-consists.cdp2");
            string? envelopes = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_ENVELOPES");

            void Check(string label, Action action)
            {
                try
                {
                    action();
                    checks.Add(label);
                }
                catch (Exception error)
                {
                    failures.Add(label + ": " + error);
                    Console.Error.WriteLine(failures[^1]);
                }
            }

            PickerActivity Activity(string name) => new(Path.Combine(output, name));
            string[] Pending(PickerActivity picker)
            {
                string inbox = Path.Combine(picker.FilesDir.AbsolutePath, "UserData", "editing", "kuid-inbox");
                if (!Directory.Exists(inbox)) return [];
                string[] members = Directory.GetFiles(inbox);
                Require(members.All(path => path.EndsWith(".tlkuid", StringComparison.Ordinal)),
                    "The picker retained a partial document.");
                return members;
            }

            void VerifyPackage(PickerActivity picker, int count)
            {
                using var package = ZipFile.OpenRead(Pending(picker).Single());
                var packageAssets = ReadJson(package, "package.json")["assets"]!.AsArray();
                var configs = packageAssets.Where(row => row!["kind"]!.GetValue<string>() == "consist")
                    .Select(row => package.GetEntry(row!["folder"]!.GetValue<string>() + "/config.chump")!);
                var rows = package.Entries.Where(entry => entry.FullName.EndsWith("/consist.json", StringComparison.Ordinal));
                Require(rows.Count() == count && configs.Count() == count, "Unexpected package member count.");
                for (int i = 0; i < count; i++)
                {
                    var row = expected[i]!;
                    string key = row["kuid"]!.GetValue<string>().Replace(':', '-');
                    using var converted = package.GetEntry($"converted/{key}/consist.json")!.Open();
                    Require(JsonNode.DeepEquals(row, JsonNode.Parse(converted)), "Consist metadata or vehicle order changed.");
                }
                string[] sourceHashes = configs.Select(entry =>
                {
                    using var stream = entry.Open();
                    return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
                }).Order().ToArray();
                Require(sourceHashes.SequenceEqual(expected.Take(count)
                    .Select(row => row!["sourceSha256"]!.GetValue<string>()).Order()), "Original config bytes changed.");
            }

            foreach (var (extension, name) in new[] { (".cdp", "ordinary.cdp"), (".cdp2", "legacy-description.cdp2") })
            {
                Check($"Normal document picker imports {extension} from a nonseekable SAF stream", () =>
                {
                    var picker = Activity(extension[1..]);
                    string path = Path.Combine(output, "source" + extension);
                    File.Copy(envelopes is null ? archive : Path.Combine(envelopes, name), path);
                    picker.Document(path);
                    VerifyPackage(picker, 2);
                });
            }

            foreach (var (label, path, count) in new[]
            {
                ("single", single, 1), ("bucket", bucket, 1), ("two-buckets", loose, 2)
            })
            {
                Check("Normal folder picker imports " + label, () =>
                {
                    var picker = Activity(label);
                    picker.Folder(path);
                    VerifyPackage(picker, count);
                });
            }

            Check("A malformed archive keeps no partial package or temporary copy", () =>
            {
                var picker = Activity("truncated");
                Refuses(() => picker.Document(Path.Combine(fixture, "truncated.cdp2")));
                Require(Pending(picker).Length == 0, "Truncated archive left staged content.");
            });

            Check("An unsupported config in the second bucket queues nothing", () =>
            {
                var picker = Activity("mixed-configs");
                Refuses(() => picker.Folder(Path.Combine(fixture, "mixed-loose")), "import_local_kuid98.py --package");
                Require(Pending(picker).Length == 0, "Mixed folder partially queued a consist.");
            });

            Check("An archive mixing supported and unsupported source assets points to Windows preparation", () =>
            {
                var picker = Activity("mixed-archive");
                Refuses(() => picker.Document(Path.Combine(fixture, "mixed-unsupported.cdp2")), "import_local_kuid98.py --package");
                Require(Pending(picker).Length == 0, "Mixed archive partially queued a consist.");
            });

            Check("An unrelated sibling is refused before opening any config", () =>
            {
                var picker = Activity("extra-sibling");
                picker.ContentResolver.ExtraChildren[loose] = [["extra", "notes.txt", "text/plain"]];
                Refuses(() => picker.Folder(loose));
                Require(picker.ContentResolver.ConfigOpenCount == 0 && Pending(picker).Length == 0,
                    "Raw import started before the complete tree was verified.");
            });

            Check("Duplicate provider names and reused document IDs are refused before reading configs", () =>
            {
                var duplicate = Activity("duplicate-name");
                duplicate.ContentResolver.ExtraChildren[single] = [["duplicate", "CONFIG.CHUMP", "application/octet-stream"]];
                Refuses(() => duplicate.Folder(single));
                Require(duplicate.ContentResolver.ConfigOpenCount == 0 && Pending(duplicate).Length == 0, "Duplicate name was read.");

                var alias = Activity("duplicate-id");
                alias.ContentResolver.ExtraChildren[loose] = [[bucket, "hash-77", ContentResolver.DirectoryMime]];
                Refuses(() => alias.Folder(loose));
                Require(alias.ContentResolver.ConfigOpenCount == 0 && Pending(alias).Length == 0, "Duplicate ID was read.");
            });

            Check("Prepared package takes priority over raw config detection", () =>
            {
                var picker = Activity("prepared-priority");
                string source = Path.Combine(output, "prepared-with-raw-sibling");
                ZipFile.ExtractToDirectory(Path.Combine(fixture, "python-cdp2.tlkuid"), source);
                File.Copy(Path.Combine(fixture, "standalone.chump"), Path.Combine(source, "config.chump"));
                picker.Folder(source);
                Require(Pending(picker).Length == 1 && !Path.GetFileName(Pending(picker)[0]).StartsWith("classic-consists-", StringComparison.Ordinal),
                    "Raw fallback displaced a prepared package.");
            });

            Check("Oversized folder selection is refused before opening configs", () =>
            {
                var picker = Activity("too-many-configs");
                string root = Path.Combine(output, "bounded-tree", "hash-00");
                for (int i = 0; i <= TrainzLab.Assets.ClassicSourceConsists98.MaximumConfigs; i++)
                {
                    int content = (i + 1) * 256 + (8123456 & 255);
                    string asset = Path.Combine(root, FormattableString.Invariant($"kuid2 8123456 {content} 2"));
                    Directory.CreateDirectory(asset);
                    File.Copy(Path.Combine(fixture, "standalone.chump"), Path.Combine(asset, "config.chump"));
                }
                Refuses(() => picker.Folder(root));
                Require(picker.ContentResolver.ConfigOpenCount == 0 && Pending(picker).Length == 0,
                    "Oversized raw selection opened a config.");
            });

            Check("Unrelated non-ZIP document retains the existing diagnostic", () =>
            {
                var picker = Activity("unknown-document");
                string unknown = Path.Combine(output, "reference.txt");
                File.WriteAllText(unknown, "This independently authored document is not an asset package.");
                Refuses(() => picker.Document(unknown), "not a prepared asset ZIP");
                Require(Pending(picker).Length == 0, "Unknown document left staged content.");
            });

            if (Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_GROUND_FIXTURE") is { } groundFixture)
                GroundChecks(groundFixture);

            void GroundChecks(string groundFixture)
            {
                string stock = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_STOCK")!;
                string mixedFixture = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_MIXED_FIXTURE")!;
                string looseGround = Path.Combine(groundFixture, "loose");
                string groundAsset = Path.Combine(looseGround, "hash-0D", "kuid2 8123456 194102 2");
                var coldStates = new List<ColdGroundState>();

                void VerifyGroundRestart(PickerActivity picker, string oracle, int? one, int consists)
                {
                    if (consists != 0) VerifyPackage(picker, consists);
                    string oracleFolder = Path.Combine(groundFixture, "oracle", oracle);
                    var reference = JsonNode.Parse(File.ReadAllBytes(Path.Combine(oracleFolder, "package.json")))!;
                    var referencePixels = JsonNode.Parse(File.ReadAllBytes(oracleFolder + ".json"))!;
                    var referenceRows = reference["assets"]!.AsArray().Where(row => one is null ||
                        row!["content"]!.GetValue<int>() == one).ToArray();
                    string state = Path.Combine(picker.FilesDir.AbsolutePath, "UserData");
                    var installedFiles = new Dictionary<string, string>(StringComparer.Ordinal);
                    using (var queued = ZipFile.OpenRead(Pending(picker).Single()))
                    {
                        var manifest = ReadJson(queued, "package.json");
                        var assets = manifest["assets"]!.AsArray();
                        Require(assets.Count == referenceRows.Length + consists, "Unexpected mixed package membership.");
                        foreach (var wanted in referenceRows)
                        {
                            string converted = wanted!["converted"]!.GetValue<string>();
                            string original = wanted["folder"]!.GetValue<string>();
                            var got = assets.Single(row => row!["converted"]!.GetValue<string>() == converted);
                            Require(JsonNode.DeepEquals(got, wanted), "Ground KUID or dependency rows changed.");
                            var originals = reference["members"]!.AsObject().Where(member =>
                                member.Key.StartsWith(original + "/", StringComparison.Ordinal));
                            foreach (var member in originals)
                            {
                                string sha = member.Value!["sha256"]!.GetValue<string>();
                                using var source = queued.GetEntry(member.Key)!.Open();
                                Require(Hash(source) == sha, "A nested original ground member changed.");
                                installedFiles.Add(member.Key, sha);
                            }

                            string description = converted + "/asset.json";
                            var asset = ReadJson(queued, description);
                            string texture = asset["materials"]![0]!["texture"]!.GetValue<string>();
                            Require(texture.StartsWith("addons/", StringComparison.Ordinal), "Expected a published texture path.");
                            string textureMember = texture["addons/".Length..];
                            using var imageStream = queued.GetEntry(textureMember)!.Open();
                            using var imageBytes = new MemoryStream();
                            imageStream.CopyTo(imageBytes);
                            var image = StbImageSharp.ImageResult.FromMemory(imageBytes.ToArray(), StbImageSharp.ColorComponents.RedGreenBlueAlpha);
                            var wantedPixels = referencePixels[converted]!;
                            Require(wantedPixels["dimensions"]!.AsArray().Select(number => number!.GetValue<int>())
                                .SequenceEqual(new[] { image.Width, image.Height }) &&
                                Convert.ToHexString(SHA256.HashData(image.Data)).ToLowerInvariant() ==
                                wantedPixels["rgbaSha256"]!.GetValue<string>(), "Ground companion changed decoded texture.");
                            installedFiles.Add(textureMember, Path.GetFileNameWithoutExtension(textureMember));
                        }
                        foreach (var item in assets.Where(row => row!["kind"]!.GetValue<string>() == "consist"))
                        {
                            foreach (string member in new[] { item!["folder"]!.GetValue<string>() + "/config.chump",
                                item["converted"]!.GetValue<string>() + "/consist.json" })
                            {
                                using var source = queued.GetEntry(member)!.Open();
                                installedFiles.Add(member, Hash(source));
                            }
                        }
                    }

                    if (consists != 0)
                    {
                        string inbox = Path.Combine(state, "editing", "kuid-inbox");
                        foreach (string name in new[] { "8123456-403171-2.tlkuid", "8123456-403174-2.tlkuid" })
                            File.Copy(Path.Combine(fixture, name), Path.Combine(inbox, name));
                    }
                    var restart = new ColdGroundState(state,
                        referenceRows.Select(row => $"{row!["user"]}:{row["content"]}:{row["version"]}").ToArray(),
                        expected.Take(consists).Select(row => row!["kuid"]!.GetValue<string>()).ToArray(), installedFiles);
                    VerifyAndroidStartup(stock, restart);
                    coldStates.Add(restart);
                }

                foreach (string document in new[] { "authored.cdp", "authored-mode2.cdp2" })
                {
                    Check("Ground document and Android startup preserve exact source and decoded texture for " + document, () =>
                    {
                        var picker = Activity(document);
                        picker.Document(Path.Combine(groundFixture, document));
                        VerifyGroundRestart(picker, document, null, 0);
                    });
                }
                foreach (var (folder, source, one) in new[]
                    { ("ground-single", groundAsset, (int?)194102), ("ground-hash", looseGround, null) })
                {
                    Check("Ground folder and Android startup preserve nested texture members for " + folder, () =>
                    {
                        var picker = Activity(folder);
                        picker.Folder(source);
                        VerifyGroundRestart(picker, "loose", one, 0);
                    });
                }

                foreach (string document in new[] { "mixed-v0.cdp", "mixed.cdp2" })
                {
                    Check("Mixed ground and consists survive normal picker and Android startup for " + document, () =>
                    {
                        var picker = Activity(document);
                        picker.Document(Path.Combine(mixedFixture, document));
                        VerifyGroundRestart(picker, "authored-mode2.cdp2", null, 2);
                    });
                }

                Check("Mixed hash buckets survive normal folder picker and Android startup", () =>
                {
                    var picker = Activity("mixed-ground-hash-folder");
                    picker.Folder(Path.Combine(mixedFixture, "hash-root"));
                    VerifyGroundRestart(picker, "authored-mode2.cdp2", null, 2);
                });

                Check("Config-bearing loose siblings with nested terrain companions survive Android startup", () =>
                {
                    var picker = Activity("mixed-ground-folder");
                    string siblings = Path.Combine(output, "mixed-loose-siblings");
                    CopyTree(groundAsset, Path.Combine(siblings, "Authored Ground"));
                    foreach (string path in Directory.EnumerateDirectories(loose).SelectMany(bucket => Directory.EnumerateDirectories(bucket)))
                        CopyTree(path, Path.Combine(siblings, Path.GetFileName(path)));
                    picker.Folder(siblings);
                    VerifyGroundRestart(picker, "loose", 194102, 2);
                });

                Check("An unsafe nested provider filename is refused before any raw config is opened", () =>
                {
                    var picker = Activity("unsafe-ground-path");
                    picker.ContentResolver.ExtraChildren[Path.Combine(groundAsset, "content")] =
                        [["outside", "../forged.png", "application/octet-stream"]];
                    Refuses(() => picker.Folder(groundAsset), "Ambiguous Classic folder member");
                    Require(picker.ContentResolver.ConfigOpenCount == 0 && Pending(picker).Length == 0,
                        "Unsafe companion path opened a raw config.");
                });

                Check("Raw companion path and member limits refuse the listing before opening configs", () =>
                {
                    var longPath = Activity("long-ground-path");
                    longPath.ContentResolver.ExtraChildren[groundAsset] = [["long", new string('x', 451), "application/octet-stream"]];
                    Refuses(() => longPath.Folder(groundAsset), "oversized member path");
                    Require(longPath.ContentResolver.ConfigOpenCount == 0 && Pending(longPath).Length == 0,
                        "Oversized companion path opened a raw config.");

                    var tooMany = Activity("many-ground-members");
                    tooMany.ContentResolver.ExtraChildren[groundAsset] = Enumerable.Range(0, 8193)
                        .Select(index => new[] { $"fake-{index}", $"member-{index}.txt", "application/octet-stream" }).ToArray();
                    Refuses(() => tooMany.Folder(groundAsset), "too many members");
                    Require(tooMany.ContentResolver.ConfigOpenCount == 0 && Pending(tooMany).Length == 0,
                        "Oversized member listing opened a raw config.");
                });

                Check("A cold host process repeats Android startup and preserves all successful ground and mixed publications", () =>
                {
                    Require(coldStates.Count > 0, "No source was admitted for the cold startup check.");
                    string request = Path.Combine(output, "cold-android-startup.json");
                    File.WriteAllText(request, JsonSerializer.Serialize(new ColdGroundBatch(stock, coldStates.ToArray())));
                    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true };
                    start.ArgumentList.Add(typeof(Build98AndroidClassicSafProbe).Assembly.Location);
                    start.ArgumentList.Add("--cold-ground");
                    start.ArgumentList.Add(request);
                    using var process = Process.Start(start)!;
                    if (!process.WaitForExit(45_000))
                    {
                        process.Kill();
                        throw new TimeoutException("Cold Android startup check exceeded 45 seconds.");
                    }
                    Require(process.ExitCode == 0, "Cold Android startup refused a previous publication.");
                });
            }

            bool passed = failures.Count == 0;
            File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new { passed, checks, failures, fixture }));
            return passed ? 0 : 1;
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new { passed = false, checks, failures, fixture, error = error.ToString() }));
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }

    private static JsonNode ReadJson(ZipArchive archive, string member)
    {
        using var source = archive.GetEntry(member)!.Open();
        return JsonNode.Parse(source)!;
    }

    private static string Hash(Stream source) => Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant();

    private static void VerifyAndroidStartup(string stock, ColdGroundState published)
    {
        string state = published.State;
        TrainzLab.Assets.AssetLoader.ApplyAndroidLocalContentAtStartup98(stock, state);
        string inbox = Path.Combine(state, "editing", "kuid-inbox");
        Require(!Directory.EnumerateFiles(inbox).Any(), "Android startup left a file pending.");
        var installed = TrainzLab.Assets.ImportedContentInventory98.Read(stock, state).Rows;
        foreach (string key in published.GroundKeys)
        {
            string unversioned = key.EndsWith(":0", StringComparison.Ordinal) ? key[..^2] : key;
            Require(installed.Any(item => item.Kind == "groundtexture" && (item.Kuid == key || item.Kuid == unversioned)),
                "Android startup did not list the exact ground source " + key);
        }
        foreach (string key in published.ConsistKeys)
            Require(installed.Any(item => item.Kind == "consist" && item.Kuid == key),
                "Android startup did not list the exact consist " + key);
        foreach (var file in published.Files)
        {
            using var actual = File.OpenRead(Path.Combine(state, "local", file.Key));
            Require(Hash(actual) == file.Value, "An admitted source member changed on startup: " + file.Key);
        }
    }

    private static void CopyTree(string source, string destination)
    {
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string copy = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
            File.Copy(file, copy);
        }
    }

    private static void Refuses(Action action, string? text = null)
    {
        try { action(); }
        catch (InvalidDataException error) when (text is null || error.Message.Contains(text, StringComparison.OrdinalIgnoreCase)) { return; }
        throw new InvalidOperationException("Expected picker refusal.");
    }

    private sealed record AppDirectory(string AbsolutePath);

    private sealed class PickerActivity(string state)
    {
        public AppDirectory FilesDir { get; } = new(state);
        public ContentResolver ContentResolver { get; } = new();
        internal void Folder(string path) => CopyPreparedKuidFolder98(new(path), default);
        internal void Document(string path) => CopyLocalKuidDocument98(new(path), default);

        // GENERATED_SAF_METHODS
    }
}

namespace Android.Net
{
    internal sealed class Uri(string id, bool children = false) : IDisposable
    {
        internal string Id => id;
        internal bool Children => children;
        internal string Scheme => "content";
        public void Dispose() { }
    }
}

namespace Android.Provider
{
    using Android.Net;
    internal static class DocumentsContract
    {
        internal static string GetTreeDocumentId(Uri uri) => uri.Id;
        internal static Uri BuildChildDocumentsUriUsingTree(Uri uri, string id) => new(id, true);
        internal static Uri BuildDocumentUriUsingTree(Uri uri, string id) => new(id);
    }
}

namespace Android.Content
{
    using Android.Net;
    internal sealed class ContentResolver
    {
        internal const string SchemeContent = "content";
        internal const string DirectoryMime = "vnd.android.document/directory";
        internal Dictionary<string, string[][]> ExtraChildren { get; } = new(StringComparer.Ordinal);
        internal int ConfigOpenCount { get; private set; }

        internal Cursor Query(Uri uri, string[] projection, string? selection, string[]? arguments, string? sort)
        {
            if (!uri.Children) return new([[Path.GetFileName(uri.Id)]]);
            var rows = Directory.EnumerateFileSystemEntries(uri.Id).Order().Select(path => new[]
            {
                path, Path.GetFileName(path), Directory.Exists(path) ? DirectoryMime : "application/octet-stream"
            });
            return new(rows.Concat(ExtraChildren.GetValueOrDefault(uri.Id) ?? []));
        }

        internal Stream OpenInputStream(Uri uri)
        {
            if (Path.GetFileName(uri.Id).Equals("config.chump", StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(uri.Id).Equals("config.txt", StringComparison.OrdinalIgnoreCase)) ConfigOpenCount++;
            return new ProviderStream(uri.Id);
        }

        private sealed class ProviderStream(string path) : FileStream(path, FileMode.Open, FileAccess.Read)
        {
            public override bool CanSeek => false;
            public override long Length => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        }
    }

    internal sealed class Cursor(IEnumerable<string[]> values) : IDisposable
    {
        private readonly IEnumerator<string[]> rows = values.GetEnumerator();
        public bool MoveToNext() => rows.MoveNext();
        public string GetString(int index) => rows.Current[index];
        public void Dispose() => rows.Dispose();
    }
}

namespace Android.Util
{
    internal static class Log
    {
        internal static void Warn(string tag, string warning) => Console.Error.WriteLine($"{tag} {warning}");
    }
}
