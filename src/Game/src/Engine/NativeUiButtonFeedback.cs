namespace TrainzLab.Engine;

/// <summary>Shared discrete pointer state. Each painter supplies its own skin;
/// IRadio blend flags and optional IButton pulse are not ordinary button defaults.
/// The source IElement bits are 0 outside, 1 inside, and 3 held inside.</summary>
public readonly record struct NativeUiButtonFeedback(bool Enabled,uint Pointer,bool Selected)
{
    public bool Hovered=>Enabled&&(Pointer&1)!=0;
    public bool Pressed=>Enabled&&(Pointer&2)!=0;
    public bool Highlighted=>Enabled&&(Selected||Hovered);
    public int StandardColumn=>!Enabled?96:Pressed?64:Hovered?32:0;
    public string BrowserSuffix=>!Enabled?"-disabled":Pressed?"-click":Hovered?"-mouseover":"";
    // For a caller's authored off/on skin, both inside pointer states use on.
    // This is not a generic IButton frame rule: source flag9d5 can select a
    // tinted frame0 instead (captured Map button10196 is such an owner).
    public string OnOff=>Hovered?"on":"off";
}
