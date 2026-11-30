using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildPausedSource78Scenario()
    {
        var rows=new List<object>();
        void Step(string name,Action action)=>_shellSteps.Enqueue(new(){Name=name,Run=action,MaxFrames=900});
        void Wait(string name)
        {int start=0;_shellSteps.Enqueue(new(){Name=name,Run=()=>start=_shellFrame,Done=()=>_shellFrame-start>=3,MaxFrames=900});}
        void Check(string name,Func<bool> test)=>Step(name,()=>
        {bool ok=test();object state=PausedSourceState78();RecordShellCheck(name,ok,JsonSerializer.Serialize(state));rows.Add(new{name,ok,state});});
        Step("paused78 exact original font/context geometry",()=>
        {
            var rect=SourcePausedRect78(1258,600,47);
            RecordShellCheck("paused78 actual original anchor603277 and48x16 quad envelope",
                rect==new PausedNativeRect78(603,277,48,16)&&PausedInk==Vector4.One&&PausedSourceFontFlags78==0x185,
                $"native={rect}; original width28a154=141; six advances9,8,8,7,7,8");
        });
        Step("paused78 isolated original glyph-pixel consumer",()=>rows.Add(PausedSourceGlyphProbe78()));
        Step("paused78 load ordinary Driver session",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        _shellSteps.Enqueue(new(){Name="paused78 wait for live Driver",Done=()=>_shellState==ShellStateKind.Driver,MaxFrames=4800});
        Wait("paused78 Driver HUD paints");
        Step("paused78 use ordinary pause control",()=>ShellSyntheticClick("driver-pause"));
        Wait("paused78 Paused native text paints");
        Check("paused78 live paused painter uses current native raster and original advance",()=>
            _shellState==ShellStateKind.Paused&&_pausedSourcePaints78>0&&_pausedSourceAdvance78==47&&
            _pausedSourceRaster78==_surfaceRasterLastNative&&
            _pausedSourceRect78==SourcePausedRect78(_pausedSourceRaster78.X,_pausedSourceRaster78.Y,47));
        Step("paused78 capture actual normal paused frame",()=>_shellPendingCapture="paused-source78-live");
        _shellSteps.Enqueue(new(){Name="paused78 wait for physical capture",Done=()=>_shellPendingCapture is null,MaxFrames=900});
        Step("paused78 capture3020 reference through same source painter",()=>
        {
            string dir=_options.ShellCaptureDir??throw new InvalidOperationException("paused-source78 requires captures");
            CaptureShellReferenceFrame(Path.Combine(dir,"paused-source78-reference.png"),3020,1440,
                ()=>
                {
                    _renderer!.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                    BuildLampDraws();_renderer.Draw(_scene!,_camera!,3020f/1440,_wireframe,_debugFlat,_lampDraws);
                },()=>{DrawNativeDriverHud(3020,1440);DrawSourcePaused78(3020,1440);});
            rows.Add(new{name="reference",state=PausedSourceState78()});
        });
        Wait("paused78 restore actual window raster after reference");
        int paints=0;
        Step("paused78 resume through ordinary media control",()=>{ShellSyntheticClick("driver-pause");paints=_pausedSourcePaints78;});
        Wait("paused78 resumed Driver paints");
        Check("paused78 resumed Driver adds no Paused text",()=>_shellState==ShellStateKind.Driver&&_pausedSourcePaints78==paints);
        Step("paused78 write finite receipt",()=>
        {
            Directory.CreateDirectory(_options.StateDir!);
            File.WriteAllText(Path.Combine(_options.StateDir!,"paused-source78.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
        });
    }

    // A labelled RGBA8 component fixture isolates the real UiBatch font shader
    // from the world and vendor565 quantization. Golden pixels are read from
    // the immutable original guest atlas at the six source-returned positions;
    // no PC rasterizer, debug font, fitted ink colour or rescaled screenshot.
    private object PausedSourceGlyphProbe78()
    {
        const int width=1258,height=600,left=603,top=277,rw=48,rh=16;
        int previous=GL.GetInteger(GetPName.FramebufferBinding);int[] viewport=new int[4];GL.GetInteger(GetPName.Viewport,viewport);
        float oldScale=_ui!.Scale;Vector2i? oldRaster=_ui.RasterSize;
        int fbo=GL.GenFramebuffer(),colour=GL.GenRenderbuffer();
        try
        {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer,fbo);GL.BindRenderbuffer(RenderbufferTarget.Renderbuffer,colour);
            GL.RenderbufferStorage(RenderbufferTarget.Renderbuffer,RenderbufferStorage.Rgba8,width,height);
            GL.FramebufferRenderbuffer(FramebufferTarget.Framebuffer,FramebufferAttachment.ColorAttachment0,RenderbufferTarget.Renderbuffer,colour);
            bool complete=GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer)==FramebufferErrorCode.FramebufferComplete;
            GL.Viewport(0,0,width,height);GL.Disable(EnableCap.ScissorTest);GL.ClearColor(0,0,0,1);GL.Clear(ClearBufferMask.ColorBufferBit);
            _ui.Scale=1;_ui.RasterSize=new(width,height);_ui.Begin(width,height);DrawSourcePaused78(width,height);_ui.End();
            byte[] pixels=new byte[rw*rh*4];GL.ReadPixels(left,height-top-rh,rw,rh,PixelFormat.Rgba,PixelType.UnsignedByte,pixels);
            using FileStream stream=File.OpenRead(Path.Combine(AppContext.BaseDirectory,"ui","hud_android_native_skia14.png"));
            var atlas=ImageResult.FromStream(stream,ColorComponents.RedGreenBlueAlpha);
            byte[] golden=new byte[rw*rh*4];for(int i=3;i<golden.Length;i+=4)golden[i]=255;
            int[] positions={603,612,620,628,635,642},sizes={10,9,9,8,8,9};string text="Paused";
            for(int g=0;g<text.Length;g++)for(int y=0;y<rh;y++)for(int x=0;x<sizes[g];x++)
            {
                int src=((text[g]/16*24+1+y)*atlas.Width+text[g]%16*16+1+x)*4;
                int dst=(y*rw+positions[g]-left+x)*4;float alpha=atlas.Data[src+3]/255f;
                for(int c=0;c<3;c++)golden[dst+c]=(byte)Math.Clamp((int)MathF.Round(atlas.Data[src+c]*alpha+golden[dst+c]*(1-alpha)),0,255);
            }
            int maxError=0,bad=0,nonzero=0;
            for(int y=0;y<rh;y++)for(int x=0;x<rw;x++)for(int c=0;c<3;c++)
            {
                int expected=golden[(y*rw+x)*4+c],actual=pixels[((rh-1-y)*rw+x)*4+c];
                int error=Math.Abs(actual-expected);maxError=Math.Max(maxError,error);if(error>2)bad++;
                if(c==0&&expected>0)nonzero++;
            }
            RecordShellCheck("paused78 actual glyphRGBA8 source-pixel comparison2304channels",
                complete&&bad==0&&nonzero>0&&_pausedSourceAdvance78==47,$"complete={complete}; bad={bad}/2304; maxError={maxError}; coverage={nonzero}");
            string directory=_options.ShellCaptureDir??_options.StateDir!;Directory.CreateDirectory(directory);
            File.WriteAllBytes(Path.Combine(directory,"paused78-rgba8-actual-bottom-up.bin"),pixels);
            File.WriteAllBytes(Path.Combine(directory,"paused78-rgba8-source-top-down.bin"),golden);
            return new{profile="explicit RGBA8 native glyph component",complete,bad,maxError,nonzero,width=rw,height=rh,channels=2304,
                sourcePositions=positions,sourceSizes=sizes,state=PausedSourceState78()};
        }
        finally
        {
            _ui.Scale=oldScale;_ui.RasterSize=oldRaster;GL.BindFramebuffer(FramebufferTarget.Framebuffer,previous);
            GL.Viewport(viewport[0],viewport[1],viewport[2],viewport[3]);GL.DeleteRenderbuffer(colour);GL.DeleteFramebuffer(fbo);
        }
    }
}
