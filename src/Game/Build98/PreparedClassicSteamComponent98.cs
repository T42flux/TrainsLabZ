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
