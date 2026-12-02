using System.Globalization;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

/// <summary>A source-model component admitted through the normal prepared mesh and physics binder.</summary>
internal static class PreparedClassicSteamComponent98
{
    internal const string Schema = "trainzlab-classic-steam-component/1";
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
    }

    internal static EngineData Engine(string directory, JsonElement row, SurveyorNativeKuid request)
    {
        byte[] bytes = PreparedElectricVehicle98.ReadMember(directory, row, "engine", "config.chump", 1024 * 1024);
        var source = new SurveyorNativeConfig(bytes);
        if (!PreparedFreshNativeStock98.OwnKuid(source, request))
            throw new InvalidDataException("Classic steam component has a different enginespec.");
        return PreparedGarrattSteam98.ReadSteamEngine98(source,
            FormattableString.Invariant($"{request.User}:{request.Content}"), PreparedLocalVehicleStore98.Hash(bytes));
    }

    internal static SurveyorNativeConfig BogieTable(SurveyorNativeConfig body, int count)
    {
        var table = PartitionedFirstSaveWire98.Nested(body, "bogeys");
        if (count < 2 || table.Fields.Count != count)
            throw new InvalidDataException("Classic steam component has a different authored bogey count.");
        return table;
    }

    internal static void ValidateBogie(string directory, JsonElement row, JsonElement bogie,
        SurveyorNativeConfig table, int ordinal, string role, string mesh, string hash, bool animated)
    {
        var original = PartitionedFirstSaveWire98.Nested(table, ordinal.ToString(CultureInfo.InvariantCulture));
        var request = original.ReadKuid("bogey");
        var selected = PreparedLocalVehicleStore98.Kuid(bogie.GetProperty("source"));
        var config = PreparedElectricVehicle98.ReadConfig(directory, row, role);
        if (request != PreparedLocalVehicleStore98.Kuid(bogie.GetProperty("requested")) ||
            request.User != selected.User || request.Content != selected.Content || selected.Version < request.Version ||
            !PreparedFreshNativeStock98.OwnKuid(config, selected) || config.ReadText("kind") != "bogey")
            throw new InvalidDataException("Classic steam bogey provider differs from its authored request.");
        var model = PartitionedFirstSaveWire98.Nested(PartitionedFirstSaveWire98.Nested(config, "mesh-table"), "default");
        string sourceMesh = model.ReadText("mesh").Replace('\\', '/').ToLowerInvariant();
        byte[] bytes = PreparedElectricVehicle98.ReadMember(directory, row, role, sourceMesh, 64 * 1024 * 1024);
        if (sourceMesh != mesh || PreparedLocalVehicleStore98.Hash(bytes) != hash)
            throw new InvalidDataException("Classic steam bogey model differs from its authored mesh slot.");
        float direct = PreparedElectricVehicle98.Number(config, "direct-drive", 0);
        if (direct != bogie.GetProperty("directDrive").GetByte() || !animated && direct != 0 ||
            PreparedElectricVehicle98.Number(config, "animdist", 0) != PreparedLocalVehicleStore98.Number(bogie.GetProperty("animationDistanceM")) ||
            PreparedElectricVehicle98.Number(original, "reversed", 0) != bogie.GetProperty("reversed").GetByte() ||
            bogie.GetProperty("reversed").GetByte() > 1)
            throw new InvalidDataException("Classic steam bogey motion differs from its authored settings.");
    }
}
