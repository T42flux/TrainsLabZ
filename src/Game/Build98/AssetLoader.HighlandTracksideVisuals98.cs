using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private const string HighlandTracksideMeshReceipt98 = "69637368b0a48672bb83b1dccbbe9da7c72760318b14b19796bbcffb95a1fcd2";
    private const string HighlandTracksideAttachmentSha98 = "46118f9e2f5c086d842bbdff9a4e84dfa3059e2bca404bc058374921d274a5f6";

    private static IReadOnlyDictionary<string, HighlandSearchlight98>? AppendHighlandTracksideVisuals98(
        string assets, string mapDirectory, string catalogue,
        JsonElement map, AuthoredRouteData? route, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements)
    {
        if (!map.TryGetProperty("externalHighlandTracksideVisuals98", out var declaration))
            return null;
        if (!HighlandTrackTargets98.IsMap(mapDirectory) || route?.Sha256 != HighlandProfile4Placement98.TrackSha ||
            !map.GetProperty("routePreparationOnly98").GetBoolean() ||
            map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != HighlandRouteKuid98 ||
            declaration.GetProperty("receiptSha256").GetString() != HighlandTracksideMeshReceipt98)
            throw new InvalidDataException("Trackside presentation requires the exact private Highland route.");

        string directory = Path.Combine(mapDirectory, "external-highland-trackside-visuals");
        using var receipt = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(
            Path.Combine(directory, "receipt.json"), 1024 * 1024, HighlandTracksideMeshReceipt98));
        using var attachments = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(
            Path.Combine(mapDirectory, "source_attachments.json"), 1024 * 1024, HighlandTracksideAttachmentSha98));
        var bank = receipt.RootElement;
        var source = attachments.RootElement;
        if (bank.GetProperty("schema").GetString() != "trainzlab-highland-trackside-visual-sources/1" ||
            bank.GetProperty("routeKuid").GetString() != HighlandRouteKuid98 ||
            source.GetProperty("schema").GetString() != "native-source-attachments/1" ||
            source.GetProperty("routeKuid").GetString() != HighlandRouteKuid98 ||
            source.GetProperty("trackSha256").GetString() != route.Sha256)
            throw new InvalidDataException("Highland trackside mesh and attachment sources do not agree.");

        foreach (var member in bank.GetProperty("members").EnumerateObject())
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, member.Name), 16 * 1024 * 1024,
                member.Value.GetString());
        foreach (string optional in new[] { "textures.json", "gloss.json" })
            if (File.Exists(Path.Combine(directory, optional)))
                throw new InvalidDataException("Highland trackside bank has an unpinned geometry input.");

        var sourceModels = bank.GetProperty("sourceModels");
        int meshCount = bank.GetProperty("meshCount").GetInt32();
        var prepared = new List<(int Part, Vector3 Position, float Yaw, string Name)>();
        var modelUses = new Dictionary<string, int>(StringComparer.Ordinal);
        var aspects = new Dictionary<string, IReadOnlyDictionary<int, HighlandSearchlight98.Aspect>>(StringComparer.Ordinal);
        var lamps = new Dictionary<string, HighlandSearchlight98>(StringComparer.Ordinal);
        var offsets = new HashSet<int>();
        foreach (var row in source.GetProperty("instances").EnumerateArray())
        {
            string kind = row.GetProperty("tag").GetString()!;
            string kuid = row.GetProperty("kuid").GetString()!;
            if (!offsets.Add(row.GetProperty("recordOffset").GetInt32()) ||
                row.GetProperty("placementIndices").GetArrayLength() != 0)
                throw new InvalidDataException("A Highland trackside owner or prior placement was repeated.");
            if (!sourceModels.TryGetProperty(kuid, out var model)) continue;
            if (kind is not ("bOgs" or "2Ost") ||
                !route.Links.TryGetValue(row.GetProperty("resolvedHandle").GetUInt32(), out var link) || link.Kind != "tSkt" ||
                row.GetProperty("sourceKuid").GetString() != kuid + ":127")
                throw new InvalidDataException("A Highland trackside mesh loses its exact authored attachment.");
            var position = row.GetProperty("position");
            var point = new Vector3(position[0].GetSingle(), position[1].GetSingle(), position[2].GetSingle());
            float yaw = MathHelper.RadiansToDegrees(row.GetProperty("rotation").GetSingle());
            if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z) || !float.IsFinite(yaw))
                throw new InvalidDataException("A Highland trackside owner has an invalid cached source pose.");
            string name = row.GetProperty("name").GetString()!;
            modelUses[kuid] = modelUses.GetValueOrDefault(kuid) + 1;
            if (kuid is "-12:214" or "-12:24004")
            {
                if (!aspects.TryGetValue(kuid, out var table))
                    aspects.Add(kuid, table = HighlandSearchlight98.ReadAspects(assets, model));
                string actor = "native:route:" + row.GetProperty("recordId").GetUInt32();
                lamps.Add(actor, new(kuid, placements.Count + prepared.Count, table));
            }
            foreach (var value in model.GetProperty("parts").EnumerateArray())
            {
                int part = value.GetInt32();
                if ((uint)part >= (uint)meshCount) throw new InvalidDataException("Foreign Highland trackside mesh part.");
                prepared.Add((part, point, yaw, name));
            }
        }
        if (offsets.Count != 392 || modelUses.Values.Sum() != bank.GetProperty("actorUses").GetInt32() ||
            sourceModels.EnumerateObject().Any(model => modelUses.GetValueOrDefault(model.Name) !=
                model.Value.GetProperty("useCount").GetInt32()))
            throw new InvalidDataException("The Highland trackside drawing owners differ from the verified source count.");

        int firstMesh = LoadPortableCatalogueGeometry98(catalogue, directory, materials, meshes, textures, out int loaded);
        if (loaded != meshCount) throw new InvalidDataException("Highland trackside mesh part count differs.");
        foreach (var part in prepared)
            placements.Add(new SceneryPlacementData
            {
                MeshId = firstMesh + part.Part, Position = part.Position, YawDeg = part.Yaw,
                Name = part.Name, SourceAttached = true
            });
        if (lamps.Count != 185) throw new InvalidDataException("The Highland searchlight actor bank is incomplete.");
        return lamps;
    }
}
