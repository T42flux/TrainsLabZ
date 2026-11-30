using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // These words/dimensions were exported by executing the exact Simulator
    // DEX552 explicit-user arithmetic and DEX582 float-to-int size conversion.
    // They include the genuine599 rows; no post-hoc minimum-height clamp.
    private static readonly (int W,int H,int Setting,int Word,int X,int Y)[] SurfaceRasterSourceCases=
    {
        (3020,1440,1,0x3f800000,3020,1440),(3020,1440,2,0x3f355556,2139,1020),(3020,1440,3,0x3ed55556,1258,600),
        (1600,900,1,0x3f800000,1600,900),(1600,900,2,0x3f555555,1333,750),(1600,900,3,0x3f2aaaaa,1066,599),
        (1924,1055,1,0x3f800000,1924,1055),(1924,1055,2,0x3f48cbd4,1509,827),(1924,1055,3,0x3f1197a8,1094,599),
        (1258,600,1,0x3f800000,1258,600),(1258,600,2,0x3f800000,1258,600),(1258,600,3,0x3f800000,1258,600),
        (1200,480,1,0x3f800000,1200,480),(1200,480,2,0x3f800000,1200,480),(1200,480,3,0x3f800000,1200,480),
        (1200,601,1,0x3f800000,1200,601),(1200,601,2,0x3f7fc97a,1199,600),(1200,601,3,0x3f7f92f4,1198,600),
        (1200,700,1,0x3f800000,1200,700),(1200,700,2,0x3f6db6db,1114,650),(1200,700,3,0x3f5b6db7,1028,600),
        (1920,1080,1,0x3f800000,1920,1080),(1920,1080,2,0x3f471c72,1493,840),(1920,1080,3,0x3f0e38e4,1066,600),
        (1440,3020,1,0x3f800000,1440,3020),(1440,3020,2,0x3f196e33,863,1810),(1440,3020,3,0x3e4b7198,286,600),
    };

    private void BuildSurfaceRaster78Scenario(bool restart)
    {
        var rows=new List<object>();
        void Step(string name,Action action)=>_shellSteps.Enqueue(new(){Name=name,Run=action,MaxFrames=900});
        void Wait(string name,int count=2)
        {int start=0;_shellSteps.Enqueue(new(){Name=name,Run=()=>start=_shellFrame,Done=()=>_shellFrame-start>=count,MaxFrames=900});}
        void Check(string name,Func<bool> check)=>Step(name,()=>
        {bool ok=check();var state=SurfaceRasterState();RecordShellCheck(name,ok,JsonSerializer.Serialize(state));rows.Add(new{name,ok,state});});
        bool CurrentSurface(string path)
        {
            Vector2i physical=ClientSize;
            Vector2i native=SceneResolutionTarget.ScaledSize(physical.X,physical.Y,
                ShellSettings.ResolutionScaleFactor(physical.Y,_surfaceRasterStartupSetting));
            return _surfaceRasterLastPath==path&&_surfaceRasterLastPhysical==physical&&_surfaceRasterLastNative==native&&
                _surfaceRasterLastDrawViewport.SequenceEqual(new[]{0,0,native.X,native.Y})&&
                _surfaceRasterLastOutputViewport.SequenceEqual(new[]{0,0,physical.X,physical.Y})&&
                _surfaceRasterLastOutputFramebuffer==0&&_ui!.LastProjectionSize==physical&&_ui.LastRasterSize==native;
        }
        void PointerTo(float normalized)
        {
            var r=SettingsSourceSliderRect(ShellUiW,ShellUiH);
            Vector2 Point(float x)=>new(r.X+x*r.W/200f,r.Y+r.H*.5f);
            void Input(float x,bool press,bool down)
            {var p=Point(x);_uiFixturePointer=p;_uiFixtureDown=down;HandleUiPointer(p,press,down);}
            Input(100,true,true);Input(normalized==0?20:180,false,true);Input(normalized==0?20:180,false,false);
        }
        Wait("surface78 wait for startup menu raster");
        Step("surface78 exact source CPU arithmetic",()=>
        {
            int passed=0;var cases=new List<object>();
            foreach(var c in SurfaceRasterSourceCases)
            {
                float f=ShellSettings.ResolutionScaleFactor(c.H,c.Setting);
                var size=SceneResolutionTarget.ScaledSize(c.W,c.H,f);
                bool word=BitConverter.SingleToInt32Bits(f)==c.Word,dimensions=size==new Vector2i(c.X,c.Y);
                passed+=(word?1:0)+(dimensions?1:0);cases.Add(new{c.W,c.H,c.Setting,f,word,size=new[]{size.X,size.Y},dimensions});
            }
            RecordShellCheck("surface78 actual source54 float-word/size comparisons",passed==54,$"{passed}/54");
            rows.Add(new{name="source54",passed,cases});
            bool clips=UiBatch.RasterClip(154.23999f,154.2f,1.2f,1.2f,1,3020,1440,1258,600)==(64,64,1,1)&&
                UiBatch.RasterClip(-1,-1,6,6,1,1200,900,600,450)==(-1,-1,3,3)&&
                UiBatch.RasterClip(10,20,30,40,1,1200,900,1200,900)==(10,20,30,40)&&
                UiBatch.RasterClip(10,20,30,40,1.5f,1200,900,600,450)==(7,15,23,30);
            RecordShellCheck("surface78 clip conversion precedes native-grid integer rounding",clips,null);
        });
        Check("surface78 startup preference owns UI-only framebuffer",()=>
            _surfaceRasterStartupSetting==ShellSettings.Load(_options.StateDir).NativeResolutionSetting&&CurrentSurface("menu"));
        if(restart)
        {
            Check("surface78 fresh process consumes previously accepted restart request",()=>
            {
                string p=Path.Combine(_options.StateDir!,"surface-raster78-restart-request.json");
                if(!File.Exists(p))return false;
                using var j=JsonDocument.Parse(File.ReadAllText(p));
                return j.RootElement.GetProperty("nativeSetting").GetInt32()==_surfaceRasterStartupSetting;
            });
        }
        Step("surface78 explicit RGBA8 component fixture",()=>rows.Add(SurfaceRasterGpuProbe(SceneSurfacePrecision.DesktopRgba8)));
        Step("surface78 actual original EGL component-depth probe",()=>rows.Add(SurfaceRasterGpuProbe(SceneSurfacePrecision.OriginalEglRgb565)));
        Step("surface78 Off retains original component precision at1:1",()=>rows.Add(SurfaceRasterGpuProbe(SceneSurfacePrecision.OriginalEglRgb565,true)));
        if(!restart)
        {
            float original=_shellSettings.ResolutionScaling;
            float pending=_surfaceRasterStartupSetting==3?0:1;
            Step("surface78 open normal Video setting",()=>
            {OpenNativeSettings();LayoutShellControls();ShellSyntheticClick("settings-tab-3");LayoutShellControls();});
            Wait("surface78 Video raster before pointer edit");
            float hitW=0,hitH=0;
            Step("surface78 pending preference through existing pointer owner",()=>
            {hitW=ShellUiW;hitH=ShellUiH;PointerTo(pending);});
            Wait("surface78 pending preference paints without changing active surface");
            Check("surface78 pointer/layout remain physical and preference waits for restart",()=>
                _shellSettings.ResolutionScaling==pending&&ShellUiW==hitW&&ShellUiH==hitH&&
                _shellSettings.NativeResolutionSetting!=_surfaceRasterStartupSetting&&CurrentSurface("menu"));
            Step("surface78 Cancel normal settings",()=>ShellSyntheticClick("settings-cancel"));
            Wait("surface78 Cancel redraw");
            Check("surface78 Cancel restores saved preference and retains active raster",()=>
                !_shellSettingsOpen&&_shellSettings.ResolutionScaling==original&&
                ShellSettings.Load(_options.StateDir).ResolutionScaling==original&&CurrentSurface("menu"));
            Step("surface78 accept a different restart preference",()=>
            {OpenNativeSettings();LayoutShellControls();ShellSyntheticClick("settings-tab-3");LayoutShellControls();PointerTo(pending);ShellSyntheticClick("settings-close");});
            Wait("surface78 accepted preference still uses startup raster");
            Check("surface78 accepted save defers active raster until a fresh process",()=>
                !_shellSettingsOpen&&_shellSettings.ResolutionScaling==pending&&
                ShellSettings.Load(_options.StateDir).ResolutionScaling==pending&&CurrentSurface("menu"));
            Step("surface78 write finite fresh-process request",()=>
                File.WriteAllText(Path.Combine(_options.StateDir!,"surface-raster78-restart-request.json"),
                    JsonSerializer.Serialize(new{nativeSetting=_shellSettings.NativeResolutionSetting,previousStartup=_surfaceRasterStartupSetting})));
        }
        Step("surface78 enter actual Railyard",()=>ShellSyntheticClick("main-railyard"));
        Wait("surface78 Railyard paints",4);
        Check("surface78 preview and UI share the Railyard native target",()=>_shellState==ShellStateKind.Railyard&&CurrentSurface("railyard"));
        Step("surface78 return through Railyard Back",()=>ShellSyntheticClick("railyard-back"));
        Wait("surface78 Mainmenu paints again");
        Step("surface78 load normal Driver",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        _shellSteps.Enqueue(new(){Name="surface78 wait for Driver",Done=()=>_shellState==ShellStateKind.Driver,MaxFrames=4800});
        Wait("surface78 Driver HUD paints");
        Check("surface78 world and HUD share the Driver native target",()=>CurrentSurface("driver"));
        Vector2i originalSize=ClientSize;
        Step("surface78 resize desktop drawable",()=>ClientSize=new(Math.Max(640,originalSize.X-73),Math.Max(480,originalSize.Y-47)));
        Wait("surface78 resized drawable paints",4);
        Check("surface78 desktop resize recomputes startup setting at actual height",()=>ClientSize!=originalSize&&CurrentSurface("driver"));
        Step("surface78 restore desktop drawable",()=>ClientSize=originalSize);
        Wait("surface78 restored drawable paints",4);
        Step("surface78 actual reference target uses same production surface owner",()=>
        {
            if(_options.ShellCaptureDir is null)throw new InvalidOperationException("surface-raster78 requires a capture directory");
            CaptureUiReference74("surface-raster78-driver-reference");
            RecordShellCheck("surface78 reference compositor keeps caller FBO destination",
                _surfaceRasterLastPath=="reference"&&_surfaceRasterLastPhysical==new Vector2i(3020,1440)&&
                _surfaceRasterLastOutputFramebuffer!=0&&_surfaceRasterLastOutputViewport.SequenceEqual(new[]{0,0,3020,1440}),
                JsonSerializer.Serialize(SurfaceRasterState()));
        });
        Step("surface78 write app-level receipt",()=>
        {Directory.CreateDirectory(_options.StateDir!);File.WriteAllText(Path.Combine(_options.StateDir!,restart?"surface-raster78-restart.json":"surface-raster78.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));});
    }

    private object SurfaceRasterGpuProbe(SceneSurfacePrecision precision,bool identity=false)
    {
        const int width=3020,height=1440;
        int previous=GL.GetInteger(GetPName.FramebufferBinding);int[] viewport=new int[4];GL.GetInteger(GetPName.Viewport,viewport);
        float oldScale=_ui!.Scale;var oldRaster=_ui.RasterSize;
        int fbo=GL.GenFramebuffer(),colour=GL.GenRenderbuffer();
        try
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,fbo);GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer,colour);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer,RenderbufferStorage.Rgba8,width,height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,FramebufferAttachment.ColorAttachment0,RenderbufferTarget.Renderbuffer,colour);
            int destinationSamples=GL.GetInteger(GetPName.Samples);
            using var target=new SceneResolutionTarget();
            target.Begin(width,height,identity?1:ShellSettings.ResolutionScaleFactor(height,3),fbo,precision);
            bool original=precision==SceneSurfacePrecision.OriginalEglRgb565;
            string profile=precision+(identity?" identity":" enlarged");
            var n=target.Size;int[] components=new int[4];
            int actualSamples=GL.GetInteger(GetPName.Samples);
            bool dither=GL.IsEnabled(EnableCap.Dither),multisample=GL.IsEnabled(EnableCap.Multisample),
                sampleAlphaToCoverage=GL.IsEnabled(EnableCap.SampleAlphaToCoverage);
            var channels=new[]{FramebufferParameterName.FramebufferAttachmentRedSize,FramebufferParameterName.FramebufferAttachmentGreenSize,
                FramebufferParameterName.FramebufferAttachmentBlueSize,FramebufferParameterName.FramebufferAttachmentAlphaSize};
            for(int i=0;i<4;i++)GL.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer,FramebufferAttachment.ColorAttachment0,channels[i],out components[i]);
            GL.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer,FramebufferAttachment.DepthAttachment,FramebufferParameterName.FramebufferAttachmentDepthSize,out int depthBits);
            int stencilBits=0;
            if(original)GL.GetFramebufferAttachmentParameter(FramebufferTarget.Framebuffer,FramebufferAttachment.StencilAttachment,FramebufferParameterName.FramebufferAttachmentStencilSize,out stencilBits);
            GL.Disable(EnableCap.ScissorTest);GL.ClearColor(0,0,1,1);GL.Clear(ClearBufferMask.ColorBufferBit);
            _ui.Scale=1;_ui.RasterSize=n;_ui.Begin(width,height);
            float sx=width/(float)n.X,sy=height/(float)n.Y;
            _ui.BeginClip(64.25f*sx,64.25f*sy,.5f*sx,.5f*sy);
            _ui.BeginClip(63*sx,63*sy,3*sx,3*sy);
            _ui.Rect(0,0,width,height,new(1,0,0,.5f));_ui.Rect(0,0,width,height,new(0,1,0,.5f));
            _ui.EndClip();_ui.EndClip();_ui.End();target.Composite();
            byte[] native=new byte[4],neighbour=new byte[4],physical=new byte[4];
            GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer,target.ResolveFramebuffer);
            GL.ReadPixels(64,n.Y-65,1,1,PixelFormat.Rgba,PixelType.UnsignedByte,native);
            GL.ReadPixels(63,n.Y-65,1,1,PixelFormat.Rgba,PixelType.UnsignedByte,neighbour);
            int px=(int)MathF.Floor(64.5f*sx),py=(int)MathF.Floor(64.5f*sy);
            GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer,fbo);
            GL.ReadPixels(px,height-1-py,1,1,PixelFormat.Rgba,PixelType.UnsignedByte,physical);
            double tx=(px+.5)*n.X/width-.5,ty=(py+.5)*n.Y/height-.5;
            double weight=Math.Max(0,1-Math.Abs(tx-64))*Math.Max(0,1-Math.Abs(ty-64));
            double[] expected=Enumerable.Range(0,3).Select(i=>neighbour[i]+(native[i]-neighbour[i])*weight).ToArray();
            GL.BindTexture(TextureTarget.Texture2D,target.CompositeTexture);
            GL.GetTexParameter(TextureTarget.Texture2D,GetTextureParameter.TextureWrapS,out int wrapS);
            GL.GetTexParameter(TextureTarget.Texture2D,GetTextureParameter.TextureWrapT,out int wrapT);
            GL.GetTexParameter(TextureTarget.Texture2D,GetTextureParameter.TextureMinFilter,out int min);
            GL.GetTexParameter(TextureTarget.Texture2D,GetTextureParameter.TextureMagFilter,out int mag);
            GL.GetTexLevelParameter(TextureTarget.Texture2D,0,GetTextureParameter.TextureInternalFormat,out int internalFormat);
            int[] textureComponents=new int[4];
            var textureChannels=new[]{GetTextureParameter.TextureRedSize,GetTextureParameter.TextureGreenSize,
                GetTextureParameter.TextureBlueSize,GetTextureParameter.TextureAlphaSize};
            for(int i=0;i<4;i++)GL.GetTexLevelParameter(TextureTarget.Texture2D,0,textureChannels[i],out textureComponents[i]);
            var error=GL.GetError();
            // Independent finite golden: quantize after each .5-alpha pass.
            // RGB565 nearest gives(8/31,32/63,8/31); one component-bit step
            // bounds the separately unknown actual dither/sample pattern.
            int[] golden=original?new[]{66,130,66}:new[]{64,128,64};
            int[] tolerance=original?new[]{9,5,9}:new[]{1,1,1};
            bool blend=Enumerable.Range(0,3).All(i=>Math.Abs(native[i]-golden[i])<=tolerance[i])&&neighbour[0]==0&&neighbour[1]==0&&neighbour[2]==255;
            bool linear=Enumerable.Range(0,3).All(i=>Math.Abs(physical[i]-expected[i])<=2)&&(identity||physical[1]<native[1]-10);
            bool sampler=wrapS==(int)TextureWrapMode.ClampToEdge&&wrapT==wrapS&&min==(int)TextureMinFilter.Linear&&mag==(int)TextureMagFilter.Linear;
            int[] expectedBits=original?new[]{5,6,5,0}:new[]{8,8,8,8};
            bool precisionOk=components.SequenceEqual(expectedBits)&&textureComponents.SequenceEqual(expectedBits)&&depthBits==24&&stencilBits==(original?8:0)&&
                internalFormat==(original?(int)SizedInternalFormat.Rgb565:(int)PixelInternalFormat.Rgba8);
            bool alphaOk=!original||(native[3]==255&&neighbour[3]==255&&physical[3]==255);
            RecordShellCheck("surface78 "+profile+" typed attachment and two UI blends",precisionOk&&blend&&alphaOk,$"bits={string.Join(',',components)} D{depthBits}S{stencilBits}, native={string.Join(',',native)}, golden={string.Join(',',golden)}");
            RecordShellCheck("surface78 "+profile+" physical pixel equals native-grid linear/clamp prediction",linear&&sampler&&error==ErrorCode.NoError,$"actual={string.Join(',',physical)} expected={string.Join(',',expected)} GL={error}");
            if(identity)RecordShellCheck("surface78 Off retains typed target without reporting resampling",target.Active&&!target.IsResampled&&n==new Vector2i(width,height),profile);
            RecordShellCheck("surface78 "+profile+" preserves actual single-sample destination",destinationSamples==0&&target.Samples==0&&actualSamples==0,$"destination={destinationSamples}, requested={target.Samples}, actual={actualSamples}");
            return new{name="whole-frame native probe",profile,nativeWidth=n.X,nativeHeight=n.Y,components,textureComponents,depthBits,stencilBits,internalFormat,golden,tolerance,native,neighbour,physical,expected,weight,px,py,wrapS,wrapT,min,mag,blend,linear,sampler,precisionOk,alphaOk,resampled=target.IsResampled,error=error.ToString(),destinationSamples,requestedSamples=target.Samples,actualSamples,dither,multisample,sampleAlphaToCoverage,
                qualification=original?"Actual chosen EGL565/D24S8 component policy; vendor115/dither/sample pattern not byte-identity claims":"Explicit desktop RGBA8 component fixture, not original colour precision"};
        }
        finally
        {
            _ui.Scale=oldScale;_ui.RasterSize=oldRaster;
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,previous);GL.Viewport(viewport[0],viewport[1],viewport[2],viewport[3]);
            GL.DeleteFramebuffer(fbo);GL.DeleteRenderbuffer(colour);
        }
    }
}
