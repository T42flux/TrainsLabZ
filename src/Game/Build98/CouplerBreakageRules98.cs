using System.Text.Json;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

internal static partial class CouplerBreakageHudRule98
{
    private const string OriginalDefaults = "{\"scenariobehavior.stateflags\":[1],\"couplerbreakagerule.showhud\":[1]}";
    internal const string ShowCaption = "Show the Coupler Breakage Display";
    internal const string HideCaption = "Hide the Coupler Breakage Display";
    internal const string Asset = "-16:289734:0";
    internal const string Class = "CouplerBreakageRule";
    internal const string Show = "couplerbreakagerule.showhud";

    internal static JsonElement Fresh() => JsonSerializer.Deserialize<JsonElement>(OriginalDefaults);
    internal static bool Visible(JsonElement properties) => CompiledSessionProperties83.Flag(properties, Show, true);
}

internal static partial class CouplerBreakageCheck98
{
    private const string OriginalDefaults = "{\"scenariobehavior.stateflags\":[1]}";
    internal const string Asset = "447264:1017:0";
    internal const string Class = "CouplerBreakageCheck";
    internal const string Notification = "Coupler breakage notify";
    internal static JsonElement Fresh() => JsonSerializer.Deserialize<JsonElement>(OriginalDefaults);
}

public sealed partial class GslHost
{
    // The original SetProperties calls Show/Hide only for an unpaused rule.
    internal void RestoreCouplerHudRules98()
    {
        if (compiledSessions83 is not { } runtime) return;
        runtime.RestartCouplerChecksAfterLoad98();
        foreach (var session in runtime.Sessions.Values.Where(session => session.State == CompiledSessionState83.Active))
            foreach (var descriptor in session.Entry.Rules)
                if (descriptor.ScriptClass == CouplerBreakageHudRule98.Class &&
                    session.Rules.TryGetValue(descriptor.InstanceId(session.Id), out var rule) &&
                    CompiledSessionRuntime83.IsActivelyPresentingCouplerHud98(rule))
                    CouplerStrainVisibility98?.Invoke(CouplerBreakageHudRule98.Visible(CompiledSessionProperties83.Object(descriptor)));
    }
}

public sealed partial class CompiledSessionRuntime83
{
    private const int CouplerPaused98 = 24;
    private const int CouplerTriggered98 = 25;
    private const int CouplerDelivery98 = 26;

    internal static bool IsActivelyPresentingCouplerHud98(CompiledSessionRuleInstance83 rule) =>
        rule.State == CompiledSessionRuleState83.Waiting && rule.Pc == DirectActiveEffect83 &&
        DirectLocal83(rule, CouplerPaused98) == 0;

    private static bool IsCouplerBreakageRule98(CompiledSessionRuleInstance83 rule) =>
        rule.ClassName is CouplerBreakageHudRule98.Class or CouplerBreakageCheck98.Class;

    private static void MarkCouplerPaused98(CompiledSessionRuleInstance83 rule, bool paused)
    {
        if (IsCouplerBreakageRule98(rule))
            DirectLocal83(rule, CouplerPaused98, paused ? 1 : 0);
    }

    private bool ResumeCouplerBreakageRule98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)
    {
        if (!IsCouplerBreakageRule98(rule)) return false;
        if (DirectLocal83(rule, CouplerPaused98) == 0) return true;
        MarkCouplerPaused98(rule, false);
        rule.State = CompiledSessionRuleState83.Ready;
        rule.Pc = 0;
        ResetCouplerCheckForActivation98(session, rule);
        session.ActivationOrder.Add(rule.Id);
        RulesActivated++;
        return true;
    }

    private bool PauseCouplerBreakageRule98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)
    {
        if (!IsCouplerBreakageRule98(rule)) return false;
        if (DirectLocal83(rule, CouplerPaused98) != 0) return true;
        MarkCouplerPaused98(rule, true);
        if (rule.ClassName == CouplerBreakageCheck98.Class)
            foreach (var child in session.Entry.Rule(rule.RuleIndex)!.Children)
                if (session.Rules.TryGetValue(DirectRuleId83(session.Id, child), out var existing))
                    PauseDirectOrderedChild89(session, existing);
        if (rule.State == CompiledSessionRuleState83.Ready && rule.ClassName == CouplerBreakageHudRule98.Class)
        {
            rule.State = CompiledSessionRuleState83.Waiting;
            rule.Pc = DirectActiveEffect83;
        }
        return true;
    }

    private void ResetCouplerCheckForActivation98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)
    {
        if (rule.ClassName != CouplerBreakageCheck98.Class) return;
        if (_host is ICompiledSessionTouchHost89 { HasAuthoredTouchRoute89: true } endpoints)
            endpoints.AuthoredRuleActor89(session.Id, rule.RuleIndex, rule.ClassName);
        foreach (int child in session.Entry.Rule(rule.RuleIndex)!.Children)
            ResetDirectSimultaneousChild89(session, session.Entry.Rule(child)!);
    }

    internal void RestartCouplerChecksAfterLoad98()
    {
        foreach (var session in _sessions.Values)
            foreach (var rule in session.Rules.Values.Where(rule => rule.ClassName == CouplerBreakageCheck98.Class))
                DirectLocal83(rule, CouplerTriggered98, 0);
    }

    private void ObserveCouplerBreakage98(CompiledRuleEvent83 packet)
    {
        if (packet.Sequence == 0 || packet.Major != "Vehicle" ||
            packet.Minor != CouplerBreakageCheck98.Notification) return;
        var destination = packet.Destination == 0 ? null :
            (_host as ICompiledSessionTouchHost89)?.AuthoredTouchReceiver89(packet.Destination);
        if (packet.Destination != 0 && destination?.ClassName != CouplerBreakageCheck98.Class) return;
        foreach (var session in _sessions.Values.Where(session => session.State == CompiledSessionState83.Active))
            foreach (var rule in session.Rules.Values.Where(rule => rule.ClassName == CouplerBreakageCheck98.Class &&
                         rule.State is CompiledSessionRuleState83.Ready or CompiledSessionRuleState83.Waiting).ToArray())
            {
                if (destination is not null &&
                    (destination.SessionId != session.Id || destination.RuleIndex != rule.RuleIndex)) continue;
                var seen = rule.TryGetLocal(CouplerDelivery98)?.StringValue;
                if (ulong.TryParse(seen, out ulong previous) && packet.Sequence <= previous) continue;
                rule.SetLocal(CouplerDelivery98, new SnapshotLocal83
                {
                    Kind = SnapshotLocal83.KindString,
                    StringValue = packet.Sequence.ToString(System.Globalization.CultureInfo.InvariantCulture)
                });
                if (DirectLocal83(rule, CouplerPaused98) != 0 || DirectLocal83(rule, CouplerTriggered98) != 0) continue;
                DirectLocal83(rule, CouplerTriggered98, 1);
                foreach (int child in session.Entry.Rule(rule.RuleIndex)!.Children)
                    ResetDirectSimultaneousChild89(session, session.Entry.Rule(child)!);
                UpdateCouplerBreakageChildren98(session, rule);
            }
    }

    private void UpdateCouplerBreakageChildren98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)
    {
        // The original Touch callback can advance an already latched check while paused.
        if (OwnComplete83(rule) || DirectLocal83(rule, CouplerTriggered98) == 0) return;
        foreach (int index in session.Entry.Rule(rule.RuleIndex)!.Children)
        {
            if (!session.Rules.TryGetValue(DirectRuleId83(session.Id,index), out var child) || !WasComplete83(child))
            {
                StartRule(session, session.Entry.Rule(index)!);
                return;
            }
        }
        SetDirectComplete83(rule, true);
        DirectLocal83(rule, CouplerTriggered98, 0);
    }
}

#if TRAINZLAB_SURVEYOR_90S1
public sealed partial class TrainzLabWindow
{
    private void EditCouplerBreakageHud98(SurveyorAuthoring93 draft, SurveyorRule93 rule, string title,
        SvDialog96 profile, Action restore)
    {
        var page = HudOptionsPage98(title, profile, restore);
        bool original = CouplerBreakageHudRule98.Visible(rule.Instance), show = original;
        page.Ok = () =>
        {
            try
            {
                if (show != original)
                    draft.SetRuleProperty(rule.SourceKey, CouplerBreakageHudRule98.Show,
                        JsonSerializer.SerializeToElement(show ? 1 : 0));
            }
            finally { restore(); }
        };
        Describe();

        RuleText98 Option(string key, string caption, bool value)
        {
            page.Commands[key] = () =>
            {
                show = value;
                Describe();
            };
            return new(caption, new(key, caption, 0), Checked: show == value, RadioValue: value ? 1 : 0);
        }

        void Describe()
        {
            page.RuleParagraphs98 =
            [
                [new("Show warnings for coupler stress and breakage.")],
                [Option("show-hud", CouplerBreakageHudRule98.ShowCaption, true)],
                [Option("hide-hud", CouplerBreakageHudRule98.HideCaption, false)]
            ];
            ShowSurveyorDialog96(page);
        }
    }
}
#endif
