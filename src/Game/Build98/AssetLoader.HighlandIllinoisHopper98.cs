using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private const string HighlandIllinoisHopperKuid98 = "-25:64:127";
    private const string HighlandIllinoisHopperGeometrySha98 =
        "9f9b6c3151061bf8afc55de98800d68ec38eeaddc5a65123b2add96ea82af3d1";
    private const string HighlandIllinoisHopperCoalPixelsSha98 =
        "36d9a4bb63d8f6e99ab4923d3ed1c7f69f9e16ebc3d7b6935a1b743044e5ebbc";

    private sealed record HighlandIllinoisHopperMotion98(JsonElement Load, NativeKinAnimation Clip,
        VehicleAnimationCatalogue.Model Rig, NativeProductInventory.Snapshot Inventory);

    private static HighlandIllinoisHopperMotion98 ReadHighlandIllinoisHopper98(string mapDirectory,
        string folder, JsonElement body, SurveyorNativeConfig config)
    {
        var references = body.GetProperty("references").GetProperty("kuid-table");
        if (SleeperText98(body, "kuid") != HighlandIllinoisHopperKuid98 ||
            config.ReadText("script") != "gondola" || config.ReadText("class") != "Gondola" ||
            !references.EnumerateArray().Any(key => key.GetArrayLength() == 3 &&
                key[0].GetInt32() == 46162 && key[1].GetInt32() == 50005 && key[2].GetInt32() == 0))
            throw new InvalidDataException("The Highland Illinois Central hopper script or authored truck reference differs.");

        string session = Path.Combine(mapDirectory, HighlandProfile4Session98.Bank);
        using var extension = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(
            Path.Combine(session, "roster-extension", "receipt.json"), 64 * 1024, HighlandFreightCallbacks98.ReceiptSha));
        var receipt = extension.RootElement.GetProperty("bodies").GetProperty(HighlandIllinoisHopperKuid98);
        if (SleeperText98(receipt, "geometrySha256") != HighlandIllinoisHopperGeometrySha98 ||
            SleeperText98(receipt, "truck") != HighlandPrrBogie98)
            throw new InvalidDataException("The Highland Illinois Central hopper lost its exact body or official PRR replacement.");
        _ = HighlandFreightCallbacks98.Read(mapDirectory);
        string assets = Path.GetFullPath(Path.Combine(mapDirectory, "..", ".."));
        _ = HighlandFreightProductTextures98.Load(assets, "44179:60013");

        var load = body.GetProperty("slots").GetProperty("load");
        var meshTable = body.GetProperty("bodyMeshTable").GetProperty("load");
        var effect = meshTable.GetProperty("effects").GetProperty("product-texture");
        var motion = receipt.GetProperty("slotMotion").GetProperty("load");
        var clipSource = load.GetProperty("clip");
        string mesh = SleeperText98(load, "member"), meshSha = SleeperText98(load, "sha256");
        string clipFile = SleeperText98(clipSource, "file"), clipSha = SleeperText98(clipSource, "sha256");
        if (SleeperText98(meshTable, "mesh") != mesh || SleeperText98(meshTable, "anim") != SleeperText98(clipSource, "source") ||
            meshTable.GetProperty("auto-create")[0].GetInt32() != 1 || meshTable.GetProperty("use-parent-bounds")[0].GetInt32() != 1 ||
            SleeperText98(effect, "kind") != "texture-replacement" || SleeperText98(effect, "texture") != "load_map.texture" ||
            meshSha != SleeperText98(motion, "sourceMeshSha256") || clipSha != SleeperText98(motion, "clipSha256") ||
            clipFile != "load.kin" || load.GetProperty("mounts").EnumerateObject().Any() ||
            !load.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("meshId").GetInt32()).SequenceEqual(new[] { 6, 7 }))
            throw new InvalidDataException("The Highland Illinois Central hopper's original load slot differs.");
        var clip = NativeKinAnimation.Read(PreparedLocalVehicleStore98.Read(Path.Combine(folder, clipFile), 64 * 1024, clipSha), clipSha);
        var bones = PreparedElectricVehicle98.Bones(motion.GetProperty("bones"), clip);
        var rig = new VehicleAnimationCatalogue.Model(mesh, meshSha, bones, []);

        using var products = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(session, HighlandProfile4Cargo98.TemplatesFile),
            16 * 1024, HighlandProfile4Cargo98.TemplatesSha));
        var coal = products.RootElement.GetProperty("originalProducts").GetProperty("44179:60013:10");
        var queue = body.GetProperty("originalQueues").GetProperty("load0");
        var product = queue.GetProperty("product-kuid");
        uint capacity = queue.GetProperty("size")[0].GetUInt32(), initial = queue.GetProperty("initial-count")[0].GetUInt32();
        if (capacity != 55750 || initial != capacity || SleeperText98(queue, "animated-mesh") != "load" ||
            SleeperText98(product, "kuid") != "44179:60013" || product.GetProperty("version").GetInt32() != 0)
            throw new InvalidDataException("The Highland Illinois Central hopper's original coal queue differs.");
        var inventory = new NativeProductInventory.Snapshot();
        inventory.Queues.Add(new() { Name = "load0", ProductKuid = "44179:60013", Capacity = capacity,
            Quantity = initial, MassPerUnit = coal.GetProperty("mass").GetSingle() });
        if (!inventory.Valid()) throw new InvalidDataException("Invalid original Highland Illinois Central coal inventory.");
        return new(load, clip, rig, inventory);
    }
}
