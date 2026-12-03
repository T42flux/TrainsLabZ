using System.Security.Cryptography;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal sealed record ClassicRoadTrafficRoute98(bool DriveOnRight, SurveyorNativeKuid[] Cars)
{
    internal const string Catalogue = "roadTraffic";
    internal const string Schema = "trainzlab-classic-road-traffic/1";
}

public static partial class ClassicSourceGroundTextures98
{
    internal static ClassicRoadTrafficRoute98? ReadRouteTraffic98(string root, string map)
    {
        string folder = Path.Combine(root, "maps", map);
        RouteCatalogues98.EnsureRegistered(folder);
        var declaration = RouteCatalogues98.Find(map);
        if (declaration is null || !declaration.Catalogues.TryGetValue(ClassicRoadTrafficRoute98.Catalogue, out var entry))
            return null;
        string sidecar = Path.Combine(folder, entry.File);
        using var document = System.Text.Json.JsonDocument.Parse(ReadPinned(sidecar, entry.Sha256));
        var row = document.RootElement;
        if (row.GetProperty("schema").GetString() != ClassicRoadTrafficRoute98.Schema ||
            row.GetProperty("map").GetString() != map)
            throw new InvalidDataException("Classic road traffic catalogue belongs to another map.");

        string routeName = ConfigName(row.GetProperty("routeConfig").GetString());
        var route = ReadOwner(Path.Combine(folder, "native-source", "route", routeName),
            row.GetProperty("routeConfigSha256").GetString(), "map");
        var cars = ReadCars(route);
        bool onRight = false;
        if (row.TryGetProperty("regionConfig", out var sourceRegion))
        {
            string regionName = ConfigName(sourceRegion.GetString());
            var region = ReadOwner(Path.Combine(folder, "catalogues", "road-region", regionName),
                row.GetProperty("regionConfigSha256").GetString(), "region");
            var requested = Kuid(route.GetValueOrDefault("region"));
            var resolved = Kuid(region.GetValueOrDefault("kuid"));
            if (row.TryGetProperty("regionRevision", out var revision))
            {
                if (requested.User <= 0 || requested.User != resolved.User || requested.Content != resolved.Content ||
                    requested.Version >= resolved.Version ||
                    revision.GetProperty("requested").GetString() != requested.ToString() ||
                    revision.GetProperty("physical").GetString() != resolved.ToString())
                    throw new InvalidDataException("Classic road traffic region revision binding differs from its sources.");
            }
            else if (requested != resolved)
                throw new InvalidDataException("Classic road traffic region differs from its authored route reference.");
            onRight = RawSpline.Integer(region, "ontheright") != 0;
            cars.AddRange(ReadCars(region));
        }
        return new(onRight, cars.ToArray());
    }

    private static List<SurveyorNativeKuid> ReadCars(Dictionary<string, object> owner)
    {
        var cars = new List<SurveyorNativeKuid>();
        while (owner.TryGetValue(FormattableString.Invariant($"car{cars.Count}"), out var member))
            cars.Add(Kuid(member));
        return cars;
    }

    private static string ConfigName(string? name) => name switch
    {
        "config.chump" => name,
        "config.txt" => name,
        _ => throw new InvalidDataException("Invalid Classic road traffic config name.")
    };

    private static Dictionary<string, object> ReadOwner(string path, string? expectedSha, string kind)
    {
        byte[] data = ReadPinned(path, expectedSha);
        var config = path.EndsWith(".chump", StringComparison.Ordinal) ? BinaryConfig(data) : TextConfig(data);
        if (Text(config, "kind") != kind)
            throw new InvalidDataException("Classic road traffic owner has an unexpected kind: " + path);
        return config;
    }

    private static byte[] ReadPinned(string path, string? expectedSha)
    {
        UserSessionRegistry93.NoLinks(path);
        using var file = File.OpenRead(path);
        if (file.Length is < 1 or > MiB)
            throw new InvalidDataException("Classic road traffic source exceeds its size limit.");
        var bytes = new byte[(int)file.Length];
        file.ReadExactly(bytes);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(expectedSha, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Classic road traffic bytes differ from their declared source: " + path);
        return bytes;
    }
}
