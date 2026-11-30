namespace TrainzLab.Engine;

// Scalar control flow from430a24/61028c/541af8/51ff94. No fitted scene pose,
// arbitrary velocity, reciprocal-route requirement or callback success.
public static class NativeBuildablePlacementGeometry132
{
    public readonly record struct SourceSpan(int Handle,uint Start,uint End);
    public readonly record struct Relocation(NativeTrackCoordinate Coordinate,bool Completed);
    public static NativeTrackCoordinate? InitializeAttachedResource(INativeTrackRoute route,uint resourceStart,uint resourceEnd,
        bool lookupFacing,IReadOnlyList<SourceSpan> boundaryPortOrder)
    {
        //430a24 passes !lookupFacing to61028c: true chooses resource+94/end,
        //false chooses+90/start.5f55fc scans the knot's four native ports in
        //stored order, matching the SAME resource (not an arbitrary neighbour).
        uint knot=lookupFacing?resourceStart:resourceEnd;
        foreach(var span in boundaryPortOrder)
        {
            if(span.Start!=knot&&span.End!=knot)continue;
            if(!route.TryLength(span.Handle,out float length)||length<=0)continue;
            //605140 yields(0,true) at leaf start. At leaf end5f55fc takes
            //(length,true) then flips it: exactly(0,false), not(length,true).
            return new(span.Handle,0f,span.Start==knot);
        }
        return null;
    }
    public static NativeTrackCoordinate Flip(INativeTrackRoute route,NativeTrackCoordinate value)
    {
        if(!route.TryLength(value.Edge,out float length))return value;
        return value with{Flipped=!value.Flipped,Distance=value.Distance<length?length-value.Distance:0f};
    }
    public static Relocation Reposition(INativeTrackRoute route,NativeTrackCoordinate priorCentre,
        NativeVehicleTrackOffsets prior,NativeVehicleTrackOffsets own,float ownSlack,int ownEnd,int priorEnd)
    {
        if(ownEnd is not(1 or 2)||priorEnd is not(1 or 2)||!float.IsFinite(ownSlack)||ownSlack<0)
            throw new InvalidDataException("Invalid extracted original Reposition endpoint/slack.");
        //541af8 caches the requested PRIOR endpoint, including a clamped
        //failed traversal. Equal end numbers reverse this coordinate first.
        var contact=NativeTrackTraversal.Advance(route,priorCentre,priorEnd==1?prior.FrontCoupler:-prior.RearCoupler).Coordinate;
        if(ownEnd==priorEnd)contact=Flip(route,contact);
        var slack=NativeTrackTraversal.Advance(route,contact,ownSlack*(ownEnd==1?-.5f:.5f));
        var centre=NativeTrackTraversal.Advance(route,slack.Coordinate,ownEnd==1?-own.FrontCoupler:own.RearCoupler);
        //Original publishes centre even on failure; wrapper ignores this bool,
        //couples unconditionally and later returns !53bc88, not Completed.
        return new(centre.Coordinate,slack.Completed&&centre.Completed);
    }
    public static Relocation AdvanceAttached(INativeTrackRoute route,NativeTrackCoordinate initializedEndpoint,
        float argument,bool direction)
    {
        //430a24 calls5ee0cc with third argument0, and aborts when it returns0.
        //Only AFTER success does false direction call4110d8 (coordinate flip).
        var moved=NativeTrackTraversal.Advance(route,initializedEndpoint,argument);
        return new(!direction&&moved.Completed?Flip(route,moved.Coordinate):moved.Coordinate,moved.Completed);
    }
}
