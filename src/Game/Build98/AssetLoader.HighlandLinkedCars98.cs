using System.Text.Json;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private const string HighlandLinkedCarsReceipt98 = "e376bd22489b3f69fe5197decc736ceedc582da6c0c5375b2f388511db221145";

    private static HighlandStaticExpansion98? AppendHighlandLinkedCars98(string mapDirectory, string catalogue,
        JsonElement map, AuthoredTerrainData? terrain, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements,
        HighlandStaticExpansion98? expansion)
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
            materials, meshes, textures, placements, Bank);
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
