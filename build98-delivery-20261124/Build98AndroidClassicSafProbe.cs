using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using global::Android.Content;

internal static class Build98AndroidClassicSafProbe
{
    public static int Main(string[] args)
    {
        string output = args[^1];
        string fixture = Environment.GetEnvironmentVariable("B98_ANDROID_CLASSIC_SAF_FIXTURE")
            ?? throw new InvalidDataException("B98_ANDROID_CLASSIC_SAF_FIXTURE is required.");
        var checks = new List<string>();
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
                action();
                checks.Add(label);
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
                var configs = package.Entries.Where(entry => entry.FullName.EndsWith("/config.chump", StringComparison.Ordinal));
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
                    string asset = Path.Combine(root, "asset-" + i);
                    Directory.CreateDirectory(asset);
                    File.Copy(Path.Combine(fixture, "standalone.chump"), Path.Combine(asset, "config.chump"));
                }
                Refuses(() => picker.Folder(root), "too many configs");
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

            File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new { passed = true, checks, fixture }));
            return 0;
        }
        catch (Exception error)
        {
            File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new { passed = false, checks, fixture, error = error.ToString() }));
            Console.Error.WriteLine(error);
            return 1;
        }
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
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
            if (Path.GetFileName(uri.Id).Equals("config.chump", StringComparison.OrdinalIgnoreCase)) ConfigOpenCount++;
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
