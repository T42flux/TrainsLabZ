using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal sealed record RosworthUkPointMotorResource98(IReadOnlyList<int> SharedModeMeshIds)
{
    internal static readonly SurveyorNativeKuid Key = new(24166, 67906);
    internal const float LateralOffset = 0f;
    internal const string Name = "UK Point Motor";
    internal const string SourceConfigSha256 = "d32d3a4ac1ac679c6ec3a812d584b2afb4e8f153df497ecbca51ebf239604d83";
}

public static partial class AssetLoader
{
    private static void RegisterRosworthUkPointMotor98(string mapId, LocalKuidAddons98 loaded,
        List<MaterialData> materials, List<MeshData> meshes, Dictionary<string, TextureImage> textures)
    {
        if (mapId != NativeRouteContent111.Rosworth ||
            Environment.GetEnvironmentVariable("TRAINZLAB_LOCAL_UK_POINT_MOTOR98") is not { Length: > 0 } directory)
            return;

        try
        {
            var parts = ReadLocalUkPointMotor98(Path.GetFullPath(directory));
            var addedTextures = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
            var addedMaterials = new List<MaterialData>(parts.Length);
            var addedMeshes = new List<MeshData>(parts.Length);
            foreach (var part in parts)
            {
                var source = part.Texture;
                string hash = source.SourcePngSha256922!;
                string key = $"addons/textures/{hash}.png";
                if (!textures.TryGetValue(key, out var present))
                {
                    var image = new TextureImage
                    {
                        Path = key, SourcePngPath922 = source.SourcePngPath922, SourcePngSha256922 = hash,
                        Width = source.Width, Height = source.Height, HasAlpha = source.HasAlpha, Rgba = []
                    };
                    image.ReleaseReconstructiblePixels922();
                    addedTextures.TryAdd(key, image);
                }
                else if (present.SourcePngSha256922 != hash)
                    throw new InvalidDataException("Existing texture does not match the UK Point Motor content key.");

                int materialId = materials.Count + addedMaterials.Count;
                addedMaterials.Add(new MaterialData
                {
                    Id = materialId, Name = part.Material.Name, Texture = key,
                    BaseColor = part.Material.BaseColor, DoubleSided = part.Material.DoubleSided,
                });
                addedMeshes.Add(new MeshData
                {
                    Name = part.Mesh.Name, MaterialId = materialId,
                    Vertices = part.Mesh.Vertices, Indices = part.Mesh.Indices,
                    AabbMin = part.Mesh.AabbMin, AabbMax = part.Mesh.AabbMax
                });
            }

            var meshIds = Array.AsReadOnly(Enumerable.Range(meshes.Count, addedMeshes.Count).ToArray());
            foreach (var (key, image) in addedTextures) textures.Add(key, image);
            materials.AddRange(addedMaterials);
            meshes.AddRange(addedMeshes);
            loaded.UkPointMotor98 = new(meshIds);
        }
        catch (Exception error) when (LocalAddonDataError98(error))
        {
            string message = $"{RosworthUkPointMotorResource98.Name}: {error.Message}";
            loaded.Failures.Add((RosworthUkPointMotorResource98.Key.ToString(), message, error.ToString()));
            Console.Error.WriteLine(message);
        }
    }
}
