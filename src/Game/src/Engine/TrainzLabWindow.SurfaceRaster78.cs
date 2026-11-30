using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Exact Simulator DEX552/582: the startup preference resizes the entire
    // SurfaceHolder, not a world-only FBO. Setter586 stores without scaleView.
    // Current native Display13706000/default target and contexta1046580 both
    // retain1258x600; Android's physical game area is3020x1440. See the immutable
    // source/heap joins in artifacts/ui-completion78-20261025/compositor-contract.
    private int _surfaceRasterStartupSetting=3;
    private SceneSurfacePrecision _surfaceRasterPrecision=SceneSurfacePrecision.DesktopRgba8;
    private Vector2i? _surfaceRasterPreviousUiSize;
    private Vector2i _surfaceRasterLastPhysical,_surfaceRasterLastNative;
    private int[] _surfaceRasterLastDrawViewport=Array.Empty<int>();
    private int[] _surfaceRasterLastOutputViewport=Array.Empty<int>();
    private int _surfaceRasterLastDrawFramebuffer,_surfaceRasterLastOutputFramebuffer;
    private string _surfaceRasterLastPath="";
    private int _surfaceRasterFrames;
    private int _surfaceRasterLastEffective98;
    private (Vector2i Display, Vector2i World, int Setting, bool LowEnd)? _loggedWorldRaster98;

    private bool SurfaceRasterRequiresRestart98 => ShellSettings.MobileDisplayPolicy ||
        _surfaceRasterPrecision == SceneSurfacePrecision.OriginalEglRgb565;

    private void InitializeSurfaceRaster()
    {
        _surfaceRasterStartupSetting=_shellSettings.NativeResolutionSetting;
        // Normal PC builds retain the earlier 32-bit UI clarity correction
        // without depending on a preview-launcher environment override.
        // Source EGL565 remains an explicit original-raster comparison mode.
        _surfaceRasterPrecision=Environment.GetEnvironmentVariable("TRAINZLAB_SURFACE_PRECISION83")switch
        {
            null or "" or "desktop"=>SceneSurfacePrecision.DesktopRgba8,
            "original"=>SceneSurfacePrecision.OriginalEglRgb565,
            _=>throw new InvalidDataException("Unknown UI surface precision comparison policy.")
        };
    }

    private void BeginShellSurface(int width,int height,string path,int destinationFramebuffer=0)
    {
#if !TRAINZLAB_ANDROID
        if (destinationFramebuffer == 0 && FramebufferSize is { X: > 0, Y: > 0 } pixels)
        {
            width = pixels.X;
            height = pixels.Y;
        }
#endif
        int setting = ShellActive ? _shellSettings.WorldResolutionSetting98(SurfaceRasterRequiresRestart98,
            _surfaceRasterStartupSetting, _settingsBefore) : 1;
        float factor = ShellSettings.ResolutionScaleFactor(height, setting);
        _sceneResolution.Begin(width,height,factor,destinationFramebuffer,
            ShellActive?_surfaceRasterPrecision:SceneSurfacePrecision.DesktopRgba8);
        _surfaceRasterPreviousUiSize=_ui?.RasterSize;
        if(_ui is not null)_ui.RasterSize=_sceneResolution.Size;
        _surfaceRasterLastPhysical=new(width,height);
        _surfaceRasterLastNative=_sceneResolution.Size;
        _surfaceRasterLastPath=path;
        _surfaceRasterLastEffective98 = setting;
        if (path == "driver" && destinationFramebuffer == 0)
        {
            var sample = (_surfaceRasterLastPhysical, _surfaceRasterLastNative, setting, LowEnd97f10.Enabled);
            if (_loggedWorldRaster98 != sample)
            {
                _loggedWorldRaster98 = sample;
                DebugLog.Add(DebugSeverity.Info, "world-raster", $"display {width}x{height}; " +
                    $"world {_sceneResolution.Size.X}x{_sceneResolution.Size.Y}; " +
                    $"resolution {setting}; low-end {sample.Item4}; anisotropy maximum {Aniso.Max:G}x");
            }
        }
    }

    // Desktop presents the reduced world before drawing its full-resolution UI.
    // Simulator DEX 582 gives Android a single scaled window buffer for world and UI.
    // Android keeps drawable pixel coordinates for layout/input and projects both onto
    // that buffer's raster grid, then enlarges it once in CompleteShellSurface.
    private bool _uiPresented97f2;
    private void PresentWorldForUi97f2()
    {
        if(OperatingSystem.IsAndroid()||_uiPresented97f2||!_sceneResolution.Active||!_sceneResolution.IsResampled)return;
        _sceneResolution.Composite();
        _uiPresented97f2=true;
        if(_ui is not null)_ui.RasterSize=_surfaceRasterLastPhysical;
    }

    private void CompleteShellSurface()
    {
        _surfaceRasterLastDrawViewport=new int[4];
        GL.GetInteger(GetPName.Viewport,_surfaceRasterLastDrawViewport);
        _surfaceRasterLastDrawFramebuffer=GL.GetInteger(GetPName.FramebufferBinding);
        if(!_uiPresented97f2)_sceneResolution.Composite();
        _uiPresented97f2=false;
        _surfaceRasterLastOutputViewport=new int[4];
        GL.GetInteger(GetPName.Viewport,_surfaceRasterLastOutputViewport);
        _surfaceRasterLastOutputFramebuffer=GL.GetInteger(GetPName.FramebufferBinding);
        if(_ui is not null)_ui.RasterSize=_surfaceRasterPreviousUiSize;
        _surfaceRasterFrames++;
    }

    private object SurfaceRasterState()=>new
    {
        startupNativeSetting=_surfaceRasterStartupSetting,
        currentNativeSetting=_shellSettings.NativeResolutionSetting,
        effectiveNativeSetting=_surfaceRasterLastEffective98,
        physicalWidth=_surfaceRasterLastPhysical.X,physicalHeight=_surfaceRasterLastPhysical.Y,
        nativeWidth=_surfaceRasterLastNative.X,nativeHeight=_surfaceRasterLastNative.Y,
        drawViewport=_surfaceRasterLastDrawViewport,outputViewport=_surfaceRasterLastOutputViewport,
        drawFramebuffer=_surfaceRasterLastDrawFramebuffer,outputFramebuffer=_surfaceRasterLastOutputFramebuffer,
        path=_surfaceRasterLastPath,frames=_surfaceRasterFrames,
        precision=_sceneResolution.Precision.ToString(),resampled=_sceneResolution.IsResampled,
        precisionQualification="Actual chosen EGL565/D24S8 component-depth policy; vendor115 storage/dither and destination sample pattern not byte-identity claims",
        uiRasterWidth=_ui?.LastRasterSize.X,
        uiRasterHeight=_ui?.LastRasterSize.Y,
        nativeGlyphDetailReady=_ui?.NativeGlyphDetailReady98,
        compositor=!_sceneResolution.Active?"direct":
            !_sceneResolution.IsResampled?"identity texel copy":
            OperatingSystem.IsAndroid()?"whole-frame linear enlargement":"world linear enlargement before UI"
    };
}
