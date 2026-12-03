#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original IM chunks in the current scene's portable mesh banks.</summary>
internal static class DriverCompoundModels98
{
    internal const string DirectoryName = "driver-compound-models98";
    internal const string IndustryDirectoryName = "driver-industry-models98";
    internal sealed record Part(int MeshId, string File, string? Bone, bool Spinner, IReadOnlyList<float>? BindPose);
    internal sealed record CrossingAnimation(float Fps, float[] Root, IReadOnlyDictionary<string, float[][]> Gates,
        float? NativeDuration98 = null)
    {
        internal bool LegacyAdjoining98 { get; init; }
        internal LegacyCrossingBell98? LegacyBell98 { get; init; }
    }
    internal sealed record Entry(string Kind, string Name, IReadOnlyList<Part> Parts, CrossingAnimation? Animation)
    {
        internal IReadOnlyList<LocalCrossingChildPart98> AttachmentParts98 { get; init; } = [];
        internal IEnumerable<int> MeshIds98 => Parts.Select(part => part.MeshId)
            .Concat(AttachmentParts98.Select(part => part.MeshId));
    }

    internal static IReadOnlyDictionary<string, Entry> Read(SceneAssets assets)
    {
        var result = new Dictionary<string, Entry>(StringComparer.Ordinal);
        var (catalogue, _) = InstalledTrackObjects98.CatalogueContext(assets.AssetsDir);
        ReadPack(DirectoryName, assets.LocalAddons98.DriverCompoundMeshOffset98, assets.LocalAddons98.DriverCompoundMeshCount98);
        ReadPack(IndustryDirectoryName, assets.LocalAddons98.DriverIndustryMeshOffset98, assets.LocalAddons98.DriverIndustryMeshCount98);
        foreach (var (key, entry) in assets.LocalAddons98.RigidCompounds98)
        {
            if (entry.ResolveTrack(assets) is null) continue;
            var model = entry.Model;
            if (entry.AttachedScenery98 is { } attachment && LocalCrossingChild98.Resolve(assets, attachment) is { } parts)
                model = model with { AttachmentParts98 = parts };
            result.Add(key.ToString(), model);
        }
        return result;

        void ReadPack(string directory, int? offset, int count)
        {
            if (offset is not int meshOffset) return;
            string source = Path.Combine(catalogue, directory, "entries.json");
            using var document = JsonDocument.Parse(File.ReadAllBytes(source));
            var root = document.RootElement;
            if (root.GetProperty("schema").GetString() != "driver-compound-models/1")
                throw new InvalidDataException("Unknown native compound render catalogue.");
            var used = new HashSet<int>();
            foreach (var row in root.GetProperty("entries").EnumerateObject())
            {
                string kind = row.Value.GetProperty("kind").GetString()!;
                string name = row.Value.GetProperty("name").GetString()!;
                if ((kind == "industry") != (directory == IndustryDirectoryName))
                    throw new InvalidDataException("Compound render model kind belongs to another source bank.");
                var parts = new List<Part>();
                foreach (var resource in row.Value.GetProperty("parts").EnumerateArray())
                {
                    int slot = resource.GetProperty("mesh").GetInt32();
                    if (slot < 0 || slot >= count || !used.Add(slot) || meshOffset + slot >= assets.Meshes.Count)
                        throw new InvalidDataException("Compound render slot is outside its original package bank.");
                    string file = resource.GetProperty("file").GetString()!;
                    string? bone = resource.GetProperty("bone").GetString();
                    bool spinner = resource.GetProperty("spinner").GetBoolean();
                    float[]? bind = resource.TryGetProperty("bind", out var pose) && pose.ValueKind == JsonValueKind.Array
                        ? Matrix(pose)
                        : null;
                    parts.Add(new(checked(meshOffset + slot), file, bone, spinner, bind));
                }
                if (parts.Count == 0 || (kind == "turntable") != parts.Any(p => p.Spinner))
                    throw new InvalidDataException("Compound render model has an inconsistent part list.");
                CrossingAnimation? animation = null;
                if (row.Value.TryGetProperty("crossingAnimation", out var clip) && clip.ValueKind == JsonValueKind.Object)
                {
                    var gates = clip.GetProperty("gates").EnumerateObject().ToDictionary(bone => bone.Name,
                        bone => bone.Value.EnumerateArray().Select(Matrix).ToArray(), StringComparer.Ordinal);
                    float rate = clip.GetProperty("fps").GetSingle();
                    if (kind != "mocrossing" || !float.IsFinite(rate) || rate <= 0 || gates.Count != 2 ||
                        gates.Keys.Any(bone => !parts.Any(part => part.Bone == bone)) ||
                        gates.Values.Any(frames => frames.Length < 2 || frames.Length != gates.Values.First().Length))
                        throw new InvalidDataException("Invalid original crossing gate clip.");
                    animation = new(rate, Matrix(clip.GetProperty("root")), gates);
                }
                result.Add(row.Name, new(kind, name, parts.AsReadOnly(), animation));
            }
            if (used.Count != count)
                throw new InvalidDataException("Compound render bank contains unowned mesh slots.");
        }

        static float[] Matrix(JsonElement row)
        {
            var result = row.EnumerateArray().Select(value => value.GetSingle()).ToArray();
            if (result.Length != 12 || result.Any(value => !float.IsFinite(value)))
                throw new InvalidDataException("Invalid original compound model matrix.");
            return result;
        }
    }
}
#endif
