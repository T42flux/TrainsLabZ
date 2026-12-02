using System.Text.Json;

namespace TrainzLab.Assets;

internal sealed record HighlandStaticExpansion98(IReadOnlySet<int> NightMeshes, string SoundCatalogueSha256)
{
    internal const string SoundCatalogue = "catalog-highland-static-expansion.json";
}

public sealed partial class SceneAssets
{
    internal HighlandStaticExpansion98? HighlandStaticExpansion98 { get; init; }
}

public static partial class AssetLoader
{
    private static HighlandStaticExpansion98? AppendHighlandStaticExpansion98(string mapDirectory, string catalogue,
        JsonElement map, AuthoredTerrainData? terrain, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements,
        List<ExternalSceneryActorBank98> actorBanks)
    {
        if (!map.TryGetProperty("externalHighlandStaticExpansion98", out var declaration)) return null;
        const string Obs = "0633f923563ced4f9c085ec9f309d1ee0f78730cd908e894b21213eb443c9cb8";
        const string Graph = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
        const string Receipt = "59e0346e437a2483aacb801a1fbc2e093d014a23606f9b66e4f91d3a83d5bb31";
        const string DirectoryName = "external-highland-static-expansion";
        if (map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != HighlandRouteKuid98 || terrain is null ||
            terrain.RouteSha256 != Graph || Path.GetFileName(mapDirectory) != "highland-valley-industries-trs22" ||
            declaration.GetProperty("receiptSha256").GetString() != Receipt)
            throw new InvalidDataException("The Highland scenery expansion requires the exact source route.");
        string directory = Path.Combine(mapDirectory, DirectoryName);
        using var proof = ReadNorthbaySceneryJson98(directory, "receipt.json", 64 * 1024, Receipt);
        var source = proof.RootElement;
        if (source.GetProperty("schema").GetString() != "trainzlab-highland-static-expansion/1" ||
            source.GetProperty("graphSha256").GetString() != Graph || source.GetProperty("sourceObsSha256").GetString() != Obs ||
            source.GetProperty("existingPlacementParts").GetInt32() != placements.Count)
            throw new InvalidDataException("The Highland scenery expansion would change existing placement owners.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "source_scenery.json"), 8 * 1024 * 1024,
            source.GetProperty("bindingsSha256").GetString());
        int meshStart = meshes.Count;
        int sceneStart = placements.Count;
        AppendExternalScenery98(mapDirectory, catalogue, declaration, HighlandRouteKuid98, Obs, terrain,
            materials, meshes, textures, placements, actorBanks, DirectoryName);
        int count = meshes.Count - meshStart;
        if (count != source.GetProperty("meshes").GetInt32() || placements.Count - sceneStart != source.GetProperty("placementParts").GetInt32())
            throw new InvalidDataException("The Highland scenery expansion no longer owns its exact geometry and placement counts.");
        var night = new HashSet<int>();
        foreach (var row in source.GetProperty("localNightMeshes").EnumerateArray())
        {
            int id = row.GetInt32();
            if ((uint)id >= (uint)count || !night.Add(meshStart + id))
                throw new InvalidDataException("A Highland night mesh has no unique authored model part.");
        }
        return new(night, source.GetProperty("soundCatalogueSha256").GetString()!);
    }
}
