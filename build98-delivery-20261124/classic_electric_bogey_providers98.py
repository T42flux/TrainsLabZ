"""Verify retained original providers on the prepared electric vehicle path."""

edit("PreparedLocalVehicles98.cs", '''        bool scriptedElectricLamps = row.TryGetProperty("lamps", out var lampManifest);
        var authoredElectricHeadlights = electric && !scriptedElectricLamps
''', '''        bool scriptedElectricLamps = row.TryGetProperty("lamps", out var lampManifest);
        if (electric && !scriptedElectricLamps && fields.Any(field => field.Name is "fonts" or "fonts-path"))
            throw new InvalidDataException("Prepared electric requires an authored TrainCar alpha number receiver.");
        var authoredElectricHeadlights = electric && !scriptedElectricLamps
''')

edit("PreparedLocalVehicles98.cs", '''            string truckDirectory = Path.Combine(directory, "original", sourceDirectory);
            float cycle = PreparedLocalVehicleStore98.Number(bogey.GetProperty("animationDistanceM"));
''', '''            string truckDirectory = Path.Combine(directory, "original", sourceDirectory);
            if (electric)
                PreparedElectricVehicle98.ValidateBogieProvider(directory, row, bogey, config, i, sourceDirectory, meshName, sha);
            float cycle = PreparedLocalVehicleStore98.Number(bogey.GetProperty("animationDistanceM"));
''')

edit("PreparedLocalVehicles98.cs", '''            string mesh = PreparedLocalVehicleStore98.Text(panto, "sourceMesh");
            string meshSha = PreparedLocalVehicleStore98.Text(panto, "sourceMeshSha256");
''', '''            string mesh = PreparedLocalVehicleStore98.Text(panto, "sourceMesh");
            if (electric && !scriptedElectricLamps && mesh.EndsWith(".pm", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Prepared electric requires the authored progressive pantograph receiver.");
            string meshSha = PreparedLocalVehicleStore98.Text(panto, "sourceMeshSha256");
''')

edit("PreparedElectricVehicle98.cs", '''    internal static EngineData Engine(string directory, JsonElement row, SurveyorNativeKuid resource)
''', '''    internal static void ValidateBogieProvider(string directory, JsonElement row, JsonElement bogey,
        SurveyorNativeConfig traincar, int ordinal, string sourceDirectory, string mesh, string sha)
    {
        var requested = PreparedLocalVehicleStore98.Kuid(bogey.GetProperty("requested"));
        var physical = PreparedLocalVehicleStore98.Kuid(bogey.GetProperty("source"));
        var provider = ReadConfig(directory, row, sourceDirectory);
        if (provider.ReadText("kind") != "bogey" || provider.ReadKuid("kuid") != physical ||
            (requested != physical && (requested.Version != 0 || requested.User != physical.User ||
                requested.Content != physical.Content)) ||
            PreparedLocalVehicleStore98.Hash(ReadMember(directory, row, sourceDirectory, mesh, 64 * 1024 * 1024)) != sha)
            throw new InvalidDataException("Prepared electric truck differs from its original bogey provider.");

        if (!traincar.Fields.Any(field => field.Name == "bogeys"))
        {
            if (traincar.ReadKuid(ordinal == 0 ? "bogey" : "bogey-1") != requested)
                throw new InvalidDataException("Prepared electric truck differs from its original bogey request.");
            return;
        }
        var table = PartitionedFirstSaveWire98.Nested(traincar, "bogeys");
        var mount = PartitionedFirstSaveWire98.Nested(table,
            (table.Fields.Count == 1 ? 0 : ordinal).ToString(CultureInfo.InvariantCulture));
        string reference = mount.Fields.Any(field => field.Name == "bogey-kuid") ? "bogey-kuid" : "bogey";
        float reversal = Number(mount, "reversed", -1);
        bool carried = bogey.TryGetProperty("reversed", out var flag) && flag.ValueKind != JsonValueKind.Null;
        if (mount.ReadKuid(reference) != requested || (carried ? flag.GetByte() != reversal : reversal >= 0))
            throw new InvalidDataException("Prepared electric truck differs from its original bogey request or reversal.");
    }

    internal static EngineData Engine(string directory, JsonElement row, SurveyorNativeKuid resource)
''')
