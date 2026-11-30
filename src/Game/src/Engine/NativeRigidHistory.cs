using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>The persistent vehicle rigid owner before and after derailment.
/// Normal publication is 0x540e30 -> 0x1f0c54; admission 0x53a714 retains it.
/// Publication presence is owned separately by TrainSim's off-track roster.</summary>
public sealed class NativeRigidHistory
{
    public NativeOffTrackState Body { get; }
    public NativeSectorPoint PreviousCentre { get; private set; }
    public Quaternion PreviousOrientation { get; private set; }
    public float SampleTime { get; private set; }
    private Quaternion[] _bogieLocal=[];
    public IReadOnlyList<Quaternion> BogieLocal=>_bogieLocal;

    /// <summary>The actual Bogey +0x38 local rotations. The original off-track
    /// post preserves these; FirstPost's heading reader continues consuming them.</summary>
    public void RetainBogies(IReadOnlyList<Quaternion> rotations)
    {
        ArgumentNullException.ThrowIfNull(rotations);
        if(rotations.Count>128)throw new InvalidDataException("Unbounded retained bogie population.");
        foreach(var q in rotations)
        {
            float square=q.Y*q.Y;square+=q.X*q.X;square+=q.Z*q.Z;square+=q.W*q.W;
            if(!float.IsFinite(q.X)||!float.IsFinite(q.Y)||!float.IsFinite(q.Z)||!float.IsFinite(q.W)||
                !(square>0)||!float.IsFinite(square))throw new InvalidDataException("Invalid retained local bogie quaternion.");
        }
        _bogieLocal=rotations.ToArray();
    }

    public NativeRigidHistory(NativeOffTrackState body)
    {
        Body=body??throw new ArgumentNullException(nameof(body));
        PreviousCentre=new(body.Sector,body.RetainedPosition);
        PreviousOrientation=body.ActorOrientation;
    }

    /// <summary>Publish the actual actor/body placement, not longitudinal
    /// momentum. Equal/backward times leave all rigid words and history intact.
    /// Native vector division is componentwise; no reciprocal reassociation.</summary>
    public bool Publish(NativeSectorPoint centre,Vector3 actorPosition,
        Quaternion actorOrientation,float now)
    {
        Body.ActorPosition=actorPosition;Body.ActorOrientation=actorOrientation;
        if(!(SampleTime<now))return false;
        Vector3 delta=NativePortDirection.Difference(centre,PreviousCentre);
        float square=delta.Y*delta.Y;square+=delta.X*delta.X;square+=delta.Z*delta.Z;
        Vector3 velocity;
        if(square>2500f||SampleTime<=0f)velocity=Vector3.Zero;
        else
        {
            float elapsed=now-SampleTime;
            velocity=new(delta.X/elapsed,delta.Y/elapsed,delta.Z/elapsed);
        }
        Body.V(4,velocity);Body.SetQ(actorOrientation);Body.V(0xcc,actorPosition);
        PreviousCentre=centre;PreviousOrientation=actorOrientation;SampleTime=now;
        Body.RetainedPosition=InBodySector(centre);
        return true;
    }

    /// <summary>0x53a714 replaces retained centre/orientation only. In
    /// particular it does not reset rigid velocity, pose, flags or sample time.</summary>
    public void Admit(NativeSectorPoint retainedCentre,Quaternion retainedOrientation)
    {
        PreviousCentre=retainedCentre;PreviousOrientation=retainedOrientation;
        Body.RetainedPosition=InBodySector(retainedCentre);
    }

    private Vector3 InBodySector(NativeSectorPoint point)
    {
        int east=(short)point.Sector-(short)Body.Sector;
        int north=(short)(point.Sector>>16)-(short)(Body.Sector>>16);
        return new(point.Position.X+east*720f,point.Position.Y+north*720f,point.Position.Z+0f);
    }

    internal static NativeRigidHistory Restore(NativeOffTrackState body,
        NativeSectorPoint previous,Quaternion orientation,float sampleTime)
        =>new(body){PreviousCentre=previous,PreviousOrientation=orientation,SampleTime=sampleTime};
}

/// <summary>Additive save field for every initialized rigid owner, including
/// on-rail cars. It does not imply that the actor is derailed or published.</summary>
public sealed class SnapshotNativeRigidHistory
{
    public int Version { get; set; }=1;
    public SnapshotNativeOffTrack Body { get; set; }=new();
    public uint PreviousSector { get; set; }
    public uint[] PreviousCentreBits { get; set; }=[];
    public uint[] PreviousOrientationBits { get; set; }=[];
    public uint SampleTimeBits { get; set; }
    public uint[][]? BogieLocalBits { get; set; }
    public static SnapshotNativeRigidHistory Capture(NativeRigidHistory state)=>new()
    {
        Body=SnapshotNativeOffTrack.Capture(state.Body),PreviousSector=state.PreviousCentre.Sector,
        PreviousCentreBits=[Bits(state.PreviousCentre.Position.X),Bits(state.PreviousCentre.Position.Y),Bits(state.PreviousCentre.Position.Z)],
        PreviousOrientationBits=[Bits(state.PreviousOrientation.X),Bits(state.PreviousOrientation.Y),Bits(state.PreviousOrientation.Z),Bits(state.PreviousOrientation.W)],
        SampleTimeBits=Bits(state.SampleTime),
        BogieLocalBits=state.BogieLocal.Select(q=>new[]{Bits(q.X),Bits(q.Y),Bits(q.Z),Bits(q.W)}).ToArray()
    };
    private static uint Bits(float x)=>BitConverter.SingleToUInt32Bits(x);
    public NativeRigidHistory Restore()
    {
        if(Version!=1||Body is null||PreviousCentreBits is null||PreviousCentreBits.Length!=3||
            PreviousOrientationBits is null||PreviousOrientationBits.Length!=4)
            throw new InvalidDataException("Invalid rigid-history version/shape.");
        float F(uint x)=>BitConverter.UInt32BitsToSingle(x);
        if(PreviousCentreBits.Concat(PreviousOrientationBits).Append(SampleTimeBits).Any(x=>!float.IsFinite(F(x))))
            throw new InvalidDataException("Nonfinite rigid-history scalar.");
        var q=new Quaternion(F(PreviousOrientationBits[0]),F(PreviousOrientationBits[1]),F(PreviousOrientationBits[2]),F(PreviousOrientationBits[3]));
        float square=q.Y*q.Y;square+=q.X*q.X;square+=q.Z*q.Z;square+=q.W*q.W;
        if(!(square>0)||!float.IsFinite(square))throw new InvalidDataException("Invalid retained rigid-history orientation.");
        var restored=NativeRigidHistory.Restore(Body.Restore(),new(PreviousSector,new(F(PreviousCentreBits[0]),F(PreviousCentreBits[1]),F(PreviousCentreBits[2]))),q,F(SampleTimeBits));
        if(BogieLocalBits is { } bogies)
        {
            if(bogies.Length>128||bogies.Any(row=>row is null||row.Length!=4))
                throw new InvalidDataException("Invalid retained bogie quaternion layout.");
            restored.RetainBogies(bogies.Select(row=>new Quaternion(F(row[0]),F(row[1]),F(row[2]),F(row[3]))).ToArray());
        }
        return restored;
    }
}
