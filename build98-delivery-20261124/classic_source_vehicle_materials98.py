"""Extend raw passive vehicle import with the existing Classic reflection and bump receivers."""

add("ClassicSourceVehicleMaterials98.cs")
add("ClassicSourceVehicleTangents98.cs")

edit("ClassicSourceSceneryMaterials98.cs", "internal sealed class ClassicSourceSceneryMaterials98(",
    "internal sealed partial class ClassicSourceSceneryMaterials98(")

edit("ClassicSourceSceneryMaterials98.cs", """    internal (int MaterialIndex, string Name, object Terms) AddVehicle(ReadOnlySpan<byte> material, string meshRelativePath)
    {
        object? terms = null;
        var result = AddMaterial(material, meshRelativePath, allowLighting: true, allowFinishes: false,
            recordVehicleTerms: value => terms = value);
        return (result.MaterialIndex, result.Name, terms!);
    }

    private (int MaterialIndex, string Name) AddMaterial(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowLighting, bool allowFinishes, bool plainTrackside = false, Action<object>? recordVehicleTerms = null)""",
    """    private (int MaterialIndex, string Name) AddMaterial(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowLighting, bool allowFinishes, bool plainTrackside = false)""")

edit("ClassicSourceSceneryMaterials98.cs", """        if (input.UInt() != 102)
            throw input.Invalid("unsupported MATL version");
        string name = input.Text();
        int typeAt = name.LastIndexOf("m.", StringComparison.OrdinalIgnoreCase);
        string materialType = (typeAt < 0 ? name : name[(typeAt + 2)..]).ToLowerInvariant();""",
    """        var (name, materialType) = ReadName(ref input);""")

edit("ClassicSourceSceneryMaterials98.cs", """        if (input.UInt() != 0)
            throw input.Invalid("unsupported authored MATL property " + input.Text());

        uint sided = input.UInt();
        float opacity = input.Number();
        Vector3 ambient = input.Color(), diffuse = input.Color(), specular = input.Color(), emissive = input.Color();
        float shininess = input.Number();
        if (sided > 1 || opacity is < 0 or > 1 || shininess < 0)
            throw input.Invalid("invalid MATL sidedness, opacity or shininess");
        uint count = input.UInt();
        var color = new Vector4(diffuse, opacity);""",
    """        var terms = ReadTerms(ref input);
        var (sided, opacity, ambient, diffuse, specular, emissive, shininess, count) = terms;
        var color = terms.Color;""")

edit("ClassicSourceSceneryMaterials98.cs", """            var terms = new FinishKey(firstTexture, secondTexture, specular, shininess);
            return RowsFor(new(name, first.Role == 1 ? firstTexture.Texture : secondTexture.Texture, color, sided != 0, null, terms));""",
    """            var finishKey = new FinishKey(firstTexture, secondTexture, specular, shininess);
            return RowsFor(new(name, first.Role == 1 ? firstTexture.Texture : secondTexture.Texture, color, sided != 0, null, finishKey));""")

edit("ClassicSourceSceneryMaterials98.cs", r'''        if (count != (materialType == "onetex" ? 1u : 0u))
            throw input.Invalid("MATL requires exactly its authored diffuse binding count for " + name);
        string? reference = null;
        if (count == 1)
        {
            uint role = input.UInt();
            reference = input.Text();
            if (role != 1 || input.Number() != 1 || string.IsNullOrWhiteSpace(reference))
                throw input.Invalid("MATL requires one full-strength diffuse texture for " + name);
        }
        if (!input.End)
            throw input.Invalid("unexpected trailing MATL bytes");

        string path = reference is null ? "" : ResolveTexture(reference, meshRelativePath);
        recordVehicleTerms?.Invoke(new
        {
            ambient = new[] { ambient.X, ambient.Y, ambient.Z },
            diffuse = new[] { diffuse.X, diffuse.Y, diffuse.Z },
            specular = new[] { specular.X, specular.Y, specular.Z },
            emissive = new[] { emissive.X, emissive.Y, emissive.Z },
            shininess, opacity,
        });''', '''        string? reference = ReadDiffuse(ref input, name, materialType, count);
        string path = reference is null ? "" : ResolveTexture(reference, meshRelativePath);''')

edit("ClassicStaticIm98.cs", """    internal sealed record Part(uint ChunkId, ReadOnlyMemory<byte> Material, float[] Vertices, uint[] Indices);""",
    """    internal sealed record Part(uint ChunkId, ReadOnlyMemory<byte> Material, float[] Vertices, uint[] Indices)
    {
        internal float[]? Tangents { get; init; }
    }""")

edit("ClassicStaticIm98.cs", """        List<Attachment>? lampAttachments = null)
    {
        cancellation.ThrowIfCancellationRequested();""",
    """        List<Attachment>? lampAttachments = null, bool allowTangents = false)
    {
        cancellation.ThrowIfCancellationRequested();""")

edit("ClassicStaticIm98.cs", """                    parts.Add(ReadPart(section.Body, memberName, ref packedGeometryBytes, meshBudget, cancellation));""",
    """                    parts.Add(ReadPart(section.Body, memberName, ref packedGeometryBytes, meshBudget, cancellation, allowTangents));""")

edit("ClassicStaticIm98.cs", """    private static Part ReadPart(ReadOnlyMemory<byte> part, string name, ref long packedBytes, int meshBudget, CancellationToken cancellation)""",
    """    private static Part ReadPart(ReadOnlyMemory<byte> part, string name, ref long packedBytes, int meshBudget,
        CancellationToken cancellation, bool allowTangents)""")

edit("ClassicStaticIm98.cs", """        var (vertices, indices) = ReadGeometry(geometry.Span, name, ref packedBytes, meshBudget, cancellation);
        return new(id, material, vertices, indices);
    }

    private static (float[] Vertices, uint[] Indices) ReadGeometry(ReadOnlySpan<byte> data, string name,
        ref long packedBytes, int meshBudget, CancellationToken cancellation)""",
    """        var (vertices, indices, tangents) = ReadGeometry(geometry.Span, name, ref packedBytes, meshBudget, cancellation, allowTangents);
        return new(id, material, vertices, indices) { Tangents = tangents };
    }

    private static (float[] Vertices, uint[] Indices, float[]? Tangents) ReadGeometry(ReadOnlySpan<byte> data, string name,
        ref long packedBytes, int meshBudget, CancellationToken cancellation, bool allowTangents)""")

edit("ClassicStaticIm98.cs", """        if (version == 201 && reader.Word() != 0) throw Invalid(name, "GEOM vertex tangents require their own receiver");""",
    """        uint tangentFlag = version == 201 ? reader.Word() : 0;
        if (tangentFlag != 0 && (!allowTangents || tangentFlag != 1))
            throw Invalid(name, "GEOM vertex tangents require their own receiver");""")

edit("ClassicStaticIm98.cs", """        if (vertexCount is 0 or > 65536 || indexCount == 0 || indexCount != triangleIndices ||
            vertexCount * 32L + indexCount * 2L + faceNormals * 12L != reader.Remaining)
            throw Invalid(name, "Inconsistent GEOM vertex, triangle or normal extent");

        packedBytes += vertexCount * 32L + indexCount * 4L + 16;""",
    """        long tangentBytes = tangentFlag * (long)vertexCount * 12;
        if (vertexCount is 0 or > 65536 || indexCount == 0 || indexCount != triangleIndices ||
            vertexCount * 32L + indexCount * 2L + faceNormals * 12L + tangentBytes != reader.Remaining)
            throw Invalid(name, "Inconsistent GEOM vertex, triangle, normal or tangent extent");

        packedBytes += vertexCount * 32L + indexCount * 4L + 16 + tangentBytes;""")

edit("ClassicStaticIm98.cs", """        // The host's TLCM bank renders per-vertex normals. The source face bank stays in the original IM member.
        return (vertices, indices);""",
    """        // The host's TLCM bank renders per-vertex normals. The source face bank stays in the original IM member.
        reader.Skip((int)(faceNormals * 12L));
        float[]? tangents = tangentBytes == 0 ? null : new float[vertexCount * 3];
        if (tangents is not null)
            for (int i = 0; i < tangents.Length; i += 3)
            {
                if ((i & 0x7fff) == 0) cancellation.ThrowIfCancellationRequested();
                float x = reader.Float(), y = reader.Float(), z = reader.Float();
                tangents[i] = x;
                tangents[i + 1] = z;
                tangents[i + 2] = -y;
            }
        return (vertices, indices, tangents);""")

edit("ClassicStaticIm98.cs", """        internal float FiniteFloat()
        {
            float value = BinaryPrimitives.ReadSingleLittleEndian(Take(4));""",
    """        internal void Skip(int count) => _ = Take(count);
        internal float Float() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));
        internal float FiniteFloat()
        {
            float value = Float();""")

edit("ClassicSourcePassiveVehicles98.cs", """using System.Text.Json;""",
    """using System.Text.Json;
using OpenTK.Mathematics;""")

edit("ClassicSourcePassiveVehicles98.cs", """        private readonly record struct MaterialKey(string Name, string Texture, float Red, float Green, float Blue, float Alpha, bool DoubleSided);""",
    """        private readonly record struct MaterialKey(string Name, string Texture, Vector4 Color, bool DoubleSided,
            string? SourceBindings, ClassicSourceSceneryMaterials98.VehicleFinish? Finish, string? NormalTexture);""")

edit("ClassicSourcePassiveVehicles98.cs", """            var preparedTextures = new HashSet<string>(StringComparer.Ordinal);
            long meshExtent = 16;""",
    """            var preparedTextures = new HashSet<string>(StringComparer.Ordinal);
            using var bumpBank = new MemoryStream();
            using var bumpWriter = new BinaryWriter(bumpBank);
            int remainingDropRows = 4 * MiB / 8;
            long meshExtent = 16;""")

edit("ClassicSourcePassiveVehicles98.cs", """            if (meshExtent > remainingBytes)
                throw new InvalidDataException("Classic vehicle geometry exceeds the remaining prepared package limit.");""",
    """            if (meshExtent + bumpBank.Length > remainingBytes)
                throw new InvalidDataException("Classic vehicle geometry exceeds the remaining prepared package limit.");""")

edit("ClassicSourcePassiveVehicles98.cs", """            var manifest = new
            {
                schema = "trainzlab-local-vehicle-preparation/2", kuid = Wire(key), name = owner.Name,
                massKg = PreparedElectricVehicle98.Number(bodyConfig, "mass"), enginespec = Wire(owner.Engine.Value),
                engineProvider = Wire(engine.Owner.Key), engineConfigSha256 = Hash(engine.Members["config.chump"]),
                origin = Text(owner.Config, "origin") ?? "", company = Text(owner.Config, "company") ?? "",
                description = Text(owner.Config, "description") ?? "", materials = materialRows, meshesSha256 = Hash(meshBank),
                bodyLevels = new[] { new { threshold = 0, source = bodyModel.Path, sourceMeshSha256 = bodyModel.Sha256, parts = bodyModel.Parts } },
                bogeys, frontCouplerM = front, rearCouplerM = rear, nativePlacement = PreparedFreshNativeStock98.Placement,
                sources = provenance,
            };""",
    """            var manifest = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["schema"] = "trainzlab-local-vehicle-preparation/2", ["kuid"] = Wire(key), ["name"] = owner.Name,
                ["massKg"] = PreparedElectricVehicle98.Number(bodyConfig, "mass"), ["enginespec"] = Wire(owner.Engine.Value),
                ["engineProvider"] = Wire(engine.Owner.Key), ["engineConfigSha256"] = Hash(engine.Members["config.chump"]),
                ["origin"] = Text(owner.Config, "origin") ?? "", ["company"] = Text(owner.Config, "company") ?? "",
                ["description"] = Text(owner.Config, "description") ?? "", ["materials"] = materialRows, ["meshesSha256"] = Hash(meshBank),
                ["bodyLevels"] = new[] { new { threshold = 0, source = bodyModel.Path, sourceMeshSha256 = bodyModel.Sha256, parts = bodyModel.Parts } },
                ["bogeys"] = bogeys, ["frontCouplerM"] = front, ["rearCouplerM"] = rear,
                ["nativePlacement"] = PreparedFreshNativeStock98.Placement, ["sources"] = provenance,
            };
            if (bumpBank.Length != 0)
            {
                byte[] tangents = bumpBank.ToArray();
                Add("bump_tangents.bin", tangents);
                manifest.Add("bumpTangentsSha256", Hash(tangents));
            }""")

edit("ClassicSourcePassiveVehicles98.cs", """                int budget = Math.Min(remainingBytes, ClassicStaticIm98.MaximumMemberBytes) - (int)meshExtent;
                var geometry = ClassicStaticIm98.ReadBounded(sourceMesh, path, budget, cancellation, frames);""",
    """                int budget = Math.Min(remainingBytes - (int)bumpBank.Length, ClassicStaticIm98.MaximumMemberBytes) - (int)meshExtent;
                var geometry = ClassicStaticIm98.ReadBounded(sourceMesh, path, budget, cancellation, frames, allowTangents: true);""")

edit("ClassicSourcePassiveVehicles98.cs", """                    meshExtent += 20 + Encoding.UTF8.GetByteCount(name) + 4L * (part.Vertices.Length + (long)part.Indices.Length);
                    if (meshExtent > Math.Min(remainingBytes, ClassicStaticIm98.MaximumMemberBytes) || meshes.Count >= ClassicStaticIm98.MaximumParts)
                        throw new InvalidDataException("Raw Classic vehicle exceeds the prepared geometry limits.");""",
    """                    var partRow = new Dictionary<string, object?>(StringComparer.Ordinal)
                    {
                        ["meshId"] = meshes.Count, ["mesh"] = name, ["parent"] = null, ["railyard"] = material.Terms,
                    };
                    if (material.NormalTexture is not null)
                    {
                        var bump = ClassicSourceVehicleTangents98.Prepare(part, name, remainingDropRows, cancellation);
                        part = bump.Geometry;
                        var tangents = part.Tangents!;
                        long tangentBytes = tangents.Length * 4L;
                        if (bumpBank.Length + tangentBytes > ClassicStaticIm98.MaximumMemberBytes ||
                            bumpBank.Length + tangentBytes + meshExtent > remainingBytes)
                            throw new InvalidDataException("Classic vehicle exceeds the prepared bump tangent limit.");
                        partRow.Add("bumpTangents", new { offset = (int)bumpBank.Length, count = tangents.Length / 3 });
                        if (bump.Dropped is not null)
                        {
                            remainingDropRows -= bump.Dropped.Length;
                            partRow.Add("sourceZeroAreaTriangles", bump.Dropped);
                        }
                        foreach (float tangent in tangents) bumpWriter.Write(tangent);
                    }
                    else if (part.Tangents is not null)
                        throw new InvalidDataException("Raw Classic vehicle tangents require a matching original normal map: " + name);
                    meshExtent += 20 + Encoding.UTF8.GetByteCount(name) + 4L * (part.Vertices.Length + (long)part.Indices.Length);
                    if (meshExtent + bumpBank.Length > remainingBytes || meshExtent > ClassicStaticIm98.MaximumMemberBytes ||
                        meshes.Count >= ClassicStaticIm98.MaximumParts)
                        throw new InvalidDataException("Raw Classic vehicle exceeds the prepared geometry limits.");""")

edit("ClassicSourcePassiveVehicles98.cs", """                    parts[i] = new { meshId = meshes.Count, mesh = name, parent = (string?)null, railyard = material.Terms };
                    var row = materials.Rows[material.MaterialIndex];
                    var color = row.BaseColor;
                    var materialKey = new MaterialKey(row.Name, row.Texture, color[0], color[1], color[2], color[3], row.DoubleSided);""",
    """                    parts[i] = partRow;
                    string? sourceKey = material.SourceBindings is null ? null : JsonSerializer.Serialize(material.SourceBindings);
                    var materialKey = new MaterialKey(material.Name, material.Texture, material.Color, material.DoubleSided,
                        sourceKey, material.Finish, material.NormalTexture);""")

edit("ClassicSourcePassiveVehicles98.cs", """                        materialRows.Add(new { id, name = row.Name, texture = row.Texture,
                            baseColor = color, doubleSided = row.DoubleSided });""",
    """                        var color = material.Color;
                        var row = new Dictionary<string, object>(StringComparer.Ordinal)
                        {
                            ["id"] = id, ["name"] = material.Name, ["texture"] = material.Texture,
                            ["baseColor"] = new[] { color.X, color.Y, color.Z, color.W }, ["doubleSided"] = material.DoubleSided,
                        };
                        if (material.SourceBindings is not null) row.Add("sourceBindings", material.SourceBindings);
                        if (material.Finish is not null) row.Add("finish", material.Finish.PortableRow());
                        if (material.NormalTexture is not null) row.Add("normalTexture", material.NormalTexture);
                        materialRows.Add(row);""")
