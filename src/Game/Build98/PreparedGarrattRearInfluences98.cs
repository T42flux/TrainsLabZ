using System.Buffers.Binary;
using System.Text;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

internal sealed record PreparedGarrattRearInfluences98(
    VehicleAnimationCatalogue.Bone[] Bones, VehicleBoneBinding?[] Parts)
{
    private const string TenderMesh = "gossen_tender_steam_bogey.im";
    private const string TenderSha = "fafa351ced2c98445ab19db21c8fd2912d494d6d827f68d39af0abb8fc962a8d";

    internal static PreparedGarrattRearInfluences98 Read(string directory, string sourceDirectory,
        string meshName, string sha, string animation, int[] meshIds, List<MeshData> meshes, NativeKinAnimation clip)
    {
        if (meshName != TenderMesh || sha != TenderSha || meshIds.Length != 47 || meshIds.Distinct().Count() != 47)
            throw new InvalidDataException("Garratt tender geometry differs from the source influence owner.");
        byte[] bytes = PreparedLocalVehicleStore98.Read(
            Path.Combine(directory, "original", sourceDirectory, TenderMesh), 1024 * 1024, TenderSha);
        var chunk = InfluenceChunk(bytes);
        using var source = new MemoryStream(bytes, chunk.Offset, chunk.Length, writable: false);
        return ReadBank(source, meshName, sha, animation, meshIds, meshes, clip, exactGarratt: true);
    }

    internal static PreparedGarrattRearInfluences98 ReadClassic(byte[] original, string meshName, string sha,
        string animation, int[] meshIds, List<MeshData> meshes, NativeKinAnimation clip)
    {
        if (meshIds.Distinct().Count() != meshIds.Length || PreparedLocalVehicleStore98.Hash(original) != sha)
            throw new InvalidDataException("Classic rigid INFL source or prepared mesh identity differs.");
        var influences = new List<ReadOnlyMemory<byte>>();
        var parts = ClassicStaticIm98.ReadBounded(original, meshName, ClassicStaticIm98.MaximumMemberBytes, default,
            lampAttachments: [], allowTangents: true, legacyInfluences: influences);
        if (parts.Length != meshIds.Length || influences.Count != 1)
            throw new InvalidDataException("Classic rigid bogey source lacks one matching INFL bank.");
        for (int i = 0; i < parts.Length; i++)
        {
            var sourcePart = parts[i];
            var mesh = meshes[meshIds[i]];
            if (sourcePart.ChunkId != i || sourcePart.Parent is not null ||
                !sourcePart.Indices.AsSpan().SequenceEqual(mesh.Indices) ||
                !sourcePart.Vertices.AsSpan().SequenceEqual(mesh.Vertices))
                throw new InvalidDataException("Classic rigid INFL prepared geometry differs from its authored chunk.");
        }
        using var source = new MemoryStream(influences[0].ToArray(), writable: false);
        var binding = ReadBank(source, meshName, sha, animation, meshIds, meshes, clip, exactGarratt: false);
        for (int i = 0; i < parts.Length; i++)
            if (parts[i].RigidInfluence != (binding.Parts[i] is not null))
                throw new InvalidDataException("Classic GEOM rigid declaration and INFL owner disagree.");
        return binding;
    }

    private static PreparedGarrattRearInfluences98 ReadBank(Stream source, string meshName, string sha, string animation,
        int[] meshIds, List<MeshData> meshes, NativeKinAnimation clip, bool exactGarratt)
    {
        using var reader = new BinaryReader(source);
        uint version = reader.ReadUInt32();
        int countBones = reader.ReadInt32();
        if (version != 100 || (exactGarratt ? countBones != 24 : countBones is < 1 or > 256))
            throw new InvalidDataException("Unexpected rigid bogey INFL version or bone count.");
        var bones = new VehicleAnimationCatalogue.Bone[countBones];
        var world = new Matrix4[bones.Length];
        var bindings = new VehicleBoneBinding?[meshIds.Length];
        var named = new Dictionary<string, int>(StringComparer.Ordinal);
        int assigned = 0;
        for (int i = 0; i < bones.Length; i++)
        {
            string name = SourceName(reader);
            string parentName = SourceName(reader);
            int parent = -1;
            if ((i == 0 ? parentName.Length != 0 : !named.TryGetValue(parentName, out parent)) ||
                !named.TryAdd(name, i) || !clip.Bones.Any(bone => bone.Name == name))
                throw new InvalidDataException("Garratt tender influence parent or KIN track differs.");

            var translation = Vector(reader);
            Vector3 x = Vector(reader), y = Vector(reader), z = Vector(reader);
            if (!exactGarratt && (x != Vector3.UnitX || y != Vector3.UnitY || z != Vector3.UnitZ))
                throw new InvalidDataException("Classic rigid INFL rotation needs bone-local tangent projection.");
            // INFL stores its source rotation by columns. In the row-vector
            // matrix each stored column is one row before converting to GL.
            var local = new Matrix4(x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0,
                z.X, z.Y, z.Z, 0, translation.X, translation.Y, translation.Z, 1);
            world[i] = parent < 0 ? local : local * world[parent];
            var q = System.Numerics.Quaternion.CreateFromRotationMatrix(new System.Numerics.Matrix4x4(
                x.X, x.Y, x.Z, 0, y.X, y.Y, y.Z, 0, z.X, z.Y, z.Z, 0, 0, 0, 0, 1));
            bones[i] = new(name, parent, translation, new Quaternion(q.X, q.Y, q.Z, q.W));
            var native = world[i];
            var nativeTranslation = new Vector3(native.M41, native.M42, native.M43);
            float[] rotation = [native.M11, native.M21, native.M31, native.M12, native.M22,
                native.M32, native.M13, native.M23, native.M33];
            Matrix4 rest = VehicleBoneCatalogue.ToRenderMatrix(nativeTranslation, rotation);
            Matrix4 inverse = Matrix4.Invert(rest);
            if (reader.ReadInt32() != bindings.Length)
                throw new InvalidDataException("Garratt tender influence GEOM count differs.");
            for (int part = 0; part < bindings.Length; part++)
            {
                if (reader.ReadInt32() != part)
                    throw new InvalidDataException("Garratt tender influence GEOM order differs.");
                int count = reader.ReadInt32();
                if (count == 0) continue;
                int id = meshIds[part];
                if (bindings[part] is not null || count <= 0 || count != meshes[id].VertexCount)
                    throw new InvalidDataException("Garratt tender geometry no longer has one complete rigid influence.");
                meshes[id] = BindVertices(reader, meshes[id], count, rest, inverse);
                bindings[part] = new(name, meshName, sha, animation, nativeTranslation, rotation, rest);
                assigned += count;
            }
        }
        if (source.Position != source.Length ||
            (exactGarratt ? assigned != 6183 || bindings.Count(part => part is not null) != 34 : assigned == 0))
            throw new InvalidDataException("Rigid bogey influence extent or coverage differs.");
        return new(bones, bindings);
    }

    private static MeshData BindVertices(BinaryReader reader, MeshData mesh, int count, Matrix4 rest, Matrix4 inverse)
    {
        float[] vertices = (float[])mesh.Vertices.Clone();
        var visited = new bool[count];
        Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        for (int i = 0; i < count; i++)
        {
            int index = reader.ReadInt32();
            if ((uint)index >= (uint)count || visited[index] || reader.ReadSingle() != 1f)
                throw new InvalidDataException("Garratt tender INFL vertex is repeated, out of range or not full weight.");
            visited[index] = true;
            Vector3 native = Vector(reader);
            var local = new Vector3(native.X, native.Z, -native.Y);
            int v = MeshData.VertexStrideFloats * index;
            var prepared = new Vector3(vertices[v], vertices[v + 1], vertices[v + 2]);
            var delta = Vector3.TransformPosition(local, rest) - prepared;
            if (delta.LengthSquared > 1e-12f)
                throw new InvalidDataException("Garratt tender INFL does not reconstruct the prepared bind-pose vertex.");
            var normal = Vector3.TransformVector(new(vertices[v + 3], vertices[v + 4], vertices[v + 5]), inverse);
            vertices[v] = local.X; vertices[v + 1] = local.Y; vertices[v + 2] = local.Z;
            vertices[v + 3] = normal.X; vertices[v + 4] = normal.Y; vertices[v + 5] = normal.Z;
            min = Vector3.ComponentMin(min, local);
            max = Vector3.ComponentMax(max, local);
        }
        return new MeshData { Name = mesh.Name, MaterialId = mesh.MaterialId, Vertices = vertices, Indices = mesh.Indices,
            AabbMin = min, AabbMax = max };
    }

    private static Vector3 Vector(BinaryReader reader)
    {
        var value = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
            throw new InvalidDataException("Non-finite Garratt tender influence transform.");
        return value;
    }

    private static string SourceName(BinaryReader reader)
    {
        int length = reader.ReadInt32();
        if (length is < 0 or > 64)
            throw new InvalidDataException("Invalid Garratt tender influence name extent.");
        return Encoding.ASCII.GetString(reader.ReadBytes(length)).TrimEnd('\0');
    }

    private static (int Offset, int Length) InfluenceChunk(byte[] bytes)
    {
        var data = bytes.AsSpan();
        if (!data[..4].SequenceEqual("JIRF"u8) || BinaryPrimitives.ReadInt32LittleEndian(data[4..]) != data.Length - 8)
            throw new InvalidDataException("Invalid Garratt tender JIRF extent.");
        int offset = data[8..12].SequenceEqual("IDXM"u8) ? 12 : 8;
        (int Offset, int Length) found = default;
        while (offset < data.Length)
        {
            var tag = data.Slice(offset, 4);
            int size = BinaryPrimitives.ReadInt32LittleEndian(data[(offset + 4)..]);
            offset += 8;
            if (size < 0 || size > data.Length - offset)
                throw new InvalidDataException("Invalid Garratt tender JIRF chunk extent.");
            if (tag.SequenceEqual("INFL"u8))
            {
                if (found.Length != 0)
                    throw new InvalidDataException("Multiple Garratt tender INFL chunks.");
                found = (offset, size);
            }
            offset += size;
        }
        return found.Length > 0 ? found : throw new InvalidDataException("Missing Garratt tender INFL chunk.");
    }
}
