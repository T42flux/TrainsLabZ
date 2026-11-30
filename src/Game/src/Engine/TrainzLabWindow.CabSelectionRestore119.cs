namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // The optional existing interior-look vehicle is a durable physical key.
    // Rebind only its actual restored split manager after native composition;
    // the former app consist index cannot identify this selected manager.
    private void RestoreSavedCloneInteriorSelection119(SnapshotUi.InteriorLookState? savedLook)
    {
        if(savedLook is null||_driverCameraMode is not("Internal View" or "Cab interior view")||
            _sim?.NativeWorld is null||_nativeSession is not{Suspended:false})return;
        var clone=_sim.ActiveCloneManagers.SingleOrDefault(c=>_sim.IsSplitCloneActive(c)&&
            c.Members.Any(car=>car.SourceKey==savedLook.Vehicle));
        if(clone is null)return; // Ordinary app targets and older saves keep their existing path.
        var target=new NativeQuickDriveRouteTarget(_sim,clone,clone.ManagerIdentity);
        if(!_sim.TryQuickDriveRouteMembers(target,out var members)||
            !members.Any(car=>car.SourceKey==savedLook.Vehicle))return;
        _quickDriveNativeSelection=target;
        _activeSelectionSim=_sim;_activeSelectedVehicleKey=savedLook.Vehicle;
        _driverDcc=_sim.QuickDriveRouteDcc(target);
        _interiorLookTarget=savedLook.Vehicle;
        _interiorLookYaw=savedLook.Yaw;_interiorLookPitch=savedLook.Pitch;
    }
}
