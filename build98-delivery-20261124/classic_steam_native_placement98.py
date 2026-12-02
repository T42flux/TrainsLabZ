"""Authenticate retained Classic steam frames for ordinary native Driver placement."""

edit("NativeTrainStockBroker93.cs", "    private static int VehicleStateSize98(ReadOnlySpan<byte> state)",
     "    internal static int VehicleStateSize98(ReadOnlySpan<byte> state)")

edit("PreparedClassicSteamComponent98.cs", '''    internal const string Schema = "trainzlab-classic-steam-component/1";''', '''    internal const string Schema = "trainzlab-classic-steam-component/1";
    internal const string VehicleSchema = "trainzlab-classic-steam-vehicle/1";

    internal static bool HasSteamGeometry(string schema) => schema is Schema or VehicleSchema;

    internal static NativeEditorVehicle93 ReadPlacement(string directory, JsonElement row, SurveyorNativeKuid resource)
    {
        // A retained TrainControls9 record can prove a complete selected vehicle frame
        // for fresh Driver placement even when its original formation is read-only in Surveyor.
        var proof = row.GetProperty("sourcePlacement");
        byte[] bytes = PreparedLocalVehicleStore98.Read(Path.Combine(directory, "original", "placement.trc"), 8 * 1024 * 1024,
            PreparedLocalVehicleStore98.Text(proof, "bankSha256"));
        var bank = new NativeTrainAuthoringBank93(bytes, false);
        uint trainId = proof.GetProperty("train").GetUInt32();
        int ordinal = proof.GetProperty("ordinal").GetInt32();
        var manager = bank.Read().SingleOrDefault(train => train.Key.Id == trainId);
        if (manager is null || (uint)ordinal >= manager.Vehicles.Count || manager.Vehicles[ordinal].Resource != resource)
            throw new InvalidDataException("Classic steam placement names a different native vehicle.");
        var vehicle = manager.Vehicles[ordinal];
        byte[] record = bank.Record(trainId);
        if (NativeTrainAuthoringBank93.U(record, 24) != 9 || manager.Vehicles[0].PrefixOffset != 48)
            throw new InvalidDataException("Classic steam placement requires its original TrainControls9 frame.");
        var state = new NativeTrainTrailer93(record[manager.TailOffset..], manager.Vehicles.Count).VehicleStatePass();
        int start = 0;
        for (int i = 0; i <= ordinal; ++i)
        {
            int size = NativeTrainStockBroker93.VehicleStateSize98(state.AsSpan(start));
            if (size == 0) throw new InvalidDataException("Classic steam placement has no complete selected Vehicle102 state.");
            if (i == ordinal)
            {
                byte[] secondary = state.AsSpan(start, size).ToArray();
                var primary = record.AsSpan(vehicle.PrefixOffset, vehicle.BodyOffset + vehicle.BodyLength - vehicle.PrefixOffset);
                byte[] frame = new byte[primary.Length + size];
                primary.CopyTo(frame);
                secondary.CopyTo(frame, primary.Length);
                if (!NativeTrainStockBroker93.HasEmptyProductPass98(secondary) ||
                    PreparedLocalVehicleStore98.Hash(frame) != PreparedLocalVehicleStore98.Text(proof, "frameSha256"))
                    throw new InvalidDataException("Classic steam placement differs from the complete original vehicle span.");
                return vehicle;
            }
            start += size;
        }
        throw new InvalidDataException("Classic steam placement has no selected native vehicle.");
    }''')

edit("PreparedLocalVehicles98.cs", '''                if (Text(document.RootElement, "schema") != PreparedGarrattVehicle98.Schema)
                    result.Add(ReadDonor(directory, document.RootElement, resource));''', '''                if (Text(document.RootElement, "schema") is not (PreparedGarrattVehicle98.Schema or
                    PreparedClassicSteamComponent98.VehicleSchema))
                    result.Add(ReadDonor(directory, document.RootElement, resource));''')

edit("PreparedLocalVehicles98.cs", '''                schema is not ("trainzlab-local-vehicle-preparation/2" or PreparedElectricVehicle98.Schema or PreparedGarrattVehicle98.Schema))''', '''                schema is not ("trainzlab-local-vehicle-preparation/2" or PreparedElectricVehicle98.Schema or
                    PreparedGarrattVehicle98.Schema or PreparedClassicSteamComponent98.VehicleSchema))''')

edit("PreparedLocalVehicles98.cs", '''            if (classicSteamComponent && row.TryGetProperty("donor", out _))
                throw new InvalidDataException("The Classic steam model component cannot grant native stock placement.");''', '''            if (PreparedClassicSteamComponent98.HasSteamGeometry(schema) && row.TryGetProperty("donor", out _))
                throw new InvalidDataException("A Classic steam preparation cannot grant Surveyor donor authority.");''')

edit("PreparedLocalVehicles98.cs", '''                bool garratt = PreparedLocalVehicleStore98.Text(row, "schema") == PreparedGarrattVehicle98.Schema;
                var donor = garratt || classicSteamComponent ? null : PreparedLocalVehicleStore98.ReadDonor(directory, row, resource);''', '''                string schema = PreparedLocalVehicleStore98.Text(row, "schema");
                bool garratt = schema == PreparedGarrattVehicle98.Schema;
                bool classicSteam = PreparedClassicSteamComponent98.HasSteamGeometry(schema);
                if (schema == PreparedClassicSteamComponent98.VehicleSchema)
                    _ = PreparedClassicSteamComponent98.ReadPlacement(directory, row, resource);
                var donor = garratt || classicSteam ? null : PreparedLocalVehicleStore98.ReadDonor(directory, row, resource);''')

edit("PreparedLocalVehicles98.cs", '''                var textureOwners = localMaterials.Where(material => !classicSteamComponent || material.Texture is not null ||''',
     '''                var textureOwners = localMaterials.Where(material => !classicSteam || material.Texture is not null ||''')

edit("PreparedLocalVehicles98.cs", '''        bool classicSteam = schema == PreparedClassicSteamComponent98.Schema;''',
     '''        bool classicSteam = PreparedClassicSteamComponent98.HasSteamGeometry(schema);''')
