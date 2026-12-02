using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

internal static partial class DriverCommandRules98
{
    private const string CheckDefaults = "{\"runonce/\":{\"configassethandler.configprefix\":\"driver-cmd-run-once\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1251\",\"version\":127},\"genericboolhandler.boolvalue\":[0]},\"drivername/\":{\"configassethandler.configprefix\":\"driver-char\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1251\",\"version\":127},\"enumeratedassethandler.assettype\":\"drivercharacter\"},\"drivercommands/\":{\"configassetgrouphandler.configprefix\":\"commands-list\",\"configassetgrouphandler.assetkuid\":{\"kuid\":\"-18:1251\",\"version\":127},\"genericlisthandler.tabletitles\":{\"0\":\"<font color=#000000><i>Driver Command</i></font>&nbsp;&nbsp;\"},\"genericlisthandler.listitems\":{},\"htmlpagelisthandler.prefixcounter\":[0]},\"scenariobehavior.stateflags\":[1]}";
    private const string FilterDefaults = "{\"enabledisablemode/\":{\"configassethandler.configprefix\":\"driver-cmd-mode\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1236\",\"version\":127},\"genericboolhandler.boolvalue\":[1]},\"drivercharacter/\":{\"configassethandler.configprefix\":\"driver-cmd-list\",\"configassethandler.assetkuid\":{\"kuid\":\"-18:1236\",\"version\":127},\"assetchecklisthandler.assettype\":\"drivercommand\",\"assetchecklisthandler.items\":{}},\"trainfilter/\":{\"trainfilter/specvehicle/\":{\"trainfilter/specvehicle/itemslist\":{}},\"trainfilter/vehicletype/\":{\"trainfilter/vehicletype/itemslist\":{}},\"trainfilter/driver/\":{\"trainfilter/driver/itemslist\":{}},\"trainfilter/filtertrains\":[0],\"trainfilter/usercontroltrains\":[1]},\"scenariobehavior.stateflags\":[1]}";
    internal const string CheckAsset = "-18:1251:0";
    internal const string FilterAsset = "-18:1236:0";
    internal const string CheckClass = "DriverCommandCheckRule";
    internal const string FilterClass = "EnableDisableDriverCommands";
    internal const string Mode = "enabledisablemode/";
    internal const string Checklist = "drivercharacter/";
    internal const string CheckedAssets = "assetchecklisthandler.items";
    internal const string Driver = "drivername/";
    internal const string SelectedAsset = "enumeratedassethandler.selectedasset";
    internal const string DriverCommands = "drivercommands/";
    internal const string Items = "genericlisthandler.listitems";
    internal const string Counter = "htmlpagelisthandler.prefixcounter";
    internal const string Once = "runonce/";
    internal const string Bool = "genericboolhandler.boolvalue";

    internal static JsonElement Fresh(string asset) =>
        JsonSerializer.Deserialize<JsonElement>(asset == CheckAsset ? CheckDefaults : FilterDefaults);

    internal static bool RunOnce(JsonElement properties) => CompiledSessionProperties83.Flag(properties.GetProperty(Once), Bool);
    internal static bool Enable(JsonElement properties) => CompiledSessionProperties83.Flag(properties.GetProperty(Mode), Bool);
    internal static JsonElement? DriverAsset(JsonElement properties) =>
        properties.GetProperty(Driver).TryGetProperty(SelectedAsset, out var selected) ? selected : null;

    internal static IEnumerable<string> Checked(JsonElement properties) => properties.GetProperty(Checklist)
        .GetProperty(CheckedAssets).EnumerateObject().Select(row => DriverAssignment.Scalar(row.Value));

    internal static IEnumerable<string> Expected(JsonElement properties) => properties.GetProperty(DriverCommands).GetProperty(Items)
        .EnumerateObject().Select(row => DriverAssignment.Scalar(row.Value.GetProperty(SelectedAsset)));

    internal static JsonObject WriteKuid(string key, int version) => new() { ["kuid"] = key, ["version"] = version };

    internal static JsonObject WriteCommand(string key, int version) => new()
    {
        ["configassethandler.configprefix"] = "command-list-item",
        ["configassethandler.assetkuid"] = WriteKuid("-18:1251", 127),
        ["enumeratedassethandler.assettype"] = "drivercommand",
        [SelectedAsset] = WriteKuid(key, version)
    };

    internal static string NextPrefix(JsonObject list)
    {
        int next = list[Counter]![0]!.GetValue<int>();
        list[Counter] = new JsonArray(checked(next + 1));
        return next.ToString(CultureInfo.InvariantCulture);
    }
}

public sealed partial class GslHost
{
    private CompiledSessionEffectResult83 ApplyDriverCommandFilter98(CompiledSessionEffectRequest83 request)
    {
        var runtime = compiledSessions83 ?? throw new InvalidOperationException("The driver command filter has no session runtime.");
        var world = NativeServiceWorld ?? throw new InvalidOperationException("The driver command filter has no world.");
        var session = runtime.Sessions[request.SessionId];
        if (session.Entry.Rules.FirstOrDefault(rule => rule.ScriptClass == "DriverSetupRule") is { } setup &&
            !runtime.IsDriverSetupCompleteForFilter98(session, setup) &&
            directDriverSetups83.GetValueOrDefault(setup.InstanceId(request.SessionId))?.Result != "completed")
            return new(true, RemainsActive: true);

        var requested = DriverCommandRules98.Checked(request.Properties).ToHashSet(StringComparer.Ordinal);
        bool enable = DriverCommandRules98.Enable(request.Properties);
        string[] allowed = world.DriverCommandAssets.Installed.Where(asset => requested.Contains(asset) == enable).ToArray();
        var filter = SourceAuthoredTrainFilter83.Parse(request.Properties.GetProperty("trainfilter/"), "trainfilter/");
        foreach (var manager in ConditionManagers83())
        {
            var driver = SourceActiveDriverSelection90.Select(world, manager.Key);
            if (driver is null || !filter.MatchesTrain(ConditionMembers83(manager))) continue;
            driver.AllowedCommandAssets98 = allowed;
            driver.CommandFilterActive98 = true;
            if (ReferenceEquals(driver, inProcessDriverMenuDriver83)) CloseInProcessDriverMenu83();
        }
        return new(true);
    }

    private string[] ReadDriverCommandNames98(CompiledSessionConditionRequest83 request)
    {
        if (DriverCommandRules98.DriverAsset(request.Properties) is not { } identity) return [];
        var owner = DriversInProcess83;
        string asset = owner.ResolveDriverAsset98(identity);
        var driver = owner.Drivers.FirstOrDefault(item => item.Kuid == asset);
        return driver is null ? [] : driver.Commands.Select(row => DriverCommandName98(row.Kuid)).ToArray();
    }

    private string[] ReadExpectedCommandNames98(CompiledSessionConditionRequest83 request) =>
        DriverCommandRules98.Expected(request.Properties).Select(DriverCommandName98).ToArray();

    private string DriverCommandName98(string asset) =>
        CommandSourceInProcess83().TryGetValue(asset, out var definition)
            ? CompiledSessionProperties83.Text(definition.GetProperty("config"), "username")
            : throw new InvalidDataException("The source command catalogue lacks " + asset);

    private void PostCommandCheck98(CompiledSessionConditionRequest83 request, string result)
    {
        uint sender = AdmitDirectRuleActor83(request.SessionId, request.RuleIndex, request.ClassName);
        if (NativePostedRouter?.Post(sender, 0, "DriverCommandCheck", result) != true)
            throw new InvalidOperationException("The command check event was refused.");
    }
}

public sealed partial class CompiledSessionRuntime83
{
    private const int CommandCheckDue98 = 28, CommandCheckCache98 = 29, CommandCheckChildren98 = 30;

    internal bool IsDriverSetupCompleteForFilter98(CompiledSessionInstance83 session, CompiledSessionRuleDescriptor83 setup) =>
        session.Rules.TryGetValue(setup.InstanceId(session.Id), out var state) && (OwnComplete83(state) ||
            state.State == CompiledSessionRuleState83.Ended);

    private void StepCommandCheck98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule,
        JsonElement properties, double clock)
    {
        if (_host is not CompiledSessionHostServices83 services ||
            services.DriverCommandNames98 is not { } current || services.ExpectedCommandNames98 is not { } expected ||
            services.CommandCheckEvent98 is not { } signal)
            throw new InvalidOperationException("The driver command check has no original queue owner.");

        var request = DirectConditionRequest83(session, rule, properties);
        if (rule.Pc == 0)
        {
            SetDirectComplete83(rule, false);
            WriteCommandCheckCache98(rule, current(request));
            DirectLocal83(rule, CommandCheckDue98, clock);
            rule.Pc = DirectActiveEffect83;
            rule.State = CompiledSessionRuleState83.Waiting;
        }

        var descriptor = session.Entry.Rule(rule.RuleIndex)!;
        if (DirectLocal83(rule, CommandCheckChildren98) != 0)
        {
            bool childrenRunning = false;
            foreach (int index in descriptor.Children)
            {
                var child = session.Rules.GetValueOrDefault(DirectRuleId83(session.Id, index));
                if (child is null || !WasComplete83(child))
                {
                    if (child is null || child.State == CompiledSessionRuleState83.Dormant)
                        StartRule(session, session.Entry.Rule(index)!);
                    childrenRunning = true;
                    break;
                }
                PauseDirectOrderedChild89(session, child);
            }
            if (!childrenRunning) DirectLocal83(rule, CommandCheckChildren98, 0);
        }

        if (clock < DirectLocal83(rule, CommandCheckDue98)) return;
        DirectLocal83(rule, CommandCheckDue98, clock + .5d);
        if (DriverCommandRules98.RunOnce(properties) && WasComplete83(rule))
        {
            FinishDirectRule83(session, rule);
            return;
        }
        if (OwnComplete83(rule))
        {
            RetireDirectChildren83(session, descriptor);
            foreach (int index in descriptor.Children)
                ResetDirectSimultaneousChild89(session, session.Entry.Rule(index)!);
            SetDirectComplete83(rule, false);
            DirectLocal83(rule, 4, 0);
            DirectLocal83(rule, CommandCheckChildren98, 0);
            return;
        }

        string[] queued = current(request);
        string[] prior = JsonSerializer.Deserialize<string[]>(rule.TryGetLocal(CommandCheckCache98)?.StringValue ?? "[]")!;
        if (prior.SequenceEqual(queued, StringComparer.Ordinal)) return;
        WriteCommandCheckCache98(rule, queued);
        string[] required = expected(request);
        if (required.SequenceEqual(queued, StringComparer.Ordinal))
        {
            signal(request, "Done");
            SetDirectComplete83(rule, true);
            return;
        }
        if (required.Length == queued.Length) signal(request, "Fail");
        if (DirectLocal83(rule, CommandCheckChildren98) != 0) return;
        foreach (int index in descriptor.Children)
        {
            var child = session.Entry.Rule(index)!;
            ResetDirectSimultaneousChild89(session, child);
            StartRule(session, child);
        }
        DirectLocal83(rule, CommandCheckChildren98, 1);
    }

    private static void WriteCommandCheckCache98(CompiledSessionRuleInstance83 rule, string[] commands) =>
        rule.SetLocal(CommandCheckCache98, new SnapshotLocal83
        {
            Kind = SnapshotLocal83.KindString, StringValue = JsonSerializer.Serialize(commands)
        });
}
