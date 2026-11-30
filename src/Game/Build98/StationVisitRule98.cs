using System.Runtime.CompilerServices;
using System.Text.Json;

namespace TrainzLab.Engine;

internal static partial class StationVisitRule98
{
    private const string Defaults = "{\"industrylist/\":{\"industrylist/industrylist\":{},\"mode\":[2]},\"trainfilter/\":{\"trainfilter/specvehicle/\":{\"trainfilter/specvehicle/itemslist\":{}},\"trainfilter/vehicletype/\":{\"trainfilter/vehicletype/itemslist\":{}},\"trainfilter/driver/\":{\"trainfilter/driver/itemslist\":{}},\"trainfilter/filtertrains\":[0],\"trainfilter/usercontroltrains\":[1]},\"scenariobehavior.stateflags\":[1]}";
    internal static readonly Dictionary<string,string> Labels = new(StringComparer.Ordinal)
    {
        ["html_description_not_selected"] = "None selected",
        ["html_description_any_train"] = "Any Train",
        ["html_description"] = "<table><tr><td width=100%><b>Station Visited Check Rule</b><br><br>\r\n\t<b>Triggers when one of the specified trains calls at one of the specified Passenger Stations.</b></td></tr></table>",
        ["description"] = "Triggers when one of the specified trains calls at one of the specified passenger stations.",
        ["description_html"] = "<b>Waits for train to call at a designated station.</b>",
        ["interface-helper-industry"] = "Industry List",
        ["interface-helper-add-industry"] = "Add Industry",
        ["interface-helper-mode"] = "Mode",
        ["interface-helper-industry-add-desc"] = "Add",
        ["interface-helper-industry-del-desc"] = "Delete",
        ["interface-helper-mode-desc"] = "Mode",
        ["train-helper-desc-driver"] = "Driver",
        ["mode-desc"] = "Trigger: $0",
        ["mode-desc-0"] = "Never",
        ["mode-desc-1"] = "Once only",
        ["mode-desc-2"] = "Once per Industry",
        ["mode-desc-3"] = "Once per Visit",
        ["mode-desc-4"] = "Once per Vehicle",
        ["mode-desc-5"] = "Always",
        ["description_info_any"] = "Waits for any train to call at one of the designated stations.",
        ["description_info_filter"] = "Waits for a train matching specific criteria to call at one of the designated stations.",
        ["description_info_any_industries"] = "Waits for any train to call at one of the following stations: $0",
        ["description_info_filter_industries"] = "Waits for a train matching specific criteria to call at one of the following stations: $0",
    };
    internal const string Asset = "60850:89005:2", Class = "IndustryVisitedCheck";
    internal const string Industry = "industrylist/", Names = "industrylist/industrylist";

    internal static JsonElement Fresh() => JsonSerializer.Deserialize<JsonElement>(Defaults);

    internal static string[] Industries(JsonElement properties) => properties.GetProperty(Industry).GetProperty(Names)
        .EnumerateObject().Where(row => !row.Name.StartsWith("__", StringComparison.Ordinal))
        .Select(row => row.Value.GetString()!).ToArray();

    internal static int Mode(JsonElement properties) => (int)CompiledSessionProperties83.Number(properties.GetProperty(Industry), "mode", 2);

    internal sealed class Monitor
    {
        private readonly List<string> _visited = [];
        private readonly Dictionary<uint,uint> _last = [];
        internal required HashSet<uint> Vehicles { get; init; }

        internal (bool RunChildren, bool Complete, bool ResetMode) Observe(int mode, string[] selected, string industry,
            uint industryId, uint manager, uint vehicle, Func<bool> matchesTrain)
        {
            bool different = true;
            if (mode is 3 or 4)
            {
                uint visit = mode == 3 ? manager : vehicle;
                different = !_last.TryGetValue(visit, out uint previous) || previous != industryId;
                _last[visit] = industryId;
            }

            if (!different || selected.Length != 0 && (!selected.Contains(industry, StringComparer.Ordinal) ||
                _visited.Contains(industry, StringComparer.Ordinal)) || !matchesTrain()) return default;

            switch (mode)
            {
                case 0: return (false, true, false);
                case 1: return (true, true, true);
                case 2:
                    _visited.Add(industry);
                    bool done = _visited.Count == selected.Length;
                    return (true, done, done);
                case 3:
                case 4:
                case 5: return (true, false, false);
                default: return (false, true, true);
            }
        }
    }
}

public sealed partial class GslHost
{
    private readonly ConditionalWeakTable<CompiledSessionRuleInstance83,StationVisitRule98.Monitor> stationMonitors98 = new();

    private StationVisitRule98.Monitor NewStationMonitor98() => new()
    {
        Vehicles = ConditionManagers83().SelectMany(row => row.Members).Select(car => car.NativeIdentity).ToHashSet()
    };

    private void BeginStationMonitor98(CompiledSessionConditionRequest83 request)
    {
        if (compiledSessions83?.Sessions.TryGetValue(request.SessionId, out var session) == true &&
            session.Rules.Values.FirstOrDefault(row => row.RuleIndex == request.RuleIndex) is { } rule)
        {
            stationMonitors98.Remove(rule);
            stationMonitors98.Add(rule, NewStationMonitor98());
        }
    }

    private void ObserveStationVisit98(CompiledRuleEvent83 message)
    {
        if (message.Major != "Vehicle" || message.Minor != "LoadComplete" || message.Source == message.Destination ||
            compiledSessions83 is not { } runtime || NativeServiceWorld?.IndustrySource83 is not { } source) return;
        var actors = EnsureDirectIndustryActors83();
        var industry = source.Industries.FirstOrDefault(row => row.ClassName != "PortalTunnel" &&
            actors.TryGetValue(row.RecordOffset, out uint identity) && identity == message.Source);
        if (industry is null) return;
        var managers = ConditionManagers83();
        var manager = managers.FirstOrDefault(row => row.Members.Any(car => car.NativeIdentity == message.Destination));
        if (manager is null) return;
        foreach (var session in runtime.Sessions.Values.Where(row => row.State == CompiledSessionState83.Active))
            foreach (var rule in session.Rules.Values.Where(row => row.ClassName == StationVisitRule98.Class &&
                row.State is CompiledSessionRuleState83.Ready or CompiledSessionRuleState83.Waiting).ToArray())
            {
                var monitor = stationMonitors98.GetValue(rule, _ => NewStationMonitor98());
                if (!monitor.Vehicles.Contains(message.Destination)) continue;
                var properties = CompiledSessionRuntime83.StationVisitProperties98(rule);
                var decision = monitor.Observe(CompiledSessionRuntime83.StationVisitMode98(rule,properties), StationVisitRule98.Industries(properties),
                    industry.Name, message.Source, ConditionManagerIdentity83(manager), message.Destination,
                    () => SourceAuthoredTrainFilter83.Parse(properties.GetProperty("trainfilter/"), "trainfilter/")
                        .MatchesTrain(ConditionMembers83(manager)));
                if (decision != default) runtime.ApplyStationVisitDecision98(session, rule, decision);
            }
    }
}

public sealed partial class CompiledSessionRuntime83
{
    private const int StationModeCleared98 = 28;
    internal static JsonElement StationVisitProperties98(CompiledSessionRuleInstance83 rule) => DirectProperties83(rule);
    internal static int StationVisitMode98(CompiledSessionRuleInstance83 rule, JsonElement properties) =>
        DirectLocal83(rule,StationModeCleared98) != 0 ? 0 : StationVisitRule98.Mode(properties);

    internal void ApplyStationVisitDecision98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule,
        (bool RunChildren, bool Complete, bool ResetMode) decision)
    {
        if (StationVisitMode98(rule,DirectProperties83(rule)) == 0 && WasComplete83(rule)) return;
        if (decision.ResetMode) DirectLocal83(rule,StationModeCleared98,1);
        if (decision.Complete) SetDirectComplete83(rule, true);
        if (decision.RunChildren)
        {
            var descriptor = session.Entry.Rule(rule.RuleIndex)!;
            RetireDirectChildren83(session, descriptor);
            foreach (int index in descriptor.Children)
            {
                var child = session.Entry.Rule(index)!;
                ResetDirectSimultaneousChild89(session, child);
                StartRule(session, child);
            }
            if (descriptor.Children.Count != 0) rule.Pc = DirectChildren83;
        }
    }

    private void StepStationVisit98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)
    {
        rule.State = CompiledSessionRuleState83.Waiting;
        if (rule.Pc != DirectChildren83 || OwnComplete83(rule)) return;
        var descriptor = session.Entry.Rule(rule.RuleIndex)!;
        foreach (int index in descriptor.Children)
        {
            if (session.Rules.GetValueOrDefault(DirectRuleId83(session.Id,index)) is { } child && WasComplete83(child))
            {
                PauseDirectOrderedChild89(session, child);
                continue;
            }
            StartRule(session, session.Entry.Rule(index)!);
            return;
        }
        SetDirectComplete83(rule, true);
    }
}
