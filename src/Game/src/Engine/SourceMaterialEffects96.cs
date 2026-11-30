using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public readonly record struct SourceMaterialAdjustment96(Vector3 AmbientRatio, Vector3 Emissive);

/// <summary>Bind existing source material terms and authored alpha shade planes.
/// This preserves the current environment and never admits a cast-shadow volume.</summary>
public static class SourceMaterialEffects96
{
    public static Dictionary<int, SourceMaterialAdjustment96> LoadMaterialAdjustments(
        string assetsDir, IReadOnlyList<MeshData> meshes, IReadOnlyList<MaterialData> materials)
    {
        var result = new Dictionary<int, SourceMaterialAdjustment96>();
        string path = Path.Combine(assetsDir, "catalog", "railyard-materials74.json");
        if (!File.Exists(path)) return result;
        using var doc = JsonDocument.Parse(File.ReadAllBytes(path));
        if (doc.RootElement.GetProperty("schema").GetString() != "trainzlab-original-railyard-materials/2")
            throw new InvalidDataException("Unsupported source material terms.");
        foreach (var row in doc.RootElement.GetProperty("parts").EnumerateArray())
        {
            int meshId = row.GetProperty("meshId").GetInt32();
            if ((uint)meshId >= meshes.Count || meshes[meshId].Name != row.GetProperty("mesh").GetString())
                throw new InvalidDataException("Source material mesh identity differs.");
            int id = meshes[meshId].MaterialId;
            if ((uint)id >= materials.Count || materials[id].Name != row.GetProperty("material").GetString())
                throw new InvalidDataException("Source material identity differs.");
            var terms = row.GetProperty("terms");
            Vector3 Color(string key)
            {
                var c = terms.GetProperty(key);
                if (c.GetArrayLength() != 3) throw new InvalidDataException("Invalid source material " + key);
                var v = new Vector3(c[0].GetSingle(), c[1].GetSingle(), c[2].GetSingle());
                if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z) ||
                    v.X < 0 || v.Y < 0 || v.Z < 0)
                    throw new InvalidDataException("Invalid source material " + key);
                return v;
            }
            var ambient = Color("ambient"); var diffuse = Color("diffuse"); var emissive = Color("emissive");
            // The existing catalog baseColor already contains diffuse. Dividing
            // only the ambient coefficient avoids applying that tint twice.
            float Ratio(float a, float d) => d > 0 ? a / d : a == 0 ? 1 :
                throw new InvalidDataException("Source ambient cannot be expressed through zero diffuse.");
            var adjustment = new SourceMaterialAdjustment96(
                new(Ratio(ambient.X, diffuse.X), Ratio(ambient.Y, diffuse.Y), Ratio(ambient.Z, diffuse.Z)), emissive);
            if (result.TryGetValue(id, out var prior) && prior != adjustment)
                throw new InvalidDataException("Conflicting source material terms.");
            result[id] = adjustment;
        }
        return result;
    }

    public static HashSet<int> AuthoredShadeMaterials(SceneAssets assets)
        => ShadeCompanions(assets).Values.SelectMany(x => x).Select(id => assets.Meshes[id].MaterialId).ToHashSet();

    private static Dictionary<int, int[]> ShadeCompanions(SceneAssets assets)
    {
        var companions = new Dictionary<int, int[]>();
        foreach (var asset in assets.SplineAssets.Values.Where(a => a.Class == "trees"))
        foreach (var group in asset.Meshes.GroupBy(m => m.File, StringComparer.Ordinal))
        {
            // Same original file role as the foliage, rather than *_shadow.im.
            // Cast volumes use separate shadow roles and opaque black textures.
            if (group.Key.Contains("shadow", StringComparison.OrdinalIgnoreCase)) continue;
            bool Shade(SplineAssetMeshInfo entry)
            {
                var mesh = assets.Meshes[entry.MeshId]; var material = assets.Materials[mesh.MaterialId];
                return material.Name.Contains("*shadow*", StringComparison.OrdinalIgnoreCase) &&
                    mesh.AabbMin.Y == mesh.AabbMax.Y && mesh.AabbMin.Y > 0 &&
                    material.Texture is {} path && assets.Textures.TryGetValue(path, out var image) &&
                    image.HasAlpha && Enumerable.Range(0, image.Width * image.Height)
                        .Any(i => image.Rgba[i * 4 + 3] is > 0 and < 255);
            }
            int[] shades = group.Where(Shade).Select(m => m.MeshId).ToArray();
            if (shades.Length == 0) continue;
            foreach (var parent in group.Where(m => !Shade(m))) companions.Add(parent.MeshId, shades);
        }
        return companions;
    }

    internal sealed record AuthoredShadeIndex98(IReadOnlyDictionary<int, int[]> Companions,
        IReadOnlySet<int> ShadeIds);

    internal static AuthoredShadeIndex98 BuildAuthoredShadeIndex98(SceneAssets assets)
    {
        var companions = ShadeCompanions(assets);
        return new(companions, companions.Values.SelectMany(x => x).ToHashSet());
    }

    public static int AppendAuthoredShades(SceneAssets assets, List<SplinePlacement> placements)
        => AppendAuthoredShades98(assets, placements, BuildAuthoredShadeIndex98(assets));

    internal static int AppendAuthoredShades98(SceneAssets assets, List<SplinePlacement> placements,
        AuthoredShadeIndex98 index)
    {
        var companions = index.Companions;
        if (companions.Count == 0 || placements.Count == 0) return 0;
        var emitted = placements.Where(p => index.ShadeIds.Contains(p.MeshId))
            .Select(p => (p.MeshId, p.Model)).ToHashSet();
        int count = placements.Count, added = 0;
        for (int i = 0; i < count; i++)
        {
            var parent = placements[i];
            if (parent.Class != "trees" || !companions.TryGetValue(parent.MeshId, out var shades)) continue;
            foreach (int id in shades)
            {
                if (!emitted.Add((id, parent.Model))) continue;
                var mesh = assets.Meshes[id];
                var lo = new Vector3(float.MaxValue); var hi = new Vector3(float.MinValue);
                for (int c = 0; c < 8; c++)
                {
                    var p = Vector3.TransformPosition(new Vector3(
                        (c & 1) == 0 ? mesh.AabbMin.X : mesh.AabbMax.X,
                        (c & 2) == 0 ? mesh.AabbMin.Y : mesh.AabbMax.Y,
                        (c & 4) == 0 ? mesh.AabbMin.Z : mesh.AabbMax.Z), parent.Model);
                    lo = Vector3.ComponentMin(lo, p); hi = Vector3.ComponentMax(hi, p);
                }
                placements.Add(new SplinePlacement { MeshId = id, Model = parent.Model,
                    WorldMin = lo, WorldMax = hi, Class = parent.Class, Kuid = parent.Kuid });
                added++;
            }
        }
        return added;
    }
}
