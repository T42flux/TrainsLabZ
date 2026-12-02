using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class HtmlAsset
    {
        internal const string Kind = "html-asset";
        internal const string ImagePrefix = "classic-html98/";

        internal sealed record Owner(SurveyorNativeKuid Key, string Name, string[] Dependencies,
            IReadOnlyDictionary<string, string> Strings, string[] Thumbnails);

        internal sealed record Installed(Owner Source, string Root, IReadOnlyDictionary<string, string> Members)
        {
            internal string Identity => FormattableString.Invariant($"{Source.Key.User}:{Source.Key.Content}");
            internal string[] OrderedPages()
            {
                var ordered = new List<string>();
                while (Source.Strings.TryGetValue("html-page-" + ordered.Count.ToString(CultureInfo.InvariantCulture),
                    out var page) && page.Length != 0) ordered.Add(page);
                return ordered.ToArray();
            }

            internal string? Find(string requested, Func<string, bool> type)
            {
                string name;
                try { name = SourcePath(requested); }
                catch (InvalidDataException) { return null; }
                return type(name) && Members.TryGetValue(name, out string? original) ? original : null;
            }

            internal byte[] Read(string member, int limit)
            {
                if (!Members.TryGetValue(member, out string? original))
                    throw new InvalidDataException("Missing Classic HTML member: " + member);
                return PreparedLocalVehicleStore98.Read(Path.Combine(Root, original), limit);
            }

            internal string? Page(string file) => Find(file, IsPage) is { } original
                ? DecodeText(Read(original, 4 * MiB), allowUnicodeBom: true) : null;

            internal Dictionary<string, string> Images(string page)
            {
                page = page.Replace('\\', '/');
                if (Find(page, IsPage) is null) return [];
                int slash = page.LastIndexOf('/');
                string directory = slash < 0 ? "" : page[..(slash + 1)];
                return Members.Values.Where(IsImage).Where(name => name.StartsWith(directory, StringComparison.OrdinalIgnoreCase))
                    .ToDictionary(name => name[directory.Length..].ToLowerInvariant(),
                        name => ImagePrefix + Source.Key + "/" + name, StringComparer.Ordinal);
            }
        }

        internal static bool IsPage(string name) => name.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith(".htm", StringComparison.OrdinalIgnoreCase);
        internal static bool IsWave(string name) => name.EndsWith(".wav", StringComparison.OrdinalIgnoreCase);
        internal static bool IsImage(string name) => Path.GetExtension(name).ToLowerInvariant() is
            ".jpg" or ".jpeg" or ".png" or ".bmp" or ".tga" or ".gif";

        private static bool IsMember(string name) => IsPage(name) || IsWave(name) || IsImage(name) ||
            name.Equals("config.chump", StringComparison.OrdinalIgnoreCase) ||
            Path.GetExtension(name).ToLowerInvariant() is ".txt" or ".css";

        internal static Owner ReadOwner(string configName, byte[] bytes, SurveyorNativeKuid? expected = null)
        {
            if (bytes.Length is 0 or > MiB || !IsConfig(configName))
                throw new InvalidDataException("Classic HTML needs an original config within 1 MiB.");
            var config = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase)
                ? BinaryConfig(bytes) : TextConfig(bytes);
            if (!string.Equals(Text(config, "kind"), Kind, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic HTML requires kind html-asset.");
            foreach (var (field, value) in config) CheckUnrestrictedField("Classic HTML", field, value);
            if (config.GetValueOrDefault("script") is not (null or "" or 0) ||
                config.GetValueOrDefault("class") is not (null or "" or 0))
                throw new InvalidDataException("An authored Classic HTML script or runtime class requires a receiver.");
            if (!float.TryParse(System.Convert.ToString(config.GetValueOrDefault("trainz-build"), CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture, out float build) || !float.IsFinite(build) || build <= 0 || build > 3.8f)
                throw new InvalidDataException("Classic HTML source must declare a build through Trainz 12.");
            var key = OwnerKuid(config.GetValueOrDefault("kuid"), expected);
            if (expected is { } exact && exact != key)
                throw new InvalidDataException("Classic HTML identity differs from its original config: " + key);
            string name = FirstText(config, "username", "asset-filename") ?? key.ToString();
            if (name.Length is < 1 or > 512 || name.Contains('\0')) throw new InvalidDataException("Invalid Classic HTML asset name.");
            var strings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (config.TryGetValue("string-table", out object? valueTable))
            {
                if (valueTable is not Dictionary<string, object> table || table.Any(row => row.Value is not string))
                    throw new InvalidDataException("Classic HTML requires text values in its string table.");
                foreach (var (keyName, value) in table) strings.Add(keyName, (string)value);
            }
            _ = Dependencies(config, "optional-kuid-table");
            string[] thumbnails = config.GetValueOrDefault("thumbnails") is Dictionary<string, object> images
                ? images.Values.OfType<Dictionary<string, object>>().Select(image => Text(image, "image"))
                    .OfType<string>().Select(SourcePath).ToArray() : [];
            return new(key, name, Dependencies(config, "kuid-table"), strings, thumbnails);
        }

        internal static Package Prepare(Dictionary<string, byte[]> files, SurveyorNativeKuid expected,
            string? downloadStationId, CancellationToken cancellation)
        {
            string config = files.ContainsKey("config.chump") ? "config.chump" : "config.txt";
            Owner owner = ReadOwner(config, files[config], expected);
            string original = OriginalFolder(owner.Key);
            string converted = FormattableString.Invariant($"converted/{owner.Key.User}-{owner.Key.Content}-{owner.Key.Version}");
            var members = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (path, bytes) in files)
            {
                cancellation.ThrowIfCancellationRequested();
                string name = SourcePath(path);
                if (!IsMember(name)) throw new InvalidDataException("Unsupported Classic HTML member: " + name);
                members.Add(original + "/" + name, bytes);
            }
            var metadata = new Dictionary<string, string> { ["kind"] = Kind, ["name"] = owner.Name };
            if (downloadStationId is not null) metadata.Add("downloadStationId", downloadStationId);
            members.Add(converted + "/asset.json", JsonSerializer.SerializeToUtf8Bytes(metadata));
            return CreatePreparedPackage(members, [new(owner.Key.User, owner.Key.Content, owner.Key.Version,
                owner.Name, Kind, original, converted, owner.Dependencies)]);
        }

        internal static Installed ReadInstalled(string root, string converted, SurveyorNativeKuid key,
            string name, IEnumerable<string> dependencies)
        {
            using var metadata = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "asset.json"), MiB));
            if (metadata.RootElement.GetProperty("kind").GetString() != Kind ||
                metadata.RootElement.GetProperty("name").GetString() != name)
                throw new InvalidDataException("Classic HTML prepared registry differs from the indexed name or kind.");
            var members = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Collect(root);
            string config = members.TryGetValue("config.chump", out string? binary) ? binary :
                members.TryGetValue("config.txt", out string? text) ? text :
                throw new InvalidDataException("Classic HTML has no installed original config.");
            var owner = ReadOwner(config, PreparedLocalVehicleStore98.Read(Path.Combine(root, config), MiB), key);
            if (owner.Name != name || !owner.Dependencies.ToHashSet(StringComparer.Ordinal).SetEquals(dependencies))
                throw new InvalidDataException("Classic HTML catalogue differs from the original owner metadata.");
            return new(owner, root, members);

            void Collect(string directory)
            {
                UserSessionRegistry93.NoLinks(directory);
                foreach (string file in Directory.EnumerateFileSystemEntries(directory))
                {
                    UserSessionRegistry93.NoLinks(file);
                    string name = SourcePath(Path.GetRelativePath(root, file));
                    if (name.Length > 450 || name.Count(character => character == '/') >= 40)
                        throw new InvalidDataException("Classic HTML path exceeds its portable bounds.");
                    if (Directory.Exists(file)) Collect(file);
                    else if (members.Count >= MaximumMembers || !IsMember(name) || !members.TryAdd(name, name))
                        throw new InvalidDataException("Invalid or repeated Classic HTML member: " + name);
                }
            }
        }

        internal static IReadOnlyDictionary<SurveyorNativeKuid, Installed> ReadCatalogue(string? stateDirectory)
        {
            string userData = PlayerDataLayout98.UserData(stateDirectory);
            string local = Path.Combine(userData, "local");
            var assets = new Dictionary<SurveyorNativeKuid, Installed>();
            ReadIndex(Path.Combine(local, "addons", "index.json"), Path.Combine(local, "addons"));
            ReadIndex(Path.Combine(userData, "assets-index.json"), local);
            return assets;

            void ReadIndex(string index, string root)
            {
                if (!File.Exists(index)) return;
                try
                {
                    using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(index, 16 * MiB));
                    if (document.RootElement.GetProperty("schema").GetString() != "trainzlab-local-addons/1") return;
                    foreach (var entry in document.RootElement.GetProperty("assets").EnumerateArray())
                        TryRead(entry, root);
                }
                catch (Exception error) when (DataError(error)) { Console.Error.WriteLine("Classic HTML index: " + error.Message); }
            }

            void TryRead(JsonElement entry, string root)
            {
                try
                {
                    if (entry.GetProperty("kind").GetString() != Kind) return;
                    var key = AssetLoader.ImportedContentKey98(entry);
                    if (assets.ContainsKey(key)) return;
                    string original = Path.Combine(root, OriginalFolder(key));
                    string converted = Path.Combine(root, "converted", FormattableString.Invariant($"{key.User}-{key.Content}-{key.Version}"));
                    assets.Add(key, ReadInstalled(original, converted, key, entry.GetProperty("name").GetString()!,
                        entry.GetProperty("dependencies").EnumerateArray().Select(dep => dep.GetString()!)));
                }
                catch (Exception error) when (DataError(error)) { Console.Error.WriteLine("Classic HTML asset: " + error.Message); }
            }
        }

        internal static Installed? Select(IEnumerable<Installed> installed, string asset) =>
            installed.Where(row => row.Identity == asset || row.Source.Key.ToString() == asset)
                .OrderByDescending(row => row.Source.Key.Version).FirstOrDefault();

        internal static string RuleIdentity(JsonElement field, string identity)
        {
            if (field.ValueKind == JsonValueKind.Object && field.TryGetProperty("version", out var version) &&
                uint.TryParse(CompiledSessionProperties83.Scalar(version), NumberStyles.None, CultureInfo.InvariantCulture,
                    out uint revision) && revision <= 127)
                return FormattableString.Invariant($"{identity}:{revision}");
            return identity;
        }

        internal static string ImagePath(string? stateDirectory, string value)
        {
            int slash = value.IndexOf('/', ImagePrefix.Length);
            if (slash < 0) throw new InvalidDataException("Classic HTML image has no asset identity.");
            var source = Select(ReadCatalogue(stateDirectory).Values, value[ImagePrefix.Length..slash]);
            string? member = source?.Find(value[(slash + 1)..], IsImage);
            if (source is null || member is null) throw new InvalidDataException("Classic HTML image is not available: " + value);
            string path = Path.Combine(source.Root, member);
            UserSessionRegistry93.NoLinks(path);
            if (new FileInfo(path).Length > MaximumMember) throw new InvalidDataException("Classic HTML image exceeds its byte limit.");
            return path;
        }

        internal static bool DataError(Exception error) => error is IOException or InvalidDataException or JsonException or
            ArgumentException or InvalidOperationException or FormatException or KeyNotFoundException or NotSupportedException or OverflowException;
    }
}
