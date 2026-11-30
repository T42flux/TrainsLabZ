namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Existing Map mode and existing InteriorLook DTO, captured BEFORE Map's
    // UpdateInteriorCamera clears the non-active cab fields. No roster inference.
    private SnapshotUi.InteriorLookState? _mapInteriorLook137;
    private SnapshotUi.InteriorLookState? CaptureActiveInteriorLook137()=>
        InteriorCameraActive&&_interiorLookTarget is {} target?
            new(1,target,_interiorLookYaw,_interiorLookPitch):null;
    private SnapshotUi.InteriorLookState? CaptureSavedInteriorLook137()=>
        _driverCameraMode=="Map view"?_mapInteriorLook137:CaptureActiveInteriorLook137();

    private void RestoreMapInteriorLook137()
    {
        if(_mapInteriorLook137 is not {} look||_mapCameraModeBeforeOverlay is not {} mode||
            !CameraSaveAdmission137.IsInteriorMode(mode))return;
        // UpdateInteriorCamera still checks its actual selected source target;
        // changing vehicle after Map entry resets look by that existing rule.
        _interiorLookTarget=look.Vehicle;
        _interiorLookYaw=look.Yaw;_interiorLookPitch=look.Pitch;
    }

    private void FinishSavedCameraUnderlay137(SnapshotUi ui)
    {
        if(ui.CameraMode!="Map view"||ui.MapCameraModeBeforeOverlay is null)return;
        // The actual source cab/roaming restore ran with its real underlying
        // mode. Publish that source owner, then enter the existing Map lifecycle.
        // EnsureDriverMap may rebuild its own GPU assets; only the real Window
        // restore calls this method. Component checks never replace that owner.
        PublishCameraOwner();
        SetDriverMapVisible(true,true);
        _driverCameraMode="Map view";
    }
}
