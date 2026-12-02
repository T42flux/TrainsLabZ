"""Supplier edits added with wq.py."""

edit('ClassicSourceVehicleMaterials98.cs', r'''    private static (string Name, string Type) ReadName(ref MaterialReader reader)
    {
        if (reader.UInt() != 102) throw reader.Invalid("unsupported MATL version");
        string name = reader.Text();
        int typeAt = name.LastIndexOf("m.", StringComparison.OrdinalIgnoreCase);
        return (name, (typeAt < 0 ? name : name[(typeAt + 2)..]).ToLowerInvariant());
    }

    private static MaterialTerms ReadTerms(ref MaterialReader reader)''',
    r'''    private static (string Name, string Type, uint Version) ReadName(ref MaterialReader reader)
    {
        uint version = reader.UInt();
        if (version is not (102 or 103)) throw reader.Invalid("unsupported MATL version");
        string name = reader.Text();
        int typeAt = name.LastIndexOf("m.", StringComparison.OrdinalIgnoreCase);
        return (name, (typeAt < 0 ? name : name[(typeAt + 2)..]).ToLowerInvariant(), version);
    }

    private static MaterialTerms ReadTerms(ref MaterialReader reader, uint version)''')

edit('ClassicSourceVehicleMaterials98.cs', r'''        if (sided > 1 || opacity is < 0 or > 1 || shininess < 0)
            throw reader.Invalid("invalid MATL sidedness, opacity or shininess");
        return new(sided, opacity, ambient, diffuse, specular, emissive, shininess, reader.UInt());''',
    r'''        if (sided > 1 || opacity is < 0 or > 1 || (version == 102 && shininess < 0))
            throw reader.Invalid("invalid MATL sidedness, opacity or shininess");
        if (version == 103)
        {
            // ANG1 LoadChunk_MATL (0x2c0dc8) scales emissive RGB and floors specular power.
            emissive *= 0.5f;
            shininess = MathF.Max(shininess, 10f);
        }
        return new(sided, opacity, ambient, diffuse, specular, emissive, shininess, reader.UInt());''')

edit('ClassicSourceVehicleMaterials98.cs', r'''        var (name, kind) = ReadName(ref reader);''',
    r'''        var (name, kind, version) = ReadName(ref reader);''')

edit('ClassicSourceVehicleMaterials98.cs', r'''        var terms = ReadTerms(ref reader);''',
    r'''        var terms = ReadTerms(ref reader, version);''')

edit('ClassicSourceSceneryMaterials98.cs', r'''        var (name, materialType) = ReadName(ref input);''',
    r'''        var (name, materialType, version) = ReadName(ref input);''')

edit('ClassicSourceSceneryMaterials98.cs', r'''        var terms = ReadTerms(ref input);''',
    r'''        var terms = ReadTerms(ref input, version);''')

edit('ClassicSourceSceneryMaterials98.cs', r'''        var lighting = new ClassicSceneryLighting98(ambient, specular, emissive, shininess);
        ClassicSceneryLighting98? authoredLighting = lighting.IsDefault(diffuse) ? null : lighting;''',
    r'''        var lighting = new ClassicSceneryLighting98(ambient, specular, emissive, shininess);
        // With zero specular RGB, v103's specular power cannot affect a diffuse-only renderer.
        var diffuseLighting = version == 103 && !allowLighting && specular == Vector3.Zero
            ? lighting with { Shininess = 0f } : lighting;
        ClassicSceneryLighting98? authoredLighting = diffuseLighting.IsDefault(diffuse) ? null : lighting;''')
