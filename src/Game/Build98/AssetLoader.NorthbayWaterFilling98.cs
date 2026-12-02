using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static void AppendNorthbayWaterFilling98(string assetsDirectory, string mapDirectory, string catalogue,
        List<MaterialData> materials, List<MeshData> meshes, Dictionary<string, TextureImage> textures,
        List<SceneryPlacementData> placements)
    {
        if (!NorthbayTrackTargets98.IsNorthbay(mapDirectory)) return;
        using var recipe = NorthbayWaterFilling98.Open(mapDirectory);
        if (recipe is null) return;
        string directory = Path.Combine(mapDirectory, NorthbayWaterFilling98.DirectoryName);
        var source = NativeIndustrySource83.Load(mapDirectory);
        var owners = source.Industries.Where(owner => owner.NorthbayWaterFilling98).ToArray();
        if (owners.Length != 10) throw new InvalidDataException("Northbay water geometry has no exact route owners.");
        var members = recipe.RootElement.GetProperty("members");
        foreach (var member in members.EnumerateObject())
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, member.Name), 512 * 1024, member.Value.GetString());
        if (File.Exists(Path.Combine(directory, "textures.json")) || File.Exists(Path.Combine(directory, "gloss.json")))
            throw new InvalidDataException("Unexpected water tank material override.");
        int first = LoadPortableCatalogueGeometry98(catalogue, directory, materials, meshes, textures, out int count);
        string[] bones = recipe.RootElement.GetProperty("parents").EnumerateArray().Select(value => value.GetString()!).ToArray();
        if (count != 6 || count != bones.Length) throw new InvalidDataException("Northbay tank geometry has a foreign part list.");
        var idle = new IndustryAnimationClock922(assetsDirectory, owners[0].Kuid, true);
        var poses = bones.Select(bone => idle.Pose("default", bone)
            ?? throw new InvalidDataException("Northbay tank part has no original bind bone.")).ToArray();
        foreach (var owner in owners)
        {
            var p = owner.Position;
            for (int part = 0; part < count; part++)
                placements.Add(new SceneryPlacementData
                {
                    MeshId = first + part, Position = new(p.X, p.Z, -p.Y),
                    YawDeg = MathHelper.RadiansToDegrees((float)owner.Rotation),
                    Name = owner.Name, SourceAttached = true, IndustryRecordOffset98 = owner.RecordOffset,
                    IndustryBone98 = bones[part], IndustryIdlePose98 = poses[part]
                });
        }
    }
}
