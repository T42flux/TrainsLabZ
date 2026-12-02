using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.TrainAuthoring;

/// <summary>
/// A fresh Surveyor stock frame for any queue-free, unscripted, non-steam traincar, written from the car's own
/// traincar and enginespec configs, so an imported car needs no donor train bank.
/// The layout is PreparedElectricNativeStock98's (ANG1 WorldScene 0x41c508, Vehicle factory 0x5c66a4).
/// Field values were compared one by one with eleven records written by the original ANG1 factory replay
/// (probe_native_stock_factory98.py): six diesels in catalog/surveyor-stock98/ang1-created-stock.dat, four
/// queue-free wagons and the queued Mk3 coach (claude-native-wagon-factory-r1, VEHICLE-IMPORT98.md).
/// All eleven originals carry flag byte 0x80 and a zero final manager word. Unpowered cars without an authored
/// value carry compression stress 0 (the recorded native coupler default) and an empty EP reservoir pipe;
/// powered cars carry 400000. Placement fields (coordinates, pose) are written when Surveyor places the car.
/// </summary>
internal static class PreparedFreshNativeStock98
{
    internal const string Placement = "queue-free/1";
    private const uint TrainId = 2;
    private const float DefaultCouplerGap = .08f;
    private const float PoweredCompressionStress = 400000f;

    // Original fresh, unattached TrainControls9 fields, identical in all eleven replayed records.
    private static readonly byte[] FreshManager = Convert.FromHexString(
        "00000000000002000000010000000000000080bf0000a0400100000000000000" +
        "000000000000000001000000010000000100000000000000c77190410000a040" +
        "0000000000000000000000000000000000000000000000000000000040000000" +
        "00000000000000000101000000000001");

    internal static NativeTrainStockSource93 Create(string directory, JsonElement row,
        SurveyorNativeKuid resource, string store)
    {
        var body = PreparedElectricVehicle98.ReadConfig(directory, row, "body");
        var engine = PreparedElectricVehicle98.ReadConfig(directory, row, "engine");
        var fields = body.Fields;
        var engineResource = body.ReadKuid("enginespec");
        bool hasProvider = row.TryGetProperty("engineProvider", out var engineProvider);
        bool matchedEngine = hasProvider
            ? PreparedPassiveEngine98.Matches(engine, engineResource, PreparedLocalVehicleStore98.Kuid(engineProvider))
            : engine.ReadKuid("kuid") == engineResource && engine.ReadText("kind") == "engine";
        if (body.ReadText("kind") != "traincar" || !OwnKuid(body, resource) ||
            fields.Any(field => field.Name is "queue" or "script" or "class") ||
            engineResource != PreparedLocalVehicleStore98.Kuid(row.GetProperty("enginespec")) || !matchedEngine)
            throw new InvalidDataException("Fresh placement requires an unscripted, queue-free TrainCar and its non-steam Engine source.");
        float engineFlag = PreparedElectricVehicle98.Number(body, "engine", 0);
        if (engineFlag is not (0 or 1) || hasProvider && engineFlag != 0)
            throw new InvalidDataException("Fresh placement requires a valid engine flag and a passive prepared provider.");
        bool powered = engineFlag == 1;
        if (PreparedPassiveEngine98.IsBasicDiesel(row))
        {
            PreparedPassiveEngine98.ValidateDieselBody(row, body);
            var diesel = PreparedPassiveEngine98.Read(directory, row, engineResource, engineResource, diesel: true);
            if (diesel.Sha256 != PreparedLocalVehicleStore98.Text(row, "engineConfigSha256"))
                throw new InvalidDataException("Basic diesel requires its exact authored Engine digest.");
        }
        string name = PreparedLocalVehicleStore98.Text(row, "name");
        if (name.Length is 0 or > 512 || name.Contains('\0') ||
            (body.Fields.Any(field => field.Name == "username") && name != body.ReadText("username")))
            throw new InvalidDataException("Fresh placement requires the source traincar name.");
        float mass = PreparedElectricVehicle98.Number(body, "mass");
        if (mass <= 0 || mass != PreparedLocalVehicleStore98.Number(row.GetProperty("massKg")))
            throw new InvalidDataException("Fresh placement requires the source traincar mass.");

        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(5u);
        writer.Write(9u);
        long start = stream.Position;
        writer.Write(TrainId);
        writer.Write("tCrt"u8);
        writer.Write(0xfffffffeu);
        writer.Write(uint.MaxValue);
        writer.Write(0u); // TrainControls payload extent.
        writer.Write(0xcaffa1dau);
        writer.Write(9u);
        writer.Write(1u);
        writer.Write(new byte[16]); // Head coordinate, written by placement.
        writer.Write(resource.Content);
        writer.Write(resource.PackedUser);
        writer.Write(false);
        writer.Write(0u);
        long bodyExtent = stream.Position;
        writer.Write(0u);
        WriteVehicle(writer, body, engine, name, mass, powered);
        PatchLength(bodyExtent);
        writer.Write(FreshManager);
        writer.Write(0xfeedceebu);
        writer.Write(0xdecafbadu);
        writer.Write(102u);
        WriteName(writer, "");
        writer.Write(false); // Unscripted.
        PreparedVehicleQueues98.Write(writer, PreparedVehicleQueues98.Read(directory, row, body));
        writer.Write(2u);
        writer.Write((byte)0x80);
        writer.Write(0u);
        PatchLength(start + 16);
        writer.Write(uint.MaxValue);
        writer.Write(16u);
        writer.Write(0xfeedceebu);
        writer.Write(5u);
        writer.Write(9u);
        writer.Write(uint.MaxValue);
        return new(store + "/" + Path.GetFileName(directory) + "/vehicle.json", false, stream.ToArray())
        {
            LocalSelection98 = (TrainId, 0, resource), FreshPlacement98 = true
        };

        void PatchLength(long field)
        {
            long end = stream.Position;
            stream.Position = field;
            writer.Write(checked((uint)(end - field - sizeof(uint))));
            stream.Position = end;
        }
    }

    private static void WriteVehicle(BinaryWriter writer, SurveyorNativeConfig body, SurveyorNativeConfig engine,
        string name, float mass, bool powered)
    {
        writer.Write(11u);
        writer.Write(4u);
        writer.Write(0xff000000u);
        writer.Write(false);
        writer.Write((byte)1);
        writer.Write(new byte[16]); // Actor coordinates.
        writer.Write(0f);
        writer.Write(0f);
        writer.Write(.3f);
        writer.Write((byte)0x80);
        WriteName(writer, name);
        writer.Write(2u);
        writer.Write(false);
        writer.Write(new byte[16]); // Track coordinate.
        writer.Write(false); // Brake connections on the unattached vehicle.
        writer.Write(false);
        writer.Write(new byte[16]); // Coupler displacements and velocities.
        writer.Write(true);
        writer.Write(true);
        writer.Write(0f);
        writer.Write(PreparedElectricVehicle98.Number(body, "max-coupler-gap", DefaultCouplerGap));
        writer.Write(new byte[17]); // Zero stationary acceleration and unset flags.
        WriteName(writer, "");
        writer.Write(new byte[15]);
        writer.Write(1u);
        writer.Write(true);
        writer.Write(0f);
        writer.Write(0f);
        writer.Write(3u);
        writer.Write(3u);
        writer.Write(PreparedElectricVehicle98.Number(body, "max-coupler-compression-stress",
            powered ? PoweredCompressionStress : 0f));
        writer.Write(.25f);
        writer.Write(1.1f);
        writer.Write(0f);
        writer.Write(PreparedElectricVehicle98.Number(body, "max-coupler-expansion-stress", 2500000f));
        writer.Write(PreparedElectricVehicle98.Number(body, "max-couple-velocity", 8f));
        writer.Write(1f);
        writer.Write(new byte[28]); // Duplicate position and initial orientation XYZ.
        writer.Write(1f);
        writer.Write(new byte[] { 1, 0, 1, 0, 1, 0 });
        writer.Write(1f);
        writer.Write(.13f);
        writer.Write(false);
        WriteEngine(writer, engine, mass, powered);
        writer.Write(0f);
        writer.Write(0f);
    }

    private static void WriteEngine(BinaryWriter writer, SurveyorNativeConfig engine, float mass, bool powered)
    {
        // ANG1 0x89c1e8 -> 0x89aa48 -> 0x89939c: new reservoirs hold their configured start pressure times volume.
        var volume = Values(engine, "volume");
        var pressure = Values(engine, "pressure");
        var fuelSection = Values(engine, "mass");
        var volumeScale = volume.GetValueOrDefault("scale", 1f);
        var pressureScale = pressure.GetValueOrDefault("scale", 1f);
        float Amount(string name) =>
            (float)((double)(volume.GetValueOrDefault(name) * volumeScale) *
                (pressure.GetValueOrDefault(name + "_start") * pressureScale));

        writer.Write(122u);
        writer.Write(0f);
        writer.Write(false);
        writer.Write(mass);
        writer.Write(Amount("trainbrakepipe"));
        writer.Write(powered ? Amount("epreservoirpipe") : 0f); // Unpowered originals hold an empty EP pipe.
        writer.Write(Amount("no3pipe"));
        writer.Write(Amount("no4pipe"));
        writer.Write(Amount("vacuumbrakepipe"));
        writer.Write(Amount("auxreservoir"));
        writer.Write(Amount("autobrakecylinder"));
        writer.Write(Amount("independantbrakecylinder"));
        writer.Write(Amount("vacuumbrakereservoir"));
        writer.Write(Amount("vacuumbrakecylinder"));
        writer.Write(1f); // Pipe integrity.
        writer.Write(false);
        writer.Write(0f);
        writer.Write(Amount("mainreservoir"));
        writer.Write(Amount("equaliser"));
        writer.Write(fuelSection.GetValueOrDefault("fuel") * fuelSection.GetValueOrDefault("scale", 1f));
        writer.Write(new byte[16]); // Fresh effort/load/energy state.
        writer.Write(.1f);
        writer.Write(new byte[12]);
        writer.Write(1f);
        writer.Write(0f);
        writer.Write(new byte[12]); // Original non-steam continuation.
    }

    // Imported configs store their own KUID as type13. Builtin archive configs store only the content number
    // as an integer, under their "kuid _1 <content>" folder (user -1, revision 127).
    internal static bool OwnKuid(SurveyorNativeConfig body, SurveyorNativeKuid resource)
    {
        var field = body.Fields.Single(value => value.Name == "kuid");
        if (field.Kind == 13) return body.ReadKuid("kuid") == resource;
        return field.Kind == 1 && field.Value.Length == 4 &&
               resource == new SurveyorNativeKuid(BinaryPrimitives.ReadUInt32LittleEndian(field.Value), uint.MaxValue);
    }

    private static Dictionary<string, float> Values(SurveyorNativeConfig config, string section)
    {
        var field = config.Fields.SingleOrDefault(value => value.Name == section);
        if (field is null) return new(StringComparer.Ordinal);
        if (field.Kind != 0) throw new InvalidDataException("Original configuration has a mistyped section " + section);
        var bytes = new byte[16 + field.Value.Length];
        "ACS$"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), field.Value.Length);
        field.Value.CopyTo(bytes, 16);
        var children = new SurveyorNativeConfig(bytes);
        var values = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var child in children.Fields)
        {
            float? value = child.Kind switch
            {
                1 when child.Value.Length == 4 => BinaryPrimitives.ReadInt32LittleEndian(child.Value),
                2 when child.Value.Length == 4 => BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(child.Value)),
                3 when float.TryParse(children.ReadText(child.Name), NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed) => parsed,
                _ => null,
            };
            if (value is { } number && float.IsFinite(number)) values[child.Name] = number;
        }
        return values;
    }

    private static void WriteName(BinaryWriter writer, string name)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(name);
        writer.Write(checked((uint)bytes.Length + 1));
        writer.Write(bytes);
        writer.Write((byte)0);
    }
}
