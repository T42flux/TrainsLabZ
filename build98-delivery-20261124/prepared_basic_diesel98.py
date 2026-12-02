"""Admit exact basic diesel enginespecs through the existing /2 prepared vehicle path."""

edit("PreparedPassiveEngine98.cs", '''    internal static EngineData Read(string directory, JsonElement row, SurveyorNativeKuid requested, SurveyorNativeKuid provider)
    {
        byte[] bytes = PreparedElectricVehicle98.ReadMember(directory, row, "engine", "config.chump", 1024 * 1024);
        var config = new SurveyorNativeConfig(bytes);''', '''    internal static bool IsBasicDiesel(JsonElement row) =>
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
            field.Name is "class" or "engine-sound" or "enginesound" or "hornsound" or "interior" or "light"
                or "pantograph" or "queue" or "queues" or "script" or "soundscript" or "soundscript-kuid" ||
            field.Name.StartsWith("smoke", StringComparison.Ordinal));
        if (unsupported is not null)
            throw new InvalidDataException("Basic diesel requires a separate receiver for " + unsupported.Name + ".");
    }

    internal static EngineData Read(string directory, JsonElement row, SurveyorNativeKuid requested, SurveyorNativeKuid provider,
        bool diesel = false)
    {
        byte[] bytes = PreparedElectricVehicle98.ReadMember(directory, row, "engine", "config.chump", 1024 * 1024);
        var config = new SurveyorNativeConfig(bytes);''')
edit("PreparedPassiveEngine98.cs", '''        if (build <= 0 || build > 3.8f || axles < 1 || axles > 64 || axles != (int)axles || !float.IsFinite(fuel))
            throw new InvalidDataException("Invalid original Classic passive Engine fields.");

        return new EngineData''', '''        if (build <= 0 || build > 3.8f || axles < 1 || axles > 64 || axles != (int)axles || !float.IsFinite(fuel))
            throw new InvalidDataException("Invalid original Classic Engine fields.");
        var traction = PreparedElectricVehicle98.ForceTables(config, "throttle-power", optional: !diesel);
        if (diesel && (motor is null || PreparedElectricVehicle98.Number(motor, "maxspeed") <= 0 ||
            PreparedElectricVehicle98.Number(motor, "max-accel") <= 0 ||
            PreparedElectricVehicle98.Number(motor, "max-decel") <= 0 ||
            Number(motor, "throttle-notches", 8f) != 8f ||
            traction.Any(curve => curve.Any(sample => sample.Value < 0)) ||
            !traction.Skip(1).Any(curve => curve.Any(sample => sample.Value > 0))))
            throw new InvalidDataException("Basic diesel requires positive authored motor limits and a nine-position throttle-power table.");

        return new EngineData''')
edit("PreparedPassiveEngine98.cs", '''            ThrottlePower = PreparedElectricVehicle98.ForceTables(config, "throttle-power", optional: true),''',
     '''            ThrottlePower = traction,''')

edit("PreparedFreshNativeStock98.cs", '''        bool powered = engineFlag == 1;
        string name = PreparedLocalVehicleStore98.Text(row, "name");''', '''        bool powered = engineFlag == 1;
        if (PreparedPassiveEngine98.IsBasicDiesel(row))
        {
            PreparedPassiveEngine98.ValidateDieselBody(row, body);
            var diesel = PreparedPassiveEngine98.Read(directory, row, engineResource, engineResource, diesel: true);
            if (diesel.Sha256 != PreparedLocalVehicleStore98.Text(row, "engineConfigSha256"))
                throw new InvalidDataException("Basic diesel requires its exact authored Engine digest.");
        }
        string name = PreparedLocalVehicleStore98.Text(row, "name");''')

edit("PreparedLocalVehicles98.cs", '''        bool powered = electric || garratt || classicSteam;''',
     '''        bool diesel = PreparedPassiveEngine98.IsBasicDiesel(row);
        bool powered = electric || garratt || classicSteam || diesel;
        if (diesel) PreparedPassiveEngine98.ValidateDieselBody(row, config);''')
edit("PreparedLocalVehicles98.cs", '''        var engine = hasProvider ? PreparedPassiveEngine98.Read(directory, row, engineResource,
            PreparedLocalVehicleStore98.Kuid(engineProvider)) :''',
     '''        var engine = diesel ? PreparedPassiveEngine98.Read(directory, row, engineResource, engineResource, diesel: true) :
            hasProvider ? PreparedPassiveEngine98.Read(directory, row, engineResource, PreparedLocalVehicleStore98.Kuid(engineProvider)) :''')
edit("PreparedLocalVehicles98.cs", '''            OriginalDccDisabledByte = garratt || classicSteam''',
     '''            OriginalDccDisabledByte = garratt || classicSteam || diesel''')
