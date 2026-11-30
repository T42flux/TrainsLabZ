namespace TrainzLab.Engine;

/// <summary>The original per-TrainControls desired-car ordinal, not a saved
/// interpolated pose or velocity. Absent in older port documents.</summary>
public sealed record SourceManagerCameraSave89(int Version,uint ActiveManagerIdentity,
    SourceManagerCameraSelection89[] Managers)
{
    public void Validate(SnapshotNativeContinuation? native)
    {
        if(Version!=1||Managers is null||native is null)
            throw new InvalidDataException("Saved manager camera state has no supported native carrier.");
        var known=native.Managers.Select(m=>m.ManagerId).Where(id=>id!=0)
            .Concat(native.Clones.Where(c=>!c.Retired).Select(c=>c.ManagerIdentity)).ToHashSet();
        var seen=new HashSet<uint>();
        foreach(var row in Managers)
            if(row is null||row.ManagerIdentity==0||!seen.Add(row.ManagerIdentity)||!known.Contains(row.ManagerIdentity))
                throw new InvalidDataException("Saved camera selection has no unique native manager.");
        if(ActiveManagerIdentity!=0&&!seen.Contains(ActiveManagerIdentity))
            throw new InvalidDataException("Saved active camera manager has no selected-car carrier.");
        // Original571e48 bounds-checks an ordinal and leaves constructor state
        // when it is absent/out of range. Do not replace it with a driver/first guess.
    }
}

public sealed partial class TrainzLabWindow
{
    private SourceManagerCameraSave89? CaptureSourceCameraSave89()
    {
        if(_sim?.NativeWorld is null)return null;
        var rows=CaptureSourceManagerCameras89();
        uint active=0;
        if(_cameraService.MapObjectTarget89 is null&&_activeSelectedVehicleKey is{}key)
        {
            var members = ActiveUiMembers();
            for (int ordinal = 0; ordinal < members.Count; ordinal++)
            {
                var vehicle = members[ordinal];
                if (vehicle.SourceKey != key) continue;
                active = _sim.NativeManagerIdentityOf(vehicle);
                if (DriverMapVisible && ReferenceEquals(_mapFollowVehicle98, vehicle))
                {
                    int row = Array.FindIndex(rows, row => row.ManagerIdentity == active);
                    if (row >= 0) rows[row] = rows[row] with { SelectedOrdinal = ordinal };
                }
                break;
            }
        }
        return new(1,active,rows);
    }

    private void RestoreSourceCameraSave89(SourceManagerCameraSave89? saved)
    {
        RestoreSourceManagerCameras89(saved?.Managers);
        if(saved is null||saved.ActiveManagerIdentity==0)return;
        var world=_sim??throw new InvalidDataException("Restored camera has no native world.");
        var vehicle=SourceManagerSelectedVehicle89(saved.ActiveManagerIdentity);
        var target = world.ResolveRestoredCameraTarget98(vehicle);
        if (target.ManagerIdentity != saved.ActiveManagerIdentity)
            throw new InvalidDataException("Saved camera target belongs to a different restored native manager.");
        if(target.Manager is Train train)
        {
            int index=world.Trains.IndexOf(train);
            if(index<0)throw new InvalidDataException("Saved camera train is not a restored application owner.");
            _consistIndex=index;_quickDriveNativeSelection=null;
        }
        else _quickDriveNativeSelection=target;
        // Adopt actual restored identities without selection callbacks, script
        // ticks or a camera publication before the cab/save boundary is installed.
        _activeSelectionSim=world;_activeSelectedVehicleKey=vehicle.SourceKey;
        ClearSourceMapObjectCamera89();
    }
}
