using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Capture-only scenario: ordinary pause/Map/message owners and live UI
    // wall clock. No accelerated simulation, clock/phase fixture or pulse law.
    private void BuildUiTemporal83Scenario()
    {
        var samples=new List<object>();double started=0,next=0,messageRequestedAt=0;int ordinal=0;
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=4800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck(name,ok,detail);
        void QuietPointer(){_uiFixturePointer=new(-10,-10);_uiFixtureDown=false;_uiPressedControl=null;}
        void Observe(string kind,double duration)
        {
            Step("observe ordinary "+kind+" real-time UI",()=>{started=_shellWall.Elapsed.TotalSeconds;next=0;ordinal=0;},()=>
            {
                double elapsed=_shellWall.Elapsed.TotalSeconds-started;
                if(elapsed>=next)
                {
                    double before=_shellWall.Elapsed.TotalSeconds;
                    float phaseBefore=_mapOptionsIndicator.Phase;
                    string name="temporal83-"+kind+"-"+ordinal.ToString("D2");
                    var id=kind=="pause"?"driver-pause":kind=="map"?"map-options":"hud-tools";
                    double paintBefore=0,paintAfter=0;float[]? paintControl=null;
                    bool paintMessageActive=false,paintMessageAdditive=false;string paintToolsSprite="";
                    string directory=_options.ShellCaptureDir??throw new InvalidOperationException("Temporal UI captures required");
                    int[] roi=kind=="pause"?[335,0,420,90]:kind=="map"?[0,80,480,150]:[2780,0,2920,100];
                    CaptureUiTemporalRegion83(Path.Combine(directory,name+".rgb"),3020,1440,roi,()=>
                    {
                        _renderer!.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                        BuildLampDraws();_renderer.Draw(_scene!,_camera!,3020f/1440,_wireframe,_debugFlat,_lampDraws);
                    },()=>
                    {
                        // Stamp inside the real UI painter, before PNG encoding;
                        // the outer capture clock also includes expensive I/O.
                        paintBefore=_shellWall.Elapsed.TotalSeconds;
                        DrawNativeDriverHud(3020,1440);
                        paintAfter=_shellWall.Elapsed.TotalSeconds;
                        var c=_shellControls.FirstOrDefault(c=>c.Id==id);
                        if(c is not null)paintControl=[c.X,c.Y,c.W,c.H];
                        paintMessageActive=_driverMessageBlink.Active(DriverMessageClock);
                        paintMessageAdditive=_driverMessageBlink.Additive(DriverMessageClock);
                        paintToolsSprite=DriverToolsSprite;
                    });
                    double after=_shellWall.Elapsed.TotalSeconds;
                    var control=_shellControls.FirstOrDefault(c=>c.Id==id);
                    samples.Add(new{kind,ordinal,name,clockBefore=before,clockAfter=after,paintBefore,paintAfter,paintControl,
                        paintMessageActive,paintMessageAdditive,paintToolsSprite,elapsed,
                        simulationClock=_clock,pauseStarted=_pauseGlowStarted,pauseEdge=_pauseGlowPhaseEdge,
                        pauseFixture=_pauseGlowFixtureSeconds,messageClockFixture=_driverMessageClockFixture,
                        mapPhaseBefore=phaseBefore,mapPhaseAfter=_mapOptionsIndicator.Phase,mapFrame=_mapOptionsIndicatorArtFrame,
                        messageClock=DriverMessageClock,messageDeadline=_driverMessageBlink.Deadline,
                        messageActive=_driverMessageBlink.Active(DriverMessageClock),messageAdditive=_driverMessageBlink.Additive(DriverMessageClock),
                        sourceToolsManaged=SourceToolsManaged83,toolsSprite=DriverToolsSprite,
                        control=control is null?null:new[]{control.X,control.Y,control.W,control.H}});
                    if(kind=="map")Check("reference capture preserves committed live map phase "+ordinal,phaseBefore==_mapOptionsIndicator.Phase);
                    ordinal++;next+=.5;
                }
                if(elapsed<duration)return false;
                Check(kind+" real-time capture has finite wall-clock samples",ordinal>=8);
                return true;
            });
        }
        Step("load ordinary route for temporal UI capture",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for ordinary temporal Driver",done:()=>_shellState==ShellStateKind.Driver);
        Step("pause through actual media button with live UI clock",()=>
        {
            _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;
            _pauseGlowFixtureSeconds=null;_driverMessageClockFixture=null;QuietPointer();
            LayoutShellControls();ShellSyntheticClick("driver-pause");QuietPointer();
            Check("ordinary pause owns the pulse without a clock fixture",_shellState==ShellStateKind.Paused&&_pauseGlowFixtureSeconds is null);
        });
        Observe("pause",6.2);
        Step("open actual Map caption idle owner",()=>{SelectDriverCamera("Map view");_mapOptionsOpen=false;QuietPointer();});
        Observe("map",4.2);
        Step("publish actual player-message notification",()=>
        {
            SelectDriverCamera("Chase view");CloseDriverToolbarMenus();SetDriverMessageWindowVisible(false);
            ResetDriverMessageIndicator();QuietPointer();
            messageRequestedAt=_shellWall.Elapsed.TotalSeconds;PlayerMessage("Temporal UI source notification");
        });
        Step("wait for actual posted source message effect",done:()=>
            _driverMessageBlink.Deadline>messageRequestedAt+10.9&&
            DriverToolsSprite=="hud_source_kuid_447264_1120_icon.png");
        Step("verify source message producer reaches its real painter",()=>
            Check("actual source notification publishes a live eleven-second UI deadline",
                _driverMessageBlink.Active(DriverMessageClock)&&_driverMessageBlink.Deadline-DriverMessageClock<=11.001f));
        Observe("message",11.3);
        Step("finish live temporal receipt",()=>
        {
            Check("real UI deadline expires without a clock fixture",!_driverMessageBlink.Active(DriverMessageClock)&&_driverMessageClockFixture is null);
            string directory=_options.ShellCaptureDir??throw new InvalidOperationException("Temporal UI capture directory required");
            File.WriteAllText(Path.Combine(directory,"ui-temporal83.json"),JsonSerializer.Serialize(new{
                qualification="Ordinary live UI owners, source wall clock and3020reference FBO. No clock/phase overrides or accelerated simulation. Frame callback reference captures do not advance committed map phase; renderer/GPU samples and original clip timing are measured independently.",samples},new JsonSerializerOptions{WriteIndented=true}));
            QuietPointer();
        });
    }

    // Same production reference rendering/restoration as Railyard capture;
    // only the bounded readback/sink is raw to avoid PNG timing interference.
    private void CaptureUiTemporalRegion83(string path,int width,int height,int[] roi,Action world,Action ui)
    {
        if(_ui is null)throw new InvalidOperationException("UI is not loaded.");
        int previous=GL.GetInteger(GetPName.FramebufferBinding);
        int[] viewport=new int[4];GL.GetInteger(GetPName.Viewport,viewport);
        float scale=_ui.Scale;var previousSize=_shellReferenceSize;var previousPointer=_uiFixturePointer;
        var previousRaster=_ui.RasterSize;
        int framebuffer=GL.GenFramebuffer(),color=GL.GenRenderbuffer(),depth=GL.GenRenderbuffer();
        try
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,framebuffer);
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer,color);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer,RenderbufferStorage.Rgba8,width,height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,FramebufferAttachment.ColorAttachment0,RenderbufferTarget.Renderbuffer,color);
            GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer,depth);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer,RenderbufferStorage.DepthComponent24,width,height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,FramebufferAttachment.DepthAttachment,RenderbufferTarget.Renderbuffer,depth);
            var status=GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer);
            if(status!=FramebufferErrorCode.FramebufferComplete)throw new InvalidOperationException("Reference framebuffer: "+status);
            _shellReferenceSize=new(width,height);_ui.Scale=1;
            LayoutShellControls();
            if(_uiFixturePointer.HasValue&&_uiPressedControl is {} pressed&&
               _shellControls.FirstOrDefault(c=>c.Id==pressed) is {} control)
                _uiFixturePointer=new(control.X+control.W/2,control.Y+control.H/2);
            BeginShellSurface(width,height,"reference",framebuffer);world();
            _ui.Scale=1;_ui.Begin(width,height);ui();_ui.End();
            var nativeSize=_sceneResolution.Size;
            bool enlarged=_sceneResolution.IsResampled;
            CompleteShellSurface();
            int[] actual=new int[4];GL.GetInteger(GetPName.Viewport,actual);
            RecordShellCheck("actual reference framebuffer "+Path.GetFileNameWithoutExtension(path),actual.SequenceEqual(new[]{0,0,width,height}),$"GLviewport={string.Join(',',actual)} logical={width}x{height}, physical={ClientSize}");
            int rx=roi[0],ry=roi[1],rw=roi[2]-roi[0],rh=roi[3]-roi[1];
            if(rx<0||ry<0||rw<=0||rh<=0||rx+rw>width||ry+rh>height)
                throw new InvalidDataException("Temporal ROI is outside the reference FBO.");
            byte[] pixels=new byte[rw*rh*3];GL.PixelStore(PixelStoreParameter.PackAlignment,1);
            GL.ReadPixels(rx,height-ry-rh,rw,rh,PixelFormat.Rgb,PixelType.UnsignedByte,pixels);
            byte[] flipped=new byte[pixels.Length];
            for(int y=0;y<rh;y++)System.Buffer.BlockCopy(pixels,(rh-1-y)*rw*3,flipped,y*rw*3,rw*3);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllBytes(path,flipped);
            File.WriteAllText(path+".json",JsonSerializer.Serialize(new{roi,rawWidth=rw,rawHeight=rh,
                format="RGB24 top-down",referenceWidth=width,referenceHeight=height,nativeWidth=nativeSize.X,nativeHeight=nativeSize.Y}));
            Console.WriteLine($"temporal-reference-region: {path} ({rw}x{rh}) within {width}x{height}");
            _shellCaptures.Add(new{capture=Path.GetFileNameWithoutExtension(path),path,state=_shellState.ToString(),frame=_shellFrame,
                roi,rawWidth=rw,rawHeight=rh,rawFormat="RGB24 top-down",
                width,height,viewport=actual,logicalWidth=width,logicalHeight=height,physicalWidth=ClientSize.X,physicalHeight=ClientSize.Y,
                productionDraw=true,resampled=enlarged,nativeWidth=nativeSize.X,nativeHeight=nativeSize.Y,
                startupNativeSetting=_surfaceRasterStartupSetting,rasterizationBeforeComposite=true,
                precision=_sceneResolution.Precision.ToString(),precisionRenderTarget=_sceneResolution.Active,
                compositor=enlarged?"GL_LINEAR/CLAMP_TO_EDGE":"identity",ownership=ShellOwnership()});
        }
        finally
        {
            _shellReferenceSize=previousSize;_uiFixturePointer=previousPointer;_ui.Scale=scale;_ui.RasterSize=previousRaster;LayoutShellControls();
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,previous);
            GL.Viewport(viewport[0],viewport[1],viewport[2],viewport[3]);
            GL.DeleteFramebuffer(framebuffer);GL.DeleteRenderbuffer(color);GL.DeleteRenderbuffer(depth);
        }
    }

}
