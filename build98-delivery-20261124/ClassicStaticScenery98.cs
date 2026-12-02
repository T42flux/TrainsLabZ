using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class ClassicStaticScenery98
{
    internal static SurveyorNativeKuid ValidateOwnerMetadata(string configName, byte[] bytes) =>
        ClassicSourceGroundTextures98.RawScenery.ReadOwner(configName, bytes).Key;

    internal static ClassicSourceGroundTextures98.Package ConvertOwner(Dictionary<string, byte[]> members,
        SurveyorNativeKuid? expected, string? downloadStationId, CancellationToken cancellation) =>
        ClassicSourceGroundTextures98.RawScenery.Convert(members, expected, downloadStationId, cancellation);
}

public static partial class ClassicSourceGroundTextures98
{
    internal static class RawScenery
    {
        private const string SceneryKind = "scenery";
        private static readonly string[] UnsupportedFields =
        [
            "track", "track-lod-tree", "trackside", "bridgetrack", "nightmode", "attached-track",
            "snapgrid", "snapmode", "rotate-yz", "animation-loop-speed", "soundscript",
        ];
        private static readonly string[] UnsupportedMeshFields =
            ["anim", "animation-loop-speed", "att", "att-parent", "mesh-asset", "effects"];
        private static readonly Regex SmokeField = new(@"^smoke[0-9]+$", RegexOptions.CultureInvariant);

        internal sealed record Owner(SurveyorNativeKuid Key, string Name, string[] Dependencies,
            double RotationRadians, IReadOnlyList<string> MeshReferences);

        internal static Owner ReadOwner(string configName, byte[] bytes)
        {
            if (bytes.Length is 0 or > MiB || !IsConfig(configName))
                throw new InvalidDataException("Classic scenery needs an original config within 1 MiB.");
            var config = configName.Equals("config.chump", StringComparison.OrdinalIgnoreCase)
                ? BinaryConfig(bytes) : TextConfig(bytes);
            if (!string.Equals(Text(config, "kind"), SceneryKind, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Native Classic static scenery preparation requires kind scenery.");
            foreach (var (field, value) in config)
                CheckUnrestrictedField("Classic scenery", field, value);
            if (new[] { "script", "class" }.Any(field => config.GetValueOrDefault(field) is not (null or "" or 0)))
                throw new InvalidDataException("Classic scenery script or runtime class requires its own port.");
            foreach (string field in config.Keys)
                if (UnsupportedFields.Contains(field) || SmokeField.IsMatch(field))
                    throw new InvalidDataException("Classic scenery field requires its own runtime support: " + field);

            var key = Kuid(config.GetValueOrDefault("kuid"));
            string name = FirstText(config, "username", "asset-filename") ?? key.ToString();
            if (name.Length is < 1 or > 512 || name.Contains('\0'))
                throw new InvalidDataException("Invalid Classic scenery name.");
            var dependencies = Dependencies(config, "kuid-table");
            _ = Dependencies(config, "optional-kuid-table");
            double rotation = Degrees(config.GetValueOrDefault("rotstep", 1)) * (Math.PI / 180);
            if (!float.IsFinite((float)rotation) || rotation < 0)
                throw new InvalidDataException("Invalid authored scenery rotation increment.");
            return new(key, name, dependencies, rotation, ReadMeshReferences(config));
        }

        internal static Package Convert(Dictionary<string, byte[]> files, SurveyorNativeKuid? expected,
            string? downloadStationId, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            var owner = files.TryGetValue("config.chump", out var binary) ? ReadOwner("config.chump", binary) :
                files.TryGetValue("config.txt", out var text) ? ReadOwner("config.txt", text) :
                throw new InvalidDataException("Classic scenery has no original config.chump or config.txt.");
            if (expected is { } key && owner.Key != key)
                throw new InvalidDataException("Classic scenery identity differs from its authored KUID: " + owner.Key);

            string original = OriginalFolder(owner.Key);
            string target = FormattableString.Invariant($"converted/{owner.Key.User}-{owner.Key.Content}-{owner.Key.Version}");
            var prepared = new Dictionary<string, byte[]>(StringComparer.Ordinal);
            int total = 0;
            foreach (var (path, bytes) in files)
            {
                cancellation.ThrowIfCancellationRequested();
                Add(original + "/" + SourcePath(path), bytes);
            }

            var materials = new ClassicSourceSceneryMaterials98(files, cancellation);
            var parts = new List<(ClassicStaticIm98.Part Geometry, int MaterialIndex, string Name)>();
            long packedSize = 16;
            foreach (string reference in owner.MeshReferences)
            {
                cancellation.ThrowIfCancellationRequested();
                string member = ResolveMesh(files, reference);
                foreach (var geometry in ClassicStaticIm98.Read(files[member], member, cancellation))
                {
                    var (materialIndex, materialName) = materials.Add(geometry.Material.Span, member);
                    string name = owner.Name + "/" + materialName;
                    packedSize += 20L + geometry.Vertices.Length * 4L + geometry.Indices.Length * 4L + Utf8.GetByteCount(name);
                    if (packedSize > MaximumMember || packedSize > MaximumPackageBytes - total)
                        throw new InvalidDataException("Classic scenery meshes exceed the portable byte limits.");
                    parts.Add((geometry, materialIndex, name));
                }
            }
            if (parts.Count == 0)
                throw new InvalidDataException("Classic scenery has no drawable authored parts.");

            foreach (var (path, png) in materials.Textures)
                Add(path, png);
            var description = new Dictionary<string, object>
            {
                ["kind"] = SceneryKind,
                ["name"] = owner.Name,
                ["materials"] = materials.Rows,
                ["rotationRadians"] = owner.RotationRadians,
            };
            if (!string.IsNullOrEmpty(downloadStationId))
                description.Add("downloadStationId", downloadStationId);
            cancellation.ThrowIfCancellationRequested();
            Add(target + "/asset.json", JsonSerializer.SerializeToUtf8Bytes(description));
            if (packedSize > MaximumPackageBytes - total)
                throw new InvalidDataException("Classic scenery meshes exceed the portable byte limits.");
            Add(target + "/meshes.bin", ClassicStaticIm98.Pack(parts));
            return CreatePreparedPackage(prepared,
                [new(owner.Key.User, owner.Key.Content, owner.Key.Version, owner.Name, SceneryKind,
                    original, target, owner.Dependencies)]);

            void Add(string path, byte[] bytes)
            {
                if (path.Length > 450 || bytes.Length > MaximumMember || prepared.Count >= MaximumMembers ||
                    bytes.Length > MaximumPackageBytes - total || !prepared.TryAdd(path, bytes))
                    throw new InvalidDataException("Classic scenery member exceeds the portable limits: " + path);
                total += bytes.Length;
            }
        }

        private static IReadOnlyList<string> ReadMeshReferences(Dictionary<string, object> config)
        {
            if (!config.TryGetValue("mesh-table", out var table))
                return [ReadReference(config, "asset-filename")];
            if (table is not Dictionary<string, object> slots || slots.Count > MaximumMembers)
                throw new InvalidDataException("Invalid Classic scenery mesh table.");
            var result = new List<string>();
            foreach (var (slot, value) in slots)
            {
                if (value is not Dictionary<string, object> mesh)
                    throw new InvalidDataException("Invalid Classic scenery mesh slot: " + slot);
                var auto = mesh.GetValueOrDefault("auto-create", slot == "default" ? 1 : 0);
                int active = auto switch
                {
                    int number => number,
                    string text when int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number) => number,
                    float number when float.IsFinite(number) => Math.Abs(number) >= 1 ? 1 : 0,
                    _ => throw new InvalidDataException("Invalid Classic scenery auto-create value: " + slot),
                };
                if (active == 0) continue;
                if (UnsupportedMeshFields.Any(mesh.ContainsKey))
                    throw new InvalidDataException("Classic scenery attachment or animation requires its own runtime owner: " + slot);
                result.Add(ReadReference(mesh, "mesh"));
            }
            if (result.Count == 0)
                throw new InvalidDataException("Classic scenery has no authored auto-created mesh.");
            return result;
        }

        private static string ReadReference(Dictionary<string, object> row, string field) =>
            Text(row, field) is { } value && !string.IsNullOrWhiteSpace(value) ? ResolveRelative(value, "") :
            throw new InvalidDataException("Classic scenery has no authored mesh reference: " + field);

        private static string ResolveMesh(Dictionary<string, byte[]> files, string reference)
        {
            if (files.ContainsKey(reference) && (reference.EndsWith(".im", StringComparison.OrdinalIgnoreCase) ||
                reference.EndsWith(".pm", StringComparison.OrdinalIgnoreCase)))
                return reference;
            string leaf = reference[(reference.LastIndexOf('/') + 1)..];
            string[] patterns = [reference + ".im", reference + ".pm",
                reference + "/" + leaf + ".im", reference + "/" + leaf + ".pm"];
            string[] matches = patterns.Where(files.ContainsKey).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException("Expected one authored Classic scenery IM/PM mesh at " + reference);
            return matches[0];
        }

        private static double Degrees(object value) => value switch
        {
            int number => number,
            float number => number,
            string text when double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number) => number,
            _ => throw new InvalidDataException("Invalid authored scenery rotation increment."),
        };
    }
}
