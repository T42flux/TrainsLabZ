using System.Text.Json;

namespace TrainzLab.Engine;

internal static class VehiclePhysicsRule98
{
    internal const string Filter = "trains";
    internal const string Hud = "couplerhud/";
    internal const string HudFlag = "genericboolhandler.boolvalue";

    internal sealed record Field(string Name, float Minimum, float Maximum, float Step, float Default)
    {
        internal string Key => Name + "/";
    }

    // Order and ranges from the installed VehiclePhysicsRule.Init.
    internal static IReadOnlyList<Field> Fields { get; } =
    [
        new("coupler-expansion", 100, 10000, 100, 2500),
        new("coupler-velocity", 1, 10000, 100, 5),
        new("traction-maxeffort", 1, 200, 1, 100),
        new("traction-wheelslip", 1, 100, 1, 25),
        new("traction-sanding", 0, 100, 1, 10),
        new("cabsway-level", 0, 100, 1, 10)
    ];

    internal static float Read(JsonElement instance, Field field) =>
        CompiledSessionProperties83.Find(instance, field.Key) is { } group
            ? (float)CompiledSessionProperties83.Number(group, "number", 0)
            : 0;

    internal static bool ShowHud(JsonElement instance) =>
        CompiledSessionProperties83.Find(instance, Hud) is { } group &&
        CompiledSessionProperties83.Flag(group, HudFlag);

    internal readonly record struct Settings(float Expansion, float CoupleVelocity, float MaximumMultiplier,
        float Wheelslip, float Sanding, float CabSway)
    {
        internal float Maximum(float defaultMaximum) => MaximumMultiplier * defaultMaximum;
    }

    internal static Settings ReadSettings(JsonElement instance)
    {
        float sandingBoost = Read(instance, Fields[4]) * .01f;
        return new(Read(instance, Fields[0]) * 1000f, Read(instance, Fields[1]) / 3.6f,
            Read(instance, Fields[2]) * .01f, Read(instance, Fields[3]) * .01f,
            1f + sandingBoost, Read(instance, Fields[5]) * .01f);
    }
}

public sealed partial class GslHost
{
    internal Action<bool>? CouplerStrainVisibility98 { get; set; }
    internal Action<uint>? CouplerStrainBreak98 { get; set; }
}
