namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private NativeJunctionController? originalPlayerJunctionEvents83;
    private NativeJunctionEventPublisher83? originalJunctionEvents83;

    /// <summary>Original JunctionBase changed callback4e3900 constructs
    /// (8f0150) and posts (8efeb0) Junction/Toggled from the attached Junction's
    /// GS context to destination0. This is an accepted mutation, not a sampled
    /// direction diff; the primary MOJunction identity is a separate object.</summary>
    private void PublishOriginalJunctionToggled83(uint knot)
    {
        // Historical continuations can have no admitted original GS Junction
        // registry. Their physical controller does not acquire an invented actor.
        if(SourceTrackGraph is not{HasJunctionContext:true})return;
        originalJunctionEvents83??=new(SourceTrackGraph??throw new InvalidOperationException("No current Junction graph."),
            SourcePostedRouter??throw new InvalidOperationException("No current source router."));
        originalJunctionEvents83.Changed(knot);
    }

    private void BindOriginalPlayerJunctionEvents83(NativeJunctionController controller)
    {
        if(ReferenceEquals(originalPlayerJunctionEvents83,controller))return;
        if(originalPlayerJunctionEvents83 is not null)
            throw new InvalidOperationException("The native world's point event producer is already bound.");
        originalPlayerJunctionEvents83=controller;
        // TrySet emits this only after its native branch commit, never for an
        // unchanged/refused request or initial fitted-state synchronization.
        // Script and pending native changes use their existing changed callback
        // directly and do not enter this player-specific event.
        controller.PositionChanged+=(vertex,_,_)=>
        {
            var graph=SourceTrackGraph??throw new InvalidOperationException("Point event lost its native graph.");
            var junction=graph.Junctions.Single(j=>j.Source.Vertex==vertex);
            PublishSourceJunctionChange83(junction.Source.Knot);
        };
    }
}
