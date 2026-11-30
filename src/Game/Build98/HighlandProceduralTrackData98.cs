using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

internal sealed record HighlandProceduralMeshPart98(float[] Vertices, float[] Tangents, uint[] Indices,
    JsonElement Material, IReadOnlyDictionary<string, string> MapFiles, float LongitudinalBound);

internal sealed record HighlandProceduralTrackData98(JsonElement SourceConfigs,
    IReadOnlyDictionary<string, HighlandProceduralMeshPart98[]> Meshes)
{
    // Source-spline input for the renderer. This read does not register a shape or synthesize a legacy substitute.
    internal static HighlandProceduralTrackData98 Read(string directory, string receiptSha256, AuthoredRouteData route)
    {
        const string graph = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
        if (route.Sha256 != graph || route.HighlandCurves98 is null ||
            !route.Links.TryGetValue(1142, out var link) || link.Kind != "tSkt" || link.Kuid != "-25:1320" ||
            link.Start != 2430 || link.End != 2454 || !route.Knots[2430].Handles.Where(id => id != uint.MaxValue)
                .SequenceEqual(new uint[]{1124, 1142}) || !route.Knots[2454].Handles.Where(id => id != uint.MaxValue)
                .SequenceEqual(new uint[]{1142}))
            throw new InvalidDataException("Highland procedural render input requires its exact ordinary source stretch.");

        using var doc = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(directory, "receipt.json"),
            1024 * 1024, receiptSha256));
        var root = doc.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-highland-procedural-track/1" ||
            root.GetProperty("routeKuid").GetString() != HighlandSplineRenderSpans98.RouteKuid ||
            root.GetProperty("trackSha256").GetString() != graph || root.GetProperty("link").GetUInt32() != link.Id ||
            root.GetProperty("wireKuid").GetString() != "-25:1320:127")
            throw new InvalidDataException("Highland procedural track receipt belongs to another source owner.");
        byte[] bank = PreparedLocalVehicleStore98.Read(Path.Combine(directory, "geometry.bin"), 8 * 1024 * 1024,
            root.GetProperty("geometrySha256").GetString());
        if (!bank.AsSpan(0, 4).SequenceEqual("HPM1"u8)) throw new InvalidDataException("Invalid Highland source mesh bank.");
        var textures = new HashSet<string>(StringComparer.Ordinal);
        var meshes = new Dictionary<string, HighlandProceduralMeshPart98[]>(StringComparer.Ordinal);
        int cursor = 4;
        foreach (var mesh in root.GetProperty("meshes").EnumerateObject())
        {
            var shape = new List<HighlandProceduralMeshPart98>();
            float bound = -mesh.Value.GetProperty("bounds")[1].GetSingle();
            float vertexBound = float.NegativeInfinity;
            if (!float.IsFinite(bound) || bound <= 0f)
                throw new InvalidDataException("Highland mesh lacks its original longitudinal bound.");
            foreach (var part in mesh.Value.GetProperty("parts").EnumerateArray())
            {
                int nv = part.GetProperty("vertexCount").GetInt32(), ni = part.GetProperty("indexCount").GetInt32();
                int stopVertices = checked(cursor + nv * 44), stopIndices = checked(stopVertices + ni * 2);
                if (nv is < 3 or > 65536 || ni < 3 || ni % 3 != 0 || stopIndices > bank.Length ||
                    part.GetProperty("vertexOffset").GetInt32() != cursor || part.GetProperty("indexOffset").GetInt32() != stopVertices)
                    throw new InvalidDataException("Invalid Highland source render chunk extent.");
                var vertices = new float[nv * MeshData.VertexStrideFloats];
                var tangents = new float[nv * 3];
                for (int i = 0; i < nv; i++)
                {
                    int from = cursor + i * 44, to = i * MeshData.VertexStrideFloats;
                    ReadVector(from, vertices, to);
                    vertexBound = MathF.Max(vertexBound, vertices[to + 2]);
                    ReadVector(from + 12, vertices, to + 3);
                    ReadVector(from + 24, tangents, i * 3);
                    vertices[to + 6] = F(from + 36);
                    vertices[to + 7] = F(from + 40);
                }
                var indices = new uint[ni];
                for (int i = 0; i < indices.Length; i++)
                {
                    uint index = BinaryPrimitives.ReadUInt16LittleEndian(bank.AsSpan(stopVertices + 2 * i, 2));
                    if (index >= nv) throw new InvalidDataException("Highland source index leaves its chunk.");
                    indices[i] = index;
                }
                var material = part.GetProperty("material");
                if (material.GetProperty("shader").GetString() is not ("pbrmetal" or "pbrmetalmasked"))
                    throw new InvalidDataException("Highland source render chunk has an unsupported material mode.");
                var files = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (string role in new[]{"txAlbedo", "txNormal", "txParameters"})
                {
                    string member = material.GetProperty("images").GetProperty(role).GetProperty("png").GetString()!;
                    if (member.Length != 77 || !member.StartsWith("textures/", StringComparison.Ordinal) ||
                        !member.EndsWith(".png", StringComparison.Ordinal) || member.AsSpan(9, 64).IndexOfAnyExcept("0123456789abcdef") >= 0)
                        throw new InvalidDataException("Highland authored material has an invalid texture reference.");
                    string file = Path.Combine(directory, member);
                    if (textures.Add(member) && UserSessionSourceCoordinator93.HashFile(file, 32 * 1024 * 1024) != member.Substring(9,64))
                        throw new InvalidDataException("Highland authored material texture differs from its pin.");
                    files.Add(role, file);
                }
                shape.Add(new(vertices, tangents, indices, material.Clone(), files, bound));
                cursor = stopIndices;
            }
            if (shape.Count == 0 || vertexBound != bound)
                throw new InvalidDataException("Highland original mesh and its source longitudinal bound differ.");
            meshes.Add(mesh.Name, shape.ToArray());
        }
        if (cursor != bank.Length || meshes.Count != 40)
            throw new InvalidDataException("Highland source mesh bank differs from the ordinary track and endcap assets.");
        return new(root.GetProperty("configs").Clone(), meshes);

        float F(int at)
        {
            float value = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bank.AsSpan(at, 4)));
            return float.IsFinite(value) ? value : throw new InvalidDataException("Highland source vertex is nonfinite.");
        }
        void ReadVector(int from, float[] into, int at)
        {
            // Trainz's Z-up source and the runtime GL frame share handedness.
            into[at] = F(from);
            into[at + 1] = F(from + 8);
            into[at + 2] = -F(from + 4);
        }
    }
}
