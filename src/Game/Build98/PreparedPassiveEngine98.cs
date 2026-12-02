using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

internal static class PreparedPassiveEngine98
{
    internal static bool Matches(SurveyorNativeConfig config, SurveyorNativeKuid requested, SurveyorNativeKuid provider)
    {
        if (config.ReadText("kind") != "engine" || !PreparedFreshNativeStock98.OwnKuid(config, provider))
            return false;
        if (requested == provider) return true;
        var table = config.Fields.SingleOrDefault(field => field.Name == "obsolete-table");
        if (table is null) return false;
        var aliases = PreparedElectricVehicle98.Children(table);
        return aliases.Fields.Any(field => field.Kind == 13 && aliases.ReadKuid(field.Name) == requested);
    }

    internal static bool IsBasicDiesel(JsonElement row) =>
        row.TryGetProperty("schema", out var schema) && schema.GetString() == "trainzlab-local-vehicle-preparation/2" &&
        row.TryGetProperty("powered", out var powered) && powered.ValueKind == JsonValueKind.True;

    internal static void ValidateDieselBody(JsonElement row, SurveyorNativeConfig body)
    {
        if (!row.TryGetProperty("nativePlacement", out var placement) ||
            placement.GetString() != PreparedFreshNativeStock98.Placement ||
            row.TryGetProperty("donor", out _) || row.TryGetProperty("engineProvider", out _) ||
            row.TryGetProperty("productQueues", out _) || PreparedElectricVehicle98.Number(body, "engine", 0) != 1)
            throw new InvalidDataException("Basic diesel requires powered donor-free placement and its exact non-steam Engine.");
        var unsupported = body.Fields.FirstOrDefault(field =>
            field.Name is "class" or "engine-sound" or "interior" or "light"
                or "pantograph" or "queue" or "queues" or "script" or "soundscript" or "soundscript-kuid" ||
            field.Name.StartsWith("smoke", StringComparison.Ordinal));
        if (unsupported is not null)
            throw new InvalidDataException("Basic diesel requires a separate receiver for " + unsupported.Name + ".");
        PreparedDieselAudio98.VerifyDeclaration(row, body);
    }

    internal static EngineData Read(string directory, JsonElement row, SurveyorNativeKuid requested, SurveyorNativeKuid provider,
        bool diesel = false)
    {
        byte[] bytes = PreparedElectricVehicle98.ReadMember(directory, row, "engine", "config.chump", 1024 * 1024);
        return ReadOriginal(bytes, requested, provider, diesel);
    }

    internal static EngineData ReadOriginal(byte[] bytes, SurveyorNativeKuid requested, SurveyorNativeKuid provider,
        bool diesel = false)
    {
        var config = new SurveyorNativeConfig(bytes);
        if (!Matches(config, requested, provider))
            throw new InvalidDataException("Prepared passive Engine differs from its original identity or obsolete-table.");
        var motor = Section(config, "motor");
        var mass = Section(config, "mass");
        float build = PreparedElectricVehicle98.Number(config, "trainz-build", NativeEngineLimits.MissingBuild);

        // ANG1 EngineSpec 0x5dab64 reads these default words when the old motor tags are absent.
        float acceleration = Number(motor, "max-accel", 1_000_000f);
        float deceleration = Number(motor, "max-decel", 1_000_000f);
        float axles = Number(motor, "axle-count", 4f);
        float fuel = Number(mass, "fuel", 0f) * Number(mass, "scale", 1f);
        if (build <= 0 || build > 3.8f || axles < 1 || axles > 64 || axles != (int)axles || !float.IsFinite(fuel))
            throw new InvalidDataException("Invalid original Classic Engine fields.");
        var traction = PreparedElectricVehicle98.ForceTables(config, "throttle-power", optional: !diesel);
        if (diesel && (motor is null || PreparedElectricVehicle98.Number(motor, "maxspeed") <= 0 ||
            PreparedElectricVehicle98.Number(motor, "max-accel") <= 0 ||
            PreparedElectricVehicle98.Number(motor, "max-decel") <= 0 ||
            Number(motor, "throttle-notches", 8f) != 8f ||
            traction.Any(curve => curve.Any(sample => sample.Value < 0)) ||
            !traction.Skip(1).Any(curve => curve.Any(sample => sample.Value > 0))))
            throw new InvalidDataException("Basic diesel requires positive authored motor limits and a nine-position throttle-power table.");

        return new EngineData
        {
            Kuid = FormattableString.Invariant($"{provider.User}:{provider.Content}"),
            Kind = "engine",
            Source = "prepared-original-enginespec",
            Sha256 = PreparedLocalVehicleStore98.Hash(bytes),
            TrainzBuild = build,
            MaxSpeedMps = Number(motor, "maxspeed", 0f),
            RawMaxAccelLbf = acceleration,
            RawMaxDecelLbf = deceleration,
            MaxAccelLbf = NativeEngineLimits.Acceleration(acceleration, build),
            MaxDecelLbf = NativeEngineLimits.Deceleration(deceleration, build),
            MotorResistance = Number(motor, "resistance", 0f),
            MaximumVoltage = Number(motor, "maxvoltage", 0f),
            Adhesion = Number(motor, "adhesion", 0f),
            BrakeRatio = Number(motor, "brakeratio", 20_420f),
            ThrottleNotches = Number(motor, "throttle-notches", 8f),
            AxleCount = (int)axles,
            SurfaceArea = Number(motor, "surface-area", 120f),
            MovingFrictionCoefficient = Number(motor, "moving-friction-coefficient", .03f),
            AirDragCoefficient = Number(motor, "air-drag-coefficient", .0017f),
            DrivingWheelWeightRatio = Number(motor, "driving-wheel-weight-ratio", 1f),
            ThrottleAdjustmentRate = Math.Max(PreparedElectricVehicle98.Number(config, "throttle-adjustment-rate", .01f), .01f),
            FuelMassKg = fuel,
            ThrottlePower = traction,
            DynamicBrake = PreparedElectricVehicle98.ForceTables(config, "dynamic-brake", optional: true),
            Pressures = ScaledValues(Section(config, "pressure")),
            Volumes = ScaledValues(Section(config, "volume")),
            Flowsizes = ScaledValues(Section(config, "flowsize"))
        };
    }

    private static SurveyorNativeConfig? Section(SurveyorNativeConfig config, string name)
    {
        var field = config.Fields.SingleOrDefault(value => value.Name == name);
        return field is null ? null : PreparedElectricVehicle98.Children(field);
    }

    private static float Number(SurveyorNativeConfig? config, string name, float fallback) =>
        config is null ? fallback : PreparedElectricVehicle98.Number(config, name, fallback);

    private static Dictionary<string, float> ScaledValues(SurveyorNativeConfig? config)
    {
        var values = config is null ? new Dictionary<string, float>(StringComparer.Ordinal) :
            PreparedElectricVehicle98.NumericValues(config);
        if (!values.Remove("scale", out float scale) || scale == 1f) return values;
        foreach (string key in values.Keys.ToArray())
        {
            float scaled = values[key] * scale;
            if (!float.IsFinite(scaled)) throw new InvalidDataException("Invalid original scaled Engine field " + key);
            values[key] = scaled;
        }
        return values;
    }
}
