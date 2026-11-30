namespace TrainzLab.Engine;

/// <summary>Original Map caption IButton6671e8 idle frame selection.
/// Frame0 is optionmenu_dot and frame1 is its transparent companion. The
/// desktop caller supplies the UI frame delta, independently of train time.</summary>
public sealed class NativeMapOptionsIndicator(float phase=0)
{
    public float Phase {get;private set;}=phase;

    public int Paint(float delta,bool pointerActive)
    {
        // The original hover/held branch paints frame0 without consuming the
        // idle clock. Idle uses strict >2 reset, dropping any overshoot.
        if(pointerActive)return 0;
        Phase+=delta;
        if(Phase>2){Phase=0;return 0;}
        return Phase<=1?0:1;
    }
}
