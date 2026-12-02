using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Serialization;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

internal sealed class ClassicSourceSceneryMaterials98(Dictionary<string, byte[]> members, CancellationToken cancellation = default)
{
    internal sealed record Row(
        [property: JsonPropertyName("id")] int Id,
        [property: JsonPropertyName("name")] string Name,
        [property: JsonPropertyName("texture")] string Texture,
        [property: JsonPropertyName("baseColor")] float[] BaseColor,
        [property: JsonPropertyName("doubleSided")] bool DoubleSided,
        [property: JsonPropertyName("classicLighting"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] object? ClassicLighting);

    private readonly record struct MaterialKey(string Name, string Texture, Vector4 Color, bool DoubleSided,
        ClassicSceneryLighting98? Lighting);
    private readonly List<Row> rows = [];
    private readonly Dictionary<MaterialKey, int> materialIds = [];
    private readonly Dictionary<string, byte[]> textures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> prepared = new(StringComparer.OrdinalIgnoreCase);
    private int textureBytes;
    internal IReadOnlyList<Row> Rows => rows;
    internal IReadOnlyDictionary<string, byte[]> Textures => textures;

    internal (int MaterialIndex, string Name) Add(ReadOnlySpan<byte> material, string meshRelativePath)
    {
        cancellation.ThrowIfCancellationRequested();
        var input = new MaterialReader(material, meshRelativePath);
        if (input.UInt() != 102)
            throw input.Invalid("unsupported MATL version");
        string name = input.Text();
        int typeAt = name.LastIndexOf("m.", StringComparison.OrdinalIgnoreCase);
        string materialType = (typeAt < 0 ? name : name[(typeAt + 2)..]).ToLowerInvariant();
        if (materialType is not ("notex" or "onetex"))
            throw input.Invalid("unsupported MATL type " + name);
        if (input.UInt() != 0)
            throw input.Invalid("unsupported authored MATL property " + input.Text());

        uint sided = input.UInt();
        float opacity = input.Number();
        Vector3 ambient = input.Color(), diffuse = input.Color(), specular = input.Color(), emissive = input.Color();
        float shininess = input.Number();
        if (sided > 1 || opacity is < 0 or > 1 || shininess < 0)
            throw input.Invalid("invalid MATL sidedness, opacity or shininess");
        var lighting = new ClassicSceneryLighting98(ambient, specular, emissive, shininess);
        ClassicSceneryLighting98? authoredLighting = lighting.IsDefault(diffuse) ? null : lighting;
        if (authoredLighting is not null && (!lighting.IsValid || !ClassicSceneryLighting98.ValidColor(diffuse)))
            throw input.Invalid("invalid authored MATL lighting values");

        uint count = input.UInt();
        if (count != (materialType == "onetex" ? 1u : 0u))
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
        var color = new Vector4(diffuse, opacity);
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
    }

    private string PrepareTexture(string path)
    {
        if (prepared.TryGetValue(path, out string? texture)) return texture;
        cancellation.ThrowIfCancellationRequested();
        byte[] png = ClassicSourceGroundTextures98.PrepareSceneryTexture(members, path.Length == 0 ? null : path, cancellation);
        cancellation.ThrowIfCancellationRequested();
        string member = "textures/" + Convert.ToHexString(SHA256.HashData(png)).ToLowerInvariant() + ".png";
        if (!textures.ContainsKey(member))
        {
            if (png.Length > ClassicSourceGroundTextures98.MaximumTextureBytes - textureBytes)
                throw new InvalidDataException("Converted scenery textures exceed the prepared texture byte limits.");
            textureBytes += png.Length;
            textures.Add(member, png);
        }
        texture = "addons/" + member;
        prepared.Add(path, texture);
        return texture;
    }

    private string ResolveTexture(string reference, string meshPath)
    {
        string normalized = reference.Trim().Replace('\\', '/');
        int split = meshPath.LastIndexOf('/');
        string parent = split < 0 ? "" : meshPath[..split];
        if (normalized.StartsWith('/') || normalized.Length >= 3 && normalized[1..3] == ":/" && char.IsAsciiLetter(normalized[0]))
            return ResolveAbsolute(normalized, parent);

        string relative = ClassicSourceGroundTextures98.ResolveRelative(normalized, parent);
        string? selected = Member(relative);
        if (selected is null && parent.Length > 0 && !normalized.StartsWith("../", StringComparison.Ordinal))
            selected = Member(ClassicSourceGroundTextures98.ResolveRelative(normalized, ""));
        return selected ?? throw new InvalidDataException("Missing authored scenery texture: " + reference);
    }

    private string ResolveAbsolute(string reference, string parent)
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
        }
        if (matches.Length == 0)
            throw new InvalidDataException("No packaged member matches authored scenery texture: " + reference);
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

        public string Text()
        {
            uint length = UInt();
            if ((length & 0x80000000u) != 0)
                throw Invalid("unsupported MATL string flag");
            bool wide = (length & 0x40000000u) != 0;
            int count = (int)(length & 0x3fffffffu);
            if (count > 8192 || wide && count % 2 != 0)
                throw Invalid("invalid MATL string extent");
            try
            {
                string result = (wide ? Utf16 : Utf8).GetString(Take(count)).TrimEnd('\0');
                if (result.Contains('\0')) throw Invalid("embedded terminator in MATL string");
                return result;
            }
            catch (DecoderFallbackException exception)
            {
                throw new InvalidDataException($"{path}: invalid MATL string encoding", exception);
            }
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
