using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

internal sealed partial class ClassicSourceSceneryMaterials98(Dictionary<string, byte[]> members, CancellationToken cancellation = default)
{
    internal sealed record Row(
        [property: JsonPropertyName("id")] int Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("texture")] string Texture,
        [property: JsonPropertyName("baseColor")] float[] BaseColor,
        [property: JsonPropertyName("doubleSided")] bool DoubleSided,
        [property: JsonPropertyName("classicLighting"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? ClassicLighting,
        [property: JsonPropertyName("classicFinish"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? ClassicFinish,
        [property: JsonPropertyName("normalTexture"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? NormalTexture = null,
        [property: JsonPropertyName("sourceBindings"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? SourceBindings = null);

    private readonly record struct MaterialKey(string Name, string Texture, Vector4 Color, bool DoubleSided,
        ClassicSceneryLighting98? Lighting, FinishKey? Finish, string? NormalTexture = null, string? SourceBindings = null);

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
    }
    private readonly List<Row> rows = [];
    private readonly Dictionary<MaterialKey, int> materialIds = [];
    private readonly Dictionary<string, byte[]> textures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> prepared = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> preparedWithWrap = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> preparedBumpNormal = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<(string Mesh, string Binding, string Member)> missingTextures = [];
    internal IEnumerable<object> MissingTextures => missingTextures
        .OrderBy(row => row.Mesh, StringComparer.Ordinal).ThenBy(row => row.Binding, StringComparer.Ordinal)
        .ThenBy(row => row.Member, StringComparer.Ordinal)
        .Select(row => new { mesh = row.Mesh, binding = row.Binding, member = row.Member });
    private int textureBytes;
    internal IReadOnlyList<Row> Rows => rows;
    internal IReadOnlyDictionary<string, byte[]> Textures => textures;

    internal int TextureBytes => textureBytes;
    internal bool LinkedTracksideLamp98 { get; set; }

    internal (int MaterialIndex, string Name) Add(ReadOnlySpan<byte> material, string meshRelativePath) =>
        AddMaterial(material, meshRelativePath, allowLighting: true, allowFinishes: false);

    internal (int MaterialIndex, string Name) AddScenery(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowSceneryWrap = false) =>
        AddMaterial(material, meshRelativePath, allowLighting: true, allowFinishes: true,
            allowMissingTexture: true, allowSceneryOneTex: true, allowSceneryWrap: allowSceneryWrap);

    internal (int MaterialIndex, string Name) AddSpline(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowAuthoredWorldTerms, bool unlitSpline = false, bool allowDiffuseLighting = false) =>
        AddMaterial(material, meshRelativePath, allowLighting: allowAuthoredWorldTerms || allowDiffuseLighting,
            allowFinishes: allowAuthoredWorldTerms, unlitSpline: unlitSpline);

    internal (int MaterialIndex, string Name) AddTrackside(ReadOnlySpan<byte> material, string meshRelativePath) =>
        AddMaterial(material, meshRelativePath, allowLighting: true, allowFinishes: LinkedTracksideLamp98,
            plainTrackside: !LinkedTracksideLamp98, allowSceneryOneTex: LinkedTracksideLamp98);

    internal (int MaterialIndex, string Name) AddTracksideBump(ReadOnlySpan<byte> material, string meshPath,
        out VehicleMaterial value)
    {
        value = AddVehicle(material, meshPath, tracksideBump: true);
        if (value.NormalTexture is null || value.SourceBindings is null || value.Color.W != 1)
            throw new InvalidDataException("Classic Track Object tangents require an opaque diffuse/normal material.");
        return RowsFor(new(value.Name, value.Texture, value.Color, value.DoubleSided, value.WorldLighting, null,
            value.NormalTexture, System.Text.Json.JsonSerializer.Serialize(value.SourceBindings)), value.SourceBindings);
    }

    private (int MaterialIndex, string Name) AddMaterial(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowLighting, bool allowFinishes, bool plainTrackside = false, bool allowMissingTexture = false,
        bool allowSceneryOneTex = false, bool allowSceneryWrap = false, bool unlitSpline = false)
    {
        cancellation.ThrowIfCancellationRequested();
        var input = new MaterialReader(material, meshRelativePath);
        var (name, materialType, version) = ReadName(ref input);
        bool finish = allowFinishes && (name.EndsWith("m.gloss", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("m.reflect", StringComparison.OrdinalIgnoreCase));
        if (plainTrackside ? materialType != "onetex" : !finish && materialType is not ("notex" or "onetex"))
            throw input.Invalid("unsupported MATL type " + name);
        var terms = ReadTerms(ref input, version);
        var (sided, opacity, ambient, diffuse, specular, emissive, shininess, count) = terms;
        var color = terms.Color;
        if (finish)
        {
            // The reflective world pass uses uniform material opacity for blending.
            bool repeatedEnvironment = LinkedTracksideLamp98 && materialType == "reflect" && count == 3;
            if (count != 2 && !repeatedEnvironment || (opacity != 1 && materialType != "reflect") ||
                ambient != diffuse || emissive != Vector3.Zero ||
                specular.X is < 0 or > 1 || specular.Y is < 0 or > 1 || specular.Z is < 0 or > 1)
                throw input.Invalid("unsupported authored diffuse/finish contract for " + name);
            var first = ReadBinding(ref input);
            var second = ReadBinding(ref input);
            var (primary, environment) = first.Role == 1 ? (first, second) : (second, first);
            // MATL's role-9 setter uses the last entry. An identical authored repeat has the same map and strength.
            if (repeatedEnvironment && ReadBinding(ref input) != environment)
                throw input.Invalid("unsupported differing environment bindings for " + name);
            if (primary.Role != 1 || primary.Amount != 1 || environment.Role != 9 || environment.Amount is < 0 or > 1 ||
                string.IsNullOrWhiteSpace(first.Reference) || string.IsNullOrWhiteSpace(second.Reference) || !input.End)
                throw input.Invalid("invalid authored diffuse/environment bindings for " + name);
            var firstTexture = Bind(first, meshRelativePath);
            var secondTexture = Bind(second, meshRelativePath);
            var finishKey = new FinishKey(firstTexture, secondTexture, specular, shininess);
            return RowsFor(new(name, first.Role == 1 ? firstTexture.Texture : secondTexture.Texture, color, sided != 0, null, finishKey));
        }

        var lighting = new ClassicSceneryLighting98(ambient, specular, emissive, shininess);
        var diffuseLighting = lighting;
        if (unlitSpline)
        {
            // The unlit river pass uses diffuse colour and coverage. Its source mesh retains the MATL words.
            terms.ValidateLighting(ref input);
            diffuseLighting = lighting with { Specular = Vector3.Zero, Shininess = 0f };
        }
        else if (version == 103 && !allowLighting && specular == Vector3.Zero)
        {
            // With zero specular RGB, v103's specular power cannot affect a diffuse-only renderer.
            diffuseLighting = lighting with { Shininess = 0f };
        }
        ClassicSceneryLighting98? authoredLighting = diffuseLighting.IsDefault(diffuse) ? null : lighting;
        if (authoredLighting is not null && !allowLighting)
            throw input.Invalid("independent MATL lighting requires its own spline renderer contract");
        if (authoredLighting is not null && (!lighting.IsValid || !ClassicSceneryLighting98.ValidColor(diffuse)))
            throw input.Invalid("invalid authored MATL lighting values");

        string? reference = ReadDiffuse(ref input, name, materialType, count, allowSceneryOneTex);
        try
        {
            string path = reference is null ? "" : ResolveTexture(reference, meshRelativePath, allowMissingTexture);
            return RowsFor(new(name, PrepareTexture(path, allowMissingTexture, allowSceneryWrap), color, sided != 0,
                authoredLighting, null));
        }
        catch (FileNotFoundException error) when (allowMissingTexture && reference is not null && error.FileName is not null)
        {
            missingTextures.Add((meshRelativePath, reference, error.FileName));
            return RowsFor(new(name, PrepareTexture(""), new(1, 1, 1, color.W), sided != 0, null, null));
        }
    }

    internal static void RequireEmptyPrimitiveMaterial(ReadOnlySpan<byte> material, string meshPath)
    {
        var input = new MaterialReader(material, meshPath);
        var (name, kind, version) = ReadName(ref input);
        if (kind != "notex" || ReadTerms(ref input, version).Count != 0 || !input.End)
            throw input.Invalid("empty GEOM section requires an untextured material: " + name);
    }

    private static SourceBinding ReadBinding(ref MaterialReader input) =>
        new(input.UInt(), input.Text(texturePath: true), input.Number());

    private FinishBinding Bind(SourceBinding binding, string meshPath) => new(binding.Role, binding.Reference,
        binding.Amount, PrepareTexture(ResolveTexture(binding.Reference, meshPath)));

    private (int MaterialIndex, string Name) RowsFor(MaterialKey key, VehicleBinding[]? bindings = null)
    {
        if (!materialIds.TryGetValue(key, out int id))
        {
            id = rows.Count;
            var color = key.Color;
            rows.Add(new(id, key.Name, key.Texture, [color.X, color.Y, color.Z, color.W], key.DoubleSided,
                key.NormalTexture is null ? key.Lighting?.PortableRow() : null,
                key.Finish?.PortableRow(), key.NormalTexture, bindings));
            materialIds.Add(key, id);
        }
        return (id, key.Name);
    }

    internal string PrepareTracksideCorona(string reference)
    {
        string relative = ClassicSourceGroundTextures98.ResolveRelative(reference, "");
        string extension = Path.GetExtension(relative).ToLowerInvariant();
        if (extension is not (".tga" or ".bmp" or ".png" or ".texture"))
            throw new InvalidDataException("Unsupported authored Classic signal corona image type: " + reference);
        string packed = relative[..^extension.Length] + ".texture";
        string[] candidates = [relative, packed, packed + ".txt"];
        string[] sources = candidates.Distinct(StringComparer.OrdinalIgnoreCase).Where(members.ContainsKey).ToArray();
        if (sources.Length != 1)
            throw new InvalidDataException("Expected one packaged source for Classic signal corona: " + reference);
        return PrepareTexture(sources[0]);
    }

    private string PrepareTexture(string path, bool reportMissingImages = false, bool allowSceneryWrap = false,
        bool normalMap = false)
    {
        var cache = normalMap ? preparedBumpNormal :
            allowSceneryWrap ? preparedWithWrap : prepared;
        if (cache.TryGetValue(path, out string? texture)) return texture;
        cancellation.ThrowIfCancellationRequested();
        var (png, tile) = ClassicSourceGroundTextures98.PrepareSceneryTextureWithWrap98(members, path.Length == 0 ? null : path,
            cancellation, reportMissingImages, allowSceneryWrap, normalMap);
        cancellation.ThrowIfCancellationRequested();
        // Equal pixels can have different sampler states. Keep their renderer keys distinct.
        string member = "textures/" + (tile is null ? "" : tile + "/") +
            Convert.ToHexString(SHA256.HashData(png)).ToLowerInvariant() + ".png";
        if (!textures.ContainsKey(member))
        {
            if (png.Length > ClassicSourceGroundTextures98.MaximumTextureBytes - textureBytes)
                throw new InvalidDataException("Converted scenery textures exceed the prepared texture byte limits.");
            textureBytes += png.Length;
            textures.Add(member, png);
        }
        texture = "addons/" + member;
        cache.Add(path, texture);
        return texture;
    }

    private string ResolveTexture(string reference, string meshPath, bool reportMissing = false)
    {
        string normalized = reference.Trim().Replace('\\', '/');
        int split = meshPath.LastIndexOf('/');
        string parent = split < 0 ? "" : meshPath[..split];
        if (normalized.StartsWith('/') || normalized.Length >= 3 && normalized[1..3] == ":/" && char.IsAsciiLetter(normalized[0]))
            return ResolveAbsolute(normalized, parent, reportMissing);

        string relative = ClassicSourceGroundTextures98.ResolveRelative(normalized, parent);
        string? selected = Member(relative);
        if (selected is null && parent.Length > 0 && !normalized.StartsWith("../", StringComparison.Ordinal))
            selected = Member(ClassicSourceGroundTextures98.ResolveRelative(normalized, ""));
        return selected ?? throw MissingTexture(reference, relative, reportMissing);
    }

    private static Exception MissingTexture(string reference, string member, bool reportMissing)
    {
        string message = "Missing authored scenery texture: " + reference;
        return reportMissing ? new FileNotFoundException(message, member) : new InvalidDataException(message);
    }

    private string ResolveAbsolute(string reference, string parent, bool reportMissing)
    {
        // Some exporters wrote the author's drive path. Resolve its tail only against packaged members.
        string binding = WithoutTxt(reference);
        string name = binding[(binding.LastIndexOf('/') + 1)..];
        string[] matches = members.Keys.Select(WithoutTxt).Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(key => key.AsSpan(key.LastIndexOf('/') + 1).Equals(name, StringComparison.OrdinalIgnoreCase))
            .OrderBy(key => key, StringComparer.OrdinalIgnoreCase).ToArray();
        if (matches.Length > 1)
        {
            var tails = matches.Where(key => (key.Contains('/') || parent.Length == 0) &&
                binding.EndsWith("/" + key, StringComparison.OrdinalIgnoreCase)).ToArray();
            if (tails.Length > 0)
            {
                int specificity = tails.Max(key => key.Count(c => c == '/'));
                matches = tails.Where(key => key.Count(c => c == '/') == specificity).ToArray();
            }
            else if (parent.Length > 0 && Member(parent + "/" + name) is { } adjacent)
            {
                // Some authored day and night meshes share an exported absolute path,
                // with each variant's texture packaged next to its own mesh.
                return adjacent;
            }
        }
        if (matches.Length == 0)
            throw reportMissing ? MissingTexture(reference, name, reportMissing) :
                new InvalidDataException("No packaged member matches authored scenery texture: " + reference);
        string selected = Member(matches[0])!;
        if (matches.Skip(1).Select(key => Member(key)!).Any(candidate =>
            !members[selected].AsSpan().SequenceEqual(members[candidate]) || PrepareTexture(selected) != PrepareTexture(candidate)))
            throw new InvalidDataException("Ambiguous packaged members for authored scenery texture: " + reference);
        return selected;
    }

    private string? Member(string path) => members.ContainsKey(path) ? path :
        members.ContainsKey(path + ".txt") ? path + ".txt" : null;

    private static string WithoutTxt(string path) => path.EndsWith(".texture.txt", StringComparison.OrdinalIgnoreCase) ? path[..^4] : path;

    private ref struct MaterialReader(ReadOnlySpan<byte> bytes, string path)
    {
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private static readonly Encoding Utf16 = new UnicodeEncoding(false, false, true);
        private ReadOnlySpan<byte> remaining = bytes;
        public bool End => remaining.IsEmpty;

        public uint UInt() => BinaryPrimitives.ReadUInt32LittleEndian(Take(4));

        public float Number()
        {
            float number = BitConverter.UInt32BitsToSingle(UInt());
            return float.IsFinite(number) ? number : throw Invalid("nonfinite MATL value");
        }

        public Vector3 Color() => new(Number(), Number(), Number());

        public string Text(bool texturePath = false)
        {
            uint length = UInt();
            if ((length & 0x80000000u) != 0)
                throw Invalid("unsupported MATL string flag");
            bool wide = (length & 0x40000000u) != 0;
            int count = (int)(length & 0x3fffffffu);
            if (count > 8192 || wide && count % 2 != 0)
                throw Invalid("invalid MATL string extent");
            ReadOnlySpan<byte> raw = Take(count);
            try
            {
                string result = (wide ? Utf16 : Utf8).GetString(raw).TrimEnd('\0');
                if (result.Contains('\0')) throw Invalid("embedded terminator in MATL string");
                return result;
            }
            catch (DecoderFallbackException exception)
            {
                if (!wide && texturePath && LegacyTextureLeaf(raw) is { } leaf) return leaf;
                throw new InvalidDataException($"{path}: invalid MATL string encoding", exception);
            }
        }

        private static string? LegacyTextureLeaf(ReadOnlySpan<byte> raw)
        {
            // ANG1's MATL binding reader passes the raw path through 0xac4c64,
            // which strips the authoring directory before combining the local texture path.
            raw = raw.TrimEnd((byte)0);
            if (raw.Length <= 3 || !char.IsAsciiLetter((char)raw[0]) || raw[1] != ':' ||
                raw[2] is not ((byte)'/' or (byte)'\\') || raw.Contains((byte)0) ||
                raw[2..].Contains((byte)':')) return null;
            int separator = Math.Max(raw.LastIndexOf((byte)'/'), raw.LastIndexOf((byte)'\\'));
            var leaf = raw[(separator + 1)..];
            if (leaf.IsEmpty) return null;
            foreach (byte value in leaf)
                if (value is < 0x20 or > 0x7e) return null;
            return "/" + Encoding.ASCII.GetString(leaf);
        }

        private ReadOnlySpan<byte> Take(int count)
        {
            if (count > remaining.Length) throw Invalid("truncated MATL body");
            ReadOnlySpan<byte> value = remaining[..count];
            remaining = remaining[count..];
            return value;
        }

        public InvalidDataException Invalid(string reason) => new($"{path}: {reason}");
    }
}
