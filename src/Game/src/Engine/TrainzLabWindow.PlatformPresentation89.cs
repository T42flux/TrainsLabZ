namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Android has a touch UI even while idle. A desktop touch/pen stream can
    // opt into touch controls; a narrow desktop viewport alone never does.
    private bool TouchPresentation89 => OperatingSystem.IsAndroid() || _pointerRouter.IsTouch;
}
