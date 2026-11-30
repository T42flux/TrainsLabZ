namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    // Parent Pause/retirement also ends dormant children. Only the original
    // successful Pause(false) effect sets completion history; Ended alone is
    // not evidence that TUL.SetCurrentSessionComplete was ever called.
    internal static bool CanRecoverTutorialProgress83(CompiledSessionRuleInstance83 rule)=>
        rule.ClassName=="TutorialComplete"&&rule.State==CompiledSessionRuleState83.Ended&&WasComplete83(rule);
}
