using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    private static Dictionary<string, string> InstalledDriverMembers(string root, Func<string, bool> allowed)
    {
        var members = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Collect(root, 0);
        return members;

        void Collect(string directory, int depth)
        {
            if (depth >= 40) throw new InvalidDataException("Classic driver member exceeds its path depth.");
            UserSessionRegistry93.NoLinks(directory);
            foreach (string entry in Directory.EnumerateFileSystemEntries(directory))
            {
                UserSessionRegistry93.NoLinks(entry);
                string member = SourcePath(Path.GetRelativePath(root, entry));
                if (Directory.Exists(entry)) Collect(entry, depth + 1);
                else if (members.Count >= MaximumMembers || !allowed(member) || !members.TryAdd(member, entry))
                    throw new InvalidDataException("Invalid or repeated Classic driver member: " + member);
            }
        }
    }

    private static string InstalledDriverConfig(Dictionary<string, string> files) =>
        files.GetValueOrDefault("config.chump") ?? files.GetValueOrDefault("config.txt") ??
        throw new InvalidDataException("Classic driver asset has no installed original config.");

    internal static class DriverCharacter
    {
        internal const string Kind = "drivercharacter";
        internal const string PortraitMember = "driver.png";
        internal const string PortraitPrefix = "hud_driver_local_";

        internal sealed record Owner(SurveyorNativeKuid Key, string Name, SurveyorNativeKuid Mesh,
            string Face, string[] Dependencies);
        internal sealed record Entry(string BaseKey, int Version, string Name, string Image, string? LocalPortrait, Owner? Source)
        {
            internal string RuntimeKey => Source is null ? BaseKey : Source.Key.ToString();
        }

        internal static Owner ReadOwner(string configName, byte[] bytes, SurveyorNativeKuid? expected = null)
        {
            if (bytes.Length is 0 or > MiB || !IsConfig(configName))
                throw new InvalidDataException("Classic driver character needs an original config within 1 MiB.");
            var config = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase)
                ? BinaryConfig(bytes) : TextConfig(bytes);
            if (!string.Equals(Text(config, "kind"), Kind, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic driver character requires kind drivercharacter.");
            foreach (var (field, value) in config) CheckUnrestrictedField("Classic driver character", field, value);
            if (config.GetValueOrDefault("script") is not (null or "" or 0) ||
                config.GetValueOrDefault("class") is not (null or "" or 0))
                throw new InvalidDataException("An authored Classic driver character script or runtime class requires a receiver.");
            if (!float.TryParse(System.Convert.ToString(config.GetValueOrDefault("trainz-build"), CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture, out float build) || !float.IsFinite(build) || build <= 0 || build > 3.8f)
                throw new InvalidDataException("Classic driver character must declare a build through Trainz 12.");
            var key = OwnerKuid(config.GetValueOrDefault("kuid"), expected);
            if (expected is { } exact && exact != key)
                throw new InvalidDataException("Classic driver character identity differs from its original config: " + key);
            string name = FirstText(config, "username", "asset-filename") ?? key.ToString();
            if (name.Length is < 1 or > 256 || name.Any(char.IsControl))
                throw new InvalidDataException("Invalid Classic driver character name.");
            string face = SourcePath(Text(config, "face-texture") ?? throw new InvalidDataException("Missing authored face-texture."));
            var mesh = Kuid(config.GetValueOrDefault("mesh"));
            var dependencies = Dependencies(config, "kuid-table").Append(mesh.ToString()).Distinct(StringComparer.Ordinal).ToArray();
            _ = Dependencies(config, "optional-kuid-table");
            return new(key, name, mesh, face, dependencies);
        }

        internal static Package Prepare(Dictionary<string, byte[]> files, SurveyorNativeKuid key,
            string? downloadStationId, CancellationToken cancellation)
        {
            string config = files.ContainsKey("config.chump") ? "config.chump" : "config.txt";
            Owner owner = ReadOwner(config, files[config], key);
            string texture = files.ContainsKey(owner.Face) ? owner.Face : owner.Face + ".txt";
            if (!files.ContainsKey(texture)) throw new InvalidDataException("Missing authored driver face texture: " + owner.Face);
            byte[] portrait = EncodePng(ReadTexture(files, texture, cancellation, allowNoTiling: true));
            string original = OriginalFolder(key), converted = Converted(key);
            var prepared = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (path, value) in files)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!Member(path)) throw new InvalidDataException("Unsupported Classic driver character member: " + path);
                prepared.Add(original + "/" + SourcePath(path), value);
            }
            var metadata = new Dictionary<string, string> { ["kind"] = Kind, ["name"] = owner.Name,
                ["mesh"] = owner.Mesh.ToString(), ["face"] = owner.Face, ["portraitSha256"] = Hash(portrait) };
            if (downloadStationId is not null) metadata.Add("downloadStationId", downloadStationId);
            prepared.Add(converted + "/asset.json", JsonSerializer.SerializeToUtf8Bytes(metadata));
            prepared.Add(converted + "/" + PortraitMember, portrait);
            return CreatePreparedPackage(prepared, [new(key.User, key.Content, key.Version, owner.Name, Kind, original, converted, owner.Dependencies)]);
        }

        private static bool Member(string name) => IsConfig(name) || Path.GetExtension(name).ToLowerInvariant() is
            ".tga" or ".jpg" or ".jpeg" or ".bmp" or ".png" or ".texture" or ".txt";

        internal static Entry ReadInstalled(string original, string converted, SurveyorNativeKuid key,
            string name, IEnumerable<string> dependencies)
        {
            var members = InstalledDriverMembers(original, Member);
            string config = InstalledDriverConfig(members);
            var owner = ReadOwner(Path.GetFileName(config), PreparedLocalVehicleStore98.Read(config, MiB), key);
            if (!members.ContainsKey(owner.Face) && !members.ContainsKey(owner.Face + ".txt"))
                throw new InvalidDataException("Missing installed authored driver face texture: " + owner.Face);
            using var metadata = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "asset.json"), MiB));
            var row = metadata.RootElement;
            string image = Path.Combine(converted, PortraitMember);
            if (owner.Name != name || row.GetProperty("name").GetString() != name || row.GetProperty("kind").GetString() != Kind ||
                row.GetProperty("face").GetString() != owner.Face || row.GetProperty("mesh").GetString() != owner.Mesh.ToString() ||
                !owner.Dependencies.ToHashSet(StringComparer.Ordinal).SetEquals(dependencies))
                throw new InvalidDataException("Classic driver catalogue differs from the original owner metadata.");
            byte[] bytes = PreparedLocalVehicleStore98.Read(image, MaximumMember, row.GetProperty("portraitSha256").GetString());
            if (bytes.Length < 33 || !bytes.AsSpan(12, 4).SequenceEqual("IHDR"u8))
                throw new InvalidDataException("Classic driver portrait is not a prepared PNG.");
            return new(FormattableString.Invariant($"{key.User}:{key.Content}"), (int)key.Version, name,
                FormattableString.Invariant($"{PortraitPrefix}{key.User}_{key.Content}_{key.Version}.png"), image, owner);
        }

        private static string Converted(SurveyorNativeKuid key) => FormattableString.Invariant($"converted/{key.User}-{key.Content}-{key.Version}");

        internal static Entry[] ReadLocal(string? stateDirectory)
        {
            string data = PlayerDataLayout98.UserData(stateDirectory);
            string local = Path.Combine(data, "local");
            var rows = new Dictionary<SurveyorNativeKuid, Entry>();
            Read(Path.Combine(local, "addons", "index.json"), Path.Combine(local, "addons"));
            Read(Path.Combine(data, "assets-index.json"), local);
            return rows.Values.OrderBy(row => row.Source!.Key.User).ThenBy(row => row.Source!.Key.Content)
                .ThenBy(row => row.Version).ToArray();

            void Read(string index, string root)
            {
                if (!File.Exists(index)) return;
                try
                {
                    using var source = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(index, 16 * MiB));
                    if (source.RootElement.GetProperty("schema").GetString() != "trainzlab-local-addons/1") return;
                    foreach (var item in source.RootElement.GetProperty("assets").EnumerateArray())
                    {
                        try
                        {
                            if (item.GetProperty("kind").GetString() != Kind) continue;
                            var key = AssetLoader.ImportedContentKey98(item);
                            if (rows.ContainsKey(key)) continue;
                            rows.Add(key, ReadInstalled(Path.Combine(root, OriginalFolder(key)), Path.Combine(root, Converted(key)),
                                key, item.GetProperty("name").GetString()!, item.GetProperty("dependencies").EnumerateArray()
                                    .Select(dependency => dependency.GetString()!)));
                        }
                        catch (Exception error) when (HtmlAsset.DataError(error)) { Console.Error.WriteLine("Classic driver asset: " + error.Message); }
                    }
                }
                catch (Exception error) when (HtmlAsset.DataError(error)) { Console.Error.WriteLine("Classic driver index: " + error.Message); }
            }
        }

        internal static Entry[] ReadChoices(string assets, string? stateDirectory)
        {
            using var source = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets, "catalog", "quickdrive_driver_assets.json")));
            return source.RootElement.GetProperty("drivers").EnumerateArray().OrderBy(row => row.GetProperty("order").GetInt32())
                .Select(row => new Entry(row.GetProperty("kuid").GetString()!, row.GetProperty("nativeVersion").GetInt32(),
                    row.GetProperty("name").GetString()!, row.GetProperty("portrait").GetString()!, null, null))
                .Concat(ReadLocal(stateDirectory)).DistinctBy(row => (row.BaseKey, row.Version)).ToArray();
        }
    }

    internal static class DriverMesh
    {
        internal const string Kind = "mesh";

        internal sealed record Owner(SurveyorNativeKuid Key, string Name, string[] Dependencies, string[] Members);

        internal static Owner ReadOwner(string configName, byte[] bytes, SurveyorNativeKuid? expected = null)
        {
            if (bytes.Length is 0 or > MiB || !IsConfig(configName))
                throw new InvalidDataException("Classic character mesh needs an original config within 1 MiB.");
            var config = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase)
                ? BinaryConfig(bytes) : TextConfig(bytes);
            if (!string.Equals(Text(config, "kind"), Kind, StringComparison.OrdinalIgnoreCase) ||
                config.GetValueOrDefault("mesh-table") is not Dictionary<string, object> poses || poses.Count is < 1 or > 2 ||
                !poses.ContainsKey("sitting") || poses.Keys.Any(key => key is not ("standing" or "sitting")))
                throw new InvalidDataException("Standalone Classic mesh requires authored driver sitting and optional standing poses.");
            foreach (var (field, value) in config) CheckUnrestrictedField("Classic character mesh", field, value);
            if (config.GetValueOrDefault("script") is not (null or "" or 0) ||
                config.GetValueOrDefault("class") is not (null or "" or 0))
                throw new InvalidDataException("An authored Classic character mesh script or runtime class requires a receiver.");
            if (config.TryGetValue("trainz-build", out var version) &&
                (!float.TryParse(System.Convert.ToString(version, CultureInfo.InvariantCulture), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float build) || !float.IsFinite(build) || build <= 0 || build > 3.8f))
                throw new InvalidDataException("Classic character mesh must declare a build through Trainz 12.");
            var key = OwnerKuid(config.GetValueOrDefault("kuid"), expected);
            if (expected is { } exact && exact != key)
                throw new InvalidDataException("Classic character mesh identity differs from its original config: " + key);
            string name = FirstText(config, "username", "asset-filename") ?? key.ToString();
            if (name.Length is < 1 or > 256 || name.Any(char.IsControl))
                throw new InvalidDataException("Invalid Classic character mesh name.");
            var members = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var pose in poses.Values)
            {
                if (pose is not Dictionary<string, object> row || row.Keys.Any(field => field is not ("mesh" or "auto-create")) ||
                    Text(row, "mesh") is not { Length: > 0 } authored || !authored.EndsWith(".im", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Classic character mesh requires passive indexed pose meshes.");
                members.Add(SourcePath(authored));
            }
            _ = Dependencies(config, "optional-kuid-table");
            return new(key, name, Dependencies(config, "kuid-table"), members.ToArray());
        }

        private static void CheckMesh(string member, ReadOnlySpan<byte> mesh)
        {
            if (mesh.Length < 12 || !mesh[..4].SequenceEqual("JIRF"u8) ||
                BinaryPrimitives.ReadUInt32LittleEndian(mesh[4..]) != mesh.Length - 8 || !mesh[8..12].SequenceEqual("IDXM"u8))
                throw new InvalidDataException("Invalid authored Classic character mesh extent or type: " + member);
        }

        internal static Package Prepare(Dictionary<string, byte[]> files, SurveyorNativeKuid key,
            string? downloadStationId, CancellationToken cancellation)
        {
            string config = files.ContainsKey("config.chump") ? "config.chump" : "config.txt";
            Owner owner = ReadOwner(config, files[config], key);
            foreach (string member in owner.Members)
            {
                if (!files.TryGetValue(member, out var mesh))
                    throw new InvalidDataException("Missing authored Classic character pose mesh: " + member);
                CheckMesh(member, mesh);
            }
            string original = OriginalFolder(key);
            string converted = FormattableString.Invariant($"converted/{key.User}-{key.Content}-{key.Version}");
            var prepared = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (path, value) in files)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!Member(path))
                    throw new InvalidDataException("Unsupported Classic character mesh member: " + path);
                prepared.Add(original + "/" + SourcePath(path), value);
            }
            var metadata = new Dictionary<string, string> { ["kind"] = Kind, ["name"] = owner.Name };
            if (downloadStationId is not null) metadata.Add("downloadStationId", downloadStationId);
            prepared.Add(converted + "/asset.json", JsonSerializer.SerializeToUtf8Bytes(metadata));
            return CreatePreparedPackage(prepared, [new(key.User, key.Content, key.Version, owner.Name, Kind, original, converted, owner.Dependencies)]);
        }

        internal static Owner ReadInstalled(string original, string converted, SurveyorNativeKuid key,
            string name, IEnumerable<string> dependencies)
        {
            var members = InstalledDriverMembers(original, Member);
            string config = InstalledDriverConfig(members);
            var owner = ReadOwner(Path.GetFileName(config), PreparedLocalVehicleStore98.Read(config, MiB), key);
            using var metadata = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "asset.json"), MiB));
            if (owner.Name != name || metadata.RootElement.GetProperty("name").GetString() != name ||
                metadata.RootElement.GetProperty("kind").GetString() != Kind ||
                !owner.Dependencies.ToHashSet(StringComparer.Ordinal).SetEquals(dependencies))
                throw new InvalidDataException("Classic character mesh index differs from the original owner metadata.");
            foreach (string member in owner.Members)
            {
                if (!members.TryGetValue(member, out var path))
                    throw new InvalidDataException("Missing installed Classic character pose mesh: " + member);
                CheckMesh(member, PreparedLocalVehicleStore98.Read(path, MaximumMember));
            }
            return owner;
        }

        private static bool Member(string path) => IsConfig(path) || Path.GetExtension(path).ToLowerInvariant() is
            ".im" or ".texture" or ".txt" or ".tga" or ".jpg" or ".jpeg" or ".png" or ".bmp";
    }
}
