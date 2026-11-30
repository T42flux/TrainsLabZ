using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using System.Security.Cryptography;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildMapOptionsIndicator81Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Wait(int count,string name)
        {int start=0;Step(name,()=>start=_shellFrame,()=>_shellFrame-start>=count);}
        void Check(string label,bool pass,string? detail=null)=>RecordShellCheck(label,pass,detail);
        void Capture(string name)=>Step("capture "+name,()=>
        {
            float phase=_mapOptionsIndicator.Phase;int art=_mapOptionsIndicatorArtFrame;
            string directory=_options.ShellCaptureDir??throw new InvalidOperationException("Map indicator capture directory required.");
            CaptureShellReferenceFrame(Path.Combine(directory,name+".png"),3020,1440,
                ()=>_renderer!.Draw(_scene!,_camera!,3020f/1440,_wireframe,_debugFlat,_lampDraws),
                ()=>DrawNativeDriverHud(3020,1440));
            Check("reference capture preserves committed Map indicator "+name,
                _mapOptionsIndicator.Phase==phase&&_mapOptionsIndicatorArtFrame==art);
        });
        double pausedClock=0;float heldPhase=0,hiddenPhase=0;
        NativeMapOptionsIndicator? retainedOwner=null;
        Step("load normal Map indicator world",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for Map indicator world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("open original Map caption through camera menu consumer",()=>
        {
            _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("Map options indicator81");
            _uiFixturePointer=new(-10,-10);_uiFixtureDown=false;pausedClock=_clock;
            SelectDriverCamera("Map view");_mapOptionsOpen=false;LayoutShellControls();
        });
        Wait(2,"commit first visible caption");
        Step("verify actual uploaded Map caption artwork",()=>
        {
            bool exact=true;int previous=0;GL.GetInteger(GetPName.TextureBinding2D,out previous);
            try
            {
                foreach(var (name,sha) in new[]{
                    ("hud_map_options_dot.png","378fed316842d6524e65964efa0ec2ea73559ea8f8bcba60008081040446a4e1"),
                    ("hud_map_options_flare.png","d0b6ed6b2c9aee66b76ae159dccabf61fb88bb2b6616fe8dad3e69afb1aafc84")})
                {
                    var image=Art(name);if(image is null){exact=false;continue;}
                    byte[] rgba=new byte[32*32*4];GL.BindTexture(TextureTarget.Texture2D,image.Handle);
                    GL.GetTexImage(TextureTarget.Texture2D,0,PixelFormat.Rgba,PixelType.UnsignedByte,rgba);
                    exact&=image.Width==32&&image.Height==32&&
                        Convert.ToHexString(SHA256.HashData(rgba)).ToLowerInvariant()==sha;
                }
            }
            finally{GL.BindTexture(TextureTarget.Texture2D,previous);}
            Check("actual Map GPU frames equal original source RGBA",exact);
        });
        Step("wait for original green idle phase",done:()=>_mapOptionsIndicatorArtFrame==0&&_mapOptionsIndicator.Phase<.8f);
        Capture("map-options-green-on");
        Step("wait for original transparent idle phase",done:()=>_mapOptionsIndicatorArtFrame==1);
        Step("verify Map blinks during simulation pause",()=>Check("Map caption idle reaches transparent frame while train clock is paused",
            _mapOptionsIndicator.Phase>1&&_mapOptionsIndicator.Phase<=2&&_clock==pausedClock));
        Capture("map-options-green-off");
        Step("hover actual Map-options control",()=>
        {
            LayoutShellControls();var control=_shellControls.Single(c=>c.Id=="map-options");
            _uiFixturePointer=new(control.X+control.W/2,control.Y+control.H/2);
        });
        Wait(2,"commit hovered source frame");
        Step("remember hovered idle phase",()=>heldPhase=_mapOptionsIndicator.Phase);
        Wait(3,"retain hover without consuming idle delta");
        Step("verify original hover frame and idle clock retention",()=>Check("Map hover shows original green frame without ticking idle phase",
            _mapOptionsIndicatorArtFrame==0&&_mapOptionsIndicator.Phase==heldPhase));
        Step("open options with actual pointer consumer",()=>
        {
            ShellSyntheticClick("map-options");Check("actual Map options click opens existing ten-filter panel",_mapOptionsOpen);
            _uiFixturePointer=new(-10,-10);
        });
        Step("wait for expanded green caption",done:()=>_mapOptionsIndicatorArtFrame==0&&_mapOptionsIndicator.Phase<.8f);
        Capture("map-options-expanded-green-on");
        Step("hide Map through retained chase owner",()=>
        {SelectDriverCamera("Chase view");hiddenPhase=_mapOptionsIndicator.Phase;retainedOwner=_mapOptionsIndicator;});
        Wait(4,"hidden Map owner does not paint");
        Step("verify hidden phase retention",()=>Check("hidden Map caption retains its idle phase",
            !DriverMapVisible&&_mapOptionsIndicator.Phase==hiddenPhase));
        Step("return to retained Map",()=>SelectDriverCamera("Map view"));
        Wait(2,"commit retained Map owner");
        Step("verify retained source owner",()=>Check("Map return preserves owner and current paused simulation",
            DriverMapVisible&&ReferenceEquals(_mapOptionsIndicator,retainedOwner)&&_mapOptionsIndicator.Phase<=2&&_clock==pausedClock));
    }
}
