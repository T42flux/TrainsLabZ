using System.Runtime.InteropServices;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

internal sealed record HighlandPullmanPart98(int MeshId, string? Bone, int TangentByteOffset, int VertexCount);
internal sealed record HighlandPullmanLevel98(float Threshold, string Member, string SourceSha256,
    HighlandPullmanPart98[] Parts);

internal sealed record HighlandPullmanBogie98(NativeKinAnimation Clip, VehicleAnimationCatalogue.Model Model,
    float TravelPerLoop, IReadOnlyList<MeshData> Meshes, IReadOnlyDictionary<string, HighlandPullmanLevel98[]> Slots,
    byte[] Tangents, JsonElement Materials)
{
    internal const string ManifestSha = "d5a867b1907b10cf6f6101ef80ffceb306bc3cf59ea0d825c50580c0e0733d14";

    internal VehicleAnimationCatalogue.Bogie Bind(int ordinal, string modelKey, IReadOnlyList<int> parts) =>
        new(ordinal, "58422:100068:5", modelKey, 0, TravelPerLoop, parts);
}

public static partial class AssetLoader
{
    internal static HighlandPullmanBogie98 LoadHighlandPullmanBogie98(string directory)
    {
        byte[] Member(string name, int max, string sha) =>
            PreparedLocalVehicleStore98.Read(Path.Combine(directory, name), max, sha);
        using var document = JsonDocument.Parse(Member("geometry.json", 64 * 1024, HighlandPullmanBogie98.ManifestSha));
        var manifest = document.RootElement;
        string Get(JsonElement owner, string property) => PreparedLocalVehicleStore98.Text(owner, property);
        if (Get(manifest, "schema") != "trainzlab-highland-pullman-bogey/1" ||
            Get(manifest, "kuid") != "58422:100068:5" || Get(manifest, "library") != "58422:100414:2")
            throw new InvalidDataException("Unexpected Pullman bogie resource identity.");
        _ = Member("meshes.bin", 16 * 1024 * 1024, Get(manifest, "meshesSha256"));
        var (meshes, _) = LoadCatalogMeshes(directory, "meshes.bin");
        byte[] tangents = Member("tangents.bin", 4 * 1024 * 1024, Get(manifest, "tangentsSha256"));
        if (!BitConverter.IsLittleEndian || tangents.Length % 12 != 0)
            throw new InvalidDataException("Invalid authored Pullman tangent data.");
        foreach (float value in MemoryMarshal.Cast<byte, float>(tangents.AsSpan()))
            if (!float.IsFinite(value)) throw new InvalidDataException("Nonfinite authored Pullman tangent.");
        var clip = NativeKinAnimation.ReadPullman98(
            Member("original.kin", 4096 * 2, NativeKinAnimation.PullmanSourceSha98),
            Member("anim-scale.bin", 2048, NativeKinAnimation.PullmanScaleSha98));
        var animation = manifest.GetProperty("animation");
        var rest = animation.GetProperty("bindPose");
        if (rest.GetArrayLength() != clip.Bones.Count || clip.FrameCount != animation.GetProperty("frames").GetInt32() ||
            clip.FramesPerSecond != animation.GetProperty("fps").GetSingle())
            throw new InvalidDataException("Pullman skeleton and animation population differs.");
        var bones = clip.Bones.Select((bone, i) =>
        {
            var q = rest[i][1];
            Vector3 position = PreparedLocalVehicleStore98.Vector(rest[i][0]);
            Quaternion rotation = new(q[0].GetSingle(), q[1].GetSingle(), q[2].GetSingle(), q[3].GetSingle());
            if (NativeKinMath.NormalizeV100(position, rotation) != clip.Frame(0, i))
                throw new InvalidDataException("The original Pullman rest transform differs from frame zero.");
            return new VehicleAnimationCatalogue.Bone(bone.Name, bone.Parent, position, rotation);
        }).ToArray();

        var slots = new Dictionary<string, HighlandPullmanLevel98[]>(StringComparer.Ordinal);
        int expectedTangent = 0;
        var usedMeshes = new HashSet<int>();
        foreach (var slot in manifest.GetProperty("slots").EnumerateObject())
        {
            var levels = new List<HighlandPullmanLevel98>();
            foreach (var level in slot.Value.GetProperty("levels").EnumerateArray())
            {
                var parts = new List<HighlandPullmanPart98>();
                foreach (var part in level.GetProperty("parts").EnumerateArray())
                {
                    int id = part.GetProperty("id").GetInt32(), count = part.GetProperty("vertexCount").GetInt32();
                    int tangent = part.GetProperty("tangentOffset").GetInt32();
                    string? parent = part.GetProperty("parent").GetString();
                    if ((uint)id >= (uint)meshes.Count || !usedMeshes.Add(id) || tangent != expectedTangent ||
                        meshes[id].Name != Get(part, "mesh") || meshes[id].Vertices.Length != checked(count * MeshData.VertexStrideFloats) ||
                        meshes[id].Indices.Length != checked(part.GetProperty("triangles").GetInt32() * 3) ||
                        (parent is not null && !bones.Any(bone => bone.Name == parent)))
                        throw new InvalidDataException("An authored Pullman mesh part lost its tangent or rig owner.");
                    expectedTangent = checked(expectedTangent + count * 12);
                    parts.Add(new(id, parent, tangent, count));
                }
                if (parts.Count == 0) throw new InvalidDataException("Empty Pullman LOD.");
                levels.Add(new(PreparedLocalVehicleStore98.Number(level.GetProperty("threshold")),
                    Get(level, "originalMember"), Get(level, "sha256"), parts.ToArray()));
            }
            slots.Add(slot.Name, levels.ToArray());
        }
        if (usedMeshes.Count != meshes.Count || expectedTangent != tangents.Length ||
            !slots.Values.Select(levels => levels.Length).Order().SequenceEqual(new[] { 3, 4 }))
            throw new InvalidDataException("The Pullman bogie mesh or tangent bank is incomplete.");

        var pbr = manifest.GetProperty("pbr");
        foreach (int material in meshes.Select(mesh => mesh.MaterialId).Distinct())
        {
            var paint = pbr.GetProperty(FormattableString.Invariant($"{material}"));
            if (Get(paint, "shader") != "pbrmetal") throw new InvalidDataException("Unexpected Pullman source material.");
            foreach (string role in new[] { "txAlbedo", "txNormal", "txParameters" })
            {
                string reference = Get(paint.GetProperty("textures"), role);
                if (!LocalTexturePath98(reference)) throw new InvalidDataException("Invalid Pullman material path.");
                _ = Member(reference["addons/".Length..], 8 * 1024 * 1024, Path.GetFileNameWithoutExtension(reference));
            }
        }
        var hi = slots.Values.SelectMany(levels => levels).Single(level => level.Parts.Count(part => part.Bone is not null) == 3);
        var model = new VehicleAnimationCatalogue.Model(hi.Member, hi.SourceSha256, bones, []);
        return new(clip, model, PreparedLocalVehicleStore98.Number(animation.GetProperty("distance")), meshes, slots,
            tangents, pbr.Clone());
    }
}
