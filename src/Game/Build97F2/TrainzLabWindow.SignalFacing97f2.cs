using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97-fix2: the travel direction each signal governs, for the Driver HUD Next Signal search.
///
/// Original scripthud.gs FindTrackItems takes the first signal whose GetFacingRelativeToSearchDirection() is true. The HUD
/// walks the port network, so it needs each signal's governed direction in the port edge frame. The exported facing is right
/// on the four original routes (checked against every signal's own walk), but an imported route can carry a facing that does
/// not follow the port edge orientation (Rosworth Vale: about half the signals). The signal's own native downstream walk
/// (BeginTrackSearch(true) from its source record, the walk its aspect logic uses) is authoritative: the first object it
/// finds within 1000 m lies ahead of the signal in the direction the signal governs. When that walk cannot decide (nothing
/// placed near enough, a sideways/curved geometry, or no native query world), the exported facing stays.</summary>
public sealed partial class TrainzLabWindow
{
    private Dictionary<string,Vector3>? SignalPeerPositions97f2(GslHost host)
    {
        if(_sim?.NativeWorld is null)return null;
        var positions=new Dictionary<string,Vector3>(StringComparer.Ordinal);
        void Add(string key,Vector3 position)
        {
            if(key.Length==0)return;
            positions.TryAdd(key,position);
            positions.TryAdd(key.StartsWith("route:",StringComparison.Ordinal)?key[6..]:"route:"+key,position);
        }
        foreach(var info in host.Signals)foreach(string id in info.RecordIds)Add(id,info.Position);
        foreach(var row in host.RouteObjects)Add(row.VmKey,row.Position);
        return positions;
    }

    private int? NativeSignalFacing97f2(GslSignalInfo info,TrackPose target,IReadOnlyDictionary<string,Vector3>? positions)
    {
        if(positions is null||_sim is null||_network is null||info.RecordIds.Count==0)return null;
        try
        {
            Vector3 tangent=_network.DirectionAt(target with{Dir=1});tangent.Y=0;
            if(!(tangent.LengthSquared>1e-8f))return null;
            tangent=tangent.Normalized();
            Vector3 origin=_network.PositionAt(target);
            var walk=_sim.JoinNativeSignalQuery83(info.RecordIds[0],true,1);
            walk.StepLimit=400;
            for(int step=0;step<160;step++)
            {
                if(!walk.Next()||walk.Exhausted)return null;
                if(!walk.Found||walk.Peer is not{} peer)continue;
                float distance=walk.Distance;
                if(distance<3f)continue;
                if(distance>1000f)return null;
                if(!positions.TryGetValue(peer.key,out Vector3 position))continue;
                Vector3 delta=position-origin;delta.Y=0;
                float along=Vector3.Dot(delta,tangent);
                // Only a clearly ahead/behind object decides: the straight line to it must be at least 70% of the track
                // distance (the line does not curl back) and within 60 degrees of the track direction at the signal.
                if(delta.Length<.7f*distance||MathF.Abs(along)<.5f*delta.Length)continue;
                return along>0?1:-1;
            }
        }
        catch(Exception error)when(error is not OutOfMemoryException)
        {
            DebugLog.Add(DebugSeverity.Warning,"driver-hud","signal facing walk unavailable: "+error.Message);
        }
        return null;
    }
}
