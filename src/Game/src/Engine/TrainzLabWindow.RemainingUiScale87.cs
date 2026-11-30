using System;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool RemainingMobileScale87=>OperatingSystem.IsAndroid()&&!_shellReferenceSize.HasValue;
    private float QuickDriveScale87(float h)
    {
        // Keep100% and desktop/reference geometry byte-for-byte compatible.
        if(!RemainingMobileScale87)return MathF.Max(.2f,h/1440f);
        return RemainingUiScale87.FixedWindowScale(MathF.Max(.2f,MobileUiMetricHeight87(h)/1440f),
            ShellUiW,h,QdOuterNativeW*QdFrameSkinScale,QdOuterNativeH*QdFrameSkinScale);
    }
    private float RemainingFixedScale87(float w,float h,float nativeWidth,float nativeHeight,float requested)
        =>RemainingUiScale87.FixedWindowScale(requested,w,h,nativeWidth,nativeHeight);
    private (float X,float Y,float W,float H,float S) RemainingFloatingBounds87(float w,float h,
        float nativeWidth,float nativeHeight,float requested,float x,float y)
    {
        float s=RemainingFixedScale87(w,h,nativeWidth,nativeHeight,requested);
        var r=RemainingUiScale87.FixedWindow(0,0,nativeWidth,nativeHeight,s,w,h);
        return(Math.Clamp(x,0,MathF.Max(0,w-r.W)),Math.Clamp(y,0,MathF.Max(0,h-r.H)),r.W,r.H,s);
    }
    private (float X,float Y,float W,float H) ScaledQuickDriveDialogRect87(float w,float h)
    {
        if(!RemainingMobileScale87)return QuickDriveDialogRect(w,h);
        // Fit only the presentation's default anchor. CurrentQuickDriveDialogRect83
        // still adds the exact retained native client offsets*density afterwards.
        // No stored endpoint, resize permission, native packing or drag law changes.
        return RemainingUiScale87.FixedWindow(QdOuterNativeX*QdFrameSkinScale,QdOuterNativeY*QdFrameSkinScale,
            QdOuterNativeW*QdFrameSkinScale,QdOuterNativeH*QdFrameSkinScale,QuickDriveScale(h),w,h);
    }
    private void LayoutFreeCameraPad87(float w,float h,bool rotate)
    {
        var r=RemainingMobileScale87?RemainingUiScale87.TouchPad(w,h,MobileUiMetricHeight87(h),rotate)
            :(61f*h/763f,(rotate?285f:163f)*h/763f,81f*h/763f,81f*h/763f);
        if(rotate)DriverButton("hud-free-look","Rotate camera in place (locked look)",r.Item1,r.Item2,r.Item3,r.Item4,
            EnterFreeCameraLockedLook,FreeCameraButtonAtlasAsset);
        else DriverButton("hud-free-move","Move camera (free roam)",r.Item1,r.Item2,r.Item3,r.Item4,
            EnterFreeCameraRoaming,FreeCameraButtonAtlasAsset);
    }
}
