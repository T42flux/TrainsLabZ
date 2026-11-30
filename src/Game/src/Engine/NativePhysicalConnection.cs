using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>The admitted physical stores of 0x5444fc and 0x5437ec.
/// Permission, driver admission, manager migration and script receivers are
/// separate owners. This component never reconstructs a vehicle or its caches.</summary>
public static class NativePhysicalConnection
{
    /// <summary>0x5442d8's caller-only post-disconnect stores. These do not
    /// clear the peer's capabilities or repair them on subsequent coupling.</summary>
    public static void ClearBreakCallerState(bool front,Func<int> capabilities,
        Action<int> setCapabilities,Action<float> setPipeIntegrity)
    {
        setCapabilities(capabilities()&(front?~1:~2));setPipeIntegrity(0);
    }

    public static NativeMotionVehicle? Peer(NativeMotionVehicle owner,bool front)
        =>front?owner.Front:owner.Rear;

    public static void SetConnected(NativeMotionVehicle owner,bool front,byte value,
        Action<bool,byte> publishRaw)
    {
        if(front)owner.FrontConnected=value!=0;else owner.RearConnected=value!=0;
        publishRaw(front,value);
    }

    /// <summary>Disconnect leaves physical contact, all gap/force stores and
    /// point caches intact. Native manager migration runs after these stores.</summary>
    public static void Disconnect(NativeMotionVehicle owner,NativeMotionVehicle peer,
        bool front,bool peerFront,Action<bool,byte> ownRaw,Action<bool,byte> peerRaw)
    {
        if(Peer(owner,front)!=peer||Peer(peer,peerFront)!=owner)
            throw new InvalidDataException("Disconnect requires reciprocal physical contact.");
        SetConnected(owner,front,0,ownRaw);SetConnected(peer,peerFront,0,peerRaw);
    }

    /// <summary>Existing-peer branch of 0x5444fc: no endpoint getter, gap
    /// recomputation, cache invalidation or capability repair takes place.</summary>
    public static void Rejoin(NativeMotionVehicle owner,NativeMotionVehicle peer,
        bool front,bool peerFront,Action<bool,byte> ownRaw,Action<bool,byte> peerRaw)
    {
        if(Peer(owner,front)!=peer||Peer(peer,peerFront)!=owner)
            throw new InvalidDataException("Rejoin requires reciprocal retained contact.");
        SetConnected(owner,front,1,ownRaw);SetConnected(peer,peerFront,1,peerRaw);
    }

    /// <summary>New-peer branch: publish reciprocal identities, selected raw
    /// connection bytes, manager length invalidations, then endpoint getters
    /// and the bounded binary32 distance promoted into both binary64 gaps.
    /// Callers supply admitted endpoints and the effective connection request.</summary>
    public static bool PublishContact(NativeMotionVehicle owner,NativeMotionVehicle peer,
        bool front,bool peerFront,byte request,Action<bool,byte> ownRaw,Action<bool,byte> peerRaw,
        Func<bool,NativeVehicleTrackPoint> ownPoint,Func<bool,NativeVehicleTrackPoint> peerPoint,
        Action invalidatePeerLength,Action invalidateOwnerLength)
    {
        var previous=Peer(owner,front);var other=Peer(peer,peerFront);
        if(previous is not null)return previous==peer;
        if(other is not null)return other==owner;
        if(front)owner.Front=peer;else owner.Rear=peer;
        if(peerFront)peer.Front=owner;else peer.Rear=owner;
        SetConnected(owner,front,request==0?(byte)0:(byte)1,ownRaw);
        SetConnected(peer,peerFront,request==0?(byte)0:(byte)1,peerRaw);
        invalidatePeerLength();invalidateOwnerLength();
        var a=ownPoint(front);var b=peerPoint(peerFront);
        float gap=EndpointDistance(a,b);
        // 0x51d684 admits NaN through its two ordered comparisons as well.
        if(!(gap>100f)&&!(gap< -100f))
        {
            if(front)owner.FrontGapMeters=gap;else owner.RearGapMeters=gap;
            if(peerFront)peer.FrontGapMeters=gap;else peer.RearGapMeters=gap;
        }
        return true;
    }

    public static float EndpointDistance(NativeVehicleTrackPoint a,NativeVehicleTrackPoint b)
    {
        // Coupling flattens both getter results; their stored height is retained.
        var aa=new NativeSectorPoint(a.Coordinates.Sector,new Vector3(a.Coordinates.Position.X,a.Coordinates.Position.Y,0));
        var bb=new NativeSectorPoint(b.Coordinates.Sector,new Vector3(b.Coordinates.Position.X,b.Coordinates.Position.Y,0));
        var delta=NativePortDirection.Difference(aa,bb);
        float square=delta.Y*delta.Y;square+=delta.X*delta.X;square+=delta.Z*delta.Z;
        return square*(square==0?0f:1f/MathF.Sqrt(square));
    }
}
