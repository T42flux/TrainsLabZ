using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private sealed record ClassicMeshFinish98(WorldFinishMode Mode, string Map, float Amount, Vector4 Terms)
    {
        internal WorldMaterialFinish97f12 Bind(TextureImage image) => new(Mode, image, Amount, Terms);
    }

    private static Dictionary<int, ClassicMeshFinish98> ReadClassicMeshFinishes98(JsonElement rows,
        IReadOnlyList<MaterialData> materials)
    {
        var result = new Dictionary<int, ClassicMeshFinish98>();
        foreach (var row in rows.EnumerateArray())
        {
            if (!row.TryGetProperty("classicFinish", out var finish)) continue;
            int id = row.GetProperty("id").GetInt32();
            var material = materials[id];
            WorldFinishMode mode = material.Name.EndsWith("m.gloss", StringComparison.OrdinalIgnoreCase)
                ? WorldFinishMode.Gloss
                : material.Name.EndsWith("m.reflect", StringComparison.OrdinalIgnoreCase)
                    ? WorldFinishMode.Reflective
                    : throw new InvalidDataException("Unknown Classic mesh finish material: " + material.Name);
            var bindings = finish.GetProperty("textures");
            float opacity = material.BaseColor.W;
            if (bindings.GetArrayLength() != 2 || !float.IsFinite(opacity) || opacity is < 0 or > 1 ||
                (opacity != 1 && mode != WorldFinishMode.Reflective))
                throw new InvalidDataException("A Classic mesh finish requires supported authored opacity and two texture roles.");
            string? diffuse = null, environment = null;
            float strength = 0;
            foreach (var binding in bindings.EnumerateArray())
            {
                string texture = PreparedLocalVehicleStore98.Text(binding, "texture");
                float amount = PreparedLocalVehicleStore98.Number(binding.GetProperty("amount"));
                if (!LocalTexturePath98(texture))
                    throw new InvalidDataException("Invalid Classic mesh finish texture key.");
                switch (binding.GetProperty("type").GetInt32())
                {
                    case 1 when diffuse is null && amount == 1:
                        diffuse = texture;
                        break;
                    case 9 when environment is null && amount is >= 0 and <= 1:
                        environment = texture;
                        strength = amount;
                        break;
                    default:
                        throw new InvalidDataException("Invalid or duplicate Classic mesh finish texture role.");
                }
            }
            if (diffuse is null || diffuse != material.Texture || environment is null)
                throw new InvalidDataException("Classic mesh finish bindings differ from the authored diffuse and environment pair.");
            var terms = new Vector4(PreparedLocalVehicleStore98.Vector(finish.GetProperty("specular")),
                PreparedLocalVehicleStore98.Number(finish.GetProperty("shininess")));
            if (terms.X is < 0 or > 1 || terms.Y is < 0 or > 1 || terms.Z is < 0 or > 1 || terms.W < 0)
                throw new InvalidDataException("Classic mesh finish terms exceed the renderer contract.");
            result.Add(id, new(mode, environment, strength, terms));
        }
        return result;
    }
}
