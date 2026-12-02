using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal sealed record LocalPreparedConsistCar98(SurveyorNativeKuid Key, bool Facing);
internal sealed record LocalPreparedConsist98(SurveyorNativeKuid Key, string Name, string SourceSha256,
    IReadOnlyList<LocalPreparedConsistCar98> Cars);

public static partial class AssetLoader
{
    internal static LocalPreparedConsist98 ReadLocalConsist98(string original, string converted,
        SurveyorNativeKuid key, string name, IEnumerable<SurveyorNativeKuid> dependencies)
    {
        UserSessionRegistry93.NoLinks(original);
        string native = Directory.EnumerateFiles(original).SingleOrDefault(path =>
            Path.GetFileName(path).Equals("config.chump", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("A prepared consist needs its original config.chump.");
        byte[] raw = PreparedLocalVehicleStore98.Read(native, KuidMiB98);
        string hash = PreparedLocalVehicleStore98.Hash(raw);
        var config = new SurveyorNativeConfig(raw);
        if (name.Length is 0 or > 512 || config.ReadKuid("kuid") != key || config.ReadText("kind") != "consist" ||
            config.ReadText("username") != name || config.Fields.Any(field => field.Name is "script" or "class"))
            throw new InvalidDataException("The original consist identity or runtime owner differs.");
        var group = config.Fields.SingleOrDefault(field => field.Name == "consist-list" && field.Kind == 0)
            ?? throw new InvalidDataException("The original consist has no ordered car list.");
        var authored = ImportedContentInventory98.ConfigContainer(group).Fields;
        using var description = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "consist.json"), KuidMiB98));
        var row = description.RootElement;
        var entries = row.GetProperty("vehicles");
        if (PreparedLocalVehicleStore98.Text(row, "schema") != "trainzlab-local-consist/1" ||
            PortableKey98(PreparedLocalVehicleStore98.Text(row, "kuid")) != key ||
            PreparedLocalVehicleStore98.Text(row, "name") != name ||
            PreparedLocalVehicleStore98.Text(row, "sourceSha256") != hash ||
            entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() != authored.Count ||
            authored.Count is 0 or > 4096)
            throw new InvalidDataException("The prepared consist differs from its original configuration.");

        var required = dependencies.ToHashSet();
        var authoredRequirements = new HashSet<SurveyorNativeKuid>();
        var table = config.Fields.SingleOrDefault(field => field.Name == "kuid-table");
        if (table is not null)
        {
            if (table.Kind != 0) throw new InvalidDataException("The original consist has an invalid KUID table.");
            var references = ImportedContentInventory98.ConfigContainer(table);
            foreach (var reference in references.Fields)
                authoredRequirements.Add(references.ReadKuid(reference.Name));
        }
        var cars = new LocalPreparedConsistCar98[authored.Count];
        for (int i = 0; i < cars.Length; i++)
        {
            var field = authored[i];
            if (field.Kind != 0 || field.Name != FormattableString.Invariant($"car{i}"))
                throw new InvalidDataException("The original consist car sequence differs.");
            var car = ImportedContentInventory98.ConfigContainer(field);
            var direction = car.Fields.SingleOrDefault(item => item.Name == "car-dir" && item.Kind == 1 && item.Value.Length == 4);
            int facing = direction is null ? -1 : BinaryPrimitives.ReadInt32LittleEndian(direction.Value);
            var vehicle = car.ReadKuid("car-kuid");
            var entry = entries[i];
            var declaredFacing = entry.GetProperty("facing").ValueKind;
            if (car.Fields.Count != 2 || facing is < 0 or > 1 || vehicle.IsNullResource97f11 || !required.Contains(vehicle) ||
                PortableKey98(PreparedLocalVehicleStore98.Text(entry, "kuid")) != vehicle ||
                declaredFacing != (facing == 1 ? JsonValueKind.True : JsonValueKind.False))
                throw new InvalidDataException($"The prepared consist car {i} differs from its exact authored KUID or direction.");
            cars[i] = new(vehicle, facing == 1);
            authoredRequirements.Add(vehicle);
        }
        if (!required.SetEquals(authoredRequirements))
            throw new InvalidDataException("The prepared consist dependency table differs from its original configuration.");
        return new(key, name, hash, Array.AsReadOnly(cars));
    }
}
