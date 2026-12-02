"""Bind native legacy spline parts and their material roles to the prepared spline schema."""

add("ClassicSourceSplineGeometry98.cs")

reader = "ClassicStaticIm98.cs"
edit(reader, '''    private const int MaximumMemberBytes = 64 * 1024 * 1024;
    private const int MaximumParts = 4096;
    private const int VertexWidth = 8;''', '''    internal const int MaximumMemberBytes = 64 * 1024 * 1024;
    internal const int MaximumParts = 4096;
    internal const int VertexWidth = 8;''')

edit(reader, '''    internal static Part[] Read(ReadOnlyMemory<byte> original, string memberName, CancellationToken cancellation = default)
    {''', '''    internal static Part[] Read(ReadOnlyMemory<byte> original, string memberName, CancellationToken cancellation = default) =>
        ReadBounded(original, memberName, MaximumMemberBytes, cancellation);

    internal static Part[] ReadBounded(ReadOnlyMemory<byte> original, string memberName, int meshBudget, CancellationToken cancellation)
    {''')

edit(reader, 'parts.Add(ReadPart(section.Body, memberName, ref packedGeometryBytes, cancellation));',
     'parts.Add(ReadPart(section.Body, memberName, ref packedGeometryBytes, meshBudget, cancellation));')
edit(reader, '''    private static Part ReadPart(ReadOnlyMemory<byte> part, string name, ref long packedBytes, CancellationToken cancellation)''',
     '''    private static Part ReadPart(ReadOnlyMemory<byte> part, string name, ref long packedBytes, int meshBudget, CancellationToken cancellation)''')
edit(reader, 'ReadGeometry(geometry.Span, name, ref packedBytes, cancellation);',
     'ReadGeometry(geometry.Span, name, ref packedBytes, meshBudget, cancellation);')
edit(reader, '        ref long packedBytes, CancellationToken cancellation)',
     '        ref long packedBytes, int meshBudget, CancellationToken cancellation)')
edit(reader, 'if (packedBytes > MaximumMemberBytes) throw Invalid(name, "Prepared mesh bank exceeds the portable member limit");',
     'if (packedBytes > meshBudget) throw Invalid(name, "Prepared mesh bank exceeds the portable member limit");')

resolver = '''        private static string ResolveMesh(Dictionary<string, byte[]> files, string reference)
        {
            if (files.ContainsKey(reference) && (reference.EndsWith(".im", StringComparison.OrdinalIgnoreCase) ||
                reference.EndsWith(".pm", StringComparison.OrdinalIgnoreCase)))
                return reference;
            string leaf = reference[(reference.LastIndexOf('/') + 1)..];
            string[] patterns = [reference + ".im", reference + ".pm",
                reference + "/" + leaf + ".im", reference + "/" + leaf + ".pm"];
            string[] matches = patterns.Where(files.ContainsKey).ToArray();
            if (matches.Length != 1)
                throw new InvalidDataException("Expected one authored Classic scenery IM/PM mesh at " + reference);
            return matches[0];
        }

'''
anchor = '    internal static byte[] Pack(IReadOnlyList<(Part Geometry, int MaterialIndex, string Name)> parts)'
edit(reader, anchor, "\n".join(line[4:] for line in resolver.split("\n")).replace(
    'private static string ResolveMesh(Dictionary<string, byte[]> files, string reference)',
    'internal static string ResolveMember(Dictionary<string, byte[]> files, string reference, string kind)').replace(
    '"Expected one authored Classic scenery IM/PM mesh at " + reference',
    '$"Expected one authored Classic {kind} IM/PM mesh at {reference}"') + anchor)
edit('ClassicStaticScenery98.cs', resolver, '')
edit('ClassicStaticScenery98.cs', 'string member = ResolveMesh(files, reference);',
     'string member = ClassicStaticIm98.ResolveMember(files, reference, "scenery");')

materials = 'ClassicSourceSceneryMaterials98.cs'
edit(materials, '''        [property: JsonPropertyName("classicLighting"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? ClassicLighting);

    private readonly record struct MaterialKey(string Name, string Texture, Vector4 Color, bool DoubleSided,
        ClassicSceneryLighting98? Lighting);''', '''        [property: JsonPropertyName("classicLighting"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? ClassicLighting,
        [property: JsonPropertyName("classicFinish"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? ClassicFinish);

    private readonly record struct MaterialKey(string Name, string Texture, Vector4 Color, bool DoubleSided,
        ClassicSceneryLighting98? Lighting, FinishKey? Finish);

    private readonly record struct SourceBinding(uint Role, string Reference, float Amount);
    private readonly record struct FinishBinding(
        [property: JsonPropertyName("type")] uint Role,
        [property: JsonPropertyName("source")] string Reference,
        [property: JsonPropertyName("amount")] float Amount,
        [property: JsonPropertyName("texture")] string Texture);

    private readonly record struct FinishKey(FinishBinding First, FinishBinding Second, Vector3 Specular, float Shininess)
    {
        internal object PortableRow() => new
        {
            textures = new[] { First, Second },
            specular = new[] { Specular.X, Specular.Y, Specular.Z },
            shininess = Shininess,
        };
    }''')

edit(materials, '''    internal (int MaterialIndex, string Name) Add(ReadOnlySpan<byte> material, string meshRelativePath)
    {''', '''    internal int TextureBytes => textureBytes;

    internal (int MaterialIndex, string Name) Add(ReadOnlySpan<byte> material, string meshRelativePath) =>
        AddMaterial(material, meshRelativePath, allowLighting: true, allowFinishes: false);

    internal (int MaterialIndex, string Name) AddSpline(ReadOnlySpan<byte> material, string meshRelativePath, bool allowFinishes) =>
        AddMaterial(material, meshRelativePath, allowLighting: false, allowFinishes: allowFinishes);

    private (int MaterialIndex, string Name) AddMaterial(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowLighting, bool allowFinishes)
    {''')

edit(materials, '''        if (materialType is not ("notex" or "onetex"))
            throw input.Invalid("unsupported MATL type " + name);''', '''        bool finish = allowFinishes && (name.EndsWith("m.gloss", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("m.reflect", StringComparison.OrdinalIgnoreCase));
        if (!finish && materialType is not ("notex" or "onetex"))
            throw input.Invalid("unsupported MATL type " + name);''')

edit(materials, '''        var lighting = new ClassicSceneryLighting98(ambient, specular, emissive, shininess);''', '''        uint count = input.UInt();
        var color = new Vector4(diffuse, opacity);
        if (finish)
        {
            if (count != 2 || opacity != 1 || ambient != diffuse || emissive != Vector3.Zero ||
                specular.X is < 0 or > 1 || specular.Y is < 0 or > 1 || specular.Z is < 0 or > 1)
                throw input.Invalid("unsupported authored diffuse/finish contract for " + name);
            var first = ReadBinding(ref input);
            var second = ReadBinding(ref input);
            var (primary, environment) = first.Role == 1 ? (first, second) : (second, first);
            if (primary.Role != 1 || primary.Amount != 1 || environment.Role != 9 || environment.Amount is < 0 or > 1 ||
                string.IsNullOrWhiteSpace(first.Reference) || string.IsNullOrWhiteSpace(second.Reference) || !input.End)
                throw input.Invalid("invalid authored diffuse/environment bindings for " + name);
            var firstTexture = Bind(first, meshRelativePath);
            var secondTexture = Bind(second, meshRelativePath);
            var terms = new FinishKey(firstTexture, secondTexture, specular, shininess);
            return RowsFor(new(name, first.Role == 1 ? firstTexture.Texture : secondTexture.Texture, color, sided != 0, null, terms));
        }

        var lighting = new ClassicSceneryLighting98(ambient, specular, emissive, shininess);''')

edit(materials, '''        if (authoredLighting is not null && (!lighting.IsValid || !ClassicSceneryLighting98.ValidColor(diffuse)))
            throw input.Invalid("invalid authored MATL lighting values");

        uint count = input.UInt();''', '''        if (authoredLighting is not null && !allowLighting)
            throw input.Invalid("independent MATL lighting requires its own spline renderer contract");
        if (authoredLighting is not null && (!lighting.IsValid || !ClassicSceneryLighting98.ValidColor(diffuse)))
            throw input.Invalid("invalid authored MATL lighting values");
''')

edit(materials, '''        var color = new Vector4(diffuse, opacity);
        string texture = PrepareTexture(path);
        var key = new MaterialKey(name, texture, color, sided != 0, authoredLighting);
        if (!materialIds.TryGetValue(key, out int id))
        {
            id = rows.Count;
            rows.Add(new(id, name, texture, [color.X, color.Y, color.Z, color.W], sided != 0,
                authoredLighting?.PortableRow()));
            materialIds.Add(key, id);
        }
        return (id, name);
    }''', '''        return RowsFor(new(name, PrepareTexture(path), color, sided != 0, authoredLighting, null));
    }

    private static SourceBinding ReadBinding(ref MaterialReader input) => new(input.UInt(), input.Text(), input.Number());

    private FinishBinding Bind(SourceBinding binding, string meshPath) => new(binding.Role, binding.Reference,
        binding.Amount, PrepareTexture(ResolveTexture(binding.Reference, meshPath)));

    private (int MaterialIndex, string Name) RowsFor(MaterialKey key)
    {
        if (!materialIds.TryGetValue(key, out int id))
        {
            id = rows.Count;
            var color = key.Color;
            rows.Add(new(id, key.Name, key.Texture, [color.X, color.Y, color.Z, color.W], key.DoubleSided,
                key.Lighting?.PortableRow(), key.Finish?.PortableRow()));
            materialIds.Add(key, id);
        }
        return (id, key.Name);
    }''')
