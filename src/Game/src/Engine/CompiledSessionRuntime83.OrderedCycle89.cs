using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class CompiledSessionRuntime83
{
    private bool RestartDirectOrderedCycle89(CompiledSessionInstance83 session,CompiledSessionRuleInstance83 rule,
        JsonElement properties,CompiledSessionRuleDescriptor83 descriptor,int repeats)
    {
        // Original increments only for a positive repeat count and completes
        // only on exact equality. Final completion retains the last child history.
        if(repeats>0)
        {
            int completed=checked((int)DirectLocal83(rule,1))+1;DirectLocal83(rule,1,completed);
            if(completed==repeats)return false;
        }
        // Prior children have already been paused by ordered advancement.
        // A new cycle requires virtual Reset, not another recursive Pause/cancel.
        foreach(int child in descriptor.Children)ResetDirectSimultaneousChild89(session,session.Entry.Rule(child)!);
        if(HasDirectTouchRoute89)
        {
            rule.Pc=DirectChildren83;rule.State=CompiledSessionRuleState83.Waiting;
            PostDirectTouch89(session,rule,rule);return true;
        }
        BeginDirectChildren83(session,rule,properties);return true;
    }
}
