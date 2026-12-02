"""Join the original INFO and GEOM declarations to the bounded Classic rigid INFL receiver."""

edit("ClassicStaticIm98.cs",
    '''        bool infoRead = false, lampsRead = false, emptyInfluences98 = false;''',
    '''        bool infoRead = false, lampsRead = false, emptyInfluences98 = false, rigidInfo = false;''')

edit("ClassicStaticIm98.cs",
    '''                    ReadInfo(section.Body.Span, memberName);''',
    '''                    rigidInfo = ReadInfo(section.Body.Span, memberName, legacyInfluences is not null);''')

edit("ClassicStaticIm98.cs",
    '''        if (parts.Count == 0) throw Invalid(memberName, "No drawable IM parts");''',
    '''        if (legacyInfluences is not null && rigidInfo != (legacyInfluences.Count == 1))
            throw Invalid(memberName, "INFO rigid declaration and INFL bank disagree");
        if (parts.Count == 0) throw Invalid(memberName, "No drawable IM parts");''')

edit("ClassicStaticIm98.cs",
    '''    private static void ReadInfo(ReadOnlySpan<byte> data, string name)''',
    '''    private static bool ReadInfo(ReadOnlySpan<byte> data, string name, bool allowRigidInfluences)''')

edit("ClassicStaticIm98.cs",
    '''        if (version >= 102)
        {
            if (reader.Word() != 0 || reader.Word() != 0)
                throw Invalid(name, "INFO declares skeletal influences");
        }
        if (version == 104)
            for (int i = 0; i < 6; i++) _ = reader.FiniteFloat();
        if (reader.Remaining != 0) throw Invalid(name, "Unsupported trailing INFO fields");''',
    '''        bool rigidInfluences = false;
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
        return rigidInfluences;''')

edit("ClassicStaticIm98.cs",
    '''        internal string? Parent { get; init; }''',
    '''        internal string? Parent { get; init; }
        internal bool RigidInfluence { get; init; }''')

edit("ClassicStaticIm98.cs",
    '''                    parts.Add(ReadPart(section.Body, memberName, ref packedGeometryBytes, meshBudget, cancellation, allowTangents, bones is not null));''',
    '''                    parts.Add(ReadPart(section.Body, memberName, ref packedGeometryBytes, meshBudget, cancellation,
                        allowTangents, bones is not null, legacyInfluences is not null));''')

edit("ClassicStaticIm98.cs",
    '''        CancellationToken cancellation, bool allowTangents, bool allowParent)''',
    '''        CancellationToken cancellation, bool allowTangents, bool allowParent, bool allowRigidInfluences)''')

edit("ClassicStaticIm98.cs",
    '''        var (vertices, indices, tangents, parent) = ReadGeometry(geometry.Span, name, ref packedBytes, meshBudget, cancellation, allowTangents, allowParent);
        if (!neighbors.IsEmpty) CheckNeighborTable(neighbors.Span, indices.Length, name);
        return new(id, material, vertices, indices) { Tangents = tangents, Parent = parent };''',
    '''        var (vertices, indices, tangents, parent, rigidInfluence) = ReadGeometry(geometry.Span, name, ref packedBytes,
            meshBudget, cancellation, allowTangents, allowParent, allowRigidInfluences);
        if (!neighbors.IsEmpty) CheckNeighborTable(neighbors.Span, indices.Length, name);
        return new(id, material, vertices, indices) { Tangents = tangents, Parent = parent, RigidInfluence = rigidInfluence };''')

edit("ClassicStaticIm98.cs",
    '''    private static (float[] Vertices, uint[] Indices, float[]? Tangents, string? Parent) ReadGeometry(ReadOnlySpan<byte> data, string name,
        ref long packedBytes, int meshBudget, CancellationToken cancellation, bool allowTangents, bool allowParent)''',
    '''    private static (float[] Vertices, uint[] Indices, float[]? Tangents, string? Parent, bool RigidInfluence) ReadGeometry(
        ReadOnlySpan<byte> data, string name, ref long packedBytes, int meshBudget, CancellationToken cancellation,
        bool allowTangents, bool allowParent, bool allowRigidInfluences)''')

edit("ClassicStaticIm98.cs",
    '''        if (version >= 102 && reader.Word() != 0) throw Invalid(name, "GEOM vertex influences require their own receiver");''',
    '''        uint influenceCount = version >= 102 ? reader.Word() : 0;
        if (influenceCount != 0 && (!allowRigidInfluences || influenceCount != 1))
            throw Invalid(name, "GEOM vertex influences require their own receiver");''')

edit("ClassicStaticIm98.cs",
    '''        return (vertices, indices, tangents, parent);''',
    '''        return (vertices, indices, tangents, parent, influenceCount == 1);''')

edit("PreparedGarrattRearInfluences98.cs",
    '''        return ReadBank(source, meshName, sha, animation, meshIds, meshes, clip, exactGarratt: false);''',
    '''        var binding = ReadBank(source, meshName, sha, animation, meshIds, meshes, clip, exactGarratt: false);
        for (int i = 0; i < parts.Length; i++)
            if (parts[i].RigidInfluence != (binding.Parts[i] is not null))
                throw new InvalidDataException("Classic GEOM rigid declaration and INFL owner disagree.");
        return binding;''')

