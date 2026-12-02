"""Admit exact Classic steam model components through the shared prepared binder."""

add("PreparedClassicSteamComponent98.cs")

edit("PreparedLocalVehicles98.cs", '''    internal static JsonDocument Open(string directory, out SurveyorNativeKuid resource, out string manifestSha256)
    {
        byte[] bytes''', '''    internal static JsonDocument Open(string directory, out SurveyorNativeKuid resource, out string manifestSha256) =>
        OpenPackage(directory, out resource, out manifestSha256, classicSteamComponent: false);

    internal static JsonDocument OpenPackage(string directory, out SurveyorNativeKuid resource, out string manifestSha256,
        bool classicSteamComponent)
    {
        byte[] bytes''')

edit("PreparedLocalVehicles98.cs", '''            if (schema is not ("trainzlab-local-vehicle-preparation/2" or PreparedElectricVehicle98.Schema or PreparedGarrattVehicle98.Schema))
                throw new InvalidDataException("Unknown prepared vehicle format.");''', '''            if (classicSteamComponent ? schema != PreparedClassicSteamComponent98.Schema :
                schema is not ("trainzlab-local-vehicle-preparation/2" or PreparedElectricVehicle98.Schema or PreparedGarrattVehicle98.Schema))
                throw new InvalidDataException("Unknown prepared vehicle format for this admission path.");
            if (classicSteamComponent && row.TryGetProperty("donor", out _))
                throw new InvalidDataException("The Classic steam model component cannot grant native stock placement.");''')

edit("PreparedLocalVehicles98.cs", '''        string? preparedDirectory = null)
    {
        var vehicles = new List<PreparedLocalVehicle98>();''', '''        string? preparedDirectory = null) =>
        LoadPreparedVehicleSources98(state, assets, meshes, materials, textures, preparedDirectory, classicSteamComponent: false);

    internal static PreparedLocalVehicle98 LoadPreparedClassicSteamComponent98(string directory, string assets,
        List<MeshData> meshes, List<MaterialData> materials, Dictionary<string, TextureImage> textures) =>
        LoadPreparedVehicleSources98(null, assets, meshes, materials, textures, directory, classicSteamComponent: true).Single();

    private static IReadOnlyList<PreparedLocalVehicle98> LoadPreparedVehicleSources98(string? state, string assets,
        List<MeshData> meshes, List<MaterialData> materials, Dictionary<string, TextureImage> textures,
        string? preparedDirectory, bool classicSteamComponent)
    {
        var vehicles = new List<PreparedLocalVehicle98>();''')

edit("PreparedLocalVehicles98.cs", '''                using var document = PreparedLocalVehicleStore98.Open(directory, out var resource, out var manifestSha256);''', '''                using var document = PreparedLocalVehicleStore98.OpenPackage(directory, out var resource, out var manifestSha256, classicSteamComponent);''')

edit("PreparedLocalVehicles98.cs", '''                var donor = garratt ? null : PreparedLocalVehicleStore98.ReadDonor(directory, row, resource);''', '''                var donor = garratt || classicSteamComponent ? null : PreparedLocalVehicleStore98.ReadDonor(directory, row, resource);''')

edit("PreparedLocalVehicles98.cs", '''        bool electric = schema == PreparedElectricVehicle98.Schema;
        bool garratt = schema == PreparedGarrattVehicle98.Schema;
        if (config.ReadText("kind")''', '''        bool electric = schema == PreparedElectricVehicle98.Schema;
        bool garratt = schema == PreparedGarrattVehicle98.Schema;
        bool classicSteam = schema == PreparedClassicSteamComponent98.Schema;
        bool powered = electric || garratt || classicSteam;
        if (config.ReadText("kind")''')

edit("PreparedLocalVehicles98.cs", '''        if (electric || garratt)
        {
            if (PreparedElectricVehicle98.Number(config, "engine")''', '''        if (powered)
        {
            if (PreparedElectricVehicle98.Number(config, "engine")''')

edit("PreparedLocalVehicles98.cs", '''        var engine = steam?.Engine ?? (electric ? PreparedElectricVehicle98.Engine(directory, row, engineResource) :
            TrainPhysicsCatalog.Engine(engineKey));''', '''        var engine = steam?.Engine ?? (classicSteam ? PreparedClassicSteamComponent98.Engine(directory, row, engineResource) :
            electric ? PreparedElectricVehicle98.Engine(directory, row, engineResource) : TrainPhysicsCatalog.Engine(engineKey));''')

edit("PreparedLocalVehicles98.cs", '''            mass <= 0 || (electric || garratt) && mass != PreparedElectricVehicle98.Number(config, "mass"))''', '''            mass <= 0 || powered && mass != PreparedElectricVehicle98.Number(config, "mass"))''')

edit("PreparedLocalVehicles98.cs", '''            Engine = engine, PreparedSteam98 = steam, MassKg = mass, Powered = electric || garratt, Source = "prepared-local-vehicle",
            OriginalDccDisabledByte = garratt''', '''            Engine = engine, PreparedSteam98 = steam, MassKg = mass, Powered = powered, Source = "prepared-local-vehicle",
            OriginalDccDisabledByte = garratt || classicSteam''')

edit("PreparedLocalVehicles98.cs", '''            OriginalRealEngineByte = electric || garratt ?''', '''            OriginalRealEngineByte = powered ?''')

edit("PreparedLocalVehicles98.cs", '''        if (bodyLevels.Length == 0 || bogeyRows.Length != (garratt ? 3 : 2))
            throw new InvalidDataException("Incomplete prepared vehicle geometry.");''', '''        if (bodyLevels.Length == 0 || !classicSteam && bogeyRows.Length != (garratt ? 3 : 2))
            throw new InvalidDataException("Incomplete prepared vehicle geometry.");
        var classicBogieTable = classicSteam ? PreparedClassicSteamComponent98.BogieTable(config, bogeyRows.Length) : null;''')

edit("PreparedLocalVehicles98.cs", '''        if (electric) sourceBody = sourceBody.Replace('\\\\', '/').ToLowerInvariant();
        var couplers''', '''        if (electric) sourceBody = sourceBody.Replace('\\\\', '/').ToLowerInvariant();
        if (classicSteam)
        {
            var sourceSlots = PartitionedFirstSaveWire98.Nested(config, "mesh-table");
            if (PartitionedFirstSaveWire98.Nested(sourceSlots, "default").ReadText("mesh").Replace('\\\\', '/').ToLowerInvariant() != sourceBody)
                throw new InvalidDataException("Classic steam component body differs from the original mesh slot.");
        }
        var couplers''')

edit("PreparedLocalVehicles98.cs", '''            if (garratt ? sourceDirectory != "bogey-" + i : sourceDirectory is not ("bogey-0" or "bogey-1"))''', '''            if (garratt ? sourceDirectory != "bogey-" + i : !classicSteam && sourceDirectory is not ("bogey-0" or "bogey-1"))''')

edit("PreparedLocalVehicles98.cs", '''            NativeKinAnimation? clip = null;
            if (clipName is null)
            {
                if (electric || garratt || cycle != 0 || bogey.GetProperty("animationFrames").GetInt32() != 0 ||''', '''            if (classicBogieTable is not null)
                PreparedClassicSteamComponent98.ValidateBogie(directory, row, bogey, classicBogieTable, i, sourceDirectory, meshName, sha, clipName is not null);
            NativeKinAnimation? clip = null;
            if (clipName is null)
            {
                if (electric || garratt || !classicSteam && cycle != 0 || bogey.GetProperty("animationFrames").GetInt32() != 0 ||''')

edit("PreparedLocalVehicles98.cs", '''                    garratt && clip.FramesPerSecond != PreparedLocalVehicleStore98.Number(bogey.GetProperty("animationFps")))''', '''                    (garratt || classicSteam) && clip.FramesPerSecond != PreparedLocalVehicleStore98.Number(bogey.GetProperty("animationFps")))''')

edit("PreparedLocalVehicles98.cs", '''            if (!garratt && fullFrame && !fresh)''', '''            if (!garratt && fullFrame && !fresh && !classicSteam)''')

edit("PreparedLocalVehicles98.cs", '''            float yaw = garratt ? bogey.GetProperty("reversed").GetByte() * 180f :''', '''            float yaw = garratt || classicSteam ? bogey.GetProperty("reversed").GetByte() * 180f :''')

edit("PreparedLocalVehicles98.cs", '''            if (!garratt && fresh)''', '''            if (!garratt && (fresh || classicSteam))''')

edit("PreparedLocalVehicles98.cs", '''                if (fullFrame) previewMount = VehicleBoneCatalogue.ToRenderMatrix(frame.Position, frame.Orientation);''', '''                if (fullFrame || classicSteam) previewMount = VehicleBoneCatalogue.ToRenderMatrix(frame.Position, frame.Orientation);''')

edit("PreparedLocalVehicles98.cs", '''                    Offset = garratt ? attachment : i == 0 ? frontContact : rearContact,''', '''                    Offset = garratt || classicSteam ? attachment : i == 0 ? frontContact : rearContact,''')
