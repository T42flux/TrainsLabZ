using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal sealed record LocalPreparedConsistCar98(SurveyorNativeKuid Key, bool Facing);
internal sealed record LocalPreparedConsist98(SurveyorNativeKuid Key, string Name, string SourceSha256,
    IReadOnlyList<LocalPreparedConsistCar98> Cars)
{
    internal IReadOnlyList<string> ThumbnailPaths { get; init; } = [];
    internal string Description { get; init; } = "";
    internal string? Author { get; init; }
}

public static partial class AssetLoader
{
    internal static LocalPreparedConsist98 ReadLocalConsist98(string original, string converted,
        SurveyorNativeKuid key, string name, IEnumerable<SurveyorNativeKuid> dependencies)
    {
        UserSessionRegistry93.NoLinks(original);
        string[] sources = Directory.GetFiles(original);
        string? binary = sources.SingleOrDefault(path =>
            Path.GetFileName(path).Equals("config.chump", StringComparison.OrdinalIgnoreCase));
        string source = binary ?? sources.SingleOrDefault(path =>
            Path.GetFileName(path).Equals("config.txt", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("A prepared consist needs its original config.chump or config.txt.");
        byte[] raw = PreparedLocalVehicleStore98.Read(source, KuidMiB98);
        var (authored, required) = binary is null ? ClassicSourceConsists98.DecodeTextSource(raw) :
            DecodeLocalConsistSource98(raw, new SurveyorNativeConfig(raw));
        if (authored.Key != key || authored.Name != name)
            throw new InvalidDataException("The original consist identity or runtime owner differs.");
        using var description = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "consist.json"), KuidMiB98));
        var row = description.RootElement;
        var entries = row.GetProperty("vehicles");
        if (PreparedLocalVehicleStore98.Text(row, "schema") != "trainzlab-local-consist/1" ||
            PortableKey98(PreparedLocalVehicleStore98.Text(row, "kuid")) != key ||
            PreparedLocalVehicleStore98.Text(row, "name") != name ||
            PreparedLocalVehicleStore98.Text(row, "sourceSha256") != authored.SourceSha256 ||
            entries.ValueKind != JsonValueKind.Array || entries.GetArrayLength() != authored.Cars.Count)
            throw new InvalidDataException("The prepared consist differs from its original configuration.");

        for (int i = 0; i < authored.Cars.Count; i++)
        {
            var car = authored.Cars[i];
            var entry = entries[i];
            if (PortableKey98(PreparedLocalVehicleStore98.Text(entry, "kuid")) != car.Key ||
                entry.GetProperty("facing").ValueKind != (car.Facing ? JsonValueKind.True : JsonValueKind.False))
                throw new InvalidDataException($"The prepared consist car {i} differs from its exact authored KUID or direction.");
        }
        if (!required.SetEquals(dependencies))
            throw new InvalidDataException("The prepared consist dependency table differs from its original configuration.");
        return authored;
    }

    internal static (LocalPreparedConsist98 Consist, HashSet<SurveyorNativeKuid> Dependencies) DecodeLocalConsistSource98(
        byte[] raw, SurveyorNativeConfig config)
    {
        var key = config.ReadKuid("kuid");
        string name = config.ReadText("username");
        if (key.IsNullResource97f11 || name.Length is 0 or > 512 || config.ReadText("kind") != "consist" ||
            config.Fields.Any(field => field.Name is "script" or "class"))
            throw new InvalidDataException("The original consist identity or runtime owner differs.");
        var group = config.Fields.SingleOrDefault(field => field.Name == "consist-list" && field.Kind == 0)
            ?? throw new InvalidDataException("The original consist has no ordered car list.");
        var authored = ImportedContentInventory98.ConfigContainer(group).Fields;
        if (authored.Count is 0 or > 4096)
            throw new InvalidDataException("The original consist needs 1–4096 ordered car records.");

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
            if (car.Fields.Count != 2 || facing is < 0 or > 1 || vehicle.IsNullResource97f11)
                throw new InvalidDataException($"Consist car {i} needs an exact KUID and authored direction of 0 or 1.");
            cars[i] = new(vehicle, facing == 1);
            authoredRequirements.Add(vehicle);
        }
        return (new(key, name, PreparedLocalVehicleStore98.Hash(raw), Array.AsReadOnly(cars)), authoredRequirements);
    }
}
