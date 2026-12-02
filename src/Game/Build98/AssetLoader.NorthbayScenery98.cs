using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

internal sealed record ExternalSceneryActorBank98(string ObsSha256, IReadOnlyDictionary<uint, string> Actors);

public sealed partial class SceneAssets
{
    internal IReadOnlyList<ExternalSceneryActorBank98> ExternalSceneryActorBanks98 { get; init; } = [];
}

public static partial class AssetLoader
{
    private const string NorthbayRouteKuid98 = "44700:829045:1";

    private static void AppendNorthbayScenery98(string mapDirectory, string catalogue, JsonElement map,
        AuthoredTerrainData? terrain, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements,
        List<ExternalSceneryActorBank98> actorBanks)
    {
        if (!map.TryGetProperty("externalNorthbayScenery98", out var declaration))
            return;

        const string sourceObsHash = "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb";
        const string sourceGroundHash = "557dcfd4e957fd5f9bffeb43f5762f5dda9457df9fbce670ba1826d4bfc0029a";
        if (terrain?.SourceSha256 != sourceGroundHash ||
            map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != NorthbayRouteKuid98)
            throw new InvalidDataException("Northbay scenery requires the exact TS10 route and source terrain.");
        AppendExternalScenery98(mapDirectory, catalogue, declaration, NorthbayRouteKuid98, sourceObsHash,
            terrain, materials, meshes, textures, placements, actorBanks);
    }

    private const string HighlandRouteKuid98 = "852338:100184:0";

    private static void AppendHighlandScenery98(string mapDirectory, string catalogue, JsonElement map,
        AuthoredTerrainData? terrain, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements,
        List<ExternalSceneryActorBank98> actorBanks)
    {
        if (!map.TryGetProperty("externalHighlandScenery98", out var declaration))
            return;
        const string obs = "0633f923563ced4f9c085ec9f309d1ee0f78730cd908e894b21213eb443c9cb8";
        const string ground = "ccf77a0c2bcb3ee9182ee6501d0b4e2cdc3b099321288d4bd3f1a513e427ed34";
        const string track = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
        if (terrain is null || terrain.SourceSha256 != ground || terrain.RouteSha256 != track ||
            map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != HighlandRouteKuid98)
            throw new InvalidDataException("Highland scenery requires the original route, terrain and track.");
        var names = NativeMapNameSource.Load(mapDirectory);
        if (names.Records.Count != 2885 || !names.SourceHashes.ContainsKey("native-source/route/mapfile_index.obs"))
            throw new InvalidDataException("Highland scenery requires the original actor partition bank.");
        AppendExternalScenery98(mapDirectory, catalogue, declaration, HighlandRouteKuid98, obs,
            terrain, materials, meshes, textures, placements, actorBanks);
    }

    private static void AppendClassicScenerySupplement98(string mapId, string mapDirectory, string catalogue,
        JsonElement map, AuthoredRouteData? route, AuthoredTerrainData? terrain, List<MaterialData> materials,
        List<MeshData> meshes, Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements,
        List<ExternalSceneryActorBank98> actorBanks
#if TRAINZLAB_SURVEYOR_90S1
        , Dictionary<uint, PreparedRouteScenerySmoke98> routeSmoke
#endif
        )
    {
        var source = RouteCatalogues98.Find(mapId)?.Catalogues.GetValueOrDefault("classicScenerySupplement");
        if (source is null) return;
        using var doc = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, source.File),
            1024 * 1024, source.Sha256));
        var proof = doc.RootElement;
        var routeKuid = map.GetProperty("sourceRoute").GetProperty("kuid").GetString();
        int first = placements.Count;
        int additional = proof.GetProperty("parts").GetInt32();
        if (proof.GetProperty("schema").GetString() != "trainzlab-classic-scenery-supplement/1" ||
            proof.GetProperty("map").GetString() != mapId || routeKuid is null ||
            routeKuid != proof.GetProperty("routeKuid").GetString() ||
            proof.GetProperty("first").GetInt32() != first || additional <= 0 || route is null || terrain is null ||
            route.Sha256 != proof.GetProperty("trackSha256").GetString() ||
            terrain.SourceSha256 != proof.GetProperty("terrainSha256").GetString())
            throw new InvalidDataException("Classic scenery supplement differs from the admitted original map or placement order.");
        string obs = proof.GetProperty("obsSha256").GetString() ??
            throw new InvalidDataException("Classic scenery supplement needs the original OBS hash.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "native-source", "route", "mapfile.obs"),
            32 * 1024 * 1024, obs);
        const string bank = "extra-static-scenery";
        foreach (var texture in proof.GetProperty("textures").EnumerateObject())
        {
            string sha = texture.Value.GetString() ?? "";
            if (sha.Length != 64 || !sha.All(Uri.IsHexDigit) || texture.Name != sha + ".png")
                throw new InvalidDataException("Classic scenery supplement texture needs a content-addressed name.");
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, bank, "textures", texture.Name),
                16 * 1024 * 1024, sha);
        }
        AppendExternalScenery98(mapDirectory, catalogue, proof, routeKuid, obs, terrain, materials, meshes,
            textures, placements, actorBanks, bank
#if TRAINZLAB_SURVEYOR_90S1
            , routeSmoke
#endif
            );
        if (placements.Count - first != additional)
            throw new InvalidDataException("Classic scenery supplement has an unexpected number of placement parts.");
    }

    private static void AppendExternalScenery98(string mapDirectory, string catalogue, JsonElement declaration,
        string route, string sourceObsHash, AuthoredTerrainData terrain, List<MaterialData> materials,
        List<MeshData> meshes, Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements,
        List<ExternalSceneryActorBank98> actorBanks, string assetBank = "external-scenery"
#if TRAINZLAB_SURVEYOR_90S1
        , Dictionary<uint, PreparedRouteScenerySmoke98>? routeSmoke = null
#endif
        )
    {
        bool highland = route == HighlandRouteKuid98;
        string directory = Path.Combine(mapDirectory, assetBank);
        using var receipt = ReadNorthbaySceneryJson98(directory, "receipt.json", 1024 * 1024,
            declaration.GetProperty("receiptSha256").GetString());
        var index = receipt.RootElement;
        if (index.GetProperty("routeKuid").GetString() != route ||
            index.GetProperty("sourceObsSha256").GetString() != sourceObsHash)
            throw new InvalidDataException("Northbay scenery receipt belongs to another source OBS.");

        var members = index.GetProperty("fileHashes");
        foreach (var (name, maximum) in new[] { ("materials.json", 2 * 1024 * 1024), ("meshes.bin", 64 * 1024 * 1024) })
            if (UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, name), maximum) != members.GetProperty(name).GetString())
                throw new InvalidDataException($"Northbay scenery member has changed: {name}.");

        using var data = ReadNorthbaySceneryJson98(directory, "scenery.json", 16 * 1024 * 1024,
            members.GetProperty("scenery.json").GetString());
        var root = data.RootElement;
        if (root.GetProperty("schema").GetString() != "external-route-scenery/1" ||
            root.GetProperty("routeKuid").GetString() != route ||
            root.GetProperty("sourceObsSha256").GetString() != sourceObsHash ||
            root.GetProperty("bindingsSha256").GetString() != index.GetProperty("bindingsSha256").GetString())
            throw new InvalidDataException("Northbay scenery source binding has changed.");

        var models = new Dictionary<string, (int[] Meshes, int Actors)>(StringComparer.Ordinal);
#if TRAINZLAB_SURVEYOR_90S1
        Dictionary<string, PlacedSceneryPfxCatalog27.Resource>? smokeModels = null;
#endif
        int meshCount = index.GetProperty("meshes").GetInt32();
        foreach (var model in root.GetProperty("models").EnumerateObject())
        {
            int[] parts = model.Value.GetProperty("parts").EnumerateArray().Select(part => part.GetInt32()).ToArray();
            int owners = model.Value.GetProperty("actors").GetInt32();
            if (parts.Length == 0 || owners <= 0 || parts.Any(id => (uint)id >= meshCount) ||
                !models.TryAdd(model.Name, (parts, owners)))
                throw new InvalidDataException($"Invalid Northbay scenery binding {model.Name}.");
            if (!model.Value.TryGetProperty("smoke", out _)) continue;
#if TRAINZLAB_SURVEYOR_90S1
            if (routeSmoke is not null)
            {
                (smokeModels ??= new(StringComparer.Ordinal)).Add(model.Name,
                    PreparedRouteScenerySmoke98.ReadModel(model.Name, model.Value));
                continue;
            }
#endif
            throw new InvalidDataException("This external scenery bank has no prepared route smoke receiver.");
        }

        var actors = root.GetProperty("actors");
        if (meshCount <= 0 || actors.GetArrayLength() != index.GetProperty("coveredActors").GetInt32() ||
            actors.GetArrayLength() > index.GetProperty("staticOwners").GetInt32() ||
            models.Count != index.GetProperty("convertedAssets").GetInt32())
            throw new InvalidDataException("Northbay scenery population differs from its receipt.");
        int offset = LoadPortableCatalogueGeometry98(catalogue, directory, materials, meshes, textures, out int count);
        if (count != meshCount)
            throw new InvalidDataException("Northbay scenery model count differs from its receipt.");

        var identities = new Dictionary<uint, string>(actors.GetArrayLength());
        Span<uint> words = stackalloc uint[7];
        foreach (var actor in actors.EnumerateArray())
        {
            string? tag = actor.GetArrayLength() == 11 ? actor[2].GetString() : null;
            string? kuid = tag is "sbom" or "JBOm" ? actor[1].GetString() : null;
            if (kuid is null || !identities.TryAdd(actor[0].GetUInt32(), kuid) ||
                !models.TryGetValue(kuid, out var binding) || binding.Actors <= 0)
                throw new InvalidDataException("Invalid or duplicate Northbay scenery actor.");
            for (int i = 0; i < words.Length; i++) words[i] = actor[4 + i].GetUInt32();
            var pose = DecodeExternalSceneryPose98(words, terrain.Grids, savedElevation: highland);
            models[kuid] = (binding.Meshes, binding.Actors - 1);
#if TRAINZLAB_SURVEYOR_90S1
            if (smokeModels is not null && smokeModels.TryGetValue(kuid, out var smoke))
            {
                if ((words[5] & 0x7fffffffu) != 0)
                    throw new InvalidDataException("Prepared route smoke requires a rigid yaw-only source actor.");
                uint actorTag = tag == "sbom" ? 0x6d6f6273u : 0x6d4f424au;
                routeSmoke!.Add(actor[0].GetUInt32(), new(actorTag, placements.Count, smoke));
            }
#endif
            foreach (int mesh in binding.Meshes)
                placements.Add(new()
                {
                    MeshId = offset + mesh, Position = pose.Position, Name = actor[3].GetString()!,
                    YawDeg = pose.YawDegrees, NativeSceneryOrientation98 = pose.Orientation
                });
        }
        if (models.Values.Any(binding => binding.Actors != 0))
            throw new InvalidDataException("Northbay scenery actor counts differ from the original model binding.");
        actorBanks.Add(new(sourceObsHash, identities));
    }

    internal static (Vector3 Position, Quaternion Orientation, float YawDegrees) DecodeNorthbaySceneryPose98(
        ReadOnlySpan<uint> words, IReadOnlyDictionary<uint, AuthoredTerrainGrid> terrain)
        => DecodeExternalSceneryPose98(words, terrain, savedElevation: false);

    private static (Vector3 Position, Quaternion Orientation, float YawDegrees) DecodeExternalSceneryPose98(
        ReadOnlySpan<uint> words, IReadOnlyDictionary<uint, AuthoredTerrainGrid> terrain, bool savedElevation)
    {
        var (sector, local) = NativeTerrainProjection.Normalize(words[0],
            new(BitConverter.UInt32BitsToSingle(words[1]), BitConverter.UInt32BitsToSingle(words[2]),
                BitConverter.UInt32BitsToSingle(words[3])));
        float yaw = BitConverter.UInt32BitsToSingle(words[4]);
        float pitch = BitConverter.UInt32BitsToSingle(words[5]);
        float offset = BitConverter.UInt32BitsToSingle(words[6]);
        if (!savedElevation && terrain.TryGetValue(sector, out var grid))
            local.Z = grid.Board.Height(local.X, local.Y) + offset;
        var position = new Vector3(local.X + (short)sector * 720f, local.Z,
            -(local.Y + (short)(sector >> 16) * 720f));
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z) ||
            !float.IsFinite(yaw) || !float.IsFinite(pitch) || !float.IsFinite(offset))
            throw new InvalidDataException("Nonfinite original Northbay scenery pose.");
        // Saved yaw can exceed multiple revolutions. Evaluate the argument
        // reduction in double precision before rounding the source terms.
        var (yawSine, yawCosine) = Math.SinCos(yaw * 0.5);
        var (pitchSine, pitchCosine) = Math.SinCos(pitch * 0.5);
        float sinYaw = (float)yawSine, cosYaw = (float)yawCosine;
        float sinPitch = (float)pitchSine, cosPitch = (float)pitchCosine;
        // 0x1a648c / 0x4dd44c build Z-yaw times Y-pitch in native east/north/up space.
        var orientation = new Quaternion(-sinYaw * sinPitch, sinYaw * cosPitch,
            -cosYaw * sinPitch, cosYaw * cosPitch);
        return (position, orientation, MathHelper.RadiansToDegrees(yaw));
    }

    private static JsonDocument ReadNorthbaySceneryJson98(string directory, string name, int maximum, string? expected)
    {
        string path = Path.Combine(directory, name);
        UserSessionRegistry93.NoLinks(path);
        using var stream = File.OpenRead(path);
        if (stream.Length > maximum)
            throw new InvalidDataException($"Northbay scenery member is too large: {name}.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        if (Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() != expected)
            throw new InvalidDataException($"Northbay scenery member has changed: {name}.");
        return JsonDocument.Parse(bytes);
    }
}
