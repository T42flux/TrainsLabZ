using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.TrainAuthoring;

/// <summary>
/// A fresh Surveyor stock frame for a configured, queue-free electric vehicle.
/// ANG1 WorldScene 0x41c508 calls the Vehicle factory at 0x5c66a4.
/// The two Vehicle passes use 0x535534 and 0x4dcb44 within TrainControls9 (0x583844).
/// </summary>
internal static class PreparedElectricNativeStock98
{
    internal const string Placement = "queue-free-electric/1";
    private const uint TrainId = 2;
    private const int TracksidePoseOffset = 130;
    private const float DefaultCouplerGap = .08f;
    private static readonly byte[] EmptySoup = Convert.FromHexString("41435324010000000000000000000000");

    // Original fresh, unattached TrainControls9 fields from the ANG1 replay's
    // queue-free -1:100825, -1:100132, -1:100121, -1:100122, -1:100143 and -1:100153.
    // Its head coordinate, record ID and selected member are written independently.
    private static readonly byte[] FreshManager = Convert.FromHexString(
        "00000000000002000000010000000000000080bf0000a0400100000000000000" +
        "000000000000000001000000010000000100000000000000c77190410000a040" +
        "0000000000000000000000000000000000000000000000000000000040000000" +
        "00000000000000000101000000000001");

    internal static bool IsSource(string member) =>
        member.StartsWith("UserData/local/vehicles/", StringComparison.Ordinal) &&
        member.EndsWith("/vehicle.json", StringComparison.Ordinal);

    internal static NativeTrainStockSource93 Create(string directory, JsonElement row,
        SurveyorNativeKuid resource, string store)
    {
        var body = PreparedElectricVehicle98.ReadConfig(directory, row, "body");
        var fields = body.Fields;
        var engineResource = body.ReadKuid("enginespec");
        if (body.ReadText("kind") != "traincar" || body.ReadKuid("kuid") != resource ||
            PreparedElectricVehicle98.Number(body, "engine", 0) != 1 || body.ReadKuid("pantograph").Content == 0 ||
            fields.Any(field => field.Name is "queue" or "queues") ||
            engineResource != PreparedLocalVehicleStore98.Kuid(row.GetProperty("enginespec")))
            throw new InvalidDataException("Fresh electric placement requires the exact powered TrainCar and Engine source with no product queues.");
        var engine = PreparedElectricVehicle98.Engine(directory, row, engineResource);
        if (engine.Sha256 != PreparedLocalVehicleStore98.Text(row, "engineConfigSha256"))
            throw new InvalidDataException("Fresh electric placement enginespec differs from the traincar preparation.");

        bool scripted = fields.Any(field => field.Name is "script" or "class");
        if (scripted && (body.ReadText("script") != "lights" || body.ReadText("class") != "EU43"))
            throw new InvalidDataException("Fresh electric placement cannot initialize the configured traincar script.");
        string name = PreparedLocalVehicleStore98.Text(row, "name");
        if (name.Length is 0 or > 512 || name.Contains('\0') || name != body.ReadText("username"))
            throw new InvalidDataException("Fresh electric placement requires the source traincar name.");
        float mass = PreparedElectricVehicle98.Number(body, "mass");
        if (mass <= 0 || mass != PreparedLocalVehicleStore98.Number(row.GetProperty("massKg")))
            throw new InvalidDataException("Fresh electric placement requires the source traincar mass.");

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
        WriteTrackCoordinate(writer);
        writer.Write(resource.Content);
        writer.Write(resource.PackedUser);
        writer.Write(false);
        writer.Write(0u);
        long bodyExtent = stream.Position;
        writer.Write(0u);
        WriteVehicle(writer, body, engine, name, mass, scripted);
        PatchLength(bodyExtent);
        writer.Write(FreshManager);
        writer.Write(0xfeedceebu);
        writer.Write(0xdecafbadu);
        writer.Write(102u);
        WriteName(writer, "");
        writer.Write(scripted);
        if (scripted) writer.Write(EmptySoup);
        writer.Write(0u); // Powered profile has no product queues.
        writer.Write(2u);
        writer.Write((byte)0x80);
        writer.Write(uint.MaxValue);
        PatchLength(start + 16);
        writer.Write(uint.MaxValue);
        writer.Write(16u);
        writer.Write(0xfeedceebu);
        writer.Write(5u);
        writer.Write(9u);
        writer.Write(uint.MaxValue);
        return new(store + "/" + Path.GetFileName(directory) + "/vehicle.json", false, stream.ToArray())
        {
            LocalSelection98 = (TrainId, 0, resource)
        };

        void PatchLength(long field)
        {
            long end = stream.Position;
            stream.Position = field;
            writer.Write(checked((uint)(end - field - sizeof(uint))));
            stream.Position = end;
        }
    }

    internal static void WritePlacementPose(byte[] record, NativeEditorVehicle93 frame, NativeTrainVehicleEdit93 edit)
    {
        // Vehicle11 stores a second position and a quaternion after the
        // stationary vehicle fields. Keep the imported frame on the edited rail.
        var number = NativeVehicleNumberField98.Read(record.AsSpan(frame.BodyOffset, frame.BodyLength),
            frame.CoordinateOffset - frame.BodyOffset);
        if (number.IsEmpty) throw new InvalidDataException("The electric placement has no original Vehicle11 frame.");
        int position = frame.CoordinateOffset + TracksidePoseOffset + number.Length - 5;
        record.AsSpan(frame.ActorOffset + 1, 16).CopyTo(record.AsSpan(position, 16));
        float yaw = BitConverter.UInt32BitsToSingle(edit.YawBits);
        var rotation = NativeBodyOrientation.Look(new(MathF.Sin(yaw), MathF.Cos(yaw), 0), Vector3.UnitZ);
        NativeTrainAuthoringBank93.W(record, position + 16, BitConverter.SingleToUInt32Bits(rotation.X));
        NativeTrainAuthoringBank93.W(record, position + 20, BitConverter.SingleToUInt32Bits(rotation.Y));
        NativeTrainAuthoringBank93.W(record, position + 24, BitConverter.SingleToUInt32Bits(rotation.Z));
        NativeTrainAuthoringBank93.W(record, position + 28, BitConverter.SingleToUInt32Bits(rotation.W));
    }

    private static void WriteVehicle(BinaryWriter writer, SurveyorNativeConfig body,
        EngineData engine, string name, float mass, bool scripted)
    {
        writer.Write(11u);
        writer.Write(4u);
        writer.Write(scripted ? 0xff0000ffu : 0xff000000u);
        writer.Write(scripted);
        if (scripted) writer.Write(EmptySoup);
        writer.Write((byte)1);
        writer.Write(new byte[16]); // Actor coordinates.
        writer.Write(0f);
        writer.Write(0f);
        writer.Write(.3f);
        writer.Write((byte)0);
        WriteName(writer, name);
        writer.Write(2u);
        writer.Write(false);
        WriteTrackCoordinate(writer);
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
        writer.Write(PreparedElectricVehicle98.Number(body, "max-coupler-compression-stress", 400000f));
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
        WriteEngine(writer, engine, mass);
        writer.Write(0f);
        writer.Write(0f);
    }

    private static void WriteEngine(BinaryWriter writer, EngineData engine, float mass)
    {
        // ANG1 0x89c1e8 -> 0x89aa48 -> 0x89939c. New reservoirs hold their
        // configured start pressure times volume. There is no elapsed simulation.
        var volume = engine.Volumes;
        var pressure = engine.Pressures;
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
        writer.Write(Amount("epreservoirpipe"));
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
        writer.Write(engine.FuelMassKg);
        writer.Write(new byte[16]); // Fresh effort/load/energy state.
        writer.Write(.1f);
        writer.Write(new byte[12]);
        writer.Write(1f);
        writer.Write(0f);
        writer.Write(new byte[12]); // Original non-steam continuation.
    }

    private static void WriteName(BinaryWriter writer, string name)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(name);
        writer.Write(checked((uint)bytes.Length + 1));
        writer.Write(bytes);
        writer.Write((byte)0);
    }

    private static void WriteTrackCoordinate(BinaryWriter writer) => writer.Write(new byte[16]);
}
