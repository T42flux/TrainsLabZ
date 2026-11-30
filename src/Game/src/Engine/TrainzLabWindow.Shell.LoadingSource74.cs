using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original Data.ja Loading HTML component geometry. The source table
/// emits these logical quads in the genuine 1258x600 DesktopLayer. The desktop
/// viewport adapter retains the original minimum 600-line logical canvas.</summary>
internal static class NativeLoadingLayout74
{
    internal const float LogicalHeight = 600f;
    internal const uint CaptionFontFlags = 0x84u;
    internal static float Density(float height) => height / LogicalHeight;
    internal static (float X,float Y,float W,float H) Logo(float height)
    {
        float d=Density(height);
        return (0,30*d,512*d,128*d);
    }
    internal static (float X,float Y,float W,float H) Footer(float width,float height)
    {
        float d=Density(height);
        return (0,518*d,MathF.Max(0,MathF.Floor(width/d)-3)*d,80*d);
    }
    internal static float CaptionLeft(float tableWidth,float textAdvance)
    {
        // The source HTML has49% / natural /49% cells, each with padding32.
        //4b29e8 adds the percentage preference before both padding passes.
        //4b4394 reduces each column by trunc(.9+excess*elastic/totalElastic).
        // This can overshoot the requested width; do not re-centre afterwards.
        float side=tableWidth*.49f;
        side+=64f;side+=64f;
        float middle=textAdvance+65f,minimumMiddle=textAdvance+64f;
        float preferred=side+middle;preferred+=side;
        float minimum=64f+minimumMiddle;minimum+=64f;
        float available=MathF.Max(tableWidth,minimum);
        if(available<preferred)
        {
            float elastic=preferred-minimum;
            if(elastic>0)
            {
                float excess=MathF.Min(preferred-available,elastic);
                float share=(side-64f)/elastic;
                float reduction=excess*share;reduction+=.9f;
                side-=(int)reduction;
            }
        }
        return side+32f;
    }
    //4adfe4 divides by the stored binary32 formatter scale. Multiplication
    //by3 is algebraically equivalent but produces a different final float word.
    internal static float CaptionFontX(float tableWidth,float textAdvance)
        =>CaptionLeft(tableWidth,textAdvance)/(1f/3f);
}

public sealed partial class TrainzLabWindow
{
    private const string LoadingSourceBackground74="loading_source_driver74.jpg";
    private const string LoadingSourceLogo74="loading_source_logo74.png";
    private UiImage? _loadingSourceBackground74,_loadingSourceLogo74;
    private (float X,float Y,float W,float H) _loadingSourceLogoDraw74,_loadingSourceFooterDraw74;
    private (float X,float Y,float W,float H) _loadingSourceCaptureLogo74,_loadingSourceCaptureFooter74;

    private void EnsureLoadingSource74()
    {
        string directory=Path.Combine(AppContext.BaseDirectory,"ui");
        _loadingSourceBackground74??=_ui!.Load(Path.Combine(directory,LoadingSourceBackground74));
        _loadingSourceLogo74??=_ui!.Load(Path.Combine(directory,LoadingSourceLogo74));
    }

    private void LayoutSourceLoading74(float w,float h)
    {
        float d=NativeLoadingLayout74.Density(MobileUiMetricHeight87(h));
        AddControl(new UiControl{Id="loading-menu",Text="Main menu",
            X=10*d,Y=6*d,W=118*d,H=25*d,OnClick=()=>{_driverHelpOpen=false;_browserPopup=!_browserPopup;}});
        // DlgMenuBar's actual Help6261 source radio is enabled by its constructor.
        // The same original HelpMode search owner serves Loading and browsers.
        AddControl(new UiControl{Id="loading-help",Text="Help",
            X=w-47*d,Y=5*d,W=26*d,H=26*d,
             Icon=Art("hud_native_help6261_frame0.png"),Selected=_driverHelpOpen||_sourceHelpOpen78,
             OnClick=()=>{_browserPopup=false;_driverHelpOpen=!_driverHelpOpen;}});
        // Build93's newer explicit header rule: no pre-reveal camera, Tools or
        // QuickDrive controls, including disabled/invisible hit targets.
        if(_driverHelpOpen)LayoutLoadingHelp93(w);
        LayoutSourceHelp78(w,h);
        if(_browserPopup)LayoutLoadingExitPopup926(w,h);
    }

    private void DrawSourceLoading74(float w,float h)
    {
        EnsureLoadingSource74();float d=NativeLoadingLayout74.Density(MobileUiMetricHeight87(h));
        // Build 98: Driver loads draw Trainz Driver's loading_driver_phone.html (TrainzLabWindow.DriverLoading98.cs).
        // Surveyor loads keep this layout, which is the original loading_surveyor.html, on bg_surveyor.jpg; the
        // steam train stays there as the port's own addition at the user's position.
        if(!SurveyorLoading98)DrawDriverLoadingPage98(w,h,d);
        else
        {
        // The separate first HTML body uses width=100%,height=100%. The original
        // 256-square image is deliberately stretched on both axes by the source.
        var background98=_ui!.Res97f10(LoadingSurveyorBackground98)??_loadingSourceBackground74!;
        _ui.Image(background98,0,0,w,h,Vector4.One);
        var logo=NativeLoadingLayout74.Logo(MobileUiMetricHeight87(h));_loadingSourceLogoDraw74=logo;
        _ui.Image(_loadingSourceLogo74!,logo.X,logo.Y,logo.W,logo.H,Vector4.One);
        DrawSteamLoading93(w,h);
        // Original table-only component: logo0,30..512,158; footer0,518..1255,598,
        // RGBA0,0,0,64/255. Padding32 and natural128 logo determine this geometry.
        var footer=NativeLoadingLayout74.Footer(w,h);_loadingSourceFooterDraw74=footer;
        _ui.Rect(footer.X,footer.Y,footer.W,footer.H,new(0,0,0,64f/255f));
        float captionWidth=_ui.AndroidTextWidth(LoadingBandText,d,NativeLoadingLayout74.CaptionFontFlags);
        float captionLeft=NativeLoadingLayout74.CaptionFontX(footer.W/d,captionWidth/d)*(d/3f);
        _ui.AndroidText(footer.X+captionLeft,footer.Y+32*d,LoadingBandText,
            Vector4.One,d,1,1,NativeLoadingLayout74.CaptionFontFlags);
        }

        NativeAuthoredMenuBar(w,d);
        UiControl? menu=_shellControls.FirstOrDefault(c=>c.Id=="loading-menu");
        bool menuActive=menu is not null&&(UiHover(menu)||UiDown(menu)||_browserPopup);
        NativeAuthoredMenuButton(d,menuActive);
        DrawBrowserMenuLabel(w,menuActive,d);
        UiControl? help=_shellControls.FirstOrDefault(c=>c.Id=="loading-help");
        DrawSourceHelpRadio78(help,w,h);
        if(_driverHelpOpen)DrawBrowserHelp93(w);
        DrawSourceHelp78(w,h);
        if(_browserPopup)DrawLoadingExitPopup926(w,h);
    }

    private void LayoutLoadingHelp93(float w)
    {
        float scale=DriverToolbarScale;
        DriverButton("hud-help-0","How to play",w-242*scale,48*scale,238*scale,42*scale,()=>
        {_driverHelpOpen=false;SetSourceHelpMode78(true);});
        _shellControls[^1].FontScale=scale;
        DriverButton("hud-help-1","Visit Auran website",w-242*scale,90*scale,238*scale,42*scale,()=>
        {_driverHelpOpen=false;OpenAuranWebsite93();});
        _shellControls[^1].FontScale=scale;
    }

    // The Loading MenuBar is still present while route resources are admitted.
    // Its only command is Exit. Opening it must not cancel the background load.
    private (float X,float Y,float W,float H,float D) LoadingExitPopupBounds926(float h)
    {
        float d=NativeLoadingLayout74.Density(MobileUiMetricHeight87(h));
        float width=MathF.Max(160,_ui!.AndroidTextWidth("Exit",1,0x101u)+26);
        return(10*d,36*d,width*d,44*d,d);
    }
    private void LayoutLoadingExitPopup926(float w,float h)
    {
        var b=LoadingExitPopupBounds926(h);
        AddControl(new UiControl{Id="loading-exit",Text="Exit",X=b.X,Y=b.Y+4*b.D,
            W=b.W,H=30*b.D,OnClick=ExitShellApp});
    }
    private void DrawLoadingExitPopup926(float w,float h)
    {
        var b=LoadingExitPopupBounds926(h);float d=b.D;
        SkinSlice("hud_elements.png",b.X,b.Y,b.W,b.H,0,32,128,43,4,4,4,4,d);
        var c=_shellControls.FirstOrDefault(c=>c.Id=="loading-exit");
        if(c is null)return;
        _ui!.BeginClip(b.X+3*d,b.Y+3*d,b.W-6*d,b.H-6*d);
        RecordUiButtonPaint(c,UiButtonFeedback(c),"hud_elements.png");
        if(ReferenceEquals(UiControlAt(UiPointer),c))
        {
            _ui.Rect(b.X+3*d,c.Y,b.W-6*d,c.H+d,new(0,0,0,1));
            _ui.Rect(b.X+4*d,c.Y+d,b.W-8*d,c.H-d,new(.5f,.6f,.7f,.8f));
        }
        _ui.AndroidText(b.X+12*d,c.Y+7*d,c.Text,Vector4.One,d,1,1,0x101u);
        _ui.EndClip();
    }

    private void CaptureLoadingSource74(string name)
    {
        string directory=_options.ShellCaptureDir??throw new InvalidOperationException("Loading capture directory required.");
        CaptureShellReferenceFrame(Path.Combine(directory,name+".png"),3020,1440,
            ()=>{GL.ClearColor(0,0,0,1);GL.Clear(ClearBufferMask.ColorBufferBit|ClearBufferMask.DepthBufferBit);},
            ()=>{DrawLoading(3020,1440);_loadingSourceCaptureLogo74=_loadingSourceLogoDraw74;_loadingSourceCaptureFooter74=_loadingSourceFooterDraw74;});
    }

    private void BuildLoadingSource74Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,Func<bool> pass)=>Step("assert "+name,()=>RecordShellCheck(name,pass(),null));
        Step("begin actual source Loading route",()=>
        {
            _uiFixturePointer=new(-10,-10);_uiFixtureDown=false;_uiPressedControl=null;
            BeginShellLoad(_shellMenu!.Sessions("outback-australia").First());
            RecordShellCheck("source Loading entered through actual asynchronous route loader",
                _shellState==ShellStateKind.Loading&&_shellLoad?.Task is not null&&_scene is null,null);
            CaptureLoadingSource74("loading-source-idle-reference");
        });
        Check("Loading consumes separately imported original background and logo",
            ()=>_loadingSourceBackground74?.Width==256&&_loadingSourceBackground74.Height==256&&
                _loadingSourceLogo74?.Width==512&&_loadingSourceLogo74.Height==128);
        // Build 98: a Driver load draws Trainz Driver's loading_driver_phone.html.
        Check("Loading logo uses the Driver page's 60% width and 4:1 source shape",
            ()=>_loadingSourceCaptureLogo74==NativeDriverLoadingLayout98.Pixels(NativeDriverLoadingLayout98.Logo(
                NativeDriverLoadingLayout98.TableWidth(3020f/NativeLoadingLayout74.Density(1440))),NativeLoadingLayout74.Density(1440)));
        Check("Loading band uses the Driver page's rows and cellpadding 16",
            ()=>_loadingSourceCaptureFooter74==NativeDriverLoadingLayout98.Pixels(NativeDriverLoadingLayout98.Band(
                NativeDriverLoadingLayout98.TableWidth(3020f/NativeLoadingLayout74.Density(1440))),NativeLoadingLayout74.Density(1440)));
        Check("Loading caption retains source rounded column allocation instead of geometric centring",
            ()=>BitConverter.SingleToInt32Bits(NativeLoadingLayout74.CaptionFontX(1255f,105f))==
                BitConverter.SingleToInt32Bits(1721.8499755859375f));
        Check("Loading has no invented progress,percent,phase or Cancel control",
            ()=>_shellControls.All(c=>!c.Id.StartsWith("loading-progress")&&c.Id!="loading-cancel"&&!c.Text.Contains('%')));
        Check("Loading genuine Help radio has no inferred disabled gate",
            ()=>_shellControls.Any(c=>c.Id=="loading-help"&&c.Enabled&&c.Icon is not null));
        Step("normal loading completion",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Check("Loading completes to a real installed world without a synthetic transition clock",
            ()=>_scene is not null&&_sim is not null&&_shellLoad is null);
        Step("release Loading pointer fixture",()=>{_uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;});
    }
}
