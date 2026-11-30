namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Original World.GetIndustryList includes PortalTunnel (BasePortal ->
    // Industry). Keep its genuine Portal actor/trigger owner separate from
    // loading queues while sharing the original navigation destination set.
    private static IEnumerable<NativeIndustrySource83.Industry> IndustryNavigationSources99(TrainSim world)
        =>(world.IndustrySource83??throw new InvalidOperationException("Original industry source is unbound.")).Industries
            .Concat((world.PortalSource83??throw new InvalidOperationException("Original Portal source is unbound.")).Industries);
}
