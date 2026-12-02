using System.Text.Json.Nodes;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static bool PortableTraincarTexture98(string name, string owner) =>
        name.StartsWith(owner + "/textures/", StringComparison.Ordinal) ||
        name.StartsWith(owner + "/cab-sidecar/textures/", StringComparison.Ordinal);

    private static bool PortableTraincarMember98(string name, string owner, string hash)
    {
        if (!name.StartsWith(owner + "/", StringComparison.Ordinal)) return false;
        if (PortableTraincarTexture98(name, owner))
            return name == owner + "/textures/" + hash + ".png" ||
                name == owner + "/cab-sidecar/textures/" + hash + ".png";
        string member = name[(owner.Length + 1)..];
        return member is "vehicle.json" or "meshes.bin" or "bump_tangents.bin" or "donor.trc" or
            "cab-sidecar/cab.json" or "cab-sidecar/meshes.bin" or "cab-sidecar/cab_catalogue.json" or
            "cab-sidecar/cab_control_sources.json" or "cab-sidecar/cab_materials.json" or
            "cab-sidecar/bump_tangents.bin" ||
            member.StartsWith("original/", StringComparison.Ordinal) ||
            member.StartsWith("cab-sidecar/original/", StringComparison.Ordinal);
    }

    private static void CheckPortableTraincarMembers98(HashSet<string> members, string owner)
    {
        if (!members.Contains(owner + "/vehicle.json") || !members.Contains(owner + "/meshes.bin") ||
            !members.Contains(owner + "/original/body/config.chump"))
            throw new InvalidDataException("Prepared traincar requires its manifest, meshes and original body configuration.");
        if (members.Any(name => name.StartsWith(owner + "/cab-sidecar/", StringComparison.Ordinal)) &&
            (!members.Contains(owner + "/cab-sidecar/cab.json") || !members.Contains(owner + "/cab-sidecar/meshes.bin") ||
             !members.Contains(owner + "/cab-sidecar/original/interior/config.chump")))
            throw new InvalidDataException("Prepared traincar cab sidecar is incomplete.");
    }

    private static void CheckPortableTraincarFamily98(string local, PortableKuid98 row)
    {
        string store = Path.Combine(local, "vehicles");
        string leaf = Path.GetFileName(row.Original);
        string family = FormattableString.Invariant($"{row.Key.User}-{row.Key.Content}-");
        UserSessionRegistry93.NoLinks(store);
        if (Directory.Exists(store) && Directory.EnumerateFileSystemEntries(store).Any(path =>
            Path.GetFileName(path).StartsWith(family, StringComparison.OrdinalIgnoreCase) &&
            Path.GetFileName(path) != leaf))
            throw new InvalidDataException($"Another prepared revision owns traincar {row.Key.User}:{row.Key.Content}.");
    }

    private static void PublishPortableTraincar98(string scratch, string local, string assets, PortableKuid98 row)
    {
        CheckPortableTraincarFamily98(local, row);
        CheckPortableDestination98(scratch, local, row.Original);
        ValidatePortableTraincar98(scratch, assets, row);
        PublishPortableMember98(scratch, local, row.Original);
    }

    private static void ValidatePortableTraincar98(string scratch, string assets, PortableKuid98 row)
    {
        var vehicle = LoadPreparedVehicles98(null, assets, [], [], new(StringComparer.Ordinal),
            preparedDirectory: PortablePath98(scratch, row.Original)).Single();
        if (vehicle.Resource != row.Key)
            throw new InvalidDataException("Prepared traincar differs from its exact portable KUID.");
    }

    internal static string IndexedPortableTraincarFolder98(SurveyorNativeKuid key) =>
        FormattableString.Invariant($"vehicles/{PreparedLocalVehicleStore98.PortableDirectory98}/{key.User}-{key.Content}-{key.Version}");

    private static IEnumerable<SurveyorNativeKuid> IndexedPortableTraincars98(JsonObject index)
    {
        foreach (var row in index["assets"]!.AsArray().OfType<JsonObject>())
        {
            if (row["kind"] is not JsonValue kind || !kind.TryGetValue<string>(out string? value) || value != "traincar") continue;
            var key = IndexedKuid98(row);
            string folder = IndexedPortableTraincarFolder98(key);
            if (row["folder"]?.GetValue<string>() != folder || row["converted"]?.GetValue<string>() != folder ||
                row["dependencies"] is not JsonArray { Count: 0 })
                throw new InvalidDataException($"Invalid indexed traincar paths or dependencies for {key}.");
            yield return key;
        }
    }

    internal static string[] IndexedPortableTraincarDirectories98(string state)
    {
        try
        {
            string userData = PlayerDataLayout98.UserData(state);
            string local = Path.Combine(userData, "local");
            return IndexedPortableTraincars98(ReadPortableIndex98(Path.Combine(userData, "assets-index.json")))
                .Distinct().Select(key => PortablePath98(local, IndexedPortableTraincarFolder98(key))).ToArray();
        }
        catch (Exception error) when (LocalAddonDataError98(error))
        {
            Console.Error.WriteLine($"Prepared traincar index: {error.Message}");
            return [];
        }
    }
}
