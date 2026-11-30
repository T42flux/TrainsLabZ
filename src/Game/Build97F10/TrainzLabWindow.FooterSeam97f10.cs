using System;
using System.Collections.Generic;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97-fix10 (user: "the tickbox is correct but how its blended in is wrong, there is a seam that needs fixing on
/// all of them"). The tick/cross footer plate (hud_standard-buttons.png 0,190 120x52, the recovered standard-buttons insert)
/// is drawn over the dialog frame's bottom band. Measured on the Settings window (runs/ui-10a): rows match the frame, but the
/// plate's left edge column was 15-24 brighter (118 vs 102 ...) and its top-right showed a light mark: the buttons atlas was
/// the only dialog atlas still sampled with GL_REPEAT, so the plate's outer texels blended with the opposite atlas edge and
/// with the button cells above it. The atlas now clamps (as hud_standard-dialog.png already did) and the plate's OUTER edges
/// sample half a texel inside its own pixels (no neighbouring artwork); interior 9-slice joins are unchanged.
/// Second cause, on frames drawn from the 98-row frame source: the plate is placed for the 99-row browser frame (64 units
/// above the bottom), one source row too high, so its rim stepped against the frame's rim (plate row r = frame row r+35,
/// column c = c+128, measured in the two atlases). The plate now snaps its band to the frame it sits on.</summary>
public sealed partial class TrainzLabWindow
{
    private readonly List<(Vector4 Box,float SourceHeight,float ScaleY)> _dialogFrames97f10=new();
    /// <summary>Called for every hud_standard-dialog.png frame (source from row 0) the UI draws.</summary>
    private void NoteDialogFrame97f10(float x,float y,float w,float h,float sourceHeight,float top,float bottom,float scale)
    {
        if(!(h>0)||!(top+bottom>0))return;
        float ys=MathF.Min(scale,h/(top+bottom));
        var box=new Vector4(x,y,w,h);
        for(int i=_dialogFrames97f10.Count-1;i>=0;i--)if(_dialogFrames97f10[i].Box==box){_dialogFrames97f10.RemoveAt(i);}
        _dialogFrames97f10.Add((box,sourceHeight,ys));
        if(_dialogFrames97f10.Count>24)_dialogFrames97f10.RemoveAt(0);
    }
    /// <summary>The plate's y with its band row (source 50) on the frame's band row (source 85), when it sits on a recorded frame.</summary>
    private float SnapFooterPlate97f10(float x,float y,float width,float density)
    {
        float right=x+width+8*density,bottom=y+52*density;
        float best=float.PositiveInfinity,result=y;
        for(int i=_dialogFrames97f10.Count-1;i>=0;i--)
        {
            var (box,sourceHeight,ys)=_dialogFrames97f10[i];
            float frameRight=box.X+box.Z,frameBottom=box.Y+box.W;
            float dRight=MathF.Abs(frameRight-right),dBottom=MathF.Abs(frameBottom-(bottom+12*density));
            if(dRight>2*density||dBottom>3*density||dRight+dBottom>=best)continue;
            // frame source row 86 starts at frameBottom-(sourceHeight-86)*ys; plate source row 51 starts at y+51*density
            float snapped=frameBottom-(sourceHeight-86)*ys-51*density;
            if(MathF.Abs(snapped-y)>2.5f*density)continue;
            best=dRight+dBottom;result=MathF.Abs(snapped-y)<.25f*density?y:snapped; // sub-pixel agreement keeps the caller's value
        }
        return result;
    }
    /// <summary>The footer plate exactly as SkinSlice drew it (same 9-slice, borders 40/14/20/24), sampled from its own copy
    /// (res sv97f10_footer_plate.png: the shipped atlas' 120x52 plate with a 1-texel copied border, clamped), so its
    /// edges never pick up neighbouring atlas art. Without the copy the atlas region is used as before.</summary>
    private void DrawFooterPlate97f10(float x,float y,float width,float density)
    {
        y=SnapFooterPlate97f10(x,y,width,density);
        float sx=0,sy=190;UiImage? im=_ui?.Res97f10("sv97f10_footer_plate.png");
        if(im is not null){sx=1;sy=1;}
        else if(Art("hud_standard-buttons.png") is UiImage atlas)im=atlas;
        else return;
        const float sw=120,sh=52,left=40,top=14,right=20,bottom=24;
        float h=52*density;
        float[] a={0,left,sw-right,sw},b={0,top,sh-bottom,sh};
        float xs=MathF.Min(density,width/(left+right)),ys=MathF.Min(density,h/(top+bottom));
        float[] dx={x,x+left*xs,x+width-right*xs,x+width},dy={y,y+top*ys,y+h-bottom*ys,y+h};
        for(int j=0;j<3;j++)for(int i=0;i<3;i++)
            if(dx[i+1]>dx[i]&&dy[j+1]>dy[j])
                _ui!.ImageRegion(im,dx[i],dy[j],dx[i+1]-dx[i],dy[j+1]-dy[j],sx+a[i],sy+b[j],a[i+1]-a[i],b[j+1]-b[j],Vector4.One);
    }
}
