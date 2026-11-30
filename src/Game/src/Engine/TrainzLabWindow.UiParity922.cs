namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void DrawQuickDriveMenuButton922(UiControl control,float density)
    {
        // Preserve the recovered native menu-button artwork. Register the
        // current control at its actual paint owner, as other source widgets do;
        // the old dropdown/restore branches omitted all hover/held bookkeeping.
        NativeMenuButton(control.X,control.Y,control.W,control.H,density);
        RecordUiButtonPaint(control,UiButtonFeedback(control),"hud_elements.png");
    }
}
