using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

internal static class PowerStationRule98
{
    internal const string Asset = "-16:2024:0", Class = "PowerStationRule";
    internal const string Station = "power-station", Objects = "objects";

    internal static JsonElement Fresh() => JsonSerializer.SerializeToElement(new JsonObject
    {
        ["scenariobehavior.stateflags"] = new JsonArray(1), [Station] = "", [Objects] = new JsonObject()
    });

    internal static IEnumerable<string> ReadTargets(JsonElement properties) => properties.GetProperty(Objects).EnumerateObject()
        .Where(row => !row.Name.StartsWith("__",StringComparison.Ordinal)).Select(row => row.Value.GetString()!);
}

public sealed partial class GslHost
{
    private CompiledSessionEffectResult83 BeginPowerStationRule98(CompiledSessionEffectRequest83 request)
    {
        string station = CompiledSessionProperties83.Text(request.Properties,PowerStationRule98.Station);
        if (NativeServiceWorld?.IndustrySource83 is not { } source) return new(true,RemainsActive:true);
        EnsureDirectIndustryLoading83();
        var owner = source.Industries.FirstOrDefault(row => row.Name == station);
        bool enabled = owner is not null && directIndustryLoading83!.Runtime(owner.RecordOffset)?.Processes
            .IsEnabledAndStarted98("coal_consumer") == true;
        ApplyIndustryPower98(request.Properties,enabled,source);
        return new(true,RemainsActive:true);
    }

    private void ObservePowerStation98(CompiledRuleEvent83 packet)
    {
        if (packet.Major is not ("Process-Start" or "Process-Stop") || packet.Source != packet.Destination ||
            compiledSessions83 is not { } runtime || NativeServiceWorld?.IndustrySource83 is not { } source) return;
        var actors = EnsureDirectIndustryActors83();
        var producer = source.Industries.FirstOrDefault(row => actors.GetValueOrDefault(row.RecordOffset) == packet.Source);
        if (producer is null) return;
        foreach (var session in runtime.Sessions.Values.Where(row => row.State == CompiledSessionState83.Active))
            foreach (var rule in session.Rules.Values.Where(row => row.ClassName == PowerStationRule98.Class &&
                row.State == CompiledSessionRuleState83.Waiting))
            {
                var properties = CompiledSessionRuntime83.IndustryPowerProperties98(rule);
                if (CompiledSessionProperties83.Text(properties,PowerStationRule98.Station) != producer.Name) continue;
                bool enabled = packet.Major == "Process-Start";
                WindowInProcess83("driver-notify83",ArgumentsInProcess83(new
                {
                    text = enabled ? "Power station is providing electricity" : "Power station has stopped providing electricity"
                }));
                ApplyIndustryPower98(properties,enabled,source);
            }
    }

    private void ApplyIndustryPower98(JsonElement properties,bool enabled,NativeIndustrySource83 source)
    {
        foreach (string name in PowerStationRule98.ReadTargets(properties))
            if (source.Industries.FirstOrDefault(row => row.Name == name) is { } consumer)
                directIndustryLoading83?.Runtime(consumer.RecordOffset)?.Message("Scriptlet-Enabled",enabled ? "1" : "0");
    }
}

public sealed partial class CompiledSessionRuntime83
{
    internal static JsonElement IndustryPowerProperties98(CompiledSessionRuleInstance83 rule) => DirectProperties83(rule);
}
