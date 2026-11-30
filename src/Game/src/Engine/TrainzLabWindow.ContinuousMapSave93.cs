namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private static ContinuousMapSaveAdmission93.Prepared? ValidateContinuousMapSave93(SnapshotUi ui)
    {
        if(ui is null)throw new InvalidDataException("Saved UI state is absent.");
        return ContinuousMapSaveAdmission93.Prepare(ui.ContinuousMap93,ui.RoamingCamera,ui.CameraMode);
    }
}
