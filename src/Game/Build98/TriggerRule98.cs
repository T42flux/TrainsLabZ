using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

internal static class TriggerRule98
{
    internal const string Asset = "-3:10153:0", Class = "TriggerRule";
    internal const string Target = "triggername", Vehicles = "objects", Latched = "triggered";

    internal static JsonElement Fresh() => JsonSerializer.SerializeToElement(new Dictionary<string, object>
    {
        ["scenariobehavior.stateflags"] = new[] { 1 }, [Target] = "",
        [Vehicles] = new JsonObject(), [Latched] = new[] { 0 }
    });
}

public sealed partial class GslHost
{
    private sealed record LegacyTriggerBinding98(uint Destination);
    private readonly ConditionalWeakTable<CompiledSessionRuleInstance83, LegacyTriggerBinding98> legacyTriggerBindings98 = new();

    private void ObserveLegacyTrigger98(CompiledRuleEvent83 packet)
    {
        if (packet.Major != "Object" || packet.Minor is not ("Enter" or "Leave") || compiledSessions83 is not { } runtime ||
            NativeTriggerEvents is not { } triggers) return;
        foreach (var session in runtime.Sessions.Values.Where(row => row.State == CompiledSessionState83.Active))
            foreach (var rule in session.Rules.Values.Where(row => row.ClassName == TriggerRule98.Class &&
                row.State is CompiledSessionRuleState83.Ready or CompiledSessionRuleState83.Waiting).ToArray())
            {
                var binding = legacyTriggerBindings98.GetValue(rule, _ =>
                {
                    string name = CompiledSessionProperties83.Text(CompiledSessionRuntime83.LegacyTriggerProperties98(rule), TriggerRule98.Target);
                    var keys = TriggerRuleSourceKeys90(session.Id, name);
                    if (keys.Length == 0) return new(0);
                    foreach (string key in keys)
                        if (triggers.FindWindowIdentities07(key, out uint identity) > 0)
                            return new(identity);
                    return new(0);
                });
                if (binding.Destination != 0 && binding.Destination == packet.Destination)
                    runtime.ApplyLegacyTriggerPacket98(session, rule, packet.Minor == "Enter");
            }
    }
}

public sealed partial class CompiledSessionRuntime83
{
    private const int LegacyTriggerLatch98 = 28;
    internal static JsonElement LegacyTriggerProperties98(CompiledSessionRuleInstance83 rule) => DirectProperties83(rule);

    internal void ApplyLegacyTriggerPacket98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule, bool enter)
    {
        if (enter)
        {
            DirectLocal83(rule,LegacyTriggerLatch98,2);
            StepLegacyTrigger98(session, rule, DirectProperties83(rule));
        }
        else SetDirectComplete83(rule, false);
    }

    private void StepLegacyTrigger98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule, JsonElement properties)
    {
        rule.State = CompiledSessionRuleState83.Waiting;
        bool latched = DirectLocal83(rule,LegacyTriggerLatch98) switch
        {
            0 => CompiledSessionProperties83.Flag(properties,TriggerRule98.Latched),
            2 => true,
            _ => false
        };
        if (OwnComplete83(rule) || !latched) return;
        foreach (int index in session.Entry.Rule(rule.RuleIndex)!.Children)
        {
            if (session.Rules.GetValueOrDefault(DirectRuleId83(session.Id,index)) is { } child && WasComplete83(child)) continue;
            StartRule(session, session.Entry.Rule(index)!);
            return;
        }
        DirectLocal83(rule,LegacyTriggerLatch98,1);
        SetDirectComplete83(rule, true);
    }

    private bool TryPauseLegacyTrigger98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)
    {
        if (rule.ClassName != TriggerRule98.Class) return false;
        RetireDirectChildren83(session, session.Entry.Rule(rule.RuleIndex)!);
        rule.State = CompiledSessionRuleState83.Dormant;
        return true;
    }

    private void ResetLegacyTriggerChildren98(CompiledSessionInstance83 session, CompiledSessionRuleDescriptor83 descriptor)
    {
        if (descriptor.ScriptClass != TriggerRule98.Class) return;
        foreach (int index in descriptor.Children)
            ResetDirectSimultaneousChild89(session, session.Entry.Rule(index)!);
    }
}
