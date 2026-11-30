using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

internal sealed record HighlandTurntableVisuals98(
    IReadOnlyDictionary<int, int[]> PlacementsByOwner, IReadOnlyDictionary<int, int> SpinnerOwnerByPlacement);

public sealed partial class SceneAssets
{
    internal HighlandTurntableVisuals98? HighlandTurntableVisuals98 { get; init; }
}

public static partial class AssetLoader
{
    private const string HighlandTurntableVisualSha98 = "cc2e96546b721b2d82cc22ed119fbba5d511dac343a413efc7ec930c49888680";

    private static HighlandTurntableVisuals98? AppendHighlandTurntableVisuals98(string mapDirectory, string catalogue,
        JsonElement map, AuthoredRouteData? route, List<MeshData> meshes, List<SceneryPlacementData> placements)
    {
        if (!map.TryGetProperty("externalHighlandTurntableVisuals98", out var declaration))
            return null;
        if (Path.GetFileName(mapDirectory) != HighlandCompoundDriver98.Map ||
            !map.GetProperty("routePreparationOnly98").GetBoolean() ||
            map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != HighlandRouteKuid98 ||
            declaration.GetProperty("sha256").GetString() != HighlandTurntableVisualSha98)
            throw new InvalidDataException("The turntable overlay requires the exact private Highland route.");
        using var input = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(
            Path.Combine(mapDirectory, "highland-turntable-visuals.json"), 16 * 1024, HighlandTurntableVisualSha98));
        var root = input.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-highland-turntable-visuals/1" ||
            root.GetProperty("route").GetString() != HighlandRouteKuid98 ||
            route?.Sha256 != root.GetProperty("graphSha256").GetString() ||
            placements.Count != root.GetProperty("precedingPlacements").GetInt32())
            throw new InvalidDataException("The Highland turntable overlay has a different graph or scenery placement prefix.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "source_scenery.json"), 8 * 1024 * 1024,
            root.GetProperty("sourceScenerySha256").GetString());
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "special_records.json"), 64 * 1024,
            root.GetProperty("specialRecordsSha256").GetString());
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(catalogue, "manifest.json"), 8 * 1024 * 1024,
            root.GetProperty("baseCatalogueSha256").GetString());
        string meshPath = Path.Combine(catalogue, "meshes.bin");
        UserSessionRegistry93.NoLinks(meshPath);
        using (var stream = File.OpenRead(meshPath))
            if (stream.Length > 64 * 1024 * 1024 ||
                Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant() != root.GetProperty("baseMeshSha256").GetString())
                throw new InvalidDataException("The Highland turntable's installed AUS_2 mesh bank differs.");

        var parts = root.GetProperty("parts").EnumerateArray().ToArray();
        var meshIds = new int[parts.Length];
        if (parts.Length != 5) throw new InvalidDataException("The AUS_2 part count differs from source.");
        for (int index = 0; index < parts.Length; index++)
        {
            var part = parts[index];
            int id = part.GetProperty("meshId").GetInt32();
            if (id != 976 + index || (uint)id >= (uint)meshes.Count ||
                meshes[id].MaterialId != part.GetProperty("material").GetInt32() ||
                part.GetProperty("mode").GetString() != (index == 4 ? "mode1" : "mode0"))
                throw new InvalidDataException("The Highland AUS_2 part differs from its original mode and material.");
            string texture = part.GetProperty("texture").GetString()!;
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(catalogue, texture), 8 * 1024 * 1024,
                part.GetProperty("textureSha256").GetString());
            meshIds[index] = id;
        }

        var byOwner = new Dictionary<int, int[]>();
        var moving = new Dictionary<int, int>();
        var active = root.GetProperty("active").EnumerateArray().ToArray();
        if (active.Length != 2 || root.GetProperty("dormantId").GetInt32() != 710)
            throw new InvalidDataException("The Highland active and dormant turntable census differs.");
        foreach (var row in active)
        {
            int offset = row.GetProperty("recordOffset").GetInt32();
            uint deck = row.GetProperty("deck").GetUInt32();
            int spinner = row.GetProperty("spinnerIndex").GetInt32();
            var indices = row.GetProperty("partIndices").EnumerateArray().Select(value => value.GetInt32()).ToArray();
            if (!indices.SequenceEqual(Enumerable.Range(placements.Count, meshIds.Length)) ||
                spinner != indices[^1] || !byOwner.TryAdd(offset, indices) || !moving.TryAdd(spinner, offset) ||
                !route!.Links.TryGetValue(deck, out var link) || link.Kind != "tSkt")
                throw new InvalidDataException("The Highland turntable parts need their exact original owner and placement indices.");
            var pos = row.GetProperty("position");
            var pivot = new Vector3(pos[0].GetSingle(), pos[1].GetSingle(), pos[2].GetSingle());
            float yaw = MathHelper.RadiansToDegrees(row.GetProperty("rotationRad").GetSingle());
            foreach (int mesh in meshIds)
                placements.Add(new SceneryPlacementData
                {
                    MeshId = mesh, Name = "Tside_Turntable_AUS_2", Position = pivot, YawDeg = yaw, Scale = 1f
                });
        }
        return new(byOwner, moving);
    }
}
