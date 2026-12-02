using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record ClassicLocalFreeDrive98(string Map, string RouteKuid, string Sha256)
{
    internal const string FileName = "classic-free-drive.json";
    internal const string SessionKind = "classic-local-free-drive";

    internal ShellSession Session(BrowserAssetOrigin98 origin) => new()
    {
        Id = "route-quickdrive:" + Map, RouteId = Map, SourceIdentity = RouteKuid,
        Name = "Free Drive (local)", Kind = SessionKind, State = "playable", RouteQuickDrive115 = true,
        BrowserOrigin98 = origin, Description = "Place installed trains and drive this route in Quick Drive.",
        ClassicFreeDriveSha98 = Sha256,
    };

    internal static ClassicLocalFreeDrive98? Read(string assets, string map, string mapManifest)
    {
        string directory = Path.GetDirectoryName(mapManifest)!;
        string marker = Path.Combine(directory, FileName);
        if (!File.Exists(marker)) return null;
        if (Path.GetRelativePath(assets, mapManifest).Replace('\\', '/') != $"maps/{map}/manifest.json")
            throw new InvalidDataException("Local Free Drive must belong to a registered map directory.");

        byte[] bytes = PreparedLocalVehicleStore98.Read(marker, 4096);
        using var optIn = JsonDocument.Parse(bytes);
        var entry = optIn.RootElement;
        using var manifest = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(mapManifest,
            1024 * 1024, entry.GetProperty("manifestSha256").GetString() ?? ""));
        var source = manifest.RootElement;
        string routeKuid = source.GetProperty("sourceRoute").GetProperty("kuid").GetString() ?? "";
        if (entry.GetProperty("schema").GetString() != "trainzlab-classic-free-drive/1" ||
            entry.GetProperty("map").GetString() != map || source.GetProperty("id").GetString() != map ||
            routeKuid.Length == 0 || routeKuid != entry.GetProperty("routeKuid").GetString() ||
            !source.GetProperty("routePreparationOnly98").GetBoolean())
            throw new InvalidDataException("Local Free Drive has a different map or route identity.");

        using var declaration = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(
            Path.Combine(directory, RouteCatalogues98.FileName), 4 * 1024 * 1024,
            entry.GetProperty("cataloguesSha256").GetString() ?? ""));
        var catalogues = RouteCatalogues98.Register(assets, map);
        if (catalogues is null || RouteCatalogues98.DeclaredFormat(map, "trackDirection") != RouteCatalogues98.ClassicTrackside)
            throw new InvalidDataException("Local Free Drive requires a prepared Classic route catalogue.");
        RouteCatalogues98.RequireComplete(assets, map);

        var inputs = declaration.RootElement.GetProperty("playtestSources");
        string prefix = $"maps/{map}/";
        if (!inputs.TryGetProperty(prefix + "authored_route.trk", out _) ||
            !inputs.TryGetProperty(prefix + "source_scenery.json", out _))
            throw new InvalidDataException("Local Free Drive requires pinned track and scenery sources.");
        foreach (var input in inputs.EnumerateObject())
        {
            string path = Path.GetFullPath(Path.Combine(assets, input.Name));
            string relative = Path.GetRelativePath(assets, path).Replace('\\', '/');
            string expected = input.Value.GetString() ?? "";
            if (relative != input.Name || (!relative.StartsWith(prefix, StringComparison.Ordinal) &&
                relative != "catalog/source_bridge_specs.json") || expected.Length != 64 ||
                !expected.Equals(SnapshotIdentityBuilder.Sha256(path), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Local Free Drive source differs: " + input.Name);
        }

        return new(map, routeKuid, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)));
    }
}
