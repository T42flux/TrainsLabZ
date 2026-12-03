using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static void LoadStockRuntimeSplines98(string assets, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, Dictionary<string, SplineAssetInfo> splines, LocalKuidAddons98 loaded)
    {
        if (Directory.GetParent(Path.TrimEndingDirectorySeparator(assets)) is
            { Name: "surveyor-contexts", Parent: { } installation })
            assets = installation.FullName;
        string root = Path.Combine(assets, "prebuilt", "runtime-splines98");
        string manifest = Path.Combine(root, "package.json");
        if (!File.Exists(manifest)) return;
        UserSessionRegistry93.NoLinks(manifest);
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(manifest, 4 * KuidMiB98));
        var source = document.RootElement;
        if (source.GetProperty("schema").GetString() != "trainzlab-prepared-kuid/1")
            throw new InvalidDataException("Unknown stock runtime spline package.");
        var rows = ReadPortableKuids98(source.GetProperty("assets"));
        var members = ReadPortableMemberDeclarations98(source.GetProperty("members"), rows);
        var builtIn = PortableBuiltIns98(assets);

        foreach (var (relative, member) in members)
        {
            string path = PortablePath98(root, relative);
            UserSessionRegistry93.NoLinks(path);
            using var input = File.OpenRead(path);
            if (input.Length != member.Size || !Convert.ToHexString(SHA256.HashData(input))
                    .Equals(member.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Stock runtime spline member differs: " + relative);
        }

        foreach (var row in rows)
        {
            string wire = LocalBridgeDefinition98.Wire(row.Key);
            if (row.Kind != "track" || !builtIn.Contains(row.Key) || splines.ContainsKey(wire) ||
                row.Dependencies.Any(key => !builtIn.Contains(key)))
                throw new InvalidDataException("Stock runtime spline must fill an indexed and unmaterialized track: " + row.Key);
            string config = members.ContainsKey(row.Original + "/config.chump") ? "config.chump" : "config.txt";
            string leaf = row.Original + "/" + config;
            if (!members.ContainsKey(leaf))
                throw new InvalidDataException("Stock runtime spline needs its original config: " + row.Key);
            byte[] bytes = PreparedLocalVehicleStore98.Read(PortablePath98(root, leaf), KuidMiB98);
            var owner = ClassicSourceGroundTextures98.RawSpline.ReadOwner(config, bytes, row.Key);
            if (!ClassicSourceGroundTextures98.RawSpline.IsExcludedFromStockListing98(config, bytes) ||
                owner.Name != row.IndexRow["name"]!.GetValue<string>() ||
                !owner.Dependencies.Select(PortableKey98).ToHashSet().SetEquals(row.Dependencies))
                throw new InvalidDataException("Stock runtime spline differs from its original hidden owner: " + row.Key);

            string converted = PortablePath98(root, row.Converted);
            string descriptor = Path.Combine(converted, "asset.json");
            using var asset = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(descriptor, KuidMiB98));
            if (asset.RootElement.GetProperty("kind").GetString() != "track")
                throw new InvalidDataException("Stock runtime spline payload must be track: " + row.Key);
            LoadLocalAddonCore98(root, converted, row.Key, materials, meshes, textures, splines, null, loaded,
                startup: false, assets, packagePreview: false);
            splines[wire].RuntimeOnlyStock98 = true;
        }
    }
}
