using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>
/// Source bindings for the installed MD33 and Class 47 assets. Their exported
/// vertices are in model space. Each source chunk belongs to one rigid bone.
/// </summary>
internal static class StockBogieAnimation98
{
    internal sealed record Part(int MeshId, string Parent, string GeometrySha256,
        Matrix4 ToBone, Vector3 RestTranslation, float[] RestRotation);

    internal sealed record Mount(string PartPrefix, Vector3 Offset, IReadOnlyList<int[]> BodyMeshes);
    internal sealed record Rig(string SourceMesh, string MeshSha256, IReadOnlyList<VehicleAnimationCatalogue.Bone> Bones,
        IReadOnlyDictionary<int, Part> Parts, string AnimationSha256, int Frames, float Fps, float Distance, byte DirectDrive,
        Mount? ReversedMount);

    internal static float PlacementYaw(float exportedYaw, bool isBogie, string name, int meshId, Vector3 offset,
        Rig? rig)
    {
        if (exportedYaw == 0 && isBogie && rig?.ReversedMount is { } mount && mount.Offset == offset &&
            name.StartsWith(mount.PartPrefix, StringComparison.Ordinal) && rig.Parts.ContainsKey(meshId))
            return 180f;
        return exportedYaw;
    }

    internal static Dictionary<string, Rig> Read(string folder)
    {
        var result = new Dictionary<string, Rig>(StringComparer.Ordinal);
        const string fileName = "stock_bogie_animation98.json";
        string path = Path.Combine(folder, "vehicle", fileName);
        if (!File.Exists(path)) path = Path.Combine(folder, fileName);
        if (!File.Exists(path)) return result;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        var root = doc.RootElement;
        if (String(root, "schema") != "trainzlab-stock-bogie-animation/1")
            throw new InvalidDataException("Unknown stock bogie animation supplement.");
        foreach (var row in root.GetProperty("rigs").EnumerateArray())
        {
            var bones = new List<VehicleAnimationCatalogue.Bone>();
            foreach (var bone in row.GetProperty("bones").EnumerateArray())
            {
                string name = String(bone, "name");
                int parent = bone.GetProperty("parent").GetInt32();
                var translation = Vector(bone.GetProperty("translation"));
                float[] q = Values(bone.GetProperty("quaternion"), 4);
                var rotation = new Quaternion(q[0], q[1], q[2], q[3]);
                if (parent < -1 || parent >= bones.Count || bones.Any(value => value.Name == name) || rotation.LengthSquared == 0)
                    throw new InvalidDataException("Invalid original bogie hierarchy.");
                bones.Add(new(name, parent, translation, rotation));
            }
            var parts = new Dictionary<int, Part>();
            foreach (var part in row.GetProperty("parts").EnumerateArray())
            {
                int id = part.GetProperty("meshId").GetInt32();
                string parent = String(part, "parent");
                if (!bones.Any(bone => bone.Name == parent))
                    throw new InvalidDataException("Original bogie geometry has no bone.");
                var toBone = part.GetProperty("geometryToBone");
                var matrix = VehicleBoneCatalogue.ToRenderMatrix(Vector(toBone.GetProperty("position")),
                    Values(toBone.GetProperty("rotation"), 9));
                var rest = part.GetProperty("rest");
                parts.Add(id, new(id, parent, String(part, "geometrySha256"), matrix,
                    Vector(rest.GetProperty("position")), Values(rest.GetProperty("rotation"), 9)));
            }
            var animation = row.GetProperty("animation");
            string hash = String(animation, "sha256");
            int frames = animation.GetProperty("frames").GetInt32();
            float fps = animation.GetProperty("fps").GetSingle(), distance = animation.GetProperty("distance").GetSingle();
            if (hash.Length != 64 || hash.Any(c => !Uri.IsHexDigit(c)) || frames <= 0 ||
                !float.IsFinite(fps) || fps <= 0 || !float.IsFinite(distance) || distance <= 0 || parts.Count == 0)
                throw new InvalidDataException("Invalid original bogie timing or source.");
            Mount? reversed = null;
            if (row.TryGetProperty("reversedMount", out var mount))
            {
                int slot = mount.GetProperty("ordinal").GetInt32();
                int[][] bodies = mount.GetProperty("bodyMeshes").EnumerateObject()
                    .Select(body => body.Value.EnumerateArray().Select(mesh => mesh.GetInt32()).ToArray()).ToArray();
                if (slot < 0 || bodies.Length == 0 || bodies.Any(body => body.Length == 0 || body.Any(mesh => mesh < 0)))
                    throw new InvalidDataException("Invalid original reversed bogie occurrence.");
                reversed = new(FormattableString.Invariant($"bogey{slot}_"), Vector(mount.GetProperty("offset")), bodies);
            }
            var rig = new Rig(String(row, "sourceMesh"), String(row, "meshSha256"), bones.AsReadOnly(), parts,
                hash, frames, fps, distance, animation.GetProperty("directDrive").GetByte(), reversed);
            foreach (var key in row.GetProperty("keys").EnumerateArray())
                result.Add(key.GetString() ?? throw new InvalidDataException("Stock bogie traincar key missing."), rig);
        }
        return result;
    }

    private static string String(JsonElement item, string name)
        => item.GetProperty(name).GetString() ?? throw new InvalidDataException("Missing original bogie " + name);

    private static float[] Values(JsonElement item, int count)
    {
        float[] values = item.EnumerateArray().Select(value => value.GetSingle()).ToArray();
        if (values.Length != count || values.Any(value => !float.IsFinite(value)))
            throw new InvalidDataException("Invalid original bogie transform.");
        return values;
    }

    private static Vector3 Vector(JsonElement value)
    {
        float[] v = Values(value, 3);
        return new(v[0], v[1], v[2]);
    }
}
