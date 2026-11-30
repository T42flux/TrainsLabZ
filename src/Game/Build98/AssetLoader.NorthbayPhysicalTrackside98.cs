using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private const string NorthbayPhysicalTracksideReceipt98 = "42563117d3ec9416681c349f36a2ba51af8e09049ea929cf0b28a2be1db3a315";

    private static void AppendNorthbayPhysicalTrackside98(string mapDirectory, string catalogue, JsonElement map,
        AuthoredRouteData? route, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements)
    {
        if (!map.TryGetProperty("externalNorthbayPhysicalTrackside98", out var declaration))
            return;
        if (!NorthbayTrackTargets98.IsNorthbay(mapDirectory) ||
            !map.GetProperty("routePreparationOnly98").GetBoolean() ||
            map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != NorthbayRouteKuid98 ||
            route?.Sha256 != "627a1e2a12f018e6dd2662f384cfb4731426e56cdec805ba357f1e9f3e55b7c5" ||
            declaration.GetProperty("receiptSha256").GetString() != NorthbayPhysicalTracksideReceipt98)
            throw new InvalidDataException("Physical trackside models require the pinned private Northbay map.");

        string directory = Path.Combine(mapDirectory, "external-northbay-physical-trackside");
        using var receipt = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(
            Path.Combine(directory, "receipt.json"), 64 * 1024, NorthbayPhysicalTracksideReceipt98));
        var bank = receipt.RootElement;
        if (bank.GetProperty("schema").GetString() != "trainzlab-northbay-physical-trackside/1" ||
            bank.GetProperty("routeKuid").GetString() != NorthbayRouteKuid98 ||
            bank.GetProperty("trackSha256").GetString() != route.Sha256 ||
            !bank.GetProperty("localUseOnly").GetBoolean() || bank.GetProperty("actorCount").GetInt32() != 51)
            throw new InvalidDataException("Unexpected Northbay physical trackside bank identity.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "native-source", "route", "mapfile.obs"),
            8 * 1024 * 1024, bank.GetProperty("obsSha256").GetString());

        var members = bank.GetProperty("members");
        foreach (var member in members.EnumerateObject())
        {
            if (member.Name is "placements.json") continue;
            if (member.Name is not ("meshes.bin" or "materials.json") &&
                (!member.Name.StartsWith("textures/", StringComparison.Ordinal) ||
                 member.Name["textures/".Length..] != Path.GetFileName(member.Name) ||
                 !member.Name.EndsWith(".png", StringComparison.Ordinal)))
                throw new InvalidDataException("Unexpected Northbay physical trackside member.");
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, member.Name), 2 * 1024 * 1024,
                member.Value.GetString());
        }
        foreach (string textureOverride in new[] { "textures.json", "gloss.json" })
            if (File.Exists(Path.Combine(directory, textureOverride)))
                throw new InvalidDataException("Unpinned Northbay trackside material override.");

        using var source = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(directory, "placements.json"),
            128 * 1024, members.GetProperty("placements.json").GetString()));
        var ownerIds = new HashSet<int>();
        var uses = new Dictionary<string, int>(StringComparer.Ordinal);
        var models = bank.GetProperty("models");
        int meshCount = bank.GetProperty("meshCount").GetInt32();
        var plan = new List<(int Mesh, Vector3 Pos, float Yaw, string Name)>();
        foreach (var row in source.RootElement.EnumerateArray())
        {
            if (!ownerIds.Add(row.GetProperty("actor").GetInt32()) || row.GetProperty("tag").GetString() != "2Ost" ||
                !route.Links.TryGetValue(row.GetProperty("handle").GetUInt32(), out var link) || link.Kind != "tSkt")
                throw new InvalidDataException("Northbay physical trackside loses its original rail owner.");
            string key = row.GetProperty("selected").GetString()!;
            var model = models.GetProperty(key);
            var point = row.GetProperty("savedPos");
            var position = new Vector3(point[0].GetSingle(), point[1].GetSingle(), point[2].GetSingle());
            float yaw = row.GetProperty("yaw").GetSingle();
            if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z) ||
                !float.IsFinite(yaw))
                throw new InvalidDataException("Northbay physical trackside has an invalid pose.");
            uses[key] = uses.GetValueOrDefault(key) + 1;
            foreach (var part in model.GetProperty("parts").EnumerateArray())
            {
                int id = part.GetInt32();
                if ((uint)id >= (uint)meshCount)
                    throw new InvalidDataException("Foreign Northbay physical trackside mesh part.");
                plan.Add((id, position, yaw, model.GetProperty("name").GetString()!));
            }
        }
        if (ownerIds.Count != 51 || models.EnumerateObject().Any(entry =>
                uses.GetValueOrDefault(entry.Name) != entry.Value.GetProperty("uses").GetInt32()))
            throw new InvalidDataException("Northbay physical trackside owner counts differ.");

        int first = LoadPortableCatalogueGeometry98(catalogue, directory, materials, meshes, textures, out int loaded);
        if (loaded != meshCount)
            throw new InvalidDataException("Northbay physical trackside mesh count differs.");
        foreach (var part in plan)
            placements.Add(new SceneryPlacementData
            {
                MeshId = first + part.Mesh, Position = part.Pos, YawDeg = part.Yaw, Name = part.Name, SourceAttached = true
            });
    }
}
