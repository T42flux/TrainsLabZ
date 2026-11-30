using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private readonly Dictionary<TrainVehicle,NativeOffTrackState> _nativeOffTrack=[];
    private readonly Dictionary<TrainVehicle,NativeRigidHistory> _nativeRigidHistory=[];
    private NativeOffTrackSolver.IServices? _nativeOffTrackServices;
    private Func<TrainVehicle,NativeOffTrackState>? _nativeOffTrackFactory;

    /// <summary>Bind the original terrain/random/math services and source shape
    /// factory once. Admission remains the actual 0x53a714 owning transaction.</summary>
    public void BindNativeOffTrack(NativeOffTrackSolver.IServices services,
        Func<TrainVehicle,NativeOffTrackState> factory)
    {
        ArgumentNullException.ThrowIfNull(services);ArgumentNullException.ThrowIfNull(factory);
        if(_nativeOffTrackServices is not null)throw new InvalidOperationException("Off-track services are already bound.");
        _nativeOffTrackServices=services;_nativeOffTrackFactory=factory;
    }
    public bool TryGetNativeOffTrack(TrainVehicle car,out NativeOffTrackState state)
        =>_nativeOffTrack.TryGetValue(car,out state!);
    public int NativeOffTrackCount=>_nativeOffTrack.Count;
    public int NativeRigidHistoryCount=>_nativeRigidHistory.Count;

    public NativeRigidHistory EnsureNativeRigidHistory(TrainVehicle car)
    {
        if(_nativeRigidHistory.TryGetValue(car,out var history))return history;
        var factory=_nativeOffTrackFactory??throw new InvalidOperationException("Rigid shape owner is not bound.");
        var state=factory(car);
        // A lazy shape factory may acquire its body and synchronously publish
        // through BodyPublished, which creates this exact history first.
        if(_nativeRigidHistory.TryGetValue(car,out history))return history;
        history=new(state);_nativeRigidHistory.Add(car,history);return history;
    }

    /// <summary>Call from the actual on-rail body publication immediately after
    /// its actor pose is installed. Bootstrap once before binding that callback,
    /// so the shape factory's EnsureBody cannot recursively publish this owner.</summary>
    public void PublishNativeRigidHistory(TrainVehicle car,NativeVehicleBodyPoseResult body,float now)
    {
        if(_nativeOffTrack.ContainsKey(car))return;
        var history=EnsureNativeRigidHistory(car);var point=body.Centre.Coordinates;
        int east=(short)point.Sector-(short)history.Body.Sector;
        int north=(short)(point.Sector>>16)-(short)(history.Body.Sector>>16);
        var actor=new Vector3(point.Position.X+east*720f,point.Position.Y+north*720f,point.Position.Z+0f);
        history.Publish(point,actor,body.Orientation,now);
    }

    /// <summary>Call only after the real derail receiver admitted the car.
    /// Repeated calls retain its current rigid owner rather than resetting it.</summary>
    public NativeOffTrackState EnterNativeOffTrack(TrainVehicle car)
    {
        if(_nativeOffTrack.TryGetValue(car,out var state))return state;
        var history=EnsureNativeRigidHistory(car);
        var geometry=car.SourceGeometry??throw new InvalidDataException("Admitted car has no source owner.");
        var retained=geometry.Points.CapturePoints()[(int)NativeVehiclePoint.Centre].Coordinates;
        return EnterNativeOffTrack(car,retained,history.Body.ActorOrientation);
    }

    /// <summary>Use the actual admitted 0x53a714 retained point/quaternion when
    /// its coordinate-clear service has already run. Rigid words are untouched.</summary>
    public NativeOffTrackState EnterNativeOffTrack(TrainVehicle car,NativeSectorPoint retained,Quaternion orientation)
    {
        if(_nativeOffTrack.TryGetValue(car,out var existing))return existing;
        var history=EnsureNativeRigidHistory(car);history.Admit(retained,orientation);
        _nativeOffTrack.Add(car,history.Body);return history.Body;
    }

    /// <summary>0x536494 post callback. Raw rigid position remains in the current
    /// world sector; the retained point is staged with original +0.0f height.
    /// The rigid solver owns motion, not the application mover.</summary>
    public void AdvanceNativeOffTrack(TrainVehicle car,float dt)
    {
        var service=_nativeOffTrackServices??throw new InvalidOperationException("Off-track services are not bound.");
        var state=EnterNativeOffTrack(car);
        var position=state.RetainedPosition;position.Z+=0f;state.ActorPosition=position;
        NativeOffTrackSolver.Step(state,dt,service);
        state.RetainedPosition=state.ActorPosition;
        var motion=car.SourceGeometry?.Motion??throw new InvalidDataException("Off-track vehicle has no motion owner.");
        // Original0x89a7b8 damps the separate longitudinal momentum store.
        if(MathF.Abs((float)(motion.MomentumKgMps/motion.MassKg))>=1)
            motion.MomentumKgMps*=NativeControlPower.Pow(.8f,dt);
        else motion.MomentumKgMps=0;
        // The body cache is a publication of the rigid owner, so non-render
        // consumers cannot reacquire a fitted rail body for this derailed car.
        car.SourceGeometry!.SetBody(new(new(new(state.Sector,state.ActorPosition),0),state.ActorOrientation,0));
    }
    public SnapshotNativeOffTrack? CaptureNativeOffTrack(TrainVehicle car)
        =>_nativeOffTrack.TryGetValue(car,out var state)?SnapshotNativeOffTrack.Capture(state):null;
    public void RestoreNativeOffTrack(TrainVehicle car,SnapshotNativeOffTrack row)
    {
        ValidateNativeOffTrack(car,row);
        var state=row.Restore();
        if(_nativeOffTrack.ContainsKey(car)||_nativeRigidHistory.ContainsKey(car))throw new InvalidOperationException("Rigid owner already restored.");
        _nativeRigidHistory.Add(car,new(state));_nativeOffTrack.Add(car,state);
    }
    public SnapshotNativeRigidHistory? CaptureNativeRigidHistory(TrainVehicle car)
        =>_nativeRigidHistory.TryGetValue(car,out var history)?SnapshotNativeRigidHistory.Capture(history):null;
    public void ValidateNativeRigidHistory(TrainVehicle car,SnapshotNativeRigidHistory row)
    {ArgumentNullException.ThrowIfNull(row);row.Restore();ValidateNativeOffTrack(car,row.Body);}
    public void RestoreNativeRigidHistory(TrainVehicle car,SnapshotNativeRigidHistory row,bool publishOffTrack)
    {
        ValidateNativeRigidHistory(car,row);
        if(_nativeRigidHistory.ContainsKey(car)||_nativeOffTrack.ContainsKey(car))throw new InvalidOperationException("Rigid owner already restored.");
        var history=row.Restore();_nativeRigidHistory.Add(car,history);
        if(publishOffTrack)_nativeOffTrack.Add(car,history.Body);
    }
    /// <summary>Validate every restored row before committing any off-track
    /// owner. Source constants are compared through the same immutable factory.</summary>
    public void ValidateNativeOffTrack(TrainVehicle car,SnapshotNativeOffTrack row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if(_nativeOffTrackServices is null||_nativeOffTrackFactory is null)
            throw new InvalidOperationException("Off-track services must be bound before restore.");
        NativeOffTrackState restored=row.Restore();
        NativeOffTrackState source=_nativeOffTrackFactory(car);
        // Shape identity is re-derived from immutable source, never trusted
        // from a save. All of these stores are constructor-owned constants.
        foreach(int offset in Enumerable.Range(0,22).Select(i=>0x64+i*4))
        {
            if(offset==0x9c||offset<0xb8)
                if(BitConverter.SingleToUInt32Bits(source.F(offset))!=BitConverter.SingleToUInt32Bits(restored.F(offset)))
                    throw new InvalidDataException("Saved off-track shape/inertia differs from source: "+car.SourceKey);
        }
    }
}
