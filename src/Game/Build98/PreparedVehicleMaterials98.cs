#if TRAINZLAB_SURVEYOR_90S1
using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

internal static class PreparedVehicleMaterials98
{
    internal static IEnumerable<MaterialData> NormalMaps(JsonElement rows) => rows.EnumerateArray()
        .Where(row => row.TryGetProperty("normalTexture", out _))
        .Select(row => PreparedLocalVehicleStore98.Text(row, "normalTexture")).Distinct(StringComparer.Ordinal)
        .Select(path => new MaterialData { Id = 0, Name = "Prepared vehicle normal map", Texture = path });

    internal static PreparedVehicleBumpPart98[] BumpParts(string directory, JsonElement row, IReadOnlyList<MeshData> meshes,
        int meshBase, IReadOnlyDictionary<string, TextureImage> existing, IReadOnlyDictionary<string, TextureImage> added)
    {
        var parts = row.GetProperty("bodyLevels").EnumerateArray().Concat(row.GetProperty("bogeys").EnumerateArray())
            .SelectMany(level => level.GetProperty("parts").EnumerateArray()).ToArray();
        return ReadBumpParts98(directory, row, parts, meshes, meshBase, existing, added);
    }

    internal static PreparedVehicleBumpPart98[] ReadBumpParts98(string directory, JsonElement row,
        IReadOnlyList<JsonElement> parts, IReadOnlyList<MeshData> meshes, int meshBase,
        IReadOnlyDictionary<string, TextureImage> existing, IReadOnlyDictionary<string, TextureImage> added)
    {
        var materials = row.GetProperty("materials");
        bool expected = NormalMaps(materials).Any();
        string bank = Path.Combine(directory, "bump_tangents.bin");
        if (!row.TryGetProperty("bumpTangentsSha256", out var fingerprint))
        {
            if (expected || parts.Any(part => part.TryGetProperty("bumpTangents", out _)) || File.Exists(bank))
                throw new InvalidDataException("A prepared vehicle has unpinned bump tangents or normal maps.");
            return [];
        }
        byte[] tangents = PreparedLocalVehicleStore98.Read(bank,
            64 * 1024 * 1024, fingerprint.GetString()!);
        var result = new List<PreparedVehicleBumpPart98>();
        var seen = new HashSet<int>();
        int cursor = 0;
        foreach (var part in parts)
        {
            int id = part.GetProperty("meshId").GetInt32();
            if ((uint)id >= (uint)meshes.Count) throw new InvalidDataException("Prepared bump mesh index is outside its bank.");
            var mesh = meshes[id];
            var material = materials[mesh.MaterialId];
            bool hasNormal = material.TryGetProperty("normalTexture", out var normalNode);
            if (hasNormal != part.TryGetProperty("bumpTangents", out var layout))
                throw new InvalidDataException("Prepared normal map and tangent data name different mesh parts.");
            if (!hasNormal) continue;
            int count = layout.GetProperty("count").GetInt32();
            if (!seen.Add(id) || layout.GetProperty("offset").GetInt32() != cursor || count <= 0 ||
                count != mesh.Vertices.Length / MeshData.VertexStrideFloats || count > (tangents.Length - cursor) / 12)
                throw new InvalidDataException("Invalid prepared bump tangent extent or vertex order.");
            var data = tangents.AsMemory(cursor, checked(count * 12));
            for (int i = 0; i < data.Length; i += 4)
                if (!float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(data.Span[i..])))
                    throw new InvalidDataException("Nonfinite prepared bump tangent.");
            cursor += data.Length;
            var terms = part.GetProperty("railyard");
            string normalPath = normalNode.GetString()!;
            var normal = added.TryGetValue(normalPath, out var image) ? image : existing[normalPath];
            result.Add(new(meshBase + id, data, normal, PreparedLocalVehicleStore98.Vector(terms.GetProperty("ambient")),
                PreparedLocalVehicleStore98.Vector(terms.GetProperty("diffuse")),
                PreparedLocalVehicleStore98.Vector(terms.GetProperty("specular")),
                PreparedLocalVehicleStore98.Vector(terms.GetProperty("emissive"))));
        }
        if (result.Count == 0 || cursor != tangents.Length)
            throw new InvalidDataException("The prepared bump buffer contains unused data.");
        return result.ToArray();
    }
}
#endif
