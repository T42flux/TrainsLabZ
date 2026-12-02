#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal enum ClassicLocalRuleRequirement98
{
    RuleTree,
    NativeTimeline,
    SessionMessage,
    AdditionalListLifecycle,
    RouteDefaultService,
    MapObjects,
    DriverRoster,
    ExternalAssets,
    DriverPresentation,
    SessionTransition,
    WorldSettings,
    ConditionOwner,
    UnverifiedHandler,
}

internal static class ClassicLocalRuleRequirements98
{
    internal static ClassicLocalRuleRequirement98 For(CompiledSessionRuleDescriptor83 rule)
    {
        var name = rule.ScriptClass;
        if (CompiledSessionRuntime83.HasStandardListHandler89(name))
            return ClassicLocalRuleRequirement98.RuleTree;
        if (CompiledSessionRuntime83.HasWaitHandler89(name))
            return ClassicLocalRuleRequirement98.NativeTimeline;
        if (CompiledSessionRuntime83.AdditionalListKind98(name).HasValue)
            return ClassicLocalRuleRequirement98.AdditionalListLifecycle;
        if (GslHost.UsesSessionMessage83(name))
            return ClassicLocalRuleRequirement98.SessionMessage;
        if (NativeRouteQuickDriveDefaults115.OwnsService115(name))
            return ClassicLocalRuleRequirement98.RouteDefaultService;
        if (CompiledSessionRuntime83.IsDirectCondition83(name))
            return ClassicLocalRuleRequirement98.ConditionOwner;
        return CompiledSessionRuntime83.DirectEffectKind83(name) switch
        {
            CompiledSessionEffectKind83.Junctions or CompiledSessionEffectKind83.Signals or
                CompiledSessionEffectKind83.Camera or CompiledSessionEffectKind83.Navigation or
                CompiledSessionEffectKind83.TrainControl or CompiledSessionEffectKind83.Physics
                => ClassicLocalRuleRequirement98.MapObjects,
            CompiledSessionEffectKind83.Drivers or CompiledSessionEffectKind83.Commands or
                CompiledSessionEffectKind83.ConsistData => ClassicLocalRuleRequirement98.DriverRoster,
            CompiledSessionEffectKind83.Browser or CompiledSessionEffectKind83.Sound
                => ClassicLocalRuleRequirement98.ExternalAssets,
            CompiledSessionEffectKind83.Hud or CompiledSessionEffectKind83.Fade or
                CompiledSessionEffectKind83.Map or CompiledSessionEffectKind83.Flash or
                CompiledSessionEffectKind83.Variable => ClassicLocalRuleRequirement98.DriverPresentation,
            CompiledSessionEffectKind83.EndSession or CompiledSessionEffectKind83.TutorialProgress or
                CompiledSessionEffectKind83.Objectives => ClassicLocalRuleRequirement98.SessionTransition,
            CompiledSessionEffectKind83.QuickDrive or CompiledSessionEffectKind83.TimeRate or
                CompiledSessionEffectKind83.Weather or CompiledSessionEffectKind83.WorldMode
                => ClassicLocalRuleRequirement98.WorldSettings,
            _ => ClassicLocalRuleRequirement98.UnverifiedHandler,
        };
    }

    internal static ClassicLocalRuleRequirement98 ForTemplate(string identity) =>
        For(SurveyorGlobalRuleTemplates98.Descriptor(identity)
            .Deserialize<CompiledSessionRuleDescriptor83>(CompiledSessionCatalog83.JsonOptions)!);

    internal static bool HasLocalOwner(string identity)
    {
        if (!SurveyorGlobalRuleTemplates98.Contains(identity)) return false;
        return ForTemplate(identity) is ClassicLocalRuleRequirement98.RuleTree or
            ClassicLocalRuleRequirement98.NativeTimeline or ClassicLocalRuleRequirement98.SessionMessage or
            ClassicLocalRuleRequirement98.AdditionalListLifecycle;
    }
}
#endif
