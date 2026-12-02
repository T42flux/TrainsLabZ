using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class ModelLibrary98
    {
        internal const string Kind = "library";

        internal sealed record Owner(SurveyorNativeKuid Key, string Name, string[] Dependencies);

        internal static Owner ReadOwner(string name, byte[] bytes, SurveyorNativeKuid? expected)
        {
            if (bytes.Length is 0 or > MiB || !IsConfig(name))
                throw new InvalidDataException("Classic model library needs an original config within 1 MiB.");
            var config = name.Equals("config.chump", StringComparison.OrdinalIgnoreCase) ? BinaryConfig(bytes) : TextConfig(bytes);
            if (!string.Equals(Text(config, "kind"), Kind, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Classic model library source requires its authored library kind.");
            foreach (var (field, value) in config) CheckUnrestrictedField("Classic model library", field, value);
            if (config.GetValueOrDefault("script") is not (null or "" or 0) ||
                config.GetValueOrDefault("class") is not (null or "" or 0) ||
                config.ContainsKey("script-include-table"))
                throw new InvalidDataException("Classic model library script or runtime class requires its own port.");
            if (config.TryGetValue("trainz-build", out var version) &&
                (!float.TryParse(System.Convert.ToString(version, CultureInfo.InvariantCulture), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float build) || !float.IsFinite(build) || build <= 0 || build > 3.8f))
                throw new InvalidDataException("Classic model library must declare a build through Trainz 12.");
            var key = OwnerKuid(config.GetValueOrDefault("kuid"), expected);
            if (expected is { } exact && key != exact)
                throw new InvalidDataException("Classic model library identity differs from its original config: " + key);
            string label = FirstText(config, "username", "asset-filename") ?? key.ToString();
            if (label.Length is < 1 or > 256 || label.Any(char.IsControl))
                throw new InvalidDataException("Invalid Classic model library name.");
            _ = Dependencies(config, "optional-kuid-table");
            return new(key, label, Dependencies(config, "kuid-table"));
        }

        internal static Package Prepare(Dictionary<string, byte[]> files, SurveyorNativeKuid key,
            string? downloadStationId, CancellationToken cancellation)
        {
            var name = files.ContainsKey("config.chump") ? "config.chump" : "config.txt";
            var owner = ReadOwner(name, files[name], key);
            RequireModels(files.Keys);
            string original = OriginalFolder(key);
            string converted = FormattableString.Invariant($"converted/{key.User}-{key.Content}-{key.Version}");
            var prepared = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (path, bytes) in files)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!Member(path))
                    throw new InvalidDataException("Unsupported Classic model library member: " + path);
                prepared.Add(original + "/" + SourcePath(path), bytes);
            }
            var metadata = new Dictionary<string, string> { ["kind"] = Kind, ["name"] = owner.Name };
            if (downloadStationId is not null) metadata.Add("downloadStationId", downloadStationId);
            prepared.Add(converted + "/asset.json", JsonSerializer.SerializeToUtf8Bytes(metadata));
            return CreatePreparedPackage(prepared, [new(key.User, key.Content, key.Version, owner.Name, Kind, original, converted, owner.Dependencies)]);
        }

        internal static Dictionary<string, string> InstalledMembers(string original, string converted, SurveyorNativeKuid key,
            string name, IEnumerable<string> dependencies)
        {
            var files = InstalledDriverMembers(original, Member);
            var config = InstalledDriverConfig(files);
            var owner = ReadOwner(Path.GetFileName(config), PreparedLocalVehicleStore98.Read(config, MiB), key);
            using var metadata = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "asset.json"), MiB));
            if (owner.Name != name || metadata.RootElement.GetProperty("kind").GetString() != Kind ||
                metadata.RootElement.GetProperty("name").GetString() != name ||
                !owner.Dependencies.ToHashSet(StringComparer.Ordinal).SetEquals(dependencies))
                throw new InvalidDataException("Classic model library index differs from its original owner.");
            RequireModels(files.Keys);
            return files;
        }

        internal static SurveyorNativeKuid Resolve(SurveyorNativeKuid requested, HashSet<SurveyorNativeKuid> available)
        {
            if (available.Contains(requested)) return requested;
            SurveyorNativeKuid? selected = null;
            foreach (var key in available)
                if (key.User == requested.User && key.Content == requested.Content && key.Version >= requested.Version &&
                    (selected is null || key.Version > selected.Value.Version))
                    selected = key;
            return selected ?? throw new InvalidDataException(
                $"Classic scenery requires {requested}. Import that model library dependency and restart, or select both together.");
        }

        private static void RequireModels(IEnumerable<string> members)
        {
            if (!members.Any(path => Path.GetExtension(path).ToLowerInvariant() is ".im" or ".pm"))
                throw new InvalidDataException("Classic model library has no original models.");
        }

        private static bool Member(string path) => IsConfig(path) || Path.GetExtension(path).ToLowerInvariant() is
            ".im" or ".pm" or ".kin" or ".texture" or ".txt" or ".tga" or ".jpg" or ".jpeg" or ".png" or ".bmp";
    }
}

public static partial class AssetLoader
{
    internal static IReadOnlyDictionary<SurveyorNativeKuid, JsonObject> InstalledClassicLibraries98(string userData)
    {
        var index = ReadPortableIndex98(Path.Combine(userData, "assets-index.json"));
        return index["assets"]!.AsArray().OfType<JsonObject>()
            .Where(row => row["kind"]?.GetValue<string>() == ClassicSourceGroundTextures98.ModelLibrary98.Kind)
            .ToDictionary(row => PortableKey98(row["user"]!.GetValue<int>(), row["content"]!.GetValue<uint>(),
                row["version"]!.GetValue<uint>()));
    }

    internal static Dictionary<string, byte[]> ReadClassicLibrary98(string userData, SurveyorNativeKuid key,
        JsonObject row, CancellationToken cancellation)
    {
        string root = Path.Combine(userData, "local");
        string original = PortablePath98(root, PortableOriginalFolder98(key));
        string converted = PortablePath98(root, FormattableString.Invariant($"converted/{key.User}-{key.Content}-{key.Version}"));
        var files = ClassicSourceGroundTextures98.ModelLibrary98.InstalledMembers(original, converted, key,
            row["name"]!.GetValue<string>(), row["dependencies"]!.AsArray().Select(value => value!.GetValue<string>()));
        var source = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        int remaining = ClassicSourceImports98.MaximumSourceBytes;
        foreach (var (member, path) in files)
        {
            cancellation.ThrowIfCancellationRequested();
            byte[] bytes = PreparedLocalVehicleStore98.Read(path, Math.Min(ClassicSourceImports98.MaximumMemberBytes, remaining));
            remaining -= bytes.Length;
            source.Add(member, bytes);
        }
        return source;
    }
}
