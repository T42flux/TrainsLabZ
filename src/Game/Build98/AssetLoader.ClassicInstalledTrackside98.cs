using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static void AppendClassicInstalledTrackside98(string assetsRoot, string mapDirectory, string mapId,
        AuthoredRouteData? route, RouteCatalogues98.Entry source, LocalKuidAddons98 addons, IReadOnlyList<MeshData> meshes,
        List<SceneryPlacementData> placements)
    {
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, source.File),
            4 * 1024 * 1024, source.Sha256));
        var root = document.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-classic-installed-trackside-placements/1" ||
            root.GetProperty("map").GetString() != mapId || root.GetProperty("first").GetInt32() != placements.Count ||
            route is null)
            throw new InvalidDataException("Classic installed Trackside placements differ from their base scene.");

        var origins = root.GetProperty("original");
        if (origins.GetProperty("authored_route.trk").GetString() != route.Sha256)
            throw new InvalidDataException("Classic installed Trackside placements belong to another original TRK.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "native-source", "route", "mapfile.obs"),
            32 * 1024 * 1024, origins.GetProperty("native-source/route/mapfile.obs").GetString());
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(assetsRoot, "catalog", "track-signals98", "entries.json.gz"),
            8 * 1024 * 1024, root.GetProperty("packSha256").GetString());

        var checkedPacks = new Dictionary<string, int?>(StringComparer.Ordinal)
        {
            [InstalledTrackObjects98.SignalDirectoryName] = addons.FreshSignalMeshOffset98,
        };
        if (root.TryGetProperty("packs", out var packs))
        {
            foreach (var pack in packs.EnumerateObject())
            {
                var (directory, member, offset) = pack.Name switch
                {
                    InstalledTrackObjects98.SpeedboardDirectoryName => (pack.Name, "entries.json.gz", addons.FreshSpeedboardMeshOffset98),
                    InstalledTrackObjects98.DecorationDirectoryName => (pack.Name, "entries.json.gz", addons.FreshDecorationMeshOffset98),
                    "track-objects98/main" => (InstalledTrackObjects98.DirectoryName, "main.json.gz", (int?)null),
                    _ => throw new InvalidDataException("Unknown Classic installed Trackside pack."),
                };
                _ = PreparedLocalVehicleStore98.Read(Path.Combine(assetsRoot, "catalog", directory, member),
                    8 * 1024 * 1024, pack.Value.GetString());
                if (!checkedPacks.TryAdd(pack.Name, offset))
                    throw new InvalidDataException("Repeated Classic installed Trackside pack.");
            }
        }

        var checkedMeshes = new Dictionary<int, string>();
        foreach (var row in root.GetProperty("placements").EnumerateArray())
        {
            if (row.GetProperty("index").GetInt32() != placements.Count)
                throw new InvalidDataException("Classic installed Trackside placement index is missing or repeated.");
            int mesh = row.GetProperty("mesh").GetInt32();
            string pack = row.TryGetProperty("pack", out var packMember)
                ? packMember.GetString() ?? throw new InvalidDataException("Missing Classic installed Trackside pack name.")
                : InstalledTrackObjects98.SignalDirectoryName;
            if (!checkedPacks.TryGetValue(pack, out int? meshOffset))
                throw new InvalidDataException("Unpinned Classic installed Trackside pack.");
            if (mesh < 0)
                mesh = checked((meshOffset ?? throw new InvalidDataException("The installed Trackside mesh pack is missing.")) + ~mesh);
            else if (pack is not (InstalledTrackObjects98.SignalDirectoryName or "track-objects98/main"))
                throw new InvalidDataException("A portable Classic Trackside part needs a pack-local mesh index.");
            if ((uint)mesh >= (uint)meshes.Count)
                throw new InvalidDataException("A Classic Trackside placement refers to a missing installed mesh.");
            if (!checkedMeshes.TryGetValue(mesh, out string? digest))
            {
                using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                sha.AppendData(MemoryMarshal.AsBytes(meshes[mesh].Vertices.AsSpan()));
                sha.AppendData(MemoryMarshal.AsBytes(meshes[mesh].Indices.AsSpan()));
                checkedMeshes.Add(mesh, digest = Convert.ToHexString(sha.GetHashAndReset()));
            }
            if (!digest.Equals(row.GetProperty("meshSha256").GetString(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("An installed Trackside mesh differs from its original geometry.");
            var point = row.GetProperty("position");
            placements.Add(new SceneryPlacementData
            {
                MeshId = mesh,
                Name = PreparedLocalVehicleStore98.Text(row, "assetName"),
                Position = new(PreparedLocalVehicleStore98.Number(point[0]), PreparedLocalVehicleStore98.Number(point[1]),
                    PreparedLocalVehicleStore98.Number(point[2])),
                YawDeg = PreparedLocalVehicleStore98.Number(row.GetProperty("yaw")),
                Scale = 1f,
                SourceAttached = true,
            });
        }
    }
}
