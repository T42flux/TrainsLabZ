using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

internal static class HighlandRetainedDriverCommands98
{
    internal const string Asset = "-3:10057:127";
    internal const string HaltIcon = "hud_command_401543_1090.png";
    internal const string HaltIconSha = "15473a7f419847908616227780e3463b2f941ef01e5237cb157ac0c894c840f3";

    // Source profile row 4 and the exact DriverCommandRule replay agree on this cohort.
    private static readonly IReadOnlyDictionary<string, int> Authorized = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["-3:10058"] = 127, ["-3:11149"] = 127, ["-3:11209"] = 127, ["-3:10186"] = 127,
        ["-3:10076"] = 127, ["-3:10077"] = 127, ["-3:10081"] = 127, ["-3:10082"] = 127,
        ["-3:10083"] = 127, ["-3:10090"] = 127, ["-3:10078"] = 127, [HaltTrain98.Asset] = 0
    };

    internal static int Count => Authorized.Count;
    internal static bool Contains(string key, int version) =>
        Authorized.TryGetValue(key, out int original) && original == version;

    internal static void Validate(JsonElement original, JsonElement edited)
    {
        const string commands = "commands", modified = "drivercommandrule.modified";
        var before = original.GetProperty(commands);
        var after = edited.GetProperty(commands);
        SurveyorAuthoring93.ValidateDriverCommandSoup98(before, after);
        if (SurveyorAuthoring93.DecodeDriverCommands98(after).Any(command => !Contains(command.Key, command.Version)))
            throw new InvalidDataException("Highland Driver Command contains a foreign asset or revision.");

        int baselineModified = original.GetProperty(modified)[0].GetInt32();
        var changedFlag = edited.GetProperty(modified);
        if (changedFlag.ValueKind != JsonValueKind.Array || changedFlag.GetArrayLength() != 1 ||
            changedFlag[0].ValueKind != JsonValueKind.Number || !changedFlag[0].TryGetInt32(out int value) ||
            value is not (0 or 1) || value == 0 && (baselineModified != 0 ||
                !JsonSerializer.SerializeToUtf8Bytes(before).AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(after))))
            throw new InvalidDataException("Highland command edits require the original typed modified flag.");
    }
}
