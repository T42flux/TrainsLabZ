using System.Text.Json.Serialization;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

internal sealed partial class ClassicSourceSceneryMaterials98
{
    internal sealed record VehicleBinding(
        [property: JsonPropertyName("type")] uint Role,
        [property: JsonPropertyName("path")] string Path,
        [property: JsonPropertyName("amount")] float Amount);

    internal sealed record VehicleFinish(string Texture, float Amount, Vector3 Specular, float Shininess)
    {
        internal object PortableRow() => new { texture = Texture, amount = Amount, specular = Words(Specular), shininess = Shininess };
    }

    internal sealed record VehicleMaterial(string Name, string Texture, Vector4 Color, bool DoubleSided, object Terms,
        VehicleBinding[]? SourceBindings = null, VehicleFinish? Finish = null, string? NormalTexture = null)
    {
        internal ClassicSceneryLighting98? WorldLighting { get; init; }
    }

    private readonly record struct MaterialTerms(uint Sided, float Opacity, Vector3 Ambient, Vector3 Diffuse,
        Vector3 Specular, Vector3 Emissive, float Shininess, uint Count)
    {
        internal Vector4 Color => new(Diffuse, Opacity);
        internal void ValidateLighting(ref MaterialReader reader)
        {
            if (!ClassicSceneryLighting98.ValidColor(Ambient) || !ClassicSceneryLighting98.ValidColor(Diffuse) ||
                !ClassicSceneryLighting98.ValidColor(Specular) || !ClassicSceneryLighting98.ValidColor(Emissive))
                throw reader.Invalid("invalid authored MATL lighting values");
        }
        internal object PortableRow() => new
        {
            ambient = Words(Ambient), diffuse = Words(Diffuse), specular = Words(Specular), emissive = Words(Emissive),
            shininess = Shininess, opacity = Opacity,
        };
    }

    private static float[] Words(Vector3 value) => [value.X, value.Y, value.Z];

    private static (string Name, string Type, uint Version) ReadName(ref MaterialReader reader)
    {
        uint version = reader.UInt();
        if (version is not (102 or 103)) throw reader.Invalid("unsupported MATL version");
        string name = reader.Text();
        int typeAt = name.LastIndexOf("m.", StringComparison.OrdinalIgnoreCase);
        return (name, (typeAt < 0 ? name : name[(typeAt + 2)..]).ToLowerInvariant(), version);
    }

    private static MaterialTerms ReadTerms(ref MaterialReader reader, uint version)
    {
        if (reader.UInt() != 0)
            throw reader.Invalid("unsupported authored MATL property " + reader.Text());
        uint sided = reader.UInt();
        float opacity = reader.Number();
        Vector3 ambient = reader.Color(), diffuse = reader.Color(), specular = reader.Color(), emissive = reader.Color();
        float shininess = reader.Number();
        if (sided > 1 || opacity is < 0 or > 1 || (version == 102 && shininess < 0))
            throw reader.Invalid("invalid MATL sidedness, opacity or shininess");
        if (version == 103)
        {
            // ANG1 LoadChunk_MATL (0x2c0dc8) scales emissive RGB and floors specular power.
            emissive *= 0.5f;
            shininess = MathF.Max(shininess, 10f);
        }
        return new(sided, opacity, ambient, diffuse, specular, emissive, shininess, reader.UInt());
    }

    private static string? ReadDiffuse(ref MaterialReader reader, string name, string kind, uint count,
        bool allowSceneryOneTex = false)
    {
        // ANG1 0x9ac6fc draws a OneTexture material with no bound texture through the untextured path.
        if (count != (kind == "onetex" ? 1u : 0u) && !(allowSceneryOneTex && kind == "onetex" && count == 0))
            throw reader.Invalid("MATL requires exactly its authored diffuse binding count for " + name);
        string? reference = null;
        if (count == 1)
        {
            var binding = ReadBinding(ref reader);
            // The ANG1 OneTexture draw binds the sampler directly. Its fragment shader multiplies the
            // sample by the lit vertex color and has no uniform for the stored positive map strength.
            if (binding.Role != 1 || (binding.Amount != 1 &&
                !(allowSceneryOneTex && binding.Amount is > 0 and < 1)) || string.IsNullOrWhiteSpace(binding.Reference))
                throw reader.Invalid("MATL requires one full-strength diffuse texture for " + name);
            reference = binding.Reference;
        }
        if (!reader.End) throw reader.Invalid("unexpected trailing MATL bytes");
        return reference;
    }

    internal static PreparedVehicleNumbers98.Surface? ReadNumberSurface98(ReadOnlySpan<byte> material,
        string meshPath, int fontCount)
    {
        var reader = new MaterialReader(material, meshPath);
        var (name, kind, version) = ReadName(ref reader);
        var terms = ReadTerms(ref reader, version);
        if (terms.Count > 32) throw reader.Invalid("invalid number surface material binding count for " + name);
        PreparedVehicleNumbers98.Surface? result = null;
        for (int i = 0; i < terms.Count; i++)
        {
            var binding = ReadBinding(ref reader);
            if (PreparedVehicleNumbers98.Match(binding.Reference, fontCount) is not { } surface) continue;
            if (kind != "onetex" || terms.Count != 1 || binding.Role != 1 || binding.Amount != 1)
                throw reader.Invalid("unsupported authored number surface material " + name);
            result = surface;
        }
        if (!reader.End) throw reader.Invalid("unexpected trailing number surface material bytes");
        return result;
    }

    internal VehicleMaterial AddVehicle(ReadOnlySpan<byte> material, string meshPath, bool tracksideBump = false)
    {
        cancellation.ThrowIfCancellationRequested();
        var reader = new MaterialReader(material, meshPath);
        var (name, kind, version) = ReadName(ref reader);
        if (kind is not ("notex" or "onetex" or "reflect" or "tbumptex") || tracksideBump && kind != "tbumptex")
            throw reader.Invalid("unsupported MATL type " + name);

        var terms = ReadTerms(ref reader, version);
        var lighting = new ClassicSceneryLighting98(terms.Ambient, terms.Specular, terms.Emissive, terms.Shininess);
        if (kind is "reflect" or "tbumptex" || !lighting.IsDefault(terms.Diffuse))
            terms.ValidateLighting(ref reader);
        if (kind is "notex" or "onetex")
        {
            string? diffuse = ReadDiffuse(ref reader, name, kind, terms.Count);
            string texture = PrepareTexture(diffuse is null ? "" : ResolveTexture(diffuse, meshPath));
            return new(name, texture, terms.Color, terms.Sided != 0, terms.PortableRow());
        }

        if (terms.Count is < 2 or > 32)
            throw reader.Invalid("invalid Classic vehicle MATL binding count for " + name);
        var bindings = new VehicleBinding[terms.Count];
        VehicleBinding? primary = null, map = null;
        for (int i = 0; i < bindings.Length; i++)
        {
            var input = ReadBinding(ref reader);
            if (string.IsNullOrWhiteSpace(input.Reference))
                throw reader.Invalid("empty Classic vehicle MATL binding for " + name);
            var binding = new VehicleBinding(input.Role, input.Reference, input.Amount);
            bindings[i] = binding;
            if (binding.Role == 1 && primary is null)
                primary = binding;
            else if (kind == "reflect" ? binding.Role == 9 : binding.Role == 8 && map is null)
                map = binding;
            else if (kind != "reflect" || binding.Role != 3)
                throw reader.Invalid("unsupported Classic vehicle MATL binding role for " + name);
        }
        if (!reader.End || primary is null || map is null ||
            bindings.Any(binding => binding.Role == 3 && binding.Path != primary.Path) ||
            tracksideBump && (primary.Amount != 1 || map.Amount is <= 0 or > 1))
            throw reader.Invalid("invalid Classic vehicle diffuse/map bindings for " + name);

        string main = PrepareTexture(ResolveTexture(primary.Path, meshPath));
        string secondary = PrepareTexture(ResolveTexture(map.Path, meshPath), normalMap: tracksideBump);
        // The native reflected-material setters replace the environment slot in MATL order.
        return kind == "reflect"
            ? new(name, main, terms.Color, terms.Sided != 0, terms.PortableRow(), bindings,
                new(secondary, map.Amount, terms.Specular, terms.Shininess))
            : new VehicleMaterial(name, main, terms.Color, terms.Sided != 0, terms.PortableRow(), bindings,
                NormalTexture: secondary) { WorldLighting = lighting };
    }
}
