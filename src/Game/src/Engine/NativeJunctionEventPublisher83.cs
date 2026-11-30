namespace TrainzLab.Engine;

/// <summary>Original4e3900 changed callback message, separate from primary
/// MapObject query dirtying and from the embedded occupancy window.</summary>
public sealed class NativeJunctionEventPublisher83(NativeTrackGraphContext graph,NativeScriptRouter router)
{
    public void Changed(uint knot)
    {
        if(!graph.HasJunctionContext||!graph.TryJunctionKnot(knot,out var junction))
            throw new InvalidDataException("Changed point has no attached source Junction actor.");
        if(!router.Post(junction.Identity,0,"Junction","Toggled"))
            throw new InvalidOperationException("Original Junction/Toggled post was refused.");
    }
}
