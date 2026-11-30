using System.Globalization;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Root inserts this in ShellHandleEscape after the genuine confirmation/
    // award checks. Settings and source-help retain their existing ownership.
    private bool HandleBuild93UiBack()
    {
        if(_shellSettingsOpen||_driverSettingsOpen||_sourceHelpOpen78)return false;
        if(_surveyorNavigationHelp93){CloseSurveyorNavigationHelp93();return true;}
        if(DriverFindVisible98&&_driverFindTypeOpen93&&!SessionBrowserOwnsInput83)
        {_driverFindTypeOpen93=false;return true;}
        if(_browserDeleteConfirm){CloseBrowserDelete93();return true;}
        if(BrowserPage&&_driverHelpOpen){_driverHelpOpen=false;return true;}
        if(BrowserPage&&_browserPopup){_browserPopup=false;return true;}
        if(_shellState==ShellStateKind.MainMenu&&_browserSaved){CloseBrowserSaves93();return true;}
        if(_shellState==ShellStateKind.Sessions&&_browserRouteSaves93)
        {_browserRouteSaves93=false;_browserSave=null;return true;}
        return false;
    }
    internal static string FormatGradient93(bool available,float percent)
        =>!available||!float.IsFinite(percent)?"—":percent.ToString("0.0",CultureInfo.InvariantCulture)+"%";

    private void DrawMapDriverLabel93(Vector2 anchor,string name,float w,float h)
    {
        if(_ui is null||string.IsNullOrWhiteSpace(name))return;
        // Actual3bc3f0 queue and returned3b85e4 painter use the named minimap
        // font through the C++640/480 context, not a constant screen-text size.
        // JNI remains the existing14px provider; only this role is transformed.
        float nativeGlyph=Build93UiPresentation.MapConsistNativeGlyphScale93(_mapScale);
        Vector2 glyph=MapView.ToPixels(new Vector2(nativeGlyph));
        Vector2 offset=MapView.ToPixels(new Vector2(6400,0));
        float width=_ui.AndroidTextWidth(name,1,0x181u)*glyph.X+glyph.X;
        float height=16*glyph.Y,left=anchor.X+offset.X,top=anchor.Y;
        // Map text belongs to the projected consist, not a screen-edge HUD.
        // Clamping an offscreen train to the viewport invented a detached label
        // at the bottom edge in actual British r2. Keep the true anchor and let
        // the existing Map/label clips trim partially visible text naturally.
        if(!Build93UiPresentation.MapDriverLabelIntersects(left,top,
            width,height,w,h,DriverMenuHeight83))return;
        // Parent Map clip owns the viewport. The native label painter has no
        // black rectangular backing or arbitrary per-label character crop.
        _ui.AndroidText(left,top,name,Vector4.One,1,glyph.X,glyph.Y,0x181u,snapNativeRaster:false);
    }
}

internal static class Build93UiPresentation
{
    // Native3bc3f0: clamp((zoom-200)/3840*1.5,.15,.3)*640, followed
    // by TTFont.Print's3fold metrics. NativeMapView supplies each pixel axis.
    internal static float MapConsistNativeGlyphScale93(float zoom)
        =>Math.Clamp(((zoom-200f)/3840f)*1.5f,.15f,.3f)*640f*3f;
    internal static bool MapDriverLabelIntersects(float left,float top,float width,float height,
        float viewportWidth,float viewportHeight,float toolbarBottom)
        =>float.IsFinite(left)&&float.IsFinite(top)&&width>0&&height>0&&
            left<viewportWidth&&top<viewportHeight&&left+width>0&&top+height>toolbarBottom;
    internal static bool ShowColoredEditingMarkers(bool map,bool surveyor)=>map||surveyor;
    internal static bool ShowCouplerActions(bool map,bool mapTransition)=>!map&&!mapTransition;
    internal static string SnapshotTitle(string? title)=>string.IsNullOrWhiteSpace(title)?"game-state-snapshot":title;
    internal static string Distance(float metres)=>!float.IsFinite(metres)||metres<0?"—":
        metres>=1000?(metres/1000).ToString("0.0",CultureInfo.InvariantCulture)+" km":
        MathF.Round(metres).ToString("0",CultureInfo.InvariantCulture)+" m";
    internal static readonly (string Key,string Label,string Meaning)[] NavigationHelp=
    [
        ("forward","Forward","Continue to the marked destination."),
        ("left","Left","Follow the objective toward the left-hand destination."),
        ("right","Right","Follow the objective toward the right-hand destination."),
        ("stop","Stop","Stop at the marked destination."),
        ("turnaround","Turn around","Change direction as required by the objective."),
        ("load","Load","Load the required vehicles at the marked industry."),
        ("unload","Unload","Unload the required cargo at the marked industry."),
        ("couple","Couple","Couple to the vehicles identified by the objective."),
        ("decouple","Decouple","Separate the vehicles identified by the objective.")
    ];
}
