using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private const string HighlandLegacyCoalHopperKuid98 = "44179:60006:1";
    private const string HighlandLegacyCoalHopperGeometrySha98 =
        "bd7bdf873f649806963b58c3c5fb9476bcfd1696655df7f3e10572763646e211";
    private const string HighlandLegacyCoalTruckKuid98 = "-1:100063:127";
    private const string HighlandLegacyCoalTruckSha98 =
        "0634ea62c2f5d755dda98b59897b5a2d0710eb12132265342e8dbac3b72da327";

    private sealed record HighlandLegacyCoalTruck98(VehicleAnimationCatalogue.Model Rig,
        (int Mesh, RailyardMaterialTerms Terms)[] Parts);
    private sealed record HighlandLegacyCoalSlot98(string Name, JsonElement Source,
        VehicleAnimationCatalogue.Model Rig, NativeKinAnimation Clip);
    private sealed record HighlandLegacyCoalMotion98(HighlandLegacyCoalSlot98[] Slots,
        NativeProductInventory.Snapshot Inventory);

    private static bool IsHighlandLegacyCoalTruckReference98(SurveyorNativeConfig config, string name)
    {
        // Both the original truck key and the hopper's single truck reference use
        // the legacy content-only integer. The source bank pins the -1 family.
        var field = config.Fields.Single(value => value.Name == name);
        return field.Kind == 1 && field.Value.Length == 4 &&
            BinaryPrimitives.ReadInt32LittleEndian(field.Value) == 100063;
    }

    private static HighlandLegacyCoalTruck98 ReadHighlandLegacyCoalTruck98(JsonElement truck,
        SurveyorNativeConfig config, Func<JsonElement, int> meshId)
    {
        var level = truck.GetProperty("slots").GetProperty("default").GetProperty("levels").EnumerateArray().Single();
        var parts = level.GetProperty("parts").EnumerateArray().ToArray();
        if (config.ReadText("kind") != "bogey" || !IsHighlandLegacyCoalTruckReference98(config, "kuid") ||
            truck.TryGetProperty("animationSha256", out _) || level.GetProperty("mounts").EnumerateObject().Any() ||
            parts.Length != 2 || parts.Any(part => part.GetProperty("parent").ValueKind != JsonValueKind.Null))
            throw new InvalidDataException("The original Highland coal hopper needs its exact static legacy truck.");
        return new(new(SleeperText98(level, "source"), SleeperText98(level, "sha256"), [], []),
            parts.Select(part => (meshId(part), Lights(part))).ToArray());
    }

    private static HighlandLegacyCoalMotion98 ReadHighlandLegacyCoalHopper98(string mapDirectory, string folder,
        JsonElement body, SurveyorNativeConfig config)
    {
        if (config.ReadText("script") != "Hopper" || config.ReadText("class") != "Hopper" ||
            !IsHighlandLegacyCoalTruckReference98(config, "bogey") ||
            config.Fields.Count(field => field.Name is "smoke0" or "smoke1" or "smoke2" or "smoke3") != 4)
            throw new InvalidDataException("The original Highland coal hopper script, truck, or smoke owners changed.");
        string session = Path.Combine(mapDirectory, HighlandProfile4Session98.Bank);
        using var extension = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(
            Path.Combine(session, "roster-extension", "receipt.json"), 64 * 1024, HighlandFreightCallbacks98.ReceiptSha));
        var receipt = extension.RootElement.GetProperty("bodies").GetProperty(HighlandLegacyCoalHopperKuid98);
        if (SleeperText98(receipt, "geometrySha256") != HighlandLegacyCoalHopperGeometrySha98 ||
            SleeperText98(receipt, "truck") != HighlandLegacyCoalTruckKuid98)
            throw new InvalidDataException("The Highland coal hopper lost its exact body or legacy truck.");
        _ = HighlandFreightCallbacks98.Read(mapDirectory);
        _ = HighlandFreightProductTextures98.Load(Path.GetFullPath(Path.Combine(mapDirectory, "..", "..")), "44179:60013");

        var slots = new[] { ReadSlot("load", [3, 4]), ReadSlot("left-door", [5]), ReadSlot("right-door", [6]) };
        var load = body.GetProperty("bodyMeshTable").GetProperty("load");
        var effect = load.GetProperty("effects").GetProperty("product-texture");
        var queue = body.GetProperty("originalQueues").GetProperty("load0");
        var product = queue.GetProperty("product-kuid");
        if (load.GetProperty("use-parent-bounds")[0].GetInt32() != 1 || SleeperText98(effect, "kind") != "texture-replacement" ||
            SleeperText98(effect, "texture") != "load_map.texture" || SleeperText98(queue, "animated-mesh") != "load" ||
            queue.GetProperty("size")[0].GetUInt32() != 54300 || queue.GetProperty("initial-count")[0].GetUInt32() != 0 ||
            SleeperText98(product, "kuid") != "44179:60013" || product.GetProperty("version").GetInt32() != 0)
            throw new InvalidDataException("The Highland coal hopper's authored empty load queue or material differs.");
        using var products = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(session, HighlandProfile4Cargo98.TemplatesFile),
            16 * 1024, HighlandProfile4Cargo98.TemplatesSha));
        var coal = products.RootElement.GetProperty("originalProducts").GetProperty("44179:60013:10");
        var inventory = new NativeProductInventory.Snapshot();
        inventory.Queues.Add(new() { Name = "load0", ProductKuid = "44179:60013", Capacity = 54300, Quantity = 0,
            MassPerUnit = coal.GetProperty("mass").GetSingle() });
        if (!inventory.Valid()) throw new InvalidDataException("Invalid original Highland legacy coal inventory.");
        return new(slots, inventory);

        HighlandLegacyCoalSlot98 ReadSlot(string name, int[] meshIds)
        {
            var slot = body.GetProperty("slots").GetProperty(name);
            var declaration = body.GetProperty("bodyMeshTable").GetProperty(name);
            var declaredClip = slot.GetProperty("clip");
            var motion = receipt.GetProperty("slotMotion").GetProperty(name);
            string member = SleeperText98(slot, "member"), meshSha = SleeperText98(slot, "sha256");
            string file = SleeperText98(declaredClip, "file"), clipSha = SleeperText98(declaredClip, "sha256");
            if (SleeperText98(declaration, "mesh") != member || SleeperText98(declaration, "anim") != SleeperText98(declaredClip, "source") ||
                declaration.GetProperty("auto-create")[0].GetInt32() != 1 || file != name + ".kin" ||
                slot.GetProperty("mounts").EnumerateObject().Any() ||
                !slot.GetProperty("parts").EnumerateArray().Select(part => part.GetProperty("meshId").GetInt32()).SequenceEqual(meshIds) ||
                meshSha != SleeperText98(motion, "sourceMeshSha256") || clipSha != SleeperText98(motion, "clipSha256"))
                throw new InvalidDataException("The original Highland coal hopper slot differs: " + name);
            var clip = NativeKinAnimation.Read(PreparedLocalVehicleStore98.Read(Path.Combine(folder, file), 128 * 1024, clipSha), clipSha);
            bool expectedEvents = name == "load" ? clip.Events.Count == 0 :
                clip.Events.Count == 1 && clip.Events[0] is { Frame: 139, Type: 0, Name: "door_close" };
            if (clip.FrameCount != 141 || clip.FramesPerSecond != 30 || !expectedEvents)
                throw new InvalidDataException("The original Highland coal hopper slot clock or events differ: " + name);
            var bones = PreparedElectricVehicle98.Bones(motion.GetProperty("bones"), clip);
            return new(name, slot, new(member, meshSha, bones, []), clip);
        }
    }
}
