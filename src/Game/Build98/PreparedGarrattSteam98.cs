using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

/// <summary>The exact Northbay Garratt steam and product source chain.</summary>
internal sealed class PreparedGarrattSteam98
{
    internal const string Traincar = "44700:8442";
    internal const string EngineKuid = "65931:51411";
    internal const string BodySha256 = "c8054f233f463af22ca4494ce1160252e7ab384a2ad39d02c5c3f4f515bca6f9";
    internal const string EngineSha256 = "5f70a602f80b11b0d2e377f033eb10d9e6e212a832123673f403dc03f12ab205";
    internal const string CoalSha256 = "db699a396f37a4edf3f903f9d8e9677e1147acc3340b7ff7f1be69a9d0f87f34";
    internal const string WaterSha256 = "60fd0f6231676bd2653e6e9881ce9fefc4579a780506c13d8dbf8188baea5a37";

    internal EngineData Engine { get; }
    internal IReadOnlyList<(float Speed, float Factor)> SteamPower { get; }
    private readonly NativeProductInventory.Snapshot products;

    private PreparedGarrattSteam98(EngineData engine, IReadOnlyList<(float Speed, float Factor)> steamPower,
        NativeProductInventory.Snapshot products)
    {
        Engine = engine;
        SteamPower = steamPower;
        this.products = products;
    }

    internal static PreparedGarrattSteam98 Load(byte[] bodyChump, byte[] engineChump, byte[] coalChump, byte[] waterChump)
    {
        var body = Read(bodyChump, BodySha256, new(8442, 44700u | (7u << 25)), "traincar");
        var engineResource = new SurveyorNativeKuid(51411, 65931u | (2u << 25));
        var source = Read(engineChump, EngineSha256, engineResource, "steam-engine");
        var coal = Read(coalChump, CoalSha256, new(60013, 44179u | (10u << 25)), "product");
        var waterResource = new SurveyorNativeKuid(10004, 0xfffffffdu);
        var water = Read(waterChump, WaterSha256, waterResource, "product");
        if (body.ReadKuid("enginespec") != engineResource || Scalar(body, "engine") != 1)
            throw new InvalidDataException("The Garratt traincar does not name its exact steam enginespec.");

        var engine = ReadSteamEngine98(source, EngineKuid, EngineSha256, 8);

        // The steam-power section is a speed-to-factor curve, distinct from
        // the generic motor throttle-power and dynamic-brake notch tables.
        var steamPower = ScalarFields(Section(source, "steam-power"))
            .Select(row => (Speed: TextFloat(row.Key), Factor: row.Value)).OrderBy(row => row.Speed).ToArray();
        if (steamPower.Length != 3 || steamPower[0].Speed < 0 || steamPower.Select(row => row.Speed).Distinct().Count() != steamPower.Length)
            throw new InvalidDataException("The NGG21 steam-power curve has a different source extent.");

        var queues = Section(body, "queues");
        if (!queues.Fields.Select(field => field.Name).SequenceEqual(new[] { "load-coal", "load-water" }))
            throw new InvalidDataException("The Garratt has a different source queue order.");
        var inventory = new NativeProductInventory.Snapshot
        {
            Queues = [ReadQueue(queues, "load-coal", new(60013, 44179), coal),
                      ReadQueue(queues, "load-water", waterResource, water)]
        };
        if (!inventory.Valid()) throw new InvalidDataException("The Garratt's authored inventory is invalid.");
        return new(engine, Array.AsReadOnly(steamPower), inventory);
    }

    internal static EngineData ReadSteamEngine98(SurveyorNativeConfig source, string key, string hash, int? pistonCount = null)
    {
        if (source.ReadText("kind") != "steam-engine")
            throw new InvalidDataException("The original enginespec must be a steam engine.");
        var motor = Section(source, "motor");
        var mass = Section(source, "mass");
        // Original producers 0x7c239c and 0x5db8d0 supply the omitted Classic fields.
        float build = source.Fields.Any(field => field.Name == "trainz-build") ? Scalar(source, "trainz-build") : 1.3f;
        float notches = motor.Fields.Any(field => field.Name == "throttle-notches") ? Scalar(motor, "throttle-notches") : 8f;
        float acceleration = Scalar(motor, "max-accel");
        float deceleration = Scalar(motor, "max-decel");
        var steam = NumericFields(Section(source, "steam"));
        if (!steam.TryGetValue("piston-angular-offsets", out var angles) || angles.Length == 0 ||
            pistonCount.HasValue && angles.Length != pistonCount.Value)
            throw new InvalidDataException("The original steam specification has a different piston-angle array: " + key);
        return new EngineData
        {
            Kuid = key, Kind = "steam-engine", Source = "prepared-original-enginespec", Sha256 = hash,
            TrainzBuild = build, SteamParameters = steam,
            MaxSpeedMps = Scalar(motor, "maxspeed"), RawMaxAccelLbf = acceleration, RawMaxDecelLbf = deceleration,
            MaxAccelLbf = NativeEngineLimits.Acceleration(acceleration, build),
            MaxDecelLbf = NativeEngineLimits.Deceleration(deceleration, build),
            Adhesion = Scalar(motor, "adhesion"), FuelMassKg = Scalar(mass, "fuel") * Scalar(mass, "scale"),
            MotorResistance = Scalar(motor, "resistance"), MaximumVoltage = Scalar(motor, "maxvoltage"),
            ThrottleNotches = notches, BrakeRatio = Scalar(motor, "brakeratio"),
            MovingFrictionCoefficient = Scalar(motor, "moving-friction-coefficient"),
            AirDragCoefficient = Scalar(motor, "air-drag-coefficient"), SurfaceArea = Scalar(motor, "surface-area"),
            AxleCount = PositiveCount(motor, "axle-count"), Pressures = ScalarFields(Section(source, "pressure")),
            Volumes = ScalarFields(Section(source, "volume")), Flowsizes = ScalarFields(Section(source, "flowsize"))
        };
    }

    internal NativeProductInventory.Snapshot ProductTemplate(VehiclePhysicsSpec spec)
    {
        if (spec.Traincar != Traincar || !ReferenceEquals(spec.Engine, Engine))
            throw new InvalidDataException("The Garratt inventory does not belong to the admitted steam traincar.");
        return products;
    }

    private static SurveyorNativeConfig Read(byte[] bytes, string sha, SurveyorNativeKuid resource, string kind)
    {
        if (Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() != sha)
            throw new InvalidDataException($"The source config for {resource} differs from the recorded Garratt dependency.");
        var config = new SurveyorNativeConfig(bytes);
        if (config.ReadKuid("kuid") != resource || config.ReadText("kind") != kind)
            throw new InvalidDataException($"The source config has a different KUID or kind for {resource}.");
        return config;
    }

    private static NativeProductInventory.QueueState ReadQueue(SurveyorNativeConfig queues, string name,
        SurveyorNativeKuid resource, SurveyorNativeConfig product)
    {
        var queue = Section(queues, name);
        var supplied = product.ReadKuid("kuid");
        float mass = Scalar(product, "mass");
        int capacity = PositiveCount(queue, "size");
        int quantity = Integer(queue, "initial-count");
        if (queue.ReadKuid("product-kuid") != resource || supplied.User != resource.User ||
            supplied.Content != resource.Content || mass <= 0 || quantity < 0 || quantity > capacity)
            throw new InvalidDataException("The Garratt author's product queue differs for " + name);
        return new()
        {
            Name = name, ProductKuid = FormattableString.Invariant($"{resource.User}:{resource.Content}"),
            Capacity = (uint)capacity, Quantity = (uint)quantity, MassPerUnit = mass
        };
    }

    private static SurveyorNativeConfig Section(SurveyorNativeConfig config, string name)
    {
        var field = config.Fields.Single(field => field.Name == name);
        if (field.Kind != 0) throw new InvalidDataException("Source config field is not a section: " + name);
        byte[] bytes = new byte[16 + field.Value.Length];
        "ACS$"u8.CopyTo(bytes);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), field.Value.Length);
        field.Value.CopyTo(bytes, 16);
        return new(bytes);
    }

    private static Dictionary<string, float[]> NumericFields(SurveyorNativeConfig config) =>
        config.Fields.ToDictionary(field => field.Name, field => Numbers(config, field), StringComparer.Ordinal);

    private static Dictionary<string, float> ScalarFields(SurveyorNativeConfig config) =>
        config.Fields.ToDictionary(field => field.Name, field => Scalar(config, field), StringComparer.Ordinal);

    private static float Scalar(SurveyorNativeConfig config, string name) =>
        Scalar(config, config.Fields.Single(field => field.Name == name));

    private static float Scalar(SurveyorNativeConfig config, SurveyorNativeConfigField field)
    {
        var values = Numbers(config, field);
        if (values.Length != 1) throw new InvalidDataException("Source field is not a scalar: " + field.Name);
        return values[0];
    }

    private static int Integer(SurveyorNativeConfig config, string name)
    {
        var field = config.Fields.Single(field => field.Name == name);
        if (field.Kind != 1 || field.Value.Length != 4)
            throw new InvalidDataException("Source field is not an integer: " + name);
        return BinaryPrimitives.ReadInt32LittleEndian(field.Value);
    }

    private static int PositiveCount(SurveyorNativeConfig config, string name)
    {
        int count = Integer(config, name);
        return count > 0 ? count : throw new InvalidDataException("Source count must be positive: " + name);
    }

    private static float[] Numbers(SurveyorNativeConfig config, SurveyorNativeConfigField field)
    {
        if (field.Kind == 3) return [TextFloat(config.ReadText(field.Name))];
        if (field.Kind is not (1 or 2) || field.Value.Length == 0 || field.Value.Length % 4 != 0)
            throw new InvalidDataException("Source field has an invalid numeric encoding: " + field.Name);
        var result = new float[field.Value.Length / 4];
        for (int i = 0; i < result.Length; i++)
        {
            int word = BinaryPrimitives.ReadInt32LittleEndian(field.Value.AsSpan(i * 4));
            result[i] = field.Kind == 1 ? word : BitConverter.Int32BitsToSingle(word);
            if (!float.IsFinite(result[i])) throw new InvalidDataException("Nonfinite source field: " + field.Name);
        }
        return result;
    }

    private static float TextFloat(string value) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) && float.IsFinite(number)
            ? number : throw new InvalidDataException("Malformed original steam numeric text.");
}
