using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed record SourceManagerCameraSelection89(uint ManagerIdentity,int SelectedOrdinal);

public sealed partial class TrainzLabWindow
{
    private sealed record SourceManagerCameraOwner89(object Owner,NativeTrainControlsCamera89<TrainVehicle> Camera);
    private TrainSim? _managerCameraWorld89;
    private readonly Dictionary<uint,SourceManagerCameraOwner89> _managerCameraOwners89=[];
    private int _managerCameraFrame89=-1;

    private void RefreshSourceManagerCameras89()
    {
        if(!ReferenceEquals(_managerCameraWorld89,_sim))
        {_managerCameraOwners89.Clear();_managerCameraWorld89=_sim;_managerCameraFrame89=-1;}
        if(_sim?.NativeWorld is not{}world)return;
        var live=new HashSet<uint>();
        foreach(var manager in world.Managers)
        {
            var members=manager.Members;
            uint identity=manager.Key switch{Train train=>train.NativeIdentity,NativeManagerClone clone=>clone.ManagerIdentity,
                _=>throw new InvalidDataException("Camera manager is not an original physical owner.")};
            if(identity==0||!live.Add(identity))throw new InvalidDataException("Duplicate/absent native camera manager identity.");
            if(!_managerCameraOwners89.TryGetValue(identity,out var owner)||!ReferenceEquals(owner.Owner,manager.Key))
                _managerCameraOwners89[identity]=owner=new(manager.Key,new());
            var input=new NativeTrainControlsCamera89<TrainVehicle>.Member[members.Count];
            for(int i=0;i<members.Count;i++)
            {
                var car=members[i];
                if(_sim.NativeManagerIdentityOf(car)!=identity)throw new InvalidDataException("Camera member has not committed to its native owner.");
                var offsets=car.OriginalCouplerOffsets??throw new InvalidDataException("Camera CarPosition lacks original body coupler offsets.");
                byte orientation=(_sim.PhysicalMembership??throw new InvalidDataException("Camera has no physical orientation owner.")).ControlOrientation(car);
                input[i]=new(car,car.NativeIdentity,offsets.FrontMeters,offsets.RearMeters,orientation);
            }
            owner.Camera.BindMembers(input);
        }
        foreach(uint retired in _managerCameraOwners89.Keys.Where(id=>!live.Contains(id)).ToArray())_managerCameraOwners89.Remove(retired);
    }
    private NativeTrainControlsCamera89<TrainVehicle> SourceManagerCamera89(uint identity)
    {
        RefreshSourceManagerCameras89();
        return _managerCameraOwners89.TryGetValue(identity,out var owner)?owner.Camera:
            throw new InvalidDataException("Original TrainControls camera owner no longer exists.");
    }
    private TrainVehicle SourceManagerSelectedVehicle89(uint identity)
        =>SourceManagerCamera89(identity).SelectedVehicle()??throw new InvalidDataException("Original TrainControls has no current physical member.");
    private void SelectSourceManagerVehicle89(uint identity,TrainVehicle vehicle,bool keepCurrent)
        =>SourceManagerCamera89(identity).Select(vehicle,keepCurrent);

    private void TickSourceManagerCameras89(float seconds)
    {
        RefreshSourceManagerCameras89();
        if(_managerCameraFrame89==_shellFrame)return;
        foreach(var owner in _managerCameraOwners89.Values)owner.Camera.Tick(seconds);
        _managerCameraFrame89=_shellFrame;
    }
    private Vector3 SourceManagerCameraPoint89(TrainVehicle selected,IReadOnlyList<TrainVehicle> members)
    {
        if(_sim is null||_network is null)throw new InvalidOperationException("No physical camera world/network.");
        uint identity=_sim.NativeManagerIdentityOf(selected);var state=SourceManagerCamera89(identity);
        if(!ReferenceEquals(state.Desired.Vehicle,selected))
            state.Select(selected,ReferenceEquals(_attachedCameraWorld89,_sim)&&_attachedCameraManager89==identity);
        if(state.Current.Vehicle is null)state.Tick(0);
        _attachedCameraWorld89=_sim;_attachedCameraManager89=identity;_attachedCameraFrame89=_shellFrame;
        _attachedCameraState89=new(state.Scalar(state.Current),state.Velocity);
        var current=state.Current.Vehicle??throw new InvalidDataException("Camera owner has no current physical CarPosition.");
        return CurrentCarWorldCameraPoint89(current,state.Current.Offset,state.Current.Span);
    }

    // Root's existing Save/restore owner must bind these two real state APIs.
    // This DTO is selected-car state, not a new independent pose/save schema.
    private SourceManagerCameraSelection89[] CaptureSourceManagerCameras89()
    {
        RefreshSourceManagerCameras89();
        return _managerCameraOwners89.OrderBy(p=>p.Key).Select(p=>new SourceManagerCameraSelection89(p.Key,p.Value.Camera.CaptureSelectedOrdinal())).ToArray();
    }
    private void RestoreSourceManagerCameras89(IReadOnlyList<SourceManagerCameraSelection89>? saved)
    {
        _managerCameraOwners89.Clear();_managerCameraWorld89=null;_managerCameraFrame89=-1;RefreshSourceManagerCameras89();
        if(saved is null)return; //older native versions/old port saves: original constructor state
        var seen=new HashSet<uint>();
        foreach(var row in saved)
        {
            if(!seen.Add(row.ManagerIdentity)||!_managerCameraOwners89.TryGetValue(row.ManagerIdentity,out var owner))
                throw new InvalidDataException("Saved camera selection has no unique restored physical manager.");
            owner.Camera.RestoreSelectedOrdinal(row.SelectedOrdinal);
        }
    }
    private void ResetSourceManagerCameras89()
    {_managerCameraOwners89.Clear();_managerCameraWorld89=null;_managerCameraFrame89=-1;}
}
