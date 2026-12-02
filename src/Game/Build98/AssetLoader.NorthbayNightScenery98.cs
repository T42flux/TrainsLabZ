using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    internal IReadOnlySet<int>? NorthbayNightMeshes98 { get; init; }
}

public static partial class AssetLoader
{
    private static IReadOnlySet<int>? AppendNorthbayNightScenery98(string mapDirectory, string catalogue,
        JsonElement map, AuthoredTerrainData? terrain, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements,
        List<ExternalSceneryActorBank98> actorBanks)
    {
        if (!map.TryGetProperty("externalNorthbayNightScenery98", out var declaration)) return null;
        const string directoryName = "external-northbay-night-scenery";
        const string receiptSha = "9fe283e2871c18d460b969ae9ae31cacce2f0b6b32144179145aab8a7d8cc245";
        const string baseSha = "bf43bf44040062cec9b8ee4aac9f2ff8c8b19339ae4c022bdf8417b4c1045ab2";
        const string obsSha = "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb";
        const string groundSha = "557dcfd4e957fd5f9bffeb43f5762f5dda9457df9fbce670ba1826d4bfc0029a";
        if (!NorthbayTrackTargets98.IsNorthbay(mapDirectory) || !map.GetProperty("routePreparationOnly98").GetBoolean() ||
            terrain is null || terrain.SourceSha256 != groundSha ||
            map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != NorthbayRouteKuid98 ||
            declaration.GetProperty("receiptSha256").GetString() != receiptSha ||
            map.GetProperty("externalNorthbayScenery98").GetProperty("receiptSha256").GetString() != baseSha)
            throw new InvalidDataException("Northbay's night supplement requires the exact private TS10 scenery bank.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "native-source", "route", "mapfile.obs"),
            8 * 1024 * 1024, obsSha);

        string directory = Path.Combine(mapDirectory, directoryName);
        using var proof = ReadNorthbaySceneryJson98(directory, "receipt.json", 128 * 1024, receiptSha);
        var row = proof.RootElement;
        if (row.GetProperty("schema").GetString() != "trainzlab-northbay-night-scenery/1" ||
            row.GetProperty("routeKuid").GetString() != NorthbayRouteKuid98 ||
            row.GetProperty("sourceObsSha256").GetString() != obsSha ||
            row.GetProperty("baseReceiptSha256").GetString() != baseSha ||
            !row.GetProperty("localUseOnly").GetBoolean())
            throw new InvalidDataException("Northbay's night scenery receipt belongs to another route.");
        foreach (var member in row.GetProperty("fileHashes").EnumerateObject())
        {
            if (member.Name is "materials.json" or "scenery.json" or "meshes.bin") continue;
            const string prefix = "textures/";
            if (!member.Name.StartsWith(prefix, StringComparison.Ordinal) ||
                member.Name[prefix.Length..] != member.Value.GetString() + ".png")
                throw new InvalidDataException("A Northbay night texture is outside its content-addressed bank.");
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, member.Name), 8 * 1024 * 1024, member.Value.GetString());
        }
        if (File.Exists(Path.Combine(directory, "textures.json")) || File.Exists(Path.Combine(directory, "gloss.json")))
            throw new InvalidDataException("Unexpected Northbay night scenery material override.");

        int offset = meshes.Count;
        int firstPlacement = placements.Count;
        AppendExternalScenery98(mapDirectory, catalogue, declaration, NorthbayRouteKuid98, obsSha, terrain,
            materials, meshes, textures, placements, actorBanks, directoryName);
        int count = meshes.Count - offset;
        if (count != row.GetProperty("meshes").GetInt32() ||
            placements.Count - firstPlacement != row.GetProperty("placementParts").GetInt32())
            throw new InvalidDataException("The Northbay night supplement placement extent differs from its receipt.");
        var night = new HashSet<int>();
        foreach (var part in row.GetProperty("localNightMeshes").EnumerateArray())
        {
            int mesh = part.GetInt32();
            if ((uint)mesh >= count || !night.Add(offset + mesh))
                throw new InvalidDataException("A Northbay night mesh does not own one authored part.");
        }
        int nightPlacements = 0;
        for (int i = firstPlacement; i < placements.Count; i++)
            if (night.Contains(placements[i].MeshId)) nightPlacements++;
        if (nightPlacements != row.GetProperty("nightPlacementParts").GetInt32())
            throw new InvalidDataException("The Northbay night mesh placement census changed.");
        return night;
    }
}
