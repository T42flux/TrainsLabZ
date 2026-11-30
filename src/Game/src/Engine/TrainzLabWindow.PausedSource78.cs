using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    internal readonly record struct PausedNativeRect78(float X,float Y,float Width,float Height);
    private PausedNativeRect78 _pausedSourceRect78;
    private Vector2i _pausedSourceRaster78;
    private float _pausedSourceAdvance78;
    private int _pausedSourcePaints78;
    internal const uint PausedSourceFontFlags78=0x185;

    // Native44c36c's Paused branch, not its following optional debug branch:
    // TextWidth28a154 returns3*advance; scale289a88=(213.333328,160),
    // translate289a20=(6400,(H-15)*480), setup28c014 units=(640,480).
    // Flat draw28e2c0 centres the16px glyph quad about sourceY. Point28b650
    // applies floorf(value+.001) in the captured display modes (snap01,bias0).
    // Retain the actual float operations rather than fitting physical pixels.
    internal static PausedNativeRect78 SourcePausedRect78(int width,int height,float advance)
    {
        float measured=advance*3f;
        float x=(width+measured*-.5f)*.5f*3f;
        float y=-height*.5f*3f-16f*3f*.5f;
        float scaledX=x*213.3333282470703f,scaledY=y*160f;
        float translatedX=6400f+scaledX,translatedY=(height-15f)*480f+scaledY;
        float nativeX=translatedX*(1f/640f),nativeY=translatedY*(1f/480f);
        return new(MathF.Floor(nativeX+.001f),MathF.Floor(nativeY+.001f),advance+1f,16f);
    }

    private void DrawSourcePaused78(float width,float height)
    {
        if(_ui is null)return;
        Vector2i raster=_ui.RasterSize??_ui.LastRasterSize;
        if(raster.X<=0||raster.Y<=0)return;
        float advance=_ui.AndroidTextWidth("Paused",1,PausedSourceFontFlags78);
        PausedNativeRect78 rect=SourcePausedRect78(raster.X,raster.Y,advance);
        float sx=width/raster.X,sy=height/raster.Y;
        // Shell paints the source pause word after the Driver HUD. Do not let
        // that late status pass cover an actual floating QuickDrive surface.
        if(_quickDriveTipOpen)return;
        if(_quickDriveOpen&&!_quickDriveMinimized)
        {
            var box=CurrentQuickDriveDialogRect83(width,height);
            float px=rect.X*sx,py=rect.Y*sy;
            if(px<box.X+box.W&&px+rect.Width*sx>box.X&&py<box.Y+box.H&&py+rect.Height*sy>box.Y)return;
        }
        _ui.AndroidText(rect.X*sx,rect.Y*sy,"Paused",PausedInk,1,sx,sy,PausedSourceFontFlags78);
        _pausedSourceRect78=rect;_pausedSourceRaster78=raster;
        _pausedSourceAdvance78=advance;_pausedSourcePaints78++;
    }

    private (int X0,int Y0,int X1,int Y1) PausedSourcePhysicalBounds78(int width,int height)
    {
        Vector2i raster=SceneResolutionTarget.ScaledSize(width,height,
            ShellSettings.ResolutionScaleFactor(height,_surfaceRasterStartupSetting));
        PausedNativeRect78 rect=SourcePausedRect78(raster.X,raster.Y,47f);
        float sx=width/(float)raster.X,sy=height/(float)raster.Y;
        return ((int)MathF.Floor(rect.X*sx),(int)MathF.Floor(rect.Y*sy),
            (int)MathF.Ceiling((rect.X+rect.Width)*sx),(int)MathF.Ceiling((rect.Y+rect.Height)*sy));
    }

    private object PausedSourceState78()=>new
    {
        font="font21 / original N3vFont fixed14f SANS",fontFlags=PausedSourceFontFlags78,
        native=new[]{_pausedSourceRaster78.X,_pausedSourceRaster78.Y},
        nativeRect=new[]{_pausedSourceRect78.X,_pausedSourceRect78.Y,_pausedSourceRect78.Width,_pausedSourceRect78.Height},
        advance=_pausedSourceAdvance78,ink=new[]{PausedInk.X,PausedInk.Y,PausedInk.Z,PausedInk.W},
        paints=_pausedSourcePaints78,
        qualification="Original CPU font/context operations and retained glyph pixels; desktop output mapping and current driver/compositor sampling remain separately measured"
    };
}
