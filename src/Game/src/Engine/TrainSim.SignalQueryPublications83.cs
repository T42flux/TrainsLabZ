namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    public NativeSignalQueryPublications83? SignalQueryPublications83 {get;private set;}
    private NativeSignalQueryPublications83.Snapshot? pendingSignalQueryRestore83;

    /// <summary>Only a successfully admitted original live query activates the
    /// new owner. This allocates no native identities or track contexts.</summary>
    public NativeSignalQueryPublications83 ActivateSignalQueryPublications83()
    {
        if(NativeWorld is null||SourceTrackGraph is null)
            throw new InvalidOperationException("Source signal publications require the current physical/graph owners.");
        CompleteSignalQueryPublicationsRestore83();
        return SignalQueryPublications83??=new();
    }
    internal NativeSignalQueryPublications83.Snapshot? CaptureSignalQueryPublications83()=>
        SignalQueryPublications83?.Capture()??pendingSignalQueryRestore83;
    internal void PrepareSignalQueryPublicationsRestore83(NativeSignalQueryPublications83.Snapshot? saved)
    {
        if(SignalQueryPublications83 is not null||pendingSignalQueryRestore83 is not null)
            throw new InvalidOperationException("Source query publication restore is already prepared.");
        if(saved is null)return;
        NativeSignalQueryPublications83.Validate(saved);
        pendingSignalQueryRestore83=saved with{Pending=saved.Pending.ToArray()};
    }
    /// <summary>Run after the native candidate is fully rebound, before signal
    /// schedule bind/step. Initial reconstruction is not a move publication.</summary>
    internal void CompleteSignalQueryPublicationsRestore83()
    {
        if(pendingSignalQueryRestore83 is not{}saved)return;
        var next=new NativeSignalQueryPublications83();next.Restore(saved,OwnsSignalQueryPublication83);
        SignalQueryPublications83=next;pendingSignalQueryRestore83=null;
    }
    private bool OwnsSignalQueryPublication83(NativeSignalQueryPublications83.Event e)
    {
        if(e.Kind=="context")return SourceTrackGraph?.TryLine(e.Identity,out _)==true;
        if(NativeWorld?.MovementWorldOrder.Any(c=>c.NativeIdentity==e.Identity)==true)return true;
        if(signalQueryMap83?.TryFromNativeId(e.Identity,out _)==true)return true;
        return _objectServices is{}objects&&_authoredTrackObjects.Any(p=>objects.Identity(p.Id)==e.Identity);
    }
    /// <summary>The two actual JunctionBase changed callbacks (4e3b8c and
    /// local script/control refresh) reach363e40, then362e90's primaryMO+3ac.
    /// Generic controller refresh/reconstruction is deliberately not a producer.
    /// The original callback only marks observers dirty; this transport executes
    /// no intervening script and allocates no graph context.</summary>
    internal void PublishSourceJunctionChange83(uint knot)
    {
        PublishOriginalJunctionToggled83(knot);
        if(SignalQueryPublications83 is not{}owner)return;
        if(SourceTrackGraph is not{}graph||!graph.TryJunctionKnot(knot,out var junction)||
            !junction.Source.CanonicalKey.StartsWith("route:",StringComparison.Ordinal)||
            !TryResolveSourceJunctionTarget83(junction.Source.CanonicalKey[6..],out var primary))
            throw new InvalidDataException("Changed Junction has no current original primary object.");
        owner.Publish([("object",primary.NativeId)]);
    }
    private void PublishRegistryCoordinateNotifications83(TrainVehicle car,int? oldNode,int? newNode,bool motion50=false,NativeTrackCoordinate? coordinate50=null)
    {
        if(SignalQueryPublications83 is not{}owner)return;
        uint? Context(int? node)
        {
            if(node is>=0&&SourceTrackGraph is{}graph&&graph.TryCachedLine((uint)node.Value,out var line))return line.Identity;
            return null;
        }
        uint? oldContext=Context(oldNode),newContext=Context(newNode);
        var actual50=NativeSignalMotionCoverage50.PublishCoordinateGroup(owner,car.NativeIdentity,oldContext,newContext,
            NativeSignalMotionCoverage50.Enabled&&motion50);
        if(motion50&&coordinate50 is{}coordinate)
            ObserveSignalMotionGroup50(car,coordinate,oldContext,newContext,actual50);
    }
}
