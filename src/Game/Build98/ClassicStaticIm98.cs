using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

/// <summary>Reads rigid Classic indexed mesh geometry for the existing portable model bank.</summary>
internal static class ClassicStaticIm98
{
    internal const int MaximumMemberBytes = 64 * 1024 * 1024;
    internal const int MaximumParts = 4096;
    internal const int VertexWidth = 8;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private const RegexOptions SelectorOptions = RegexOptions.CultureInvariant | RegexOptions.IgnoreCase;
    private static readonly TimeSpan SelectorTimeout = TimeSpan.FromSeconds(1);
    private static readonly Regex SelectorHeader = new(@"\A\s*version\s+1\.0\b", SelectorOptions, SelectorTimeout);
    private static readonly Regex SelectorField = new(@"\G\s*(?<key>[a-zA-Z]+)\s*=\s*(?<value>[^\s;]+)\s*;", SelectorOptions, SelectorTimeout);
    private static readonly Regex SelectorMesh = new(@"\G\s*mesh\s*\(\s*""(?<threshold>[^""]+)""\s*\)\s*\{\s*name\s*=\s*""(?<name>[^""]+)""\s*;\s*\}\s*\z",
        SelectorOptions, SelectorTimeout);

    internal sealed record Part(uint ChunkId, ReadOnlyMemory<byte> Material, float[] Vertices, uint[] Indices)
    {
        internal float[]? Tangents { get; init; }
        internal string? Parent { get; init; }
        internal bool RigidInfluence { get; init; }
    }

    internal sealed record Attachment(string Name, float[] Orientation, float[] Position);

    internal static Part[] Read(ReadOnlyMemory<byte> original, string memberName, CancellationToken cancellation = default) =>
        ReadBounded(original, memberName, MaximumMemberBytes, cancellation);

    internal static Part[] Read(ReadOnlyMemory<byte> original, string memberName, CancellationToken cancellation,
        List<Attachment>? lampAttachments) => ReadBounded(original, memberName, MaximumMemberBytes, cancellation, lampAttachments);

    internal static Part[] ReadBounded(ReadOnlyMemory<byte> original, string memberName, int meshBudget, CancellationToken cancellation,
        List<Attachment>? lampAttachments = null, bool allowTangents = false, List<ClassicRigidImSkeleton98.Bone>? bones = null,
        bool retainProgressive = false, List<ReadOnlyMemory<byte>>? legacyInfluences = null, bool allowEmptyPrimitive = false, int attachmentLimit = 64,
        bool allowZeroAreaInvalidNormals = false)
    {
        cancellation.ThrowIfCancellationRequested();
        var header = original.Span;
        if (header.Length is < 8 or > MaximumMemberBytes || !header[..4].SequenceEqual("JIRF"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) != header.Length - 8)
            throw Invalid(memberName, "Invalid or oversized JIRF header or extent");
        var remaining = original[8..];
        if (remaining.Span.StartsWith("IDXM"u8)) remaining = remaining[4..];

        var parts = new List<Part>();
        bool infoRead = false, lampsRead = false, emptyInfluences98 = false, rigidInfo = false;
        long packedGeometryBytes = 0;
        while (!remaining.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            var section = TakeSection(ref remaining, memberName);
            switch (section.Tag)
            {
                case "INFO" when !infoRead:
                    rigidInfo = ReadInfo(section.Body.Span, memberName, legacyInfluences is not null);
                    infoRead = true;
                    break;
                case "CHNK" when parts.Count < MaximumParts:
                    parts.Add(ReadPart(section.Body, memberName, ref packedGeometryBytes, meshBudget, cancellation,
                        allowTangents, bones is not null, legacyInfluences is not null, allowEmptyPrimitive, allowZeroAreaInvalidNormals));
                    break;
                case "ATCH" when lampAttachments is not null && !lampsRead:
                    ReadLampAttachments(section.Body.Span, memberName, lampAttachments, attachmentLimit);
                    lampsRead = true;
                    break;
                case "SKEL" when bones is { Count: 0 }:
                    ClassicRigidImSkeleton98.Read(section.Body, memberName, bones);
                    break;
                // Claude, 2 Dec 2026: an empty influence table (INFL version 100, count 0) loads nothing in the original
                // (TrainzIndexedMeshDefinition::LoadChunk_INFL_SKEL, native 0x2b3b1c). Most original built-in meshes have one.
                case "INFL" when !emptyInfluences98 && section.Body.Length == 8 &&
                    BinaryPrimitives.ReadUInt64LittleEndian(section.Body.Span) == 100:
                    emptyInfluences98 = true;
                    break;
                case "INFL" when legacyInfluences is { Count: 0 } && !emptyInfluences98 && section.Body.Length > 8:
                    legacyInfluences.Add(section.Body);
                    emptyInfluences98 = true;
                    break;
                case "PMIN" when retainProgressive && remaining.IsEmpty && header[8..].StartsWith("IDXM"u8) &&
                    memberName.EndsWith(".pm", StringComparison.OrdinalIgnoreCase):
                    ClassicProgressiveMesh98.ValidateBank(section.Body.Span, memberName, cancellation);
                    break;
                case "SKEL": case "INFL": case "ATCH":
                    throw Invalid(memberName, $"{section.Tag} requires a separate attachment or skeletal receiver");
                default:
                    throw Invalid(memberName, $"Unexpected or repeated IM section {section.Tag}");
            }
        }
        if (legacyInfluences is not null && rigidInfo != (legacyInfluences.Count == 1))
            throw Invalid(memberName, "INFO rigid declaration and INFL bank disagree");
        if (allowEmptyPrimitive && parts.Any(part => part.Indices.Length == 0))
            OmitEmptyPrimitives(parts, memberName, cancellation);
        if (parts.Count == 0) throw Invalid(memberName, "No drawable IM parts");
        return parts.ToArray();
    }

    private static void OmitEmptyPrimitives(List<Part> parts, string name, CancellationToken cancellation)
    {
        Vector3 min = new(float.PositiveInfinity);
        Vector3 max = new(float.NegativeInfinity);
        foreach (var part in parts.Where(part => part.Indices.Length != 0))
        {
            cancellation.ThrowIfCancellationRequested();
            for (int i = 0; i < part.Vertices.Length; i += VertexWidth)
            {
                Vector3 p = new(part.Vertices[i], part.Vertices[i + 1], part.Vertices[i + 2]);
                min = Vector3.ComponentMin(min, p);
                max = Vector3.ComponentMax(max, p);
            }
        }

        if (float.IsPositiveInfinity(min.X)) throw Invalid(name, "No drawable IM parts");
        foreach (var part in parts.Where(part => part.Indices.Length == 0))
        {
            cancellation.ThrowIfCancellationRequested();
            for (int i = 0; i < part.Vertices.Length; i += VertexWidth)
                if (part.Vertices[i] < min.X || part.Vertices[i] > max.X ||
                    part.Vertices[i + 1] < min.Y || part.Vertices[i + 1] > max.Y ||
                    part.Vertices[i + 2] < min.Z || part.Vertices[i + 2] > max.Z)
                    throw Invalid(name, "Empty GEOM section changes the drawable mesh bounds");
        }
        // Keep the source IM. The original indexed draw submits zero indices for these sections.
        parts.RemoveAll(part => part.Indices.Length == 0);
    }

    private static Part ReadPart(ReadOnlyMemory<byte> part, string name, ref long packedBytes, int meshBudget,
        CancellationToken cancellation, bool allowTangents, bool allowParent, bool allowRigidInfluences,
        bool allowEmptyPrimitive, bool allowZeroAreaInvalidNormals)
    {
        var header = part.Span;
        if (header.Length < 8) throw Invalid(name, "Truncated CHNK header");
        uint version = BinaryPrimitives.ReadUInt32LittleEndian(header);
        if (version != 1 && version is not (100 or 101))
            throw Invalid(name, $"Unsupported CHNK version {version}");
        uint id = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
        ReadOnlyMemory<byte> material = default, geometry = default, neighbors = default;
        var remaining = part[8..];
        while (!remaining.IsEmpty)
        {
            var section = TakeSection(ref remaining, name);
            switch (section.Tag)
            {
                case "MATL" when material.IsEmpty && !section.Body.IsEmpty: material = section.Body; break;
                case "GEOM" when geometry.IsEmpty && !section.Body.IsEmpty: geometry = section.Body; break;
                case "NINF" when !material.IsEmpty && !geometry.IsEmpty && remaining.IsEmpty && !section.Body.IsEmpty:
                    neighbors = section.Body;
                    break;
                default: throw Invalid(name, $"Unexpected or repeated CHNK section {section.Tag}");
            }
        }
        if (material.IsEmpty || geometry.IsEmpty) throw Invalid(name, "CHNK requires one MATL and one GEOM section");
        var (vertices, indices, tangents, parent, rigidInfluence) = ReadGeometry(geometry.Span, name, ref packedBytes,
            meshBudget, cancellation, allowTangents, allowParent, allowRigidInfluences, allowEmptyPrimitive, allowZeroAreaInvalidNormals);
        if (indices.Length == 0)
            ClassicSourceSceneryMaterials98.RequireEmptyPrimitiveMaterial(material.Span, name);
        if (!neighbors.IsEmpty) CheckNeighborTable(neighbors.Span, indices.Length, name);
        return new(id, material, vertices, indices) { Tangents = tangents, Parent = parent, RigidInfluence = rigidInfluence };
    }

    private static void CheckNeighborTable(ReadOnlySpan<byte> data, int cornerCount, string name)
    {
        if (data.Length != 4 + cornerCount * 4L || BinaryPrimitives.ReadUInt32LittleEndian(data) != 100)
            throw Invalid(name, "Invalid NINF version or triangle neighbor extent");
        // Original mesh-instance neighbor accessors (native 0x2c078c and 0x2c07fc)
        // return the same no-reference result for an absent table and a 0xffffffff entry.
        if (data[4..].IndexOfAnyExcept(byte.MaxValue) >= 0)
            throw Invalid(name, "Populated NINF triangle neighbors require their own receiver");
    }

    private static (float[] Vertices, uint[] Indices, float[]? Tangents, string? Parent, bool RigidInfluence) ReadGeometry(
        ReadOnlySpan<byte> data, string name, ref long packedBytes, int meshBudget, CancellationToken cancellation,
        bool allowTangents, bool allowParent, bool allowRigidInfluences, bool allowEmptyPrimitive, bool allowZeroAreaInvalidNormals)
    {
        var reader = new Words(data, name);
        uint version = reader.Word();
        if (version == 104) throw Invalid(name, "GEOM vertex colors require their own receiver");
        if (version is not (100 or 101 or 102 or 103 or 200 or 201))
            throw Invalid(name, $"Unsupported GEOM version {version}");
        // Claude, 2 Dec 2026: the original GEOM loader (TrainzIndexedMeshDefinition::LoadChunk_GEOM, native 0x2b675c)
        // selects the primitive from flags & 0x1f; 0 and 4 are triangle lists. All original built-in meshes use 4.
        uint flags = reader.Word();
        if ((flags & 0x1f) is not (0 or 4)) throw Invalid(name, "Unsupported GEOM flags");
        uint tangentFlag = version == 201 ? reader.Word() : 0;
        if (tangentFlag != 0 && (!allowTangents || tangentFlag != 1))
            throw Invalid(name, "GEOM vertex tangents require their own receiver");
        _ = reader.FiniteFloat(); // Authored area is source metadata, with the same render bounds as the host geometry.
        uint vertexCount = reader.Word();
        uint triangles = reader.Word();
        long triangleIndices = 3L * triangles;
        long indexCount = version == 100 ? triangleIndices : reader.Word();
        uint faceNormals = version == 100 ? vertexCount : reader.Word();
        if (version == 103 && reader.Word() != 1) throw Invalid(name, "Only one GEOM texture-coordinate bank is supported");
        uint influenceCount = version >= 102 ? reader.Word() : 0;
        if (influenceCount != 0 && (!allowRigidInfluences || influenceCount != 1))
            throw Invalid(name, "GEOM vertex influences require their own receiver");
        string? parent = null;
        uint parentBytes = version >= 200 ? reader.Word() : 0;
        if (parentBytes != 0)
        {
            if (!allowParent || parentBytes is < 2 or > 256)
                throw Invalid(name, "GEOM parent requires its own rigid or skeletal hierarchy receiver");
            parent = ClassicRigidImSkeleton98.Name(reader.Take((int)parentBytes), name);
        }
        long tangentBytes = tangentFlag * (long)vertexCount * 12;
        bool emptyPrimitive = allowEmptyPrimitive && version == 200 && flags == 4 && triangles == 0 &&
            indexCount == 0 && faceNormals == 0 && influenceCount == 0 && parentBytes == 0;
        if (vertexCount is 0 or > 65536 || (indexCount == 0 && !emptyPrimitive) || indexCount != triangleIndices ||
            vertexCount * 32L + indexCount * 2L + faceNormals * 12L + tangentBytes != reader.Remaining)
            throw Invalid(name, "Inconsistent GEOM vertex, triangle, normal or tangent extent");

        packedBytes += vertexCount * 32L + indexCount * 4L + 16 + tangentBytes;
        if (packedBytes > meshBudget) throw Invalid(name, "Prepared mesh bank exceeds the portable member limit");
        var vertices = new float[vertexCount * VertexWidth];
        var indices = new uint[indexCount];
        for (int i = 0; i < vertices.Length; i += VertexWidth)
        {
            if ((i & 0x7fff) == 0) cancellation.ThrowIfCancellationRequested();
            float x = reader.FiniteFloat(), y = reader.FiniteFloat(), z = reader.FiniteFloat();
            vertices[i] = x;
            vertices[i + 1] = z;
            vertices[i + 2] = -y;
            vertices[i + 6] = reader.FiniteFloat();
            vertices[i + 7] = reader.FiniteFloat();
        }
        if (emptyPrimitive)
        {
            // An empty primitive has no referenced normals. Only its positions can affect the drawn bank's bounds.
            reader.Skip((int)vertexCount * 12);
            return (vertices, indices, null, null, false);
        }
        for (int i = 0; i < indices.Length; i++)
        {
            if ((i & 0x7fff) == 0) cancellation.ThrowIfCancellationRequested();
            ushort index = reader.Index();
            if (index >= vertexCount) throw Invalid(name, "GEOM index out of range");
            indices[i] = index;
        }
        List<int>? invalidNormals = null;
        for (int i = 0; i < vertices.Length; i += VertexWidth)
        {
            if ((i & 0x7fff) == 0) cancellation.ThrowIfCancellationRequested();
            float x = reader.Float(), y = reader.Float(), z = reader.Float();
            if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(z))
            {
                if (!allowZeroAreaInvalidNormals || tangentBytes != 0 || influenceCount != 0 ||
                    !float.IsNaN(x) || !float.IsNaN(y) || !float.IsNaN(z))
                    throw Invalid(name, "Nonfinite IM number");
                (invalidNormals ??= []).Add(i / VertexWidth);
            }
            vertices[i + 3] = x;
            vertices[i + 4] = z;
            vertices[i + 5] = -y;
        }
        // The host's TLCM bank renders per-vertex normals. The source face bank stays in the original IM member.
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
        if (invalidNormals is not null)
            (vertices, indices) = OmitZeroAreaInvalidNormals(name, vertices, indices, invalidNormals);
        return (vertices, indices, tangents, parent, influenceCount == 1);
    }

    private static (float[] Vertices, uint[] Indices) OmitZeroAreaInvalidNormals(string name, float[] vertices,
        uint[] indices, List<int> invalidNormals)
    {
        var omitted = new HashSet<uint>(invalidNormals.Select(index => (uint)index));
        var keptIndices = new List<uint>(indices.Length);
        for (int index = 0; index < indices.Length; index += 3)
        {
            uint a = indices[index], b = indices[index + 1], c = indices[index + 2];
            if (!omitted.Contains(a) && !omitted.Contains(b) && !omitted.Contains(c))
            {
                keptIndices.Add(a);
                keptIndices.Add(b);
                keptIndices.Add(c);
                continue;
            }
            int ia = (int)a * VertexWidth, ib = (int)b * VertexWidth, ic = (int)c * VertexWidth;
            double ux = (double)vertices[ib] - vertices[ia], vx = (double)vertices[ic] - vertices[ia];
            double uy = (double)vertices[ib + 1] - vertices[ia + 1], vy = (double)vertices[ic + 1] - vertices[ia + 1];
            double uz = (double)vertices[ib + 2] - vertices[ia + 2], vz = (double)vertices[ic + 2] - vertices[ia + 2];
            if (uy * vz != uz * vy || uz * vx != ux * vz || ux * vy != uy * vx)
                throw Invalid(name, "Nonfinite normals on a drawable IM triangle");
        }
        if (keptIndices.Count == 0)
            throw Invalid(name, "Nonfinite normals on an empty IM part");
        var remap = new uint[vertices.Length / VertexWidth];
        var keptVertices = new float[vertices.Length - invalidNormals.Count * VertexWidth];
        var minimum = new float[] { float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity };
        var maximum = new float[] { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
        int cursor = 0;
        for (uint vertex = 0; vertex < remap.Length; ++vertex)
        {
            if (omitted.Contains(vertex)) continue;
            int start = (int)vertex * VertexWidth;
            remap[vertex] = (uint)(cursor / VertexWidth);
            vertices.AsSpan(start, VertexWidth).CopyTo(keptVertices.AsSpan(cursor));
            for (int axis = 0; axis < 3; ++axis)
            {
                minimum[axis] = MathF.Min(minimum[axis], vertices[start + axis]);
                maximum[axis] = MathF.Max(maximum[axis], vertices[start + axis]);
            }
            cursor += VertexWidth;
        }
        foreach (int vertex in invalidNormals)
            for (int axis = 0; axis < 3; ++axis)
                if (vertices[vertex * VertexWidth + axis] < minimum[axis] ||
                    vertices[vertex * VertexWidth + axis] > maximum[axis])
                    throw Invalid(name, "Nonfinite normals change the drawable IM bounds");
        // The source remains byte-exact in the add-on. A collinear indexed primitive produces no fragments.
        return (keptVertices, keptIndices.Select(index => remap[index]).ToArray());
    }

    private static void ReadLampAttachments(ReadOnlySpan<byte> data, string name, List<Attachment> target, int limit)
    {
        var reader = new Words(data, name);
        uint version = reader.Word(), count = reader.Word();
        if (version != 100 || count > limit - target.Count)
            throw Invalid(name, "Unsupported signal lamp ATCH version or count");
        for (int i = 0; i < count; i++)
        {
            string point = reader.AttachmentName();
            var orientation = new float[9];
            for (int j = 0; j < orientation.Length; j++) orientation[j] = reader.FiniteFloat();
            float x = reader.FiniteFloat(), y = reader.FiniteFloat(), z = reader.FiniteFloat();
            if (!float.IsFinite(x * x + y * y + z * z))
                throw Invalid(name, "Invalid signal lamp position");
            target.Add(new(point, orientation, [x, z, -y]));
        }
        if (reader.Remaining != 0) throw Invalid(name, "Unexpected trailing signal lamp ATCH bytes");
    }

    private static bool ReadInfo(ReadOnlySpan<byte> data, string name, bool allowRigidInfluences)
    {
        var reader = new Words(data, name);
        uint version = reader.Word();
        if (version is < 100 or > 104) throw Invalid(name, $"Unsupported INFO version {version}");
        for (int i = 0; i < 7; i++) _ = reader.FiniteFloat(); // Source placement metadata, as in the host parser.
        _ = reader.Word();
        bool rigidInfluences = false;
        if (version >= 102)
        {
            uint first = reader.Word(), second = reader.Word();
            // ANG1 LoadChunk_INFO copies these two declarations separately to +0x50 and +0x54.
            rigidInfluences = allowRigidInfluences && first == 1 && second == 1;
            if (!rigidInfluences && (first != 0 || second != 0))
                throw Invalid(name, "INFO declares skeletal influences");
        }
        if (version == 104)
            for (int i = 0; i < 6; i++) _ = reader.FiniteFloat();
        if (reader.Remaining != 0) throw Invalid(name, "Unsupported trailing INFO fields");
        return rigidInfluences;
    }

    private static (string Tag, ReadOnlyMemory<byte> Body) TakeSection(ref ReadOnlyMemory<byte> remaining, string name)
    {
        var header = remaining.Span;
        if (header.Length < 8) throw Invalid(name, "Truncated IM section header");
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(header[4..]);
        if (length > header.Length - 8) throw Invalid(name, "IM section exceeds its containing extent");
        string tag = Encoding.ASCII.GetString(header[..4]);
        var body = remaining.Slice(8, (int)length);
        remaining = remaining[(8 + (int)length)..];
        return (tag, body);
    }

    internal static bool IsRigidSelectorReference(string reference) =>
        reference.EndsWith(".lm", StringComparison.OrdinalIgnoreCase) ||
        reference.EndsWith(".lm.txt", StringComparison.OrdinalIgnoreCase);

    internal static string ResolveMember(Dictionary<string, byte[]> files, string reference, string kind)
    {
        if (kind == "scenery" && IsRigidSelectorReference(reference))
            return ResolveRigidSelector(files, reference);
        if (files.ContainsKey(reference) && (reference.EndsWith(".im", StringComparison.OrdinalIgnoreCase) ||
            reference.EndsWith(".pm", StringComparison.OrdinalIgnoreCase)))
            return reference;
        string leaf = reference[(reference.LastIndexOf('/') + 1)..];
        string[] patterns = [reference + ".im", reference + ".pm",
            reference + "/" + leaf + ".im", reference + "/" + leaf + ".pm"];
        string[] matches = patterns.Where(files.ContainsKey).ToArray();
        if (matches.Length != 1)
            throw new InvalidDataException($"Expected one authored Classic {kind} IM/PM mesh at {reference}");
        return matches[0];
    }

    private static string ResolveRigidSelector(Dictionary<string, byte[]> files, string reference)
    {
        string member = files.ContainsKey(reference) || reference.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)
            ? reference : reference + ".txt";
        if (!files.TryGetValue(member, out var bytes) || bytes.Length is 0 or > 64 * 1024)
            throw Invalid(reference, "Missing or oversized scenery LM selector");

        string text;
        try { text = StrictUtf8.GetString(bytes).TrimStart('\ufeff'); }
        catch (DecoderFallbackException error) { throw new InvalidDataException("Invalid scenery LM encoding: " + member, error); }
        var header = SelectorHeader.Match(text);
        if (!header.Success)
            throw Invalid(member, "Unsupported scenery LM selector version");

        int cursor = header.Length;
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        while (SelectorField.Match(text, cursor) is { Success: true } field)
        {
            if (!fields.TryAdd(field.Groups["key"].Value, field.Groups["value"].Value))
                throw Invalid(member, "Repeated scenery LM selector field");
            cursor += field.Length;
        }

        // ANG1 0x2d83bc defaults renderCutOff to zero. The single terminal level has no
        // branch changes. Its attachment cutoff is safe only for the attachment-free leaf checked by RawScenery.
        if (fields.Keys.Any(key => key.ToLowerInvariant() is not
                ("offset" or "multiplier" or "calcpoint" or "animationcutoff" or "rendercutoff" or "attachmentcutoff")) ||
            !fields.GetValueOrDefault("calcPoint", "center").Equals("center", StringComparison.OrdinalIgnoreCase) ||
            Number("offset", 0) is < 0 or >= 1 || Number("multiplier", 1) <= 0 ||
            Number("animationCutOff", 0) != 0 || Number("renderCutOff", 0) != 0 ||
            Number("attachmentCutOff", 0) is < 0 or > 1 || SelectorMesh.Match(text, cursor) is not { Success: true } mesh ||
            ParseNumber(mesh.Groups["threshold"].Value) != 1)
            throw Invalid(member, "Scenery LM selector requires one terminal rigid mesh with zero render and animation cutoffs");

        string parent = member.Contains('/') ? member[..member.LastIndexOf('/')] : "";
        string leaf = ClassicSourceGroundTextures98.ResolveRelative(mesh.Groups["name"].Value, parent);
        if (!leaf.EndsWith(".im", StringComparison.OrdinalIgnoreCase) || !files.ContainsKey(leaf))
            throw Invalid(member, "Missing scenery LM selector IM leaf: " + leaf);
        return leaf;

        float Number(string field, float fallback) =>
            fields.TryGetValue(field, out var value) ? ParseNumber(value) : fallback;

        float ParseNumber(string value) =>
            float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number)
                ? number : throw Invalid(member, "Nonfinite or malformed scenery LM selector number");
    }

    internal static byte[] Pack(IReadOnlyList<(Part Geometry, int MaterialIndex, string Name)> parts)
    {
        const string bank = "meshes.bin";
        if (parts.Count is 0 or > MaximumParts) throw Invalid(bank, "Invalid portable mesh count");
        long size = 16;
        var names = new byte[parts.Count][];
        for (int i = 0; i < parts.Count; i++)
        {
            var (geometry, materialIndex, label) = parts[i];
            if (materialIndex < 0 || string.IsNullOrWhiteSpace(label) || label.Contains('\0') || label.Length > 1024)
                throw Invalid(bank, "Invalid portable mesh material or name");
            names[i] = StrictUtf8.GetBytes(label);
            size += 20 + names[i].Length + 4L * (geometry.Vertices.Length + (long)geometry.Indices.Length);
            if (size > MaximumMemberBytes) throw Invalid(bank, "Prepared mesh bank exceeds the portable member limit");
        }
        using var stream = new MemoryStream((int)size);
        using var writer = new BinaryWriter(stream, StrictUtf8, leaveOpen: true);
        writer.Write("TLCM"u8);
        writer.Write(1);
        writer.Write(parts.Count);
        for (int i = 0; i < parts.Count; i++)
        {
            var (geometry, materialIndex, _) = parts[i];
            writer.Write(geometry.Vertices.Length / VertexWidth);
            writer.Write(geometry.Indices.Length);
            writer.Write(materialIndex);
            foreach (float value in geometry.Vertices) writer.Write(value);
            foreach (uint index in geometry.Indices) writer.Write(index);
            writer.Write(i);
        }
        writer.Write(names.Length);
        foreach (byte[] label in names)
        {
            writer.Write(label.Length);
            writer.Write(label);
        }
        return stream.ToArray();
    }

    private static InvalidDataException Invalid(string name, string reason) => new($"Classic IM {name}: {reason}.");

    private ref struct Words(ReadOnlySpan<byte> data, string name)
    {
        private ReadOnlySpan<byte> rest = data;
        internal readonly int Remaining => rest.Length;
        internal uint Word() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
        internal ushort Index() => BinaryPrimitives.ReadUInt16LittleEndian(Take(2));
        internal void Skip(int count) => _ = Take(count);
        internal float Float() => BinaryPrimitives.ReadSingleLittleEndian(Take(4));
        internal float FiniteFloat()
        {
            float value = Float();
            if (!float.IsFinite(value)) throw Invalid(name, "Nonfinite IM number");
            return value;
        }
        internal string AttachmentName()
        {
            uint length = Word();
            if (length is < 2 or > 64) throw Invalid(name, "Invalid ATCH name extent");
            // The original ATCH reader (ANG1 native 0x2afc38) reads a
            // counted string. An aligned name may occupy the entire field.
            var raw = Take((int)length);
            int end = raw.IndexOf((byte)0);
            if (end < 0) end = raw.Length;
            else if (end == 0 || raw[end..].IndexOfAnyExcept((byte)0) >= 0)
                throw Invalid(name, "Invalid ATCH name padding");
            return StrictUtf8.GetString(raw[..end]);
        }

        internal ReadOnlySpan<byte> Take(int count)
        {
            if (count > rest.Length) throw Invalid(name, "Truncated IM section data");
            var value = rest[..count];
            rest = rest[count..];
            return value;
        }
    }
}
