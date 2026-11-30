using System.Text.Json;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static void AppendHighlandPlacementBase98(string mapDirectory, string catalogue, JsonElement map,
        JsonElement declaration, AuthoredTerrainData? terrain, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements)
    {
        const string Route = "852338:100184:0";
        const string Graph = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
        const string Obs = "0633f923563ced4f9c085ec9f309d1ee0f78730cd908e894b21213eb443c9cb8";
        const string Pin = "3e63bd6ad0f537d885f723677a457fd7943854cbd9ff3791d718644f1b9637eb";
        if (terrain is null || terrain.RouteSha256 != Graph || map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != Route ||
            map.GetProperty("scenery").GetString() != "scenery.bin" || declaration.GetProperty("sha256").GetString() != Pin)
            throw new InvalidDataException("The Highland placement base requires its exact private route and TLSP.");
        string directory = Path.Combine(mapDirectory, "external-highland-placement-base");
        using var source = ReadNorthbaySceneryJson98(directory, "placement-base.json", 64 * 1024, Pin);
        var row = source.RootElement;
        if (row.GetProperty("schema").GetString() != "trainzlab-highland-placement-base/1" ||
            row.GetProperty("routeKuid").GetString() != Route || row.GetProperty("graphSha256").GetString() != Graph ||
            row.GetProperty("sourceObsSha256").GetString() != Obs || placements.Count != row.GetProperty("preservedSupplementParts").GetInt32())
            throw new InvalidDataException("Highland's ordinary base and original supplement placement owners differ.");
        using var receipt = ReadNorthbaySceneryJson98(directory, "receipt.json", 64 * 1024,
            row.GetProperty("geometryReceiptSha256").GetString());
        var members = receipt.RootElement.GetProperty("fileHashes");
        foreach (string filename in new[] { "meshes.bin", "materials.json" })
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, filename), 4 * 1024 * 1024, members.GetProperty(filename).GetString());
        string tlsp = Path.Combine(mapDirectory, "scenery.bin");
        _ = PreparedLocalVehicleStore98.Read(tlsp, 1024 * 1024, row.GetProperty("tlspSha256").GetString());
        int meshStart = LoadPortableCatalogueGeometry98(catalogue, directory, materials, meshes, textures, out int count);
        var encoded = LoadScenery(tlsp, count);
        if (count != row.GetProperty("localMeshes").GetInt32() || encoded.Count != row.GetProperty("placementParts").GetInt32())
            throw new InvalidDataException("Highland's TLSP placement base does not cover its exact parts.");
        var names = TrainzLab.Engine.NativeMapNameSource.Load(mapDirectory);
        int placement = 0;
        foreach (var actor in row.GetProperty("actors").EnumerateArray())
        {
            uint id = actor.GetProperty("recordId").GetUInt32();
            if (!names.TryActor("route:native:route:" + id, out var name))
                throw new InvalidDataException("Highland placement has no saved actor identity: " + id);
            var words = actor.GetProperty("sourcePoseWords").EnumerateArray().Select(word => word.GetUInt32()).ToArray();
            var pose = DecodeExternalSceneryPose98(words, terrain.Grids, savedElevation: true);
            var expected = actor.GetProperty("localMeshParts");
            var indices = actor.GetProperty("localPlacementIndices");
            if (expected.GetArrayLength() != indices.GetArrayLength())
                throw new InvalidDataException("Highland base actor span differs from its local mesh parts: " + id);
            for (int i = 0; i < expected.GetArrayLength(); i++)
            {
                var part = encoded[placement];
                if (indices[i].GetInt32() != placement || part.MeshId != expected[i].GetInt32() || part.Position != pose.Position ||
                    MathF.Abs(part.YawDeg - pose.YawDegrees) > .0001f || part.Name != name.AuthoredName || part.Scale != 1f)
                    throw new InvalidDataException("Highland TLSP transform differs from the original saved placement: " + id);
                placements.Add(new() { MeshId = meshStart + part.MeshId, Position = pose.Position, Name = part.Name,
                    YawDeg = pose.YawDegrees, Scale = part.Scale, NativeSceneryOrientation98 = pose.Orientation });
                placement++;
            }
        }
        if (placement != encoded.Count) throw new InvalidDataException("Unread Highland TLSP placement rows.");
        LoadNativeAttachments(mapDirectory, placements);
    }
}
