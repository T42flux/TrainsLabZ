namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    private const int AdditionalListCursor98 = 11;
    private const string ProgressiveCursor98 = "progressive-list-rule.progress";
    private const string ProgressiveMode98 = "progressive-list-rule.progress-mode";
    private const string RandomCursor98 = "random-list-rule.random-child";

    internal static AuthoredListKind98? AdditionalListKind98(string className) => className switch
    {
        "ProgressiveListRule" => AuthoredListKind98.Progressive,
        "RandomListRule" => AuthoredListKind98.Random,
        "ResetListRule" => AuthoredListKind98.Reset,
        _ => null
    };

    internal static bool HasAdditionalListSource98(CompiledSessionRuleDescriptor83 descriptor)
        => AdditionalListKind98(descriptor.ScriptClass) is { } kind &&
            descriptor.ResolvedScriptAsset == (kind switch
            {
                AuthoredListKind98.Progressive => "-18:1202:0",
                AuthoredListKind98.Random => "-18:1203:0",
                _ => "-18:1204:0"
            }) && HasDirectNativeRule98(descriptor.ScriptClass, descriptor.LibrarySha256);

    internal static bool HasAuthoredDirectSource98(CompiledSessionRuleDescriptor83 descriptor)
        => HighlandAuthoredRules98.SourceRule(descriptor) || HasAdditionalListSource98(descriptor) ||
            (descriptor.ScriptClass, descriptor.ResolvedScriptAsset) is
                ("SetCouplerMasksRule", "-18:1255:0") or
                (ObjectiveRules98.NewClass, ObjectiveRules98.NewAsset) or
                (ObjectiveRules98.ClearClass, ObjectiveRules98.ClearAsset) or
                (ObjectiveRules98.RemoveClass, ObjectiveRules98.RemoveAsset) or
                (HelperIconScaleRule98.Class, HelperIconScaleRule98.Asset) or
                (WaitCameraRule98.Class, WaitCameraRule98.Asset) or
                (CouplerBreakageCheck98.Class, CouplerBreakageCheck98.Asset) or
                (CouplerBreakageHudRule98.Class, CouplerBreakageHudRule98.Asset) or
                (DriverHudRules98.MainMenuClass, DriverHudRules98.MainMenuAsset) or
                (DriverHudRules98.IconClass, DriverHudRules98.IconAsset) or
                (WaitHudClickRule98.Class, WaitHudClickRule98.Asset) or
                (DisabledHudNotifyRule98.Class, DisabledHudNotifyRule98.Asset) or
                (NavigationRules98.DisplayClass, NavigationRules98.DisplayAsset) or
                (NavigationRules98.CheckClass, NavigationRules98.CheckAsset) or
                (NavigationRules98.ClearClass, NavigationRules98.ClearAsset) or
                (NavigationRules98.VisibilityClass, NavigationRules98.VisibilityAsset) or
                (DriverCommandRules98.CheckClass, DriverCommandRules98.CheckAsset) or
                (DriverCommandRules98.FilterClass, DriverCommandRules98.FilterAsset) or
                (WaitDriverRules98.DriverClass, WaitDriverRules98.DriverAsset) or
                (WaitWaybillRule98.Class, WaitWaybillRule98.Asset) or
                (MultiResourceRule98.Class, MultiResourceRule98.Asset) or
                (MultiplayerRule98.Class, MultiplayerRule98.Asset) or
                (LegacyHtmlRule98.VideoClass, LegacyHtmlRule98.VideoAsset) or
                (MapViewTransitionRule98.Class, MapViewTransitionRule98.Asset) or
                (DeveloperRules98.CustomClass, DeveloperRules98.CustomAsset) or
                (DeveloperRules98.InspectorClass, DeveloperRules98.InspectorAsset) or
                (PowerStationRule98.Class, PowerStationRule98.Asset) or
                (InputTableRule98.Class, InputTableRule98.Asset) or
                (TimetableRule98.Class, TimetableRule98.Asset) or
                (LoadSessionRule98.Class, LoadSessionRule98.Asset) or
                (TriggerRule98.Class, TriggerRule98.Asset) or
                (StationVisitRule98.Class, StationVisitRule98.Asset) or
                (LegacyHtmlRule98.Class, LegacyHtmlRule98.Asset) or
                (SessionModeRules98.ControlClass, SessionModeRules98.ControlAsset) or
                (SessionModeRules98.RealismClass, SessionModeRules98.RealismAsset) &&
            HasDirectNativeRule98(descriptor.ScriptClass, descriptor.LibrarySha256);

    private void InitializeAdditionalList98(CompiledSessionRuleInstance83 rule, AuthoredListKind98 kind)
    {
        var properties = DirectProperties83(rule);
        int flags = rule.StateFlags is { Count: > 0 } words ? words[0] : 1;
        DirectLocal83(rule, 3, (flags & 2) != 0 ? 1 : 0);
        DirectLocal83(rule, 4, (flags & 4) != 0 ? 1 : 0);
        if (kind != AuthoredListKind98.Reset)
        {
            string field = kind == AuthoredListKind98.Random ? RandomCursor98 : ProgressiveCursor98;
            DirectLocal83(rule, AdditionalListCursor98, checked((int)CompiledSessionProperties83.Number(properties, field)));
        }
    }

    internal void ResetNewLocalLists98(string sessionId)
    {
        if (!_sessions.TryGetValue(sessionId, out var session) || session.State != CompiledSessionState83.Registered)
            throw new InvalidDataException("A fresh local rule graph must be prepared before its initial reset.");
        // The freshly authored properties are the stock Set/GetProperties result.
        // Use each list's virtual Reset before the first unpause. Random clears
        // its chosen child here so its normal update takes the native draw.
        foreach (var descriptor in session.Entry.Rules.Where(rule => AdditionalListKind98(rule.ScriptClass) is not null))
            ResetDirectSimultaneousChild89(session, descriptor);
    }

    private void ScheduleAdditionalList98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)
    {
        if (rule.State is not (CompiledSessionRuleState83.Dormant or CompiledSessionRuleState83.Ended)
            || KnownDirectListPause89(rule) != 2)
            return;
        rule.Pc = 0;
        rule.Wait = null;
        rule.State = CompiledSessionRuleState83.Ready;
        session.ActivationOrder.Add(rule.Id);
        RulesActivated++;
    }

    private AdditionalListState98 AdditionalListStateFor98(CompiledSessionInstance83 session,
        CompiledSessionRuleInstance83 rule)
    {
        var descriptor = session.Entry.Rule(rule.RuleIndex)
            ?? throw new InvalidDataException("Authored list descriptor disappeared.");
        foreach (int index in descriptor.Children)
        {
            if (!session.Rules.ContainsKey(DirectRuleId83(session.Id, index)))
                StartDirectRule83(session, session.Entry.Rule(index)
                    ?? throw new InvalidDataException("Authored list child is absent."), dormant: true);
        }
        return new(this, session, rule, descriptor.Children);
    }

    private bool TryPauseAdditionalList98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)
    {
        if (AdditionalListKind98(rule.ClassName) is not { } kind)
            return false;
        AuthoredListRule98.Pause(kind, AdditionalListStateFor98(session, rule), paused: true);
        return true;
    }

    private sealed class AdditionalListState98(CompiledSessionRuntime83 owner, CompiledSessionInstance83 session,
        CompiledSessionRuleInstance83 rule, List<int> children) : IAuthoredListState98
    {
        public int ChildCount => children.Count;
        public int Cursor
        {
            get => checked((int)DirectLocal83(rule, AdditionalListCursor98));
            set => DirectLocal83(rule, AdditionalListCursor98, value);
        }
        public int ProgressMode => checked((int)CompiledSessionProperties83.Number(DirectProperties83(rule), ProgressiveMode98));
        public bool Paused => KnownDirectListPause89(rule) == 2;
        public bool Complete => OwnComplete83(rule);

        private CompiledSessionRuleInstance83 Child(int index) => session.Rules[DirectRuleId83(session.Id, children[index])];
        private CompiledSessionRuleDescriptor83 ChildDescriptor(int index) => session.Entry.Rule(children[index])
            ?? throw new InvalidDataException("Authored list child descriptor disappeared.");

        public void SetPaused(bool paused)
        {
            MarkDirectListPause89(rule, paused);
            rule.State = paused ? CompiledSessionRuleState83.Ended : CompiledSessionRuleState83.Waiting;
            rule.Pc = DirectChildren83;
            rule.Wait = null;
        }

        public void SetComplete() => owner.SetDirectComplete83(rule, true);

        public void ClearCompletion()
        {
            // Base Reset changes flags without posting a message to the parent.
            DirectLocal83(rule, 3, 0);
            DirectLocal83(rule, 4, 0);
        }

        public bool ChildComplete(int index) => OwnComplete83(Child(index));
        public bool ChildWasComplete(int index) => DirectLocal83(Child(index), 4) != 0;
        public void ResetChild(int index) => owner.ResetDirectSimultaneousChild89(session, ChildDescriptor(index));

        public void PauseChild(int index, bool paused)
        {
            if (!paused)
            {
                owner.StartRule(session, ChildDescriptor(index));
                return;
            }

            var child = Child(index);
            if (owner.TryPauseDirectTrigger90(session, child) || owner.TryPauseDirectStopStart89(session, child) ||
                owner.TryPauseKnownWait89(session, child))
                return;
            owner.PauseDirectOrderedChild89(session, child);
        }

        public int ChooseChild(int count) => (owner._host is CompiledSessionHostServices83 { AuthoredRandomInteger98: { } producer }
            ? producer : throw new InvalidOperationException("Random list needs the session's integer random source."))(0, count);
    }
}
