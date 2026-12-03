using System.Text.Json;
using System.Security.Cryptography;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    internal static class CarzPortable98
    {
        internal const string Kind = "carz";
        private const string Schema = "trainzlab-classic-moving-carz/1";

        internal sealed record Installed(ClassicCarzAssetBinding98.Owner Owner, SurveyorNativeKuid Provider,
            string DaySha, string NightSha, string[] Textures);

        internal static bool IsLinkedCar(string configName, byte[] bytes)
        {
            bool binary = configName.EndsWith(".chump", StringComparison.OrdinalIgnoreCase);
            if (binary && !new SurveyorNativeConfig(bytes).Fields.Any(field =>
                field.Name == "nightmode" && field.Kind == 3 && field.Value.AsSpan().SequenceEqual("car\0"u8)))
                return false;
            var config = binary ? BinaryConfig(bytes) : TextConfig(bytes);
            return Text(config, "nightmode") == "car" &&
                config.GetValueOrDefault("mesh-table") is Dictionary<string, object> slots &&
                slots.Values.OfType<Dictionary<string, object>>().Any(slot => slot.ContainsKey("mesh-asset"));
        }

        internal static SurveyorNativeKuid Key(string configName, byte[] bytes, SurveyorNativeKuid? expected)
        {
            var config = configName.EndsWith(".chump", StringComparison.OrdinalIgnoreCase) ? BinaryConfig(bytes) : TextConfig(bytes);
            var key = OwnerKuid(config.GetValueOrDefault("kuid"), expected);
            if (expected is { } exact && key != exact)
                throw new InvalidDataException("Moving Carz identity differs from its original config.");
            return key;
        }

        internal static Package Prepare(ClassicCarzAssetBinding98.Binding binding, Dictionary<string, byte[]> files,
            string? downloadStationId, CancellationToken cancellation)
        {
            var owner = binding.Owner;
            var key = owner.Key;
            string original = OriginalFolder(key);
            string converted = FormattableString.Invariant($"converted/{key.User}-{key.Content}-{key.Version}");
            var prepared = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            foreach (var (path, bytes) in files)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!OwnerMember(path) || path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) &&
                    !path.Equals(owner.Audio.Member, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Unsupported original Moving Carz member: " + path);
                prepared.Add(original + "/" + SourcePath(path), bytes);
            }
            string config = Config(files);
            prepared.Add(converted + "/asset.json", JsonSerializer.SerializeToUtf8Bytes(new
            {
                schema = Schema,
                kind = Kind,
                name = owner.Name,
                configSha256 = Hash(files[config]),
                provider = binding.Library.ToString(),
                audioSha256 = owner.Audio.Sha256,
                daySha256 = binding.Day.Sha256,
                nightSha256 = binding.Night.Sha256,
                textures = TextureHashes(binding),
                downloadStationId
            }));
            return CreatePreparedPackage(prepared,
                [new(key.User, key.Content, key.Version, owner.Name, Kind, original, converted, [binding.Library.ToString()])]);
        }

        internal static Installed ReadInstalled(string original, string converted, SurveyorNativeKuid key,
            string name, IEnumerable<SurveyorNativeKuid> dependencies)
        {
            var files = InstalledDriverMembers(original, OwnerMember);
            string path = InstalledDriverConfig(files);
            string config = Path.GetFileName(path);
            byte[] configBytes = PreparedLocalVehicleStore98.Read(path, MiB);
            using var metadata = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "asset.json"), MiB));
            var row = metadata.RootElement;
            var provider = AssetLoader.ImportedContentKey98(row.GetProperty("provider").GetString());
            if (row.GetProperty("schema").GetString() != Schema || row.GetProperty("kind").GetString() != Kind ||
                row.GetProperty("name").GetString() != name || row.GetProperty("configSha256").GetString() != Hash(configBytes) ||
                !dependencies.SequenceEqual([provider]))
                throw new InvalidDataException("Moving Carz publication differs from its original owner or physical provider.");
            var recordings = files.Where(pair => pair.Key.EndsWith(".wav", StringComparison.OrdinalIgnoreCase)).ToArray();
            if (recordings is not [var wav]) throw new InvalidDataException("Moving Carz needs its single original recording.");
            var source = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase)
            {
                [config] = configBytes,
                [wav.Key] = PreparedLocalVehicleStore98.Read(wav.Value, ClassicSourceImports98.MaximumMemberBytes)
            };
            var owner = ClassicCarzAssetBinding98.ReadOwner(source, key);
            if (owner.Name != name || row.GetProperty("audioSha256").GetString() != owner.Audio.Sha256 ||
                provider.User != owner.LibraryRequest.User || provider.Content != owner.LibraryRequest.Content ||
                provider.Version < owner.LibraryRequest.Version)
                throw new InvalidDataException("Moving Carz publication changed the original sound or mesh-library request.");
            return new(owner, provider, row.GetProperty("daySha256").GetString()!, row.GetProperty("nightSha256").GetString()!,
                row.GetProperty("textures").EnumerateArray().Select(hash => hash.GetString()!).ToArray());
        }

        internal static ClassicCarzAssetBinding98.Binding BindInstalled(Installed source, ClassicCarzAssetBinding98.Library library)
        {
            var binding = library.Bind(source.Owner);
            if (binding.Library != source.Provider || binding.Day.Sha256 != source.DaySha || binding.Night.Sha256 != source.NightSha ||
                !TextureHashes(binding).SequenceEqual(source.Textures))
                throw new InvalidDataException("Moving Carz publication differs from the selected library's original models or textures.");
            return binding;
        }

        private static string[] TextureHashes(ClassicCarzAssetBinding98.Binding binding) =>
            binding.Day.Parts.Concat(binding.Night.Parts)
                .Select(part => Convert.ToHexString(SHA256.HashData(part.Texture.Span)).ToLowerInvariant()).ToArray();

        private static string Config(Dictionary<string, byte[]> files) => files.ContainsKey("config.chump") ? "config.chump" : "config.txt";

        private static bool OwnerMember(string path) => IsConfig(path) ||
            Path.GetExtension(path).ToLowerInvariant() is ".wav" or ".jpg" or ".png" or ".jpeg" or ".tga" or ".bmp";
    }
}
