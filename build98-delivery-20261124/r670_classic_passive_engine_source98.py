"""Admit a source-verified original Classic passive Engine and its authored obsolete binding."""

add("PreparedPassiveEngine98.cs")

edit("PreparedElectricVehicle98.cs", '''    private static Dictionary<string, float> NumericValues''',
     '''    internal static Dictionary<string, float> NumericValues''')
edit("PreparedElectricVehicle98.cs", '''    private static SurveyorNativeConfig Children''',
     '''    internal static SurveyorNativeConfig Children''')
edit("PreparedElectricVehicle98.cs", '''    private static List<(float Speed, float Value)>[] ForceTables''',
     '''    internal static List<(float Speed, float Value)>[] ForceTables''')

edit("PreparedFreshNativeStock98.cs", '''        var engineResource = body.ReadKuid("enginespec");
        if (body.ReadText("kind") != "traincar" || !OwnKuid(body, resource) ||
            fields.Any(field => field.Name is "queue" or "script" or "class") ||
            engineResource != PreparedLocalVehicleStore98.Kuid(row.GetProperty("enginespec")) ||
            engine.ReadKuid("kuid") != engineResource || engine.ReadText("kind") != "engine")''',
     '''        var engineResource = body.ReadKuid("enginespec");
        bool hasProvider = row.TryGetProperty("engineProvider", out var engineProvider);
        bool matchedEngine = hasProvider
            ? PreparedPassiveEngine98.Matches(engine, engineResource, PreparedLocalVehicleStore98.Kuid(engineProvider))
            : engine.ReadKuid("kuid") == engineResource && engine.ReadText("kind") == "engine";
        if (body.ReadText("kind") != "traincar" || !OwnKuid(body, resource) ||
            fields.Any(field => field.Name is "queue" or "script" or "class") ||
            engineResource != PreparedLocalVehicleStore98.Kuid(row.GetProperty("enginespec")) || !matchedEngine)''')
edit("PreparedFreshNativeStock98.cs", '''        if (engineFlag is not (0 or 1))
            throw new InvalidDataException("Fresh placement requires an engine flag of 0 or 1.");''',
     '''        if (engineFlag is not (0 or 1) || hasProvider && engineFlag != 0)
            throw new InvalidDataException("Fresh placement requires a valid engine flag and a passive prepared provider.");''')

edit("PreparedLocalVehicles98.cs", '''        var engine = steam?.Engine ?? (classicSteam ? PreparedClassicSteamComponent98.Engine(directory, row, engineResource) :
            electric ? PreparedElectricVehicle98.Engine(directory, row, engineResource) : TrainPhysicsCatalog.Engine(engineKey));''',
     '''        bool hasProvider = row.TryGetProperty("engineProvider", out var engineProvider);
        if (hasProvider && (powered || !row.TryGetProperty("nativePlacement", out var enginePlacement) ||
            enginePlacement.GetString() != PreparedFreshNativeStock98.Placement || row.TryGetProperty("donor", out _)))
            throw new InvalidDataException("Prepared passive Engine requires donor-free passive placement.");
        var engine = hasProvider ? PreparedPassiveEngine98.Read(directory, row, engineResource,
            PreparedLocalVehicleStore98.Kuid(engineProvider)) :
            steam?.Engine ?? (classicSteam ? PreparedClassicSteamComponent98.Engine(directory, row, engineResource) :
                electric ? PreparedElectricVehicle98.Engine(directory, row, engineResource) : TrainPhysicsCatalog.Engine(engineKey));''')
