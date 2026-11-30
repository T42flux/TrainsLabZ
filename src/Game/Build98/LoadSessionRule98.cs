using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

internal static class LoadSessionRule98
{
    internal const string Asset = "401543:1160:0", Class = "LoadSession";
    internal const string Session = "session";

    internal static JsonElement Fresh() => JsonSerializer.SerializeToElement(new JsonObject());

    internal static string? Target(JsonElement properties) => properties.TryGetProperty(Session,out var target)
        ? CompiledSessionProperties83.Scalar(target) : null;
}

public sealed partial class TrainzLabWindow
{
    private sealed record RuleSessionLoad05(TrainSim World,ShellSession Session);
    private RuleSessionLoad05? _ruleSessionLoad98;

    private IEnumerable<ShellSession> RuleSessionTargets98() => _shellMenu is { } menu
        ? menu.Routes.Where(route => !route.Hidden97f1).SelectMany(route => menu.Sessions(route.Id))
            .Where(row => row.AuthoredProfileId is not null && row.SourceIdentity.Length != 0)
        : [];

    private CompiledSessionEffectResult83 QueueRuleSessionLoad98(JsonElement properties)
    {
        if (_sim is { } world && LoadSessionRule98.Target(properties) is { Length: > 0 } key &&
            RuleSessionTargets98().FirstOrDefault(row => row.SourceIdentity == key) is { State: "playable" } target)
        {
            var request = new RuleSessionLoad05(world, target);
            while (true)
            {
                var pending = Volatile.Read(ref _ruleSessionLoad98);
                if (!ReferenceEquals(world, Volatile.Read(ref _sim)) || ReferenceEquals(pending?.World, world) ||
                    ReferenceEquals(Interlocked.CompareExchange(ref _ruleSessionLoad98, request, pending), pending))
                    break;
            }
        }
        return new(true);
    }

    private bool AdvanceRuleSessionLoad98()
    {
        if (_shellLoad is not null || Interlocked.Exchange(ref _ruleSessionLoad98,null) is not { } pending ||
            !ReferenceEquals(pending.World,_sim)||_shellState is not (ShellStateKind.Driver or ShellStateKind.Paused))
            return false;
        BeginShellLoad(pending.Session);
        return true;
    }
}
