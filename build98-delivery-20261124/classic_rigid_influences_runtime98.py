"""Use the original rigid INFL binding for a proven Classic bogey partition."""

edit("ClassicStaticIm98.cs",
    '''        bool retainProgressive = false)
    {''',
    '''        bool retainProgressive = false, List<ReadOnlyMemory<byte>>? legacyInfluences = null)
    {''')

edit("ClassicStaticIm98.cs",
    '''                case "PMIN" when retainProgressive''',
    '''                case "INFL" when legacyInfluences is { Count: 0 } && !emptyInfluences98 && section.Body.Length > 8:
                    legacyInfluences.Add(section.Body);
                    emptyInfluences98 = true;
                    break;
                case "PMIN" when retainProgressive''')

edit("PreparedGarrattRearInfluences98.cs",
    '''        var chunk = InfluenceChunk(bytes);
        using var source = new MemoryStream(bytes, chunk.Offset, chunk.Length, writable: false);
        using var reader = new BinaryReader(source);
        var bones = new VehicleAnimationCatalogue.Bone[24];''',
    '''        var chunk = InfluenceChunk(bytes);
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
        return ReadBank(source, meshName, sha, animation, meshIds, meshes, clip, exactGarratt: false);
    }

    private static PreparedGarrattRearInfluences98 ReadBank(Stream source, string meshName, string sha, string animation,
        int[] meshIds, List<MeshData> meshes, NativeKinAnimation clip, bool exactGarratt)
    {
        using var reader = new BinaryReader(source);
        uint version = reader.ReadUInt32();
        int countBones = reader.ReadInt32();
        if (version != 100 || (exactGarratt ? countBones != 24 : countBones is < 1 or > 256))
            throw new InvalidDataException("Unexpected rigid bogey INFL version or bone count.");
        var bones = new VehicleAnimationCatalogue.Bone[countBones];''')

edit("PreparedGarrattRearInfluences98.cs",
    '''        if (reader.ReadUInt32() != 100 || reader.ReadInt32() != bones.Length)
            throw new InvalidDataException("Unexpected Garratt tender INFL version or bone count.");
''', '')

edit("PreparedGarrattRearInfluences98.cs",
    '''            // INFL stores its source rotation by columns.''',
    '''            if (!exactGarratt && (x != Vector3.UnitX || y != Vector3.UnitY || z != Vector3.UnitZ))
                throw new InvalidDataException("Classic rigid INFL rotation needs bone-local tangent projection.");
            // INFL stores its source rotation by columns.''')

edit("PreparedGarrattRearInfluences98.cs",
    '''        if (source.Position != source.Length || assigned != 6183 || bindings.Count(part => part is not null) != 34)
            throw new InvalidDataException("Garratt tender influence extent or coverage differs.");''',
    '''        if (source.Position != source.Length ||
            (exactGarratt ? assigned != 6183 || bindings.Count(part => part is not null) != 34 : assigned == 0))
            throw new InvalidDataException("Rigid bogey influence extent or coverage differs.");''')

edit("PreparedLocalVehicles98.cs",
    '''                bones.AddRange(rearInfluences.Bones);
            }
            skeletons.Add(modelKey,''',
    '''                bones.AddRange(rearInfluences.Bones);
            }
            else if (electric && clip is not null && bones.Count == 0)
            {
                byte[] original = PreparedElectricVehicle98.ReadMember(directory, row, sourceDirectory, meshName,
                    ClassicStaticIm98.MaximumMemberBytes);
                rearInfluences = PreparedGarrattRearInfluences98.ReadClassic(original, meshName, sha, modelKey,
                    sourceParts.Select(MeshId).ToArray(), meshes, clip);
                bones.AddRange(rearInfluences.Bones);
            }
            skeletons.Add(modelKey,''')
