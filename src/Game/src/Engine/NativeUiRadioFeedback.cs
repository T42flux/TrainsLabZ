namespace TrainzLab.Engine;

/// <summary>Original IRadio69b364 base and pointer feedback branch. The owner
/// supplies its selected/preview state; blink/pulse retain their distinct
/// original clocks. Source frame2 is an authored bitmap, not a universal glow.</summary>
public readonly record struct NativeUiRadioFeedback(int BaseFrame,bool HoverFrame,bool Additive,float Grey,bool BaseAdditive=false)
{
    /// <summary>The common IElement pointer bits consumed by both source
    /// IButton and IRadio painters. The desktop hit owner supplies inside.</summary>
    public static uint PointerState(bool enabled,bool inside,bool held)
        =>!enabled||!inside?0U:held?3U:1U;

    public static NativeUiRadioFeedback Evaluate(bool enabled,bool selected,uint pointerState,bool additiveHover)
    {
        if(!enabled)return new(0,false,false,.2f,true);
        bool hover=!selected&&pointerState!=0;
        return new(selected?1:0,hover,hover&&additiveHover,1);
    }
}
