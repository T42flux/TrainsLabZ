using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Source World43c014 services GSContext with elapsed zero after a
    /// paused world loop. Promote genuine ready packets and run the attached
    /// typed handlers at their existing clock; no physics/feed/time publication.</summary>
    private object ServiceInProcessPausedContext83(JsonElement request)
    {
        if(!IsInProcess83||!_available)throw new InvalidOperationException("No direct paused context is available.");
        var router=NativePostedRouter??throw new InvalidOperationException("No canonical paused posted router is bound.");
        router.AdvancePostedPackets(0);
        TickCompiledRules();
        TickCompiledAi(LastAuthoritativeSubmittedClock);
        TickCompiledSessions();
        if(compiledTriggerHost83 is{} triggerHost)TickCompiledTriggers(triggerHost);
        TickInProcessContext83(LastAuthoritativeSubmittedClock);
        // Presentation preparation shares the same paused outer boundary, but
        // is not responsible for advancing or acknowledging gameplay handlers.
        WindowInProcess83("paused-context78",request);
        return new{clock=LastAuthoritativeSubmittedClock,paused=true};
    }
}
