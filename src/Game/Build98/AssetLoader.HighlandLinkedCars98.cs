using System.Text.Json;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static void AppendHighlandSupportTowers98(string mapDirectory, string catalogue,
        JsonElement map, AuthoredTerrainData? terrain, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements,
        List<ExternalSceneryActorBank98> actorBanks)
    {
        if (!map.TryGetProperty("externalHighlandSupportTowers98", out var declaration)) return;
        const string bank = "external-highland-support-towers";
        const string receipt = "d4c97ed071354790241b5e982fe507c3d93f716bf35e496e7d9ab55b39393710";
        const string obs = "0633f923563ced4f9c085ec9f309d1ee0f78730cd908e894b21213eb443c9cb8";
        if (terrain is null || placements.Count != 1149 || !map.GetProperty("routePreparationOnly98").GetBoolean() ||
            map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != HighlandRouteKuid98 ||
            declaration.GetProperty("receiptSha256").GetString() != receipt ||
            map.GetProperty("externalHighlandLinkedCars98").GetProperty("receiptSha256").GetString() != HighlandLinkedCarsReceipt98)
            throw new InvalidDataException("Highland support towers require their original private route and placement prefix.");
        string directory = Path.Combine(mapDirectory, bank);
        using var source = ReadNorthbaySceneryJson98(directory, "receipt.json", 8192, receipt);
        var row = source.RootElement;
        if (!row.GetProperty("localUseOnly").GetBoolean() || row.GetProperty("coveredActors").GetInt32() != 6)
            throw new InvalidDataException("The Highland tower receipt has a foreign scope.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "source_scenery.json"), 8 * 1024 * 1024,
            row.GetProperty("bindingsSha256").GetString());
        foreach (var file in row.GetProperty("fileHashes").EnumerateObject())
        {
            if (file.Name is "meshes.bin" or "materials.json" or "scenery.json") continue;
            if (file.Name is not ("packed-owners.json" or "ATTRIBUTION.txt") && file.Name != "textures/" + file.Value.GetString() + ".png")
                throw new InvalidDataException("Unexpected Highland tower member: " + file.Name);
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, file.Name), 8 * 1024 * 1024, file.Value.GetString());
        }
        if (File.Exists(Path.Combine(directory, "textures.json")) || File.Exists(Path.Combine(directory, "gloss.json")))
            throw new InvalidDataException("Unpinned Highland tower material override.");
        int firstMesh = meshes.Count;
        AppendExternalScenery98(mapDirectory, catalogue, declaration, HighlandRouteKuid98, obs, terrain,
            materials, meshes, textures, placements, actorBanks, bank);
        if (meshes.Count != firstMesh + 2 || placements.Count != 1161)
            throw new InvalidDataException("The Highland tower placement extent changed.");
    }

    private const string HighlandLinkedCarsReceipt98 = "e376bd22489b3f69fe5197decc736ceedc582da6c0c5375b2f388511db221145";

    private static HighlandStaticExpansion98? AppendHighlandLinkedCars98(string mapDirectory, string catalogue,
        JsonElement map, AuthoredTerrainData? terrain, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements,
        HighlandStaticExpansion98? expansion, List<ExternalSceneryActorBank98> actorBanks)
    {
        if (!map.TryGetProperty("externalHighlandLinkedCars98", out var declaration))
            return expansion;
        const string Bank = "external-highland-linked-cars";
        const string Obs = "0633f923563ced4f9c085ec9f309d1ee0f78730cd908e894b21213eb443c9cb8";
        if (!map.GetProperty("routePreparationOnly98").GetBoolean() || terrain is null || expansion is null ||
            map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != HighlandRouteKuid98 ||
            declaration.GetProperty("receiptSha256").GetString() != HighlandLinkedCarsReceipt98)
            throw new InvalidDataException("Linked scenery requires the original private Highland source.");
        string directory = Path.Combine(mapDirectory, Bank);
        using var proof = ReadNorthbaySceneryJson98(directory, "receipt.json", 64 * 1024, HighlandLinkedCarsReceipt98);
        var source = proof.RootElement;
        if (source.GetProperty("schema").GetString() != "trainzlab-highland-linked-cars/1" ||
            source.GetProperty("graphSha256").GetString() != terrain.RouteSha256 ||
            source.GetProperty("coveredActors").GetInt32() != 14 || !source.GetProperty("localUseOnly").GetBoolean())
            throw new InvalidDataException("Unexpected Highland linked scenery owner identity.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "source_scenery.json"), 8 * 1024 * 1024,
            source.GetProperty("bindingsSha256").GetString());
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, "packed-owners.json"), 64 * 1024,
            source.GetProperty("fileHashes").GetProperty("packed-owners.json").GetString());
        if (File.Exists(Path.Combine(directory, "textures.json")) || File.Exists(Path.Combine(directory, "gloss.json")))
            throw new InvalidDataException("Unpinned Highland linked scenery material source.");

        int meshStart = meshes.Count;
        int placementStart = placements.Count;
        AppendExternalScenery98(mapDirectory, catalogue, declaration, HighlandRouteKuid98, Obs, terrain,
            materials, meshes, textures, placements, actorBanks, Bank);
        if (meshes.Count - meshStart != source.GetProperty("meshes").GetInt32() ||
            placements.Count - placementStart != source.GetProperty("placementParts").GetInt32())
            throw new InvalidDataException("Unexpected Highland linked scenery geometry total.");
        var night = new HashSet<int>(expansion.NightMeshes);
        foreach (var row in source.GetProperty("localNightMeshes").EnumerateArray())
        {
            int id = row.GetInt32();
            if ((uint)id >= (uint)(meshes.Count - meshStart) || !night.Add(meshStart + id))
                throw new InvalidDataException("Highland linked scenery night mesh has no unique source.");
        }
        return expansion with { NightMeshes = night };
    }
}
