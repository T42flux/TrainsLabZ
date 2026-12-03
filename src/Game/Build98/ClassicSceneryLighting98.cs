using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Assets;

internal readonly record struct ClassicSceneryLighting98(Vector3 Ambient, Vector3 Specular, Vector3 Emissive, float Shininess)
{
    internal bool IsDefault(Vector3 diffuse) => Ambient == diffuse && Specular == Vector3.Zero && Emissive == Vector3.Zero && Shininess == 0;
    internal bool IsValid => ValidColor(Ambient) && ValidColor(Specular) && ValidColor(Emissive) &&
        float.IsFinite(Shininess) && Shininess >= 0;
    internal Vector4 SpecularAndPower => new(Specular, Shininess);

    internal object PortableRow() => new
    {
        ambient = new[] { Ambient.X, Ambient.Y, Ambient.Z },
        specular = new[] { Specular.X, Specular.Y, Specular.Z },
        emissive = new[] { Emissive.X, Emissive.Y, Emissive.Z },
        shininess = Shininess,
    };

    internal static bool IsRigidDiffuseName(string name)
    {
        int suffix = name.LastIndexOf("m.", StringComparison.OrdinalIgnoreCase);
        string layout = suffix < 0 ? name : name[(suffix + 2)..];
        return layout.Equals("onetex", StringComparison.OrdinalIgnoreCase) || layout.Equals("notex", StringComparison.OrdinalIgnoreCase);
    }

    internal static bool ValidColor(Vector3 color) => ValidChannel(color.X) && ValidChannel(color.Y) && ValidChannel(color.Z);
    private static bool ValidChannel(float value) => float.IsFinite(value) && value >= 0;

    internal static Dictionary<int, ClassicSceneryLighting98> ReadRows(JsonElement rows, IReadOnlyList<MaterialData> materials, string kind)
    {
        var result = new Dictionary<int, ClassicSceneryLighting98>();
        foreach (var row in rows.EnumerateArray())
        {
            if (!row.TryGetProperty("classicLighting", out var source)) continue;
            int id = row.GetProperty("id").GetInt32();
            var material = materials[id];
            if (kind is not ("scenery" or "trackside" or "track" or "fixedtrack" or "mocrossing" or "turntable") ||
                !IsRigidDiffuseName(material.Name) || material.UnlitAlphaSurface98 ||
                row.TryGetProperty("classicFinish", out _) || !ValidColor(material.BaseColor.Xyz) ||
                material.BaseColor.W is < 0 or > 1)
                throw new InvalidDataException("Classic lighting requires a lit rigid world material: " + material.Name);
            if (source.ValueKind != JsonValueKind.Object || source.EnumerateObject().Count() != 4 ||
                !source.TryGetProperty("ambient", out var ambient) || !source.TryGetProperty("specular", out var specular) ||
                !source.TryGetProperty("emissive", out var emissive) || !source.TryGetProperty("shininess", out var shininess))
                throw new InvalidDataException("Invalid Classic scenery lighting fields: " + material.Name);

            var terms = new ClassicSceneryLighting98(Color(ambient), Color(specular), Color(emissive), Number(shininess));
            if (!terms.IsValid)
                throw new InvalidDataException("Invalid Classic scenery lighting values: " + material.Name);
            result.Add(id, terms);
        }
        return result;
    }

    private static Vector3 Color(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3)
            throw new InvalidDataException("Classic scenery lighting color must be RGB.");
        return new(Number(value[0]), Number(value[1]), Number(value[2]));
    }

    private static float Number(JsonElement value) => value.ValueKind == JsonValueKind.Number && value.TryGetSingle(out float result)
        ? result : throw new InvalidDataException("Classic scenery lighting requires numeric values.");
}
