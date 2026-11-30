using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Original DriverModule CreateSpeedPanel: STYLE_HUD_FRAME,183x58.
    // Actual original Browser size/position sequence clamps top35 to36;
    // its GetWindowBottom is94, then ScriptHUD adds its116-high Browser.
    // Preserve the existing uniform HUD viewport adapter and text transform.
    // These are outer source rectangles, not the bright interior rim bounds.
    private static (float X,float Y,float W,float H) DriverHudPlateBounds111(
        float w,float h,bool next)
    {
        var (_,y,scale)=DriverHudTransform(w,h);
        float density=2.4f*scale;
        return (w-183f*density,y+(next?94f:36f)*density,
            183f*density,(next?116f:58f)*density);
    }

    // Real11lyrHUDFrame66ef60 ->66f0b0 ->199458, style3:
    // texture index2,elements(0,32,128,43), four4px rigid borders,RGBA1.
    // Use the retained native texture, including its gradient and corners.
    // Other DriverPanel callers retain their separate historical painter.
    private void DrawDriverHudPlate111((float X,float Y,float W,float H) bounds,
        float density)
        =>SkinSlice("hud_elements.png",bounds.X,bounds.Y,bounds.W,bounds.H,
            0,32,128,43,4,4,4,4,density);
}
