using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Source: Base.ja 30501:12021. Keep edge pixels and corner notches rigid;
    // stretch only the center spans, as the original window skin does.
    private void SkinSlice(string file,float x,float y,float w,float h,
        float sx,float sy,float sw,float sh,float left,float top,float right,float bottom,float scale=1)
    {
        if(Art(file) is not UiImage im)return;
        if(sy==0&&sh>=98&&file=="hud_standard-dialog.png")NoteDialogFrame97f10(x,y,w,h,sh,top,bottom,scale); // build97-fix10: footer plates snap to it
        float[] a={0,left,sw-right,sw},b={0,top,sh-bottom,sh};
        float xs=MathF.Min(scale,w/(left+right)),ys=MathF.Min(scale,h/(top+bottom));
        float[] dx={x,x+left*xs,x+w-right*xs,x+w},dy={y,y+top*ys,y+h-bottom*ys,y+h};
        for(int j=0;j<3;j++)for(int i=0;i<3;i++)
            if(dx[i+1]>dx[i] && dy[j+1]>dy[j])
                _ui!.ImageRegion(im,dx[i],dy[j],dx[i+1]-dx[i],dy[j+1]-dy[j],sx+a[i],sy+b[j],a[i+1]-a[i],b[j+1]-b[j],Vector4.One);
    }
    /// <summary>The standard dialog frame without the baked title plate. The
    /// reference delete dialog has a frame, a close X and no title text, so it
    /// must not draw a title plate at all.</summary>
    private void NativeDialogFrame(float x,float y,float w,float h,float scale=1)
        => SkinSlice("hud_standard-dialog.png",x,y,w,h,0,0,256,98,90,32,90,30,scale);
    // Actual NewBrowser -> lyrWindowFrame::Paint (66fd88 ->199458):
    // index0,256x99, rigid91/45/95/45, colour/alpha1. The original
    // uploaded RGBA pixels exactly match this atlas, including glass alpha.
    // Keep this recovered browser contract separate from other dialog kinds.
    private void NativeBrowserFrame(float x,float y,float w,float h,float scale=1)
        => SkinSlice("hud_standard-dialog.png",x,y,w,h,0,0,256,99,91,45,95,45,scale);
    // Keep the y40 inset-panel corner arcs rigid in titleless quit/delete.
    private void NativeInsetDialogFrame(float x,float y,float w,float h,float scale=1)
        => SkinSlice("hud_standard-dialog.png",x,y,w,h,0,0,256,98,90,48,90,48,scale);
    private void NativeDialog(float x,float y,float w,float h,string title,float scale=1)
    {
        NativeDialogFrame(x,y,w,h,scale);
        float tw=MathF.Max(110,_ui!.TextWidth(title,.9f)+30)*scale;
        if(Art("hud_standard-dialog.png") is UiImage im)
            _ui.ImageRegion(im,x+(w-tw)/2,y+3*scale,tw,17*scale,96,156,127,18,Vector4.One);
        _ui.Text(x+(w-_ui.TextWidth(title,.9f*scale))/2,y+3*scale,title,ShellInk,.9f*scale);
    }
    // Save Driver Session retains the atlas's inset-panel corner curves.
    // Source y40..59 contains that panel; stretching y32..68 turns its
    // top/bottom corner arcs into an oval on a tall save window. Split
    // through the flat y48..50 interior instead. Other dialog skins keep
    // their existing composition. Original reference: 20 October 19:39:11.
    private void NativeSaveDriverDialog(float x,float y,float w,float h,string title,float scale=1)
    {
        NativeInsetDialogFrame(x,y,w,h,scale);
        // Original3020x1440: dark core x1311..1704 (393px). The atlas
        // crop's corresponding core is x3..119 of127, so its complete draw
        // width is393*127/116, not393 plus guessed edge padding. Independent
        // per-row thresholds retain the failed407px comparison. The title's
        // native Skia text position is independent of this asymmetric insert.
        float nativeScale=w/1121f,tw=430.26724f*nativeScale;
        if(Art("hud_standard-dialog.png") is UiImage im)
            _ui!.ImageRegion(im,x+(w-tw)/2+7.47f*nativeScale,y+3*scale,tw,17*scale,96,156,127,18,Vector4.One);
        _ui!.AndroidText(x+(w-_ui.AndroidTextWidth(title,scale))/2+.6f*scale,
            y+3*scale,title,Vector4.One,scale);
    }
    private void NativeWell(float x,float y,float w,float h,float scale=1)
        =>SkinSlice("hud_background-well.png",x,y,w,h,0,0,16,16,4,4,4,4,scale);
    private void NativeMenu(float x,float y,float w,float h,float scale=1)
        =>SkinSlice("hud_elements.png",x,y,w,h,0,32,128,44,5,5,5,5,scale);
    // The small Main menu control uses the button strip, not the dropdown panel.
    private void NativeMenuButton(float x,float y,float w,float h,float scale=1)
        =>SkinSlice("hud_elements.png",x,y,w,h,0,0,128,18,5,5,5,5,scale);
    // Captured lyrMenuBar3a0844 and its actual39fa64 Main menu painter:
    // source bar(0,32,128,43), button(0,75,21,21), rigid4/4/5/5.
    // Keep these authored menu-bar pieces separate from dropdown/toolbar skins.
    private void NativeAuthoredMenuBar(float w,float density)
        =>SkinSlice("hud_elements.png",0,0,w,36*density,0,32,128,43,4,4,4,4,density);
    private void NativeAuthoredMenuButton(float density,bool active=false)
        =>SkinSlice("hud_elements.png",10*density,6*density,118*density,25*density,
            active?21:0,75,21,21,4,4,5,5,density);
    // Recovered Base.ja 30501:12021 standard-buttons footer insert. It carries
    // the rounded raised shoulder absent from the standard-dialog frame skin.
    // Preserve this piece's alpha, including the curved transition and shadow.
    private void NativeRaisedDialogFooter(float x,float y,float scale)
        => NativeRaisedDialogFooter(x,y,120*scale,scale);
    /// <summary>Original standard-buttons corner with its curved shoulder and
    /// right rim held rigid. A single-button footer compresses only the flat
    /// middle; stretching the whole insert changes the shoulder's angle.</summary>
    private void NativeRaisedDialogFooter(float x,float y,float width,float scale)
        =>DrawNativeDialogFooterPlate926(x,y,width,scale);
    // Actual QuickDrive BS_OK5 lyrDialogOverlay66ea3c first199458 packet:
    // source120x52 at0,190; borders40/14/20/24; localLTRB40,0..120,52.
    // Its plate is80x52, distinct from the containing120x52 overlay. Keep
    // this caller-specific contract separate from other dialog footer skins.
    private void NativeQuickDriveOkFooter(float x,float y,float density)
        =>DrawNativeDialogFooterPlate926(x,y,80*density,density);
    /// <summary>Recovered standard-buttons atlas, 32px cells: rows0=back,
    /// 32=forward,64=confirm,96=cancel. The native off/over/on/disabled cells
    /// are separate artwork, rather than a synthetic glow over the idle icon.</summary>
    private void NativeStandardDialogButton(string id,float x,float y,float size,int row)
    {
        if(Art("hud_standard-buttons.png") is not UiImage im)return;
        UiControl? control=_shellControls.FirstOrDefault(c=>c.Id==id);
        var state=control is null?new NativeUiButtonFeedback(true,0,false):UiButtonFeedback(control);
        int column=state.StandardColumn;
        _ui!.ImageRegion(im,x,y,size,size,column,row,32,32,Vector4.One);
        RecordUiButtonPaint(control,state,"hud_standard-buttons.png",column,row);
    }
    private void NativeDialogButton(string file,float x,float y,float size)
        =>DriverImage(file,x,y,size,size);

    // Original config DlgWantSave texture6291 -> native0x5a5f4c initializer ->
    // Data.ja Surveyor/GUI/norm_but_off.tga (and its actual on-state companion).
    // The earlier synthetic twelve-band capsule discarded the source's rim,
    // alpha and face. Original native quad1025,737/242x76 registers at r=.9881;
    // its visible217x59 core starts1036,745. Callers supply that visible box.
    private void NativePill(float x, float y, float w, float h, float scale, float brighten = 1f)
    {
        string file=brighten==1f?"hud_native_pill_off.png":"hud_native_pill_on.png";
        if(Art(file) is UiImage im)
            _ui!.Image(im,x-w*(11f/217f),y-h*(8f/59f),
                w*(242f/217f),h*(76f/59f),Vector4.One);
    }

    // Config texture6271 -> native0x5a49ec -> Surveyor/GUI/ErrorIcon.tga.
    // Original77x77 quad1025,629 registers at r=.98884, including its alpha.
    private void NativeNoEntryIcon(float x,float y,float size)
    {
        if(Art("hud_native_error.png") is UiImage im)
            _ui!.Image(im,x,y,size,size,Vector4.One);
    }
}
