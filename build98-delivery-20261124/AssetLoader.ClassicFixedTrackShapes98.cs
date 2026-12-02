#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static void AppendClassicFixedTrackShapes98(string mapId, string directory, string catalogue, JsonElement map,
        AuthoredRouteData? track, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements)
    {
        var declaration = RouteCatalogues98.Find(mapId)?.Catalogues.GetValueOrDefault("classicFixedTrackShapes");
        if (declaration is null) return;
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(
            Path.Combine(directory, declaration.File), 4 * 1024 * 1024, declaration.Sha256));
        var proof = document.RootElement;
        int first = placements.Count;
        if (proof.GetProperty("schema").GetString() != "trainzlab-classic-fixed-track-shapes/1" ||
            proof.GetProperty("map").GetString() != mapId ||
            proof.GetProperty("routeKuid").GetString() != map.GetProperty("sourceRoute").GetProperty("kuid").GetString() ||
            track is null || proof.GetProperty("trackSha256").GetString() != track.Sha256 ||
            proof.GetProperty("first").GetInt32() != first)
            throw new InvalidDataException("Fixed-track model bank differs from this route or placement order.");

        var obs = NativeObsPopulation93.ReadBank93("route/mapfile.obs", Read(
            "native-source/route/mapfile.obs", "obsSha256")).Where(actor => actor.Tag == 0x6d465854)
            .ToDictionary(actor => actor.Key.Id);
        using var scenery = JsonDocument.Parse(Read("source_scenery.json", "sceneSha256"));
        using var special = JsonDocument.Parse(Read("special_records.json", "sourceSpecialSha256"));
        var sceneRows = scenery.RootElement.GetProperty("records").EnumerateArray()
            .Where(row => row.GetProperty("tag").GetString() == "TXFm" && RouteBank(row))
            .ToDictionary(row => row.GetProperty("recordId").GetUInt32());
        var owners = special.RootElement.EnumerateArray()
            .Where(row => row.GetProperty("classification").GetString() == "fixedtrack" && RouteBank(row))
            .ToDictionary(row => row.GetProperty("recordId").GetUInt32());
        var models = new Dictionary<string, (string Name, int First, int Count)>(StringComparer.Ordinal);
        foreach (var model in proof.GetProperty("models").EnumerateObject())
        {
            int slot = model.Value.GetProperty("slot").GetInt32();
            var files = model.Value.GetProperty("files");
            if (slot != models.Count || !files.TryGetProperty("meshes.bin", out _) ||
                !files.TryGetProperty("materials.json", out _))
                throw new InvalidDataException("Fixed-track model lacks its original geometry or materials.");
            string root = Path.Combine(directory, "catalogues", "classic-fixed-track-shapes", slot.ToString(
                System.Globalization.CultureInfo.InvariantCulture));
            if (File.Exists(Path.Combine(root, "textures.json")) || File.Exists(Path.Combine(root, "gloss.json")))
                throw new InvalidDataException("Fixed-track geometry must use its authenticated material and texture members.");
            foreach (var member in files.EnumerateObject())
            {
                string pin = member.Value.GetString()!;
                if (pin.Length != 64 || !pin.All(Uri.IsHexDigit) ||
                    (member.Name is not ("meshes.bin" or "materials.json") && member.Name != "textures/" + pin + ".png"))
                    throw new InvalidDataException("Invalid fixed-track model member.");
                _ = PreparedLocalVehicleStore98.Read(Path.Combine(root, member.Name), 64 * 1024 * 1024, pin);
            }
            int start = ReadPortableCatalogueGeometry98(catalogue, root, materials, meshes, textures, out int count,
                readClassicLighting: true);
            if (count <= 0 || count != model.Value.GetProperty("parts").GetInt32())
                throw new InvalidDataException("Fixed-track drawable part count differs from the prepared model.");
            models.Add(model.Name, (model.Value.GetProperty("name").GetString()!, start, count));
        }
        var seen = new HashSet<uint>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        foreach (var identity in proof.GetProperty("actors").EnumerateArray())
        {
            uint id = identity.GetUInt32();
            if (!seen.Add(id) || !obs.TryGetValue(id, out var actor) ||
                !sceneRows.TryGetValue(id, out var row) || !owners.TryGetValue(id, out var owner) ||
                row.GetProperty("recordOffset").GetInt32() != actor.IdOffset + 4 ||
                row.GetProperty("sourceKuid").GetString() != actor.Resource.ToString() ||
                BitConverter.UInt32BitsToSingle(actor.Rotation1Bits) != 0 ||
                BitConverter.UInt32BitsToSingle(actor.Rotation2Bits) != 0)
                throw new InvalidDataException("Fixed-track placement differs from its original route actor.");
            _ = NativeRouteResourceAcquisition.ValidateFixedTrackOwner98(actor, owner, track.Links);
            string wire = actor.Resource.ToString();
            if (!models.TryGetValue(wire, out var model) || !row.GetProperty("placementIndices").EnumerateArray()
                    .Select(index => index.GetInt32()).SequenceEqual(Enumerable.Range(placements.Count, model.Count)))
                throw new InvalidDataException("Fixed-track source actor lacks its exact prepared shape range.");
            used.Add(wire);
            var pose = actor.Position;
            var position = new Vector3(pose.SectorX * 720f + pose.X, pose.Z, -(pose.SectorY * 720f + pose.Y));
            float yaw = MathHelper.RadiansToDegrees(BitConverter.UInt32BitsToSingle(actor.YawBits));
            for (int part = 0; part < model.Count; part++)
                placements.Add(new() { MeshId = model.First + part, Name = model.Name, Position = position, YawDeg = yaw });
        }
        if (seen.Count == 0 || used.Count != models.Count || placements.Count - first != proof.GetProperty("parts").GetInt32())
            throw new InvalidDataException("Fixed-track model bank has unauthenticated geometry or placement extent.");

        byte[] Read(string member, string property) => PreparedLocalVehicleStore98.Read(
            Path.Combine(directory, member), 32 * 1024 * 1024, proof.GetProperty(property).GetString()!);
    }

    private static bool RouteBank(JsonElement row) =>
        (!row.TryGetProperty("bank", out var bank) || bank.GetString() == "route") &&
        (!row.TryGetProperty("native_source_member", out var member) || member.GetString() == "route/mapfile.obs");
}
#endif
