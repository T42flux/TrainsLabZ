using TrainzLab.Engine;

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
            "cab-sidecar/cab.json" or "cab-sidecar/meshes.bin" ||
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

    private static void PublishPortableTraincar98(string scratch, string local, string assets, PortableKuid98 row, bool startup)
    {
        string store = Path.Combine(local, "vehicles");
        string directory = PortablePath98(scratch, row.Original);
        string leaf = Path.GetFileName(directory);
        string family = FormattableString.Invariant($"{row.Key.User}-{row.Key.Content}-");
        UserSessionRegistry93.NoLinks(store);
        if (Directory.Exists(store) && Directory.EnumerateFileSystemEntries(store).Any(path =>
            Path.GetFileName(path).StartsWith(family, StringComparison.OrdinalIgnoreCase) &&
            Path.GetFileName(path) != leaf))
            throw new InvalidDataException($"Another prepared revision owns traincar {row.Key.User}:{row.Key.Content}.");
        CheckPortableDestination98(scratch, local, row.Original);

        if (startup) TrainPhysicsCatalog.Load(assets);
        var vehicle = LoadPreparedVehicles98(null, assets, [], [], new(StringComparer.Ordinal),
            preparedDirectory: directory).Single();
        if (vehicle.Resource != row.Key)
            throw new InvalidDataException("Prepared traincar differs from its exact portable KUID.");

        // The directory itself registers the vehicle. One same-volume move publishes the complete car.
        PublishPortableMember98(scratch, local, row.Original);
    }
}
