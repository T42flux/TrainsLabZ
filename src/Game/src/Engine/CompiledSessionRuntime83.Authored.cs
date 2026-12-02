using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Direct C# lifecycle for the shipped authored classes. Pc is a durable
/// phase, not a GSL instruction offset. Property accessors and browser-editor methods
/// are never accidentally selected as gameplay entry points.</summary>
public sealed partial class CompiledSessionRuntime83
{
    private readonly List<CompiledRuleEvent83> typedDeliveries83 = new();
    public long TypedEffects83 { get; private set; }
    public long TypedConditions83 { get; private set; }
    public bool UsesDirectAuthoredPrograms => _host is ICompiledAuthoredSessionHost83 { UseDirectAuthoredPrograms: true };
    private ICompiledAuthoredSessionHost83 TypedHost83 => (ICompiledAuthoredSessionHost83)_host;
    private const int DirectCondition83 = 1, DirectChildren83 = 2, DirectTime83 = 3,
        DirectCheckpoint83 = 4, DirectPenalty83 = 5, DirectUndoVariable83 = 6, DirectEffectDelay83 = 7, DirectActiveEffect83 = 8;

    public int PrepareDirectSession83(string sessionId)
    {
        ThrowIfDisposed();
        if (!UsesDirectAuthoredPrograms) throw new InvalidOperationException("Direct authored services are not bound.");
        if (!_sessions.TryGetValue(sessionId, out var session)) throw new InvalidDataException("Unknown authored session: " + sessionId);
        foreach (var descriptor in session.Entry.Rules) StartDirectRule83(session, descriptor, dormant: true);
        return session.Rules.Count;
    }

    internal static bool HasDirectNativeRule98(string className, string? librarySha256) =>
        HighlandAuthoredRules98.SourceLibrary(className, librarySha256) ||
        (NavigationRules98.Owns(className) || (className is DriverCommandRules98.CheckClass or DriverCommandRules98.FilterClass or "SetSignalExtendedRule" or "SetCouplerMasksRule" or SessionModeRules98.ControlClass or SessionModeRules98.RealismClass or ObjectiveRules98.NewClass or ObjectiveRules98.ClearClass or ObjectiveRules98.RemoveClass or HelperIconScaleRule98.Class or WaitCameraRule98.Class or CouplerBreakageHudRule98.Class or CouplerBreakageCheck98.Class or DriverHudRules98.MainMenuClass or DriverHudRules98.IconClass or WaitHudClickRule98.Class or DisabledHudNotifyRule98.Class or WaitDriverRules98.DriverClass or WaitWaybillRule98.Class or MultiResourceRule98.Class or LegacyHtmlRule98.Class or StationVisitRule98.Class or TriggerRule98.Class or LoadSessionRule98.Class or TimetableRule98.Class or InputTableRule98.Class or PowerStationRule98.Class or DeveloperRules98.CustomClass or DeveloperRules98.InspectorClass or MultiplayerRule98.Class or LegacyHtmlRule98.VideoClass or MapViewTransitionRule98.Class) ||
            AdditionalListKind98(className) is not null) &&
        CompiledAuthoredClassContracts83.TryGet(className, out var contract) &&
        contract.LibrarySha256.Equals(librarySha256, StringComparison.OrdinalIgnoreCase);

    internal bool IsCheckpointProgram83(string programKey, string programSha256, string className, int pc)
    {
        if (UsesDirectAuthoredPrograms)
        {
            if (!CompiledAuthoredClassContracts83.TryGet(className, out _) || pc < 0 || pc > DirectActiveEffect83 ||
                pc == DirectActiveEffect83 && className is not ("TrainControl" or CouplerBreakageHudRule98.Class or CouplerBreakageCheck98.Class or
                    NavigationRules98.DisplayClass or NavigationRules98.CheckClass or DriverCommandRules98.CheckClass or
                    DriverCommandRules98.FilterClass or LegacyHtmlRule98.Class or TimetableRule98.Class or PowerStationRule98.Class or DeveloperRules98.InspectorClass or MultiplayerRule98.Class or LegacyHtmlRule98.VideoClass)) return false;
            if (Catalog.ProgramMap.TryGetValue(programKey, out var typedProgram))
                return typedProgram.ScriptClass == className && typedProgram.ContentSha256.Equals(programSha256, StringComparison.OrdinalIgnoreCase);
            return programKey == "typed-native:" + className && HasDirectNativeRule98(className, programSha256);
        }
        return Catalog.ProgramMap.TryGetValue(programKey, out var program)
            && program.ScriptClass == className && program.ContentSha256.Equals(programSha256, StringComparison.OrdinalIgnoreCase)
            && pc >= 0 && pc <= program.InstructionCount;
    }

    private static string DirectRuleId83(string session, int index) => "session:" + session + ":rule:" + index.ToString(CultureInfo.InvariantCulture);
    private static double DirectLocal83(CompiledSessionRuleInstance83 rule, int slot)
        => rule.TryGetLocal(slot) is { } value ? Convert.ToDouble(LocalValue(value) ?? 0, CultureInfo.InvariantCulture) : 0;
    private static void DirectLocal83(CompiledSessionRuleInstance83 rule, int slot, double value)
        => rule.SetLocal(slot, new SnapshotLocal83 { Kind = SnapshotLocal83.KindFloat, FloatValue = value });
    private static bool OwnComplete83(CompiledSessionRuleInstance83 rule) => DirectLocal83(rule, 3) != 0;
    // Original ScenarioBehavior state bits2/4 distinguish current completion
    // from WasComplete. A falling condition clears only current completion;
    // Reset/restarting an instance clears the historical bit with its locals.
    private static bool WasComplete83(CompiledSessionRuleInstance83 rule)=>OwnComplete83(rule)||DirectLocal83(rule,4)!=0;
    private void SetDirectComplete83(CompiledSessionRuleInstance83 rule,bool value)
    {
        bool beforeCurrent=OwnComplete83(rule),beforeHistory=DirectLocal83(rule,4)!=0;
        DirectLocal83(rule,3,value?1:0);
        if(value)DirectLocal83(rule,4,1);
        if(beforeCurrent!=value||value&&!beforeHistory)PostDirectParentTouch89(rule);
    }

    private void StartDirectRule83(CompiledSessionInstance83 session, CompiledSessionRuleDescriptor83 descriptor, bool dormant = false)
    {
        if (!CompiledAuthoredClassContracts83.TryGet(descriptor.ScriptClass, out var contract))
            throw new InvalidDataException("No compiled source-class contract: " + descriptor.ScriptClass);
        var listKind = AdditionalListKind98(descriptor.ScriptClass);
        if (listKind is not null && !HasAdditionalListSource98(descriptor))
            throw new InvalidDataException("Authored list source identity differs.");
        string id = descriptor.InstanceId(session.Id);
        if (session.Rules.TryGetValue(id, out var existing))
        {
            if (!dormant && (descriptor.ScriptClass is SessionModeRules98.ControlClass or SessionModeRules98.RealismClass or ObjectiveRules98.NewClass or ObjectiveRules98.ClearClass or ObjectiveRules98.RemoveClass or HelperIconScaleRule98.Class or DriverHudRules98.MainMenuClass or DriverHudRules98.IconClass or LegacyHtmlRule98.Class or LegacyHtmlRule98.VideoClass or LoadSessionRule98.Class or MapViewTransitionRule98.Class) &&
                OwnComplete83(existing)) return;
            if (!dormant && listKind is not null)
            {
                ScheduleAdditionalList98(session, existing);
                return;
            }
            if (existing.State == CompiledSessionRuleState83.Dormant && !dormant)
            { ResetLegacyTriggerChildren98(session,descriptor); MarkDirectWaitPause89(existing,false); MarkDirectListPause89(existing,false); MarkCouplerPaused98(existing,false); existing.State = CompiledSessionRuleState83.Ready; session.ActivationOrder.Add(id); RulesActivated++; ResetCouplerCheckForActivation98(session,existing); BeginDirectCondition83(session,existing); return; }
            if(!dormant&&ResumeCouplerBreakageRule98(session,existing))return;
            if(!dormant&&TryUnpauseDirectTrigger90(session,existing))return;
            if(!dormant&&TryUnpauseDirectStopStart89(session,existing))return;
            if(!dormant&&TryUnpauseKnownWait89(session,existing))return;
            if(!dormant&&existing.State==CompiledSessionRuleState83.Ended&&TryResumeKnownList89(session,existing))return;
            if (existing.State is not (CompiledSessionRuleState83.Ended or CompiledSessionRuleState83.Refused)) return;
        }
        bool highlandSource = HighlandAuthoredRules98.SourceRule(descriptor);
        if (HighlandAuthoredRules98.SourceLibrary(descriptor.ScriptClass, descriptor.LibrarySha256) &&
            (!highlandSource || descriptor.ProgramKey is not null || descriptor.ProgramSha256 is not null))
            throw new InvalidDataException("The original Highland rule requires its exact typed source binding.");
        if (descriptor.ScriptClass == InputTableRule98.Class &&
            ClassicTypedRuleProvider98.RequiredFor(descriptor) &&
            (descriptor.ProgramKey is not { } providerKey || !Catalog.ProgramMap.TryGetValue(providerKey, out var provider) ||
             provider.TypedProvider is not { } typedSource || !typedSource.Matches(provider) || !typedSource.Binds(provider, descriptor)))
            throw new InvalidDataException("InputTable requires its exact verified source provider.");
        if (descriptor.ProgramKey is null && !HasDirectNativeRule98(descriptor.ScriptClass, descriptor.LibrarySha256))
            throw new InvalidDataException("No compiled authored program for " + descriptor.ScriptClass + ": " + descriptor.Refusal);
        var rule = new CompiledSessionRuleInstance83
        {
            Id = id, RuleIndex = descriptor.RuleIndex, NativeManagerIndex = descriptor.NativeManagerIndex ?? -1,
            ClassName = descriptor.ScriptClass, ProgramKey = descriptor.ProgramKey ?? "typed-native:"+descriptor.ScriptClass,
            ProgramSha256 = highlandSource ? descriptor.LibrarySha256! : descriptor.ProgramSha256 ?? contract.LibrarySha256,
            Method = contract.ActivationMethod,
            State = dormant ? CompiledSessionRuleState83.Dormant : CompiledSessionRuleState83.Ready, Pc = 0, StateFlags = descriptor.StateFlags,
            PropertiesJson = JsonSerializer.Serialize(descriptor.Properties ?? new Dictionary<string, JsonElement>()),
            ParentId = descriptor.Parent is { } parent ? DirectRuleId83(session.Id, parent) : null,
            Children = descriptor.Children.Select(child => DirectRuleId83(session.Id, child)).ToList(),
            ClockSeconds = _host.ClockSeconds,
            Owner = new SnapshotContinuationOwner83 { RuleIndex = descriptor.RuleIndex, ClassName = descriptor.ScriptClass },
        };
        MarkCouplerPaused98(rule,dormant);
        MarkDirectWaitPause89(rule,dormant);
        MarkDirectListPause89(rule,dormant || listKind is not null);
        if (listKind is { } additional)
            InitializeAdditionalList98(rule, additional);
        session.Rules[id] = rule; _rulesById[id] = rule;
        if (!dormant)
        {
            session.ActivationOrder.Add(id);
            RulesActivated++;
            ResetCouplerCheckForActivation98(session,rule);
            BeginDirectCondition83(session,rule);
        }
    }

    private static JsonElement DirectProperties83(CompiledSessionRuleInstance83 rule)
    {
        if (rule.DirectPropertiesCache83 is { } cached) return cached;
        using var document = JsonDocument.Parse(rule.PropertiesJson ?? "{}");
        JsonElement properties = document.RootElement.Clone();
        rule.DirectPropertiesCache83 = properties;
        return properties;
    }

    private void StepDirectRule83(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule, double clock)
    {
        if (rule.State is CompiledSessionRuleState83.Ended or CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused or CompiledSessionRuleState83.Dormant) return;
        try
        {
            rule.ClockSeconds = clock; rule.Steps++; Steps++; session.Steps++;
            JsonElement properties = DirectProperties83(rule);
            if (AdditionalListKind98(rule.ClassName) is { } additional)
            {
                if (rule.Pc == 0)
                    AuthoredListRule98.Pause(additional, AdditionalListStateFor98(session, rule), paused: false);
                return;
            }
            if (rule.ClassName == CouplerBreakageCheck98.Class)
            {
                rule.State = CompiledSessionRuleState83.Waiting;
                rule.Pc = DirectActiveEffect83;
                return;
            }

            if (rule.ClassName == DriverCommandRules98.CheckClass)
            {
                StepCommandCheck98(session, rule, properties, clock);
                return;
            }
            if (rule.ClassName == DriverCommandRules98.FilterClass && rule.Pc == DirectActiveEffect83)
            {
                ApplyDirectEffect83(session, rule, properties, clock);
                return;
            }
            if (rule.ClassName is InputTableRule98.Class or DeveloperRules98.CustomClass)
            {
                rule.State = CompiledSessionRuleState83.Waiting;
                return;
            }
            if (rule.ClassName == StationVisitRule98.Class)
            {
                StepStationVisit98(session, rule);
                return;
            }
            if (rule.ClassName == TriggerRule98.Class)
            {
                StepLegacyTrigger98(session,rule,properties);
                return;
            }
            if(OwnsDirectTrigger90(session,rule))return;
            if(OwnsDirectStopStart89(session,rule))return;
            if(StepKnownWaitBoundary89(session,rule,clock))return;
            if(IsDriverPacketWait98(rule.ClassName) && StepCameraWaitBoundary98(session,rule,properties,clock))return;
            if(rule.ClassName=="SetCameraRule"&&rule.Pc!=DirectChildren83)
            {StepDirectCameraRule89(session,rule,properties,clock);return;}
            if (rule.Pc == DirectChildren83)
            {
                if(rule.ClassName=="Wait"&&DirectLocal83(rule,7)!=0)return;
                if(AwaitDirectTouchCallback89(session,rule,properties))return;
                AdvanceDirectChildren83(session, rule, properties); return;
            }

            if (rule.Pc == DirectActiveEffect83 && rule.ClassName == NavigationRules98.DisplayClass &&
                EvaluateDirectCondition83(session, rule, properties))
            {
                SetDirectComplete83(rule, true);
                BeginDirectChildren83(session, rule, properties);
                return;
            }
            if(rule.Pc==DirectActiveEffect83)return;
            if(rule.Pc==DirectEffectDelay83)
            {
                if(rule.Wait?.DueClockSeconds is not{}due||clock<due)return;
                rule.Wait=null;Wakes++;WaitRetirements++;rule.State=CompiledSessionRuleState83.Ready;
                ApplyDirectEffect83(session,rule,properties,clock);return;
            }
            if (rule.Pc == DirectUndoVariable83) return; // Source Pause(true) performs the inverse once when its parent stops.
            if (rule.Pc == DirectTime83)
            {
                if (rule.Wait?.DueClockSeconds is not { } due || clock < due) return;
                rule.Wait = null; Wakes++; WaitRetirements++; rule.State = CompiledSessionRuleState83.Ready;
                BeginDirectChildren83(session, rule, properties); return;
            }
            if (rule.Pc == DirectCheckpoint83)
            {
                if (rule.Wait?.CheckpointId is not { } checkpoint) throw new InvalidDataException("Missing authored checkpoint identity.");
                string? result = _host.SessionCheckpointState(checkpoint);
                if (result is null or "waiting" or "active") return;
                if (result is "failed" or "failure") throw new InvalidDataException("Authored effect failed: " + checkpoint);
                rule.Wait = null; Wakes++; WaitRetirements++; rule.State = CompiledSessionRuleState83.Ready;
                BeginDirectChildren83(session, rule, properties); return;
            }
            if (rule.Pc == DirectPenalty83)
            {
                if (rule.Wait?.DueClockSeconds is { } due && clock < due) return;
                ModifyDirectVariable83(session, properties, "penaltyrule", false);
                int authoredInterval = checked((int)CompiledSessionProperties83.Number(properties, "penaltyrule.modifiertime", 1));
                int interval = Math.Max(1, authoredInterval);
                SetDirectTime83(rule, clock, interval, DirectPenalty83); return;
            }
            if (rule.Pc == DirectCondition83)
            {
                if(!EvaluateDirectCondition83(session,rule,properties))
                {
                    // Older snapshots can retain the previously incorrect wait
                    // phase for a one-shot false branch. Execute its actual
                    // source completion instead of stranding that saved phase.
                    if(rule.ClassName=="VariableCheckRule"&&!CompiledSessionProperties83.Flag(properties,"variablecheckrule.m_pollingbehavior"))
                    {SetDirectComplete83(rule,true);FinishDirectRule83(session,rule);}
                    return;
                }
                Wakes++; WaitRetirements++; rule.Wait = null;
                rule.State = CompiledSessionRuleState83.Ready; BeginDirectChildren83(session, rule, properties); return;
            }

            if (HasStandardListHandler89(rule.ClassName))
            {
                BeginDirectListActivation89(session,rule,properties);return;
            }
            if (HasWaitHandler89(rule.ClassName))
            {
                if(TryBeginNativeWaitTime89(session,rule,properties,clock))return;
                if(KnownDirectWaitPause89(rule)!=0){DirectLocal83(rule,7,1);DirectWaitAwaitsTouch89(rule,false);}
                BeginDirectWait89(rule,properties,clock); return;
            }
            if (rule.ClassName == "ModifyScoreRule")
            {
                ModifyDirectVariable83(session, properties, "modifyscorerule", true);
                if (CompiledSessionProperties83.Flag(properties, "modifyscorerule.undoaction"))
                {
                    rule.Pc = DirectUndoVariable83; rule.State = CompiledSessionRuleState83.Waiting;
                    DirectLocal83(rule, 2, 1); return;
                }
                SetDirectComplete83(rule,true); BeginDirectChildren83(session, rule, properties); return;
            }
            if (rule.ClassName == "PenaltyRule")
            { rule.Pc = DirectPenalty83; rule.State = CompiledSessionRuleState83.Waiting; return; }
            if (IsDirectCondition83(rule.ClassName))
            {
                // VariableCheckRule.m_pollingBehavior is inherited field16.
                // The original defaults to false: ExecuteRule evaluates once,
                // pauses children and SetComplete(true) on a false result.
                if(rule.ClassName=="VariableCheckRule"&&!CompiledSessionProperties83.Flag(properties,"variablecheckrule.m_pollingbehavior"))
                {
                    if(EvaluateDirectCondition83(session,rule,properties))BeginDirectChildren83(session,rule,properties);
                    else{SetDirectComplete83(rule,true);FinishDirectRule83(session,rule);}
                    return;
                }
                // Original ConsistCheck terminates an unconfigured filter
                // without ever unpausing its children.
                if(rule.ClassName=="ConsistCheckRule"&&CompiledSessionProperties83.Find(properties,"traindef/")is{}definition&&
                    !SourceAuthoredTrainFilter83.Parse(definition,"traindef/").Filter)
                {FinishDirectRule83(session,rule);return;}
                rule.Pc = DirectCondition83; rule.State = CompiledSessionRuleState83.Waiting;
                rule.Wait = new(CompiledSessionWaitKind83.Checkpoint, rule.Id + ":condition", clock, null, ++Waits,
                    CheckpointId: rule.ClassName);
                return;
            }
            if(rule.ClassName=="DriverScheduleRule"){SetDirectTime83(rule,clock,.5,DirectEffectDelay83);return;}
            // The exact Highland Time and Rate source also completes before its setters.
            if (rule.ClassName == SessionModeRules98.RealismClass ||
                (rule.ClassName == HighlandAuthoredRules98.TimeClass && rule.ProgramSha256 == HighlandAuthoredRules98.TimeSha))
                SetDirectComplete83(rule, true);
            ApplyDirectEffect83(session, rule, properties, clock);
        }
        catch (Exception error) when (error is not OutOfMemoryException and not StackOverflowException)
        { FaultRule(session, rule, "M5-AUTHORED-EFFECT", error.Message); }
    }

    internal static bool HasWaitHandler89(string className) => className == "Wait";

    internal static bool IsDirectCondition83(string className) => className is
        "SPADCheck" or "WaitDerailmentRule" or "WaitTrainStopStart" or "MultiJunctionAlignCheck"
        or "VariableCheckRule" or "WaitHTMLPagesRule" or "ConsistCheckRule" or "TriggerCheckRule"
        or "ResourceCheckRule" or "WaitMinimapScreen" or "SpeedingCheck" or "TimeCheck" or WaitCameraRule98.Class or WaitHudClickRule98.Class or DisabledHudNotifyRule98.Class or WaitDriverRules98.DriverClass or WaitWaybillRule98.Class or MultiResourceRule98.Class;

    private CompiledSessionConditionRequest83 DirectConditionRequest83(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule,JsonElement properties)
    {
        CompiledAuthoredClassContracts83.TryGet(rule.ClassName,out var contract);
        ulong sequence=ulong.TryParse(rule.TryGetLocal(20)?.StringValue,out var value)?value:0;
        long serial=long.TryParse(rule.TryGetLocal(21)?.StringValue,out var number)?number:0;
        return new(session.Id,rule.RuleIndex,rule.ClassName,contract.ConditionMethod??contract.ActivationMethod,properties,typedDeliveries83,sequence,serial);
    }
    private void BeginDirectCondition83(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule)
    {
        if(!IsDirectCondition83(rule.ClassName) && rule.ClassName != StationVisitRule98.Class)return;
        ulong sequence=LastDeliveredSequence;
        rule.SetLocal(20,new(){Kind=SnapshotLocal83.KindString,StringValue=sequence.ToString(CultureInfo.InvariantCulture)});
        rule.SetLocal(21,new(){Kind=SnapshotLocal83.KindString,StringValue=RulesActivated.ToString(CultureInfo.InvariantCulture)});
        if(_host is CompiledSessionHostServices83 services)services.AuthoredConditionBegin?.Invoke(DirectConditionRequest83(session,rule,DirectProperties83(rule)));
    }
    private void EndDirectConditionCycle83(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule,JsonElement properties)
    {if(_host is CompiledSessionHostServices83 services)services.AuthoredConditionCycleEnded?.Invoke(DirectConditionRequest83(session,rule,properties));}

    private bool EvaluateDirectCondition83(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule, JsonElement properties)
    {
        TypedConditions83++;
        if (rule.ClassName == "VariableCheckRule")
        {
            string name = CompiledSessionProperties83.Text(properties, "variablecheckrule.checkvariable");
            double amount = CompiledSessionProperties83.Number(properties, "variablecheckrule.checkamount");
            bool polling=CompiledSessionProperties83.Flag(properties,"variablecheckrule.m_pollingbehavior");
            // ConditionalScenarioBehavior.ThreadPollCondition sleeps exactly
            // one source second between samples. Durable typed locals5/6
            // retain its next sample and prior result through an ordinary save.
            if(polling&&rule.ClockSeconds<DirectLocal83(rule,5))return DirectLocal83(rule,6)!=0;
            bool result=CompareAuthoredVariable98(session,name,
                (int)CompiledSessionProperties83.Number(properties,"variablecheckrule.checkaction"),amount);
            if(polling){DirectLocal83(rule,5,rule.ClockSeconds+1);DirectLocal83(rule,6,result?1:0);}
            return result;
        }
        if (rule.ClassName == "TimeCheck")
        {
            return SourceAuthoredTimeCheck89.Evaluate(TypedHost83.AuthoredTimeOfDaySeconds,
                CompiledSessionProperties83.Text(properties,"time"));
        }
        var request=DirectConditionRequest83(session,rule,properties);
        return TypedHost83.EvaluateAuthoredCondition(request)
            ?? throw new InvalidDataException("No authoritative condition owner: " + rule.ClassName);
    }

    internal static CompiledSessionEffectKind83? DirectEffectKind83(string className) => className switch
    {
            "DriverSetupRule" or "DriverScheduleRule" or TimetableRule98.Class => CompiledSessionEffectKind83.Drivers,
            "DriverCommandRule" or DriverCommandRules98.FilterClass => CompiledSessionEffectKind83.Commands,
            "QuickDrive" or "StartupOptions" => CompiledSessionEffectKind83.QuickDrive,
            "DisplayCustomHUD" or "CabControlsHUD" or "ShowHideHUDPanel" or DriverHudRules98.MainMenuClass or DriverHudRules98.IconClass => CompiledSessionEffectKind83.Hud,
            DeveloperRules98.InspectorClass or LegacyHtmlRule98.Class or LegacyHtmlRule98.VideoClass or "MessagePopupRule" or "DisplayHTMLPages" or "SetHTMLPagesRule" or "tlhdRule" => CompiledSessionEffectKind83.Browser,
            "SetCameraRule" => CompiledSessionEffectKind83.Camera,
            "Fade" => CompiledSessionEffectKind83.Fade,
            "PlayWaveRule" => CompiledSessionEffectKind83.Sound,
            "SetJunctionsRule" => CompiledSessionEffectKind83.Junctions,
            "SetSignalExtendedRule" => CompiledSessionEffectKind83.Signals,
            "TrainControl" => CompiledSessionEffectKind83.TrainControl,
            "VehiclePhysicsRule" or "SetCouplerMasksRule" or CouplerBreakageHudRule98.Class => CompiledSessionEffectKind83.Physics,
            "MinimapOptions" or "ShowHideMinimap" or MapViewTransitionRule98.Class => CompiledSessionEffectKind83.Map,
            "FlashHUDIcon" or "FlashHUDPanelRule" => CompiledSessionEffectKind83.Flash,
            "EndScenario" or LoadSessionRule98.Class => CompiledSessionEffectKind83.EndSession,
            "TutorialComplete" => CompiledSessionEffectKind83.TutorialProgress,
            "TimeRateRule" => CompiledSessionEffectKind83.TimeRate,
            ObjectiveRules98.NewClass or ObjectiveRules98.RemoveClass or ObjectiveRules98.ClearClass => CompiledSessionEffectKind83.Objectives,
            NavigationRules98.DisplayClass or NavigationRules98.CheckClass or NavigationRules98.ClearClass or
                NavigationRules98.VisibilityClass => CompiledSessionEffectKind83.Navigation,
            "WeatherRule" => CompiledSessionEffectKind83.Weather,
            SessionModeRules98.RealismClass or SessionModeRules98.ControlClass or HelperIconScaleRule98.Class => CompiledSessionEffectKind83.WorldMode,
            "ShowVariableRule" => CompiledSessionEffectKind83.Variable,
            "CleanUpDerailedTrains" => CompiledSessionEffectKind83.Cleanup,
            "ConsistDataHandler" or PowerStationRule98.Class or MultiplayerRule98.Class => CompiledSessionEffectKind83.ConsistData,
        _ => null,
    };

    private void ApplyDirectEffect83(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule, JsonElement properties, double clock)
    {
        var kind = DirectEffectKind83(rule.ClassName)
            ?? throw new InvalidDataException("No direct authored class handler: " + rule.ClassName);
        var result = TypedHost83.ApplyAuthoredEffect(new(session.Id, rule.RuleIndex, rule.ClassName, rule.Method, properties, kind)
            { SourceProgramSha25698 = rule.ProgramSha256 });
        if (!result.Applied) throw new InvalidDataException(result.Error ?? "Effect owner refused " + rule.ClassName);
        if (!double.IsFinite(result.WaitSeconds) || result.WaitSeconds < 0) throw new InvalidDataException("Invalid authored effect wait duration.");
        TypedEffects83++;
        if(result.RemainsActive)
        {
            if(rule.ClassName is not ("TrainControl" or CouplerBreakageHudRule98.Class or NavigationRules98.DisplayClass or NavigationRules98.CheckClass or DriverCommandRules98.FilterClass or LegacyHtmlRule98.Class or TimetableRule98.Class or PowerStationRule98.Class or DeveloperRules98.InspectorClass or MultiplayerRule98.Class or LegacyHtmlRule98.VideoClass))throw new InvalidDataException("Unsupported active authored effect.");
            rule.Pc=DirectActiveEffect83;
            rule.State=CompiledSessionRuleState83.Waiting;
            return;
        }
        if (result.AwaitCheckpoint is { Length: > 0 } checkpoint)
        {
            rule.Pc = DirectCheckpoint83; rule.State = CompiledSessionRuleState83.Waiting;
            rule.Wait = new(CompiledSessionWaitKind83.Checkpoint, rule.Id + ":effect", clock, null, ++Waits, CheckpointId: checkpoint); return;
        }
        if (result.WaitSeconds > 0) { SetDirectTime83(rule, clock, result.WaitSeconds, DirectTime83); return; }
        if (NavigationRules98.Owns(rule.ClassName)) SetDirectComplete83(rule, true);
        BeginDirectChildren83(session, rule, properties);
    }

    private void SetDirectTime83(CompiledSessionRuleInstance83 rule, double clock, double duration, int phase)
    {
        rule.Pc = phase; rule.State = CompiledSessionRuleState83.Waiting;
        rule.Wait = new(CompiledSessionWaitKind83.Time, rule.Id + ":time", clock, clock + duration, ++Waits);
    }

    private void BeginDirectChildren83(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule, JsonElement properties)
    {
        if(IsDirectCondition83(rule.ClassName)&&_host is CompiledSessionHostServices83 services)
            services.AuthoredConditionConsumed?.Invoke(DirectConditionRequest83(session,rule,properties));
        rule.Pc = DirectChildren83; rule.State = CompiledSessionRuleState83.Waiting;
        var descriptor = session.Entry.Rule(rule.RuleIndex) ?? throw new InvalidDataException("Authored rule descriptor disappeared.");
        if (IsDriverPacketWait98(rule.ClassName))
        {
            if (rule.ClassName != WaitCameraRule98.Class)
                DirectLocal83(rule, DriverPacketWake98, 0);
            DirectLocal83(rule, CameraPollDue98, rule.ClockSeconds + 1);
            if (descriptor.Children.Count==0)
                SetDirectComplete83(rule,true);
            else if (rule.ClassName is WaitDriverRules98.DriverClass or WaitWaybillRule98.Class)
                foreach (int index in descriptor.Children) StartRule(session, session.Entry.Rule(index)!);
            else StartRule(session,session.Entry.Rule(descriptor.Children[0])!);
            return;
        }
        if (IsTrafficViolationMonitor98(rule.ClassName))
        {
            // Both original event handlers reset the child history before UpdateChildren.
            foreach (int index in descriptor.Children)
                ResetDirectSimultaneousChild89(session, session.Entry.Rule(index)!);
            DirectLocal83(rule, 0, -1);
            AdvanceTrafficViolationChildren98(session, rule, descriptor, properties);
            return;
        }
        if (descriptor.Children.Count == 0)
        {
            SetDirectComplete83(rule,true);
            if (!DirectRecurringCondition83(rule.ClassName, properties)) FinishDirectRule83(session, rule);
            return;
        }
        if (rule.ClassName is "OrderedListRule" or "Wait")
        {
            DirectLocal83(rule, 0, 0);
            StartRule(session, session.Entry.Rule(descriptor.Children[0])!);
        }
        else foreach (int child in descriptor.Children) StartRule(session, session.Entry.Rule(child)!);
    }

    private void AdvanceDirectChildren83(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule, JsonElement properties)
    {
        var descriptor = session.Entry.Rule(rule.RuleIndex) ?? throw new InvalidDataException("Authored rule descriptor disappeared.");
        if (IsTrafficViolationMonitor98(rule.ClassName))
        {
            if (rule.ClassName == "SpeedingCheck" && !EvaluateDirectCondition83(session, rule, properties))
            {
                RetireDirectChildren83(session, descriptor);
                WaitForTrafficViolation98(rule);
            }
            else AdvanceTrafficViolationChildren98(session, rule, descriptor, properties);
            return;
        }
        bool recurring = DirectRecurringCondition83(rule.ClassName, properties);
        // ConditionalScenarioBehavior.ThreadPollCondition rechecks ConsistCheck
        // every source second while children run. On a falling condition it
        // pauses them; reversible score children must undo at this boundary.
        bool level=rule.ClassName=="ConsistCheckRule"||
            rule.ClassName=="VariableCheckRule"&&CompiledSessionProperties83.Flag(properties,"variablecheckrule.m_pollingbehavior")||
            rule.ClassName=="TriggerCheckRule"&&
            CompiledSessionProperties83.Find(properties,"triggerslist/")is{}triggerOptions&&!CompiledSessionProperties83.Flag(triggerOptions,"childrulestop");
        if (level && !EvaluateDirectCondition83(session, rule, properties))
        {
            RetireDirectChildren83(session, descriptor); SetDirectComplete83(rule,false);
            if(rule.ClassName=="TriggerCheckRule"&&!recurring)
            {SetDirectComplete83(rule,true);FinishDirectRule83(session,rule);return;}
            rule.Pc = DirectCondition83; rule.State = CompiledSessionRuleState83.Waiting;
            rule.Wait = new(CompiledSessionWaitKind83.Checkpoint, rule.Id + ":condition", rule.ClockSeconds,
                null, ++Waits, CheckpointId: rule.ClassName);
            return;
        }
        var children = descriptor.Children.Select(index => session.Rules.GetValueOrDefault(DirectRuleId83(session.Id, index))).ToArray();
        if (rule.ClassName is "OrderedListRule" or "Wait")
        {
            int cursor = checked((int)DirectLocal83(rule, 0));
            if(cursor<children.Length)
            {
                if(children[cursor] is not{}current||!WasComplete83(current))return;
                // UpdateChildren pauses each previously completed child before
                // unpausing the next. Pause retains its completion history.
                PauseDirectOrderedChild89(session,current);
            }
            cursor++; DirectLocal83(rule, 0, cursor);
            if (cursor < children.Length) { StartRule(session, session.Entry.Rule(descriptor.Children[cursor])!); return; }
            if(rule.ClassName=="Wait")
            {SetDirectComplete83(rule,true);FinishDirectRule83(session,rule);return;}
            int repeats = checked((int)CompiledSessionProperties83.Number(properties, "ordered-list-rule.repeats", 1));
            if(RestartDirectOrderedCycle89(session,rule,properties,descriptor,repeats))return;
        }
        else if (rule.ClassName == "SimultaneousListRule")
        {
            int mode = checked((int)CompiledSessionProperties83.Number(properties, "simultaneous-list-rule.simultaneous-mode"));
            if(!DirectSimultaneousComplete89(mode,children))return;
            SetDirectComplete83(rule,true);
            foreach(int child in descriptor.Children)ResetDirectSimultaneousChild89(session,session.Entry.Rule(child)!);
            FinishDirectRule83(session,rule);return;
        }
        else if(!children.All(child=>child is not null&&WasComplete83(child)))return;
        // ConditionalScenarioBehavior.UpdateChildren sets completion as soon as
        // its children have completed, even when its source observer remains live.
        SetDirectComplete83(rule,true);
        if(IsDriverPacketWait98(rule.ClassName))return;
        if(recurring)
        {
            if(rule.ClassName is "WaitTrainStopStart" or "WaitDerailmentRule" or "WaitHTMLPagesRule" or "MultiJunctionAlignCheck" or "ConsistCheckRule" or "ResourceCheckRule" or MultiResourceRule98.Class)
            {
                EndDirectConditionCycle83(session,rule,properties);RetireDirectChildren83(session,descriptor);
                rule.Pc=DirectCondition83;rule.State=CompiledSessionRuleState83.Waiting;
                rule.Wait=new(CompiledSessionWaitKind83.Checkpoint,rule.Id+":condition",rule.ClockSeconds,null,++Waits,CheckpointId:rule.ClassName);
            }
            return;
        }
        SetDirectComplete83(rule,true); FinishDirectRule83(session, rule);
    }

    private static bool IsTrafficViolationMonitor98(string className) => className is "SpeedingCheck" or "SPADCheck";

    private void AdvanceTrafficViolationChildren98(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule,
        CompiledSessionRuleDescriptor83 descriptor, JsonElement properties)
    {
        // Original UpdateChildren returns on Complete and unpauses only the
        // first child with no completion history. The completed prefix keeps its state.
        if (OwnComplete83(rule)) return;
        foreach (int index in descriptor.Children)
        {
            session.Rules.TryGetValue(DirectRuleId83(session.Id, index), out var child);
            if (child is not null && WasComplete83(child)) continue;
            if (child is null || DirectLocal83(rule, 0) != index)
            {
                DirectLocal83(rule, 0, index);
                StartRule(session, session.Entry.Rule(index)!);
            }
            return;
        }
        SetDirectComplete83(rule, true);
        EndDirectConditionCycle83(session, rule, properties);
        WaitForTrafficViolation98(rule);
    }

    private void WaitForTrafficViolation98(CompiledSessionRuleInstance83 rule)
    {
        rule.Pc = DirectCondition83;
        rule.State = CompiledSessionRuleState83.Waiting;
        rule.Wait = new(CompiledSessionWaitKind83.Checkpoint, rule.Id + ":condition", rule.ClockSeconds,
            null, ++Waits, CheckpointId: rule.ClassName);
    }

    private static bool DirectRecurringCondition83(string className, JsonElement properties)
    {
        if (IsDriverPacketWait98(className)) return !DriverPacketWaitOnce98(className,properties);
        if (className is "SpeedingCheck" or "SPADCheck" or MultiResourceRule98.Class or StationVisitRule98.Class) return true;
        // A polling VariableCheck keeps its source thread after children
        // complete, then pauses/rearms those children on actual fall/rise.
        if(className=="VariableCheckRule")return CompiledSessionProperties83.Flag(properties,"variablecheckrule.m_pollingbehavior");
        if(className=="WaitDerailmentRule")return !CompiledSessionProperties83.Flag(properties,"genericboolhandler.boolvalue",true);
        if (className == "TriggerCheckRule" && CompiledSessionProperties83.Find(properties, "triggerslist/") is { } triggers)
            return !CompiledSessionProperties83.Flag(triggers, "runonlyonce", true);
        if (className is "WaitTrainStopStart" or "WaitDerailmentRule" or "MultiJunctionAlignCheck" or "WaitHTMLPagesRule" or "ConsistCheckRule" or "ResourceCheckRule" or "WaitMinimapScreen")
            return CompiledSessionProperties83.Find(properties, "runonce/") is { } once
                && !CompiledSessionProperties83.Flag(once, "genericboolhandler.boolvalue", true);
        return false;
    }

    private void RetireDirectChildren83(CompiledSessionInstance83 session, CompiledSessionRuleDescriptor83 descriptor)
    {
        foreach (int index in descriptor.Children)
        {
            if(session.Rules.TryGetValue(DirectRuleId83(session.Id,index),out var couplerChild)&&PauseCouplerBreakageRule98(session,couplerChild))continue;
            if(session.Rules.TryGetValue(DirectRuleId83(session.Id,index),out var legacyTrigger)&&TryPauseLegacyTrigger98(session,legacyTrigger))continue;
            if(session.Rules.TryGetValue(DirectRuleId83(session.Id,index),out var triggerChild)&&TryPauseDirectTrigger90(session,triggerChild))continue;
            if(session.Rules.TryGetValue(DirectRuleId83(session.Id,index),out var stopChild)&&TryPauseDirectStopStart89(session,stopChild))continue;
            if(session.Rules.TryGetValue(DirectRuleId83(session.Id,index),out var waitChild)&&TryPauseKnownWait89(session,waitChild))continue;
            if(session.Rules.TryGetValue(DirectRuleId83(session.Id,index),out var listChild)&&TryPauseAdditionalList98(session,listChild))continue;
            if(AlreadyPausedDirectList89(session,index))continue;
            if (session.Entry.Rule(index) is { } child) RetireDirectChildren83(session, child);
            if (session.Rules.TryGetValue(DirectRuleId83(session.Id, index), out var instance))
            {
                if (instance.Pc == DirectUndoVariable83 && DirectLocal83(instance, 2) != 0)
                {
                    ModifyDirectVariable83(session, DirectProperties83(instance), "modifyscorerule", true, undo: true);
                    DirectLocal83(instance, 2, 0);
                }
                if(_host is CompiledSessionHostServices83 services)services.AuthoredRuleRetired?.Invoke(session.Id,index,instance.ClassName);
                instance.Wait = null; instance.State = CompiledSessionRuleState83.Ended;
            }
        }
    }

    internal void ResetGeneratedJunctionChildren83(string sessionId,int ruleIndex)
    {
        if(!Sessions.TryGetValue(sessionId,out var session)||session.Entry.Rule(ruleIndex)is not{}descriptor||descriptor.ScriptClass!="MultiJunctionAlignCheck")
            throw new InvalidDataException("Generated junction reset has no current source rule.");
        RetireDirectChildren83(session,descriptor);
    }

    private void FinishDirectRule83(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)
    {
        if (rule.State == CompiledSessionRuleState83.Ended) return;
        MarkDirectListPause89(rule,false);
        rule.State = CompiledSessionRuleState83.Ended; rule.Wait = null; RulesEnded++;
        if (rule.ClassName == "EndScenario")
        {
            session.TerminalResults.Add(rule.ClassName); session.Result = CompiledSessionResult83.Success;
            session.State = CompiledSessionState83.Complete;
            _host.Log("compiled-session:terminal " + session.Id + " " + rule.ClassName);
        }
    }

    private static double DirectVariable83(CompiledSessionInstance83 session, string name)
        => session.Statics.TryGetValue("variable:" + name, out var value) ? Convert.ToDouble(value, CultureInfo.InvariantCulture) : 0;

    // Shared by the original condition runner and read-only derived guidance.
    // This leaves polling locals and condition counters owned by the runner.
    internal static bool CompareAuthoredVariable98(CompiledSessionInstance83 session,string name,int action,double amount)
    {
        double value=DirectVariable83(session,name);
        return action switch
        {
            0=>value<amount, 1=>value<=amount, 2=>value==amount,
            3=>value>=amount, 4=>value>amount, 5=>value!=amount,
            _=>throw new InvalidDataException("Unknown VariableCheck comparison.")
        };
    }

    private void ModifyDirectVariable83(CompiledSessionInstance83 session, JsonElement properties, string prefix, bool bounds, bool undo = false)
    {
        string name = CompiledSessionProperties83.Text(properties, prefix + ".modifiervariable");
        if (name.Length == 0)
        {
            if (prefix != "penaltyrule") return; // Original DoModifyScore skips the lookup.
            name = "score"; // PenaltyRule.SetProperties loads the original default.
        }
        double previous = DirectVariable83(session, name), amount = CompiledSessionProperties83.Number(properties, prefix + ".modifieramount");
        int action = checked((int)CompiledSessionProperties83.Number(properties, prefix + ".modifieraction"));
        if (undo && action == 2) return; // Original DoUnModifyScore explicitly cannot undo a set operation.
        if (undo) amount = -amount;
        double value = action switch
        {
            0 => previous + amount, 1 => previous - amount, 2 => amount,
            _ => throw new InvalidDataException("Unknown original variable modification action."),
        };
        if (bounds && CompiledSessionProperties83.Flag(properties, prefix + ".hasminimum"))
            value = Math.Max(value, CompiledSessionProperties83.Number(properties, prefix + ".minimum"));
        if (bounds && CompiledSessionProperties83.Flag(properties, prefix + ".hasmaximum"))
            value = Math.Min(value, CompiledSessionProperties83.Number(properties, prefix + ".maximum"));
        session.Statics["variable:" + name] = value;
        TypedEffects83++;
    }
}
