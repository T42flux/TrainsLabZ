#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

/// <summary>build97-fix4 (user: "i also can't place, make or do anything like make splines etc. on mobile"). The routes open
/// with their "route-layer" locked (flags 3), so every add was refused with only a status line ("Destination original layer
/// is hidden or locked.") that is easy to miss on a phone: nothing seemed to happen. The original asks instead
/// (Surveyor-reference/Layers-and-Properties/IMG_20261020_203708, Data.ja InterfaceTextHandheld $grps_layers_addobj_error):
/// "Error: Cannot add $(OBJ_TYPE) as the currently selected layer ($(LYR_NAME)) is locked or hidden. Would you like to unlock
/// and show this layer?" with tick / X. Tick unlocks and shows the layer; the next tap places.</summary>
public sealed partial class TrainzLabWindow
{
    private const string LockedLayerRefusal97f4 = "Destination original layer is hidden or locked.";
    private long _svLayerPromptPress97f4, _svLayerPrompted97f4 = -1;

    private void PromptLockedLayer97f4(SurveyorEditorDesktop desktop, bool pressed)
    {
        if (pressed) _svLayerPromptPress97f4++;
        if (_svLayerPrompted97f4 == _svLayerPromptPress97f4 || _svDialog96 is not null ||
            _surveyorEditor90 is not { } editor || !desktop.ConsumeStatus98(LockedLayerRefusal97f4)) return;
        _svLayerPrompted97f4 = _svLayerPromptPress97f4;
        bool session = desktop.SessionScope; byte slot = desktop.ActiveLayer;
        string name = "layer";
        try
        {
            var row = editor.Layers(session ? 2 : 1).FirstOrDefault(r => r.Slot == slot);
            if (row is not null) name = System.Text.Encoding.UTF8.GetString(row.NameBytes).TrimEnd('\0');
        }
        catch (Exception error) when (SurveyorInputFailure90(error)) { }
        string tool = desktop.Tool.ToString();
        string type = tool.Contains("Track", StringComparison.Ordinal) || tool.Contains("Spline", StringComparison.Ordinal) ? "spline"
            : tool.Contains("Train", StringComparison.Ordinal) ? "train" : "object";
        string message = "Error: Cannot add " + type + " as the currently selected layer (" + name + ") is locked or hidden.\n" +
                         "Would you like to unlock and show this layer?";
        // The original prompt window is wide (its first line is long); the generic 420-unit warning clipped it.
        var dialog = NewSurveyorDialog96("Warning"); dialog.Hidden.Add("DONT");
        dialog.Dynamic["MESS"] = () => message; dialog.Width = 600; dialog.Height = 90;
        dialog.Ok = () =>
        {
            byte flags = editor.EffectiveLayerFlags(slot);
            if ((flags & 2) != 0) editor.SetLayerLocked(slot, false);
            if ((flags & 4) != 0) editor.ToggleEffectiveLayerVisibility28(slot);
            _shellMessage = "Layer " + name + " unlocked and shown.";
        };
        ShowSurveyorDialog96(dialog);
    }
}
#endif
