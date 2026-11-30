using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Normal window controls/pointer/painter/persistence consumer. The ordinary
    //source renderer is used. Scripted pointer calls do not assert arbitrary OS
    //input or Android dispatch cadence, and captures are not whole-raster proof.
    private void BuildSettingsControls18Scenario()
    {
        void Step(string name,Action action)=>_shellSteps.Enqueue(new(){Name=name,Run=action,MaxFrames=900});
        void Wait(string name){int start=0;_shellSteps.Enqueue(new(){Name=name,Run=()=>start=_shellFrame,Done=()=>_shellFrame-start>=2,MaxFrames=900});}
        void Check(string name,Func<bool> check)=>Step(name,()=>RecordShellCheck(name,check(),null));
        Vector2 Point(float x)
        {
            var r=SettingsSourceSliderRect(ShellUiW,ShellUiH);
            return new(r.X+x*r.W/200f,r.Y+r.H*.5f);
        }
        void Pointer(float x,bool pressed,bool down)
        {
            Vector2 p=Point(x);_uiFixturePointer=p;_uiFixtureDown=down;
            HandleUiPointer(p,pressed,down);
        }
        void Capture(string name)=>Step(name,()=>
        {_uiFixturePointer=new(-10,-10);_uiFixtureDown=false;CaptureUiReference74(name);});
        Step("Settings18 open actual Sound controls",()=>
        {
            _uiFixturePointer=new(-10,-10);_uiFixtureDown=false;
            OpenNativeSettings();_settingsTab=2;ApplySettingsSliderValue("set-volume",.5f,false);LayoutShellControls();
        });
        Wait("Settings18 Sound paints");
        Check("Settings18 source200x20 live slider hit",()=>
        {
            var r=SettingsSourceSliderRect(ShellUiW,ShellUiH);var c=_shellControls.Single(c=>c.Id=="set-volume");
            return c.X==r.X&&c.Y==r.Y&&c.W==r.W&&c.H==r.H;
        });
        Check("Settings18 source24x24 checkbox live hit",()=>
        {
            var r=SettingsSourceCheckboxRect(ShellUiW,ShellUiH);var c=_shellControls.Single(c=>c.Id=="set-3d");
            return c.X==r.X&&c.Y==r.Y&&c.W==r.W&&c.H==r.H;
        });
        Step("Settings18 hover less arrow",()=>Pointer(8,false,false));Wait("Settings18 less hover paint");
        Check("Settings18 actual painter selects original less-on art on hover",()=>_settingsSliderPaint.Less&&!_settingsSliderPaint.More&&_settingsSliderPaint.Part==-2&&!_settingsSliderPaint.Down);
        Check("Settings18 hover preserves volume",()=>_shellSettings.SoundVolume==.5f);
        Step("Settings18 hover left track",()=>Pointer(40,false,false));Wait("Settings18 track hover paint");
        Check("Settings18 track hover uses both ordinary arrow states",()=>!_settingsSliderPaint.Less&&!_settingsSliderPaint.More&&_settingsSliderPaint.Part==-1);
        Step("Settings18 press less source region15",()=>Pointer(15,true,true));Wait("Settings18 less held paint");
        Check("Settings18 native strict less region applies one tenth",()=>MathF.Abs(_shellSettings.SoundVolume-.4f)<.0001f&&_settingsSliderPaint.Less&&_settingsSliderPaint.Down);
        Step("Settings18 release less",()=>Pointer(15,false,false));
        Check("Settings18 release persists Sound value",()=>MathF.Abs(ShellSettings.Load(_options.StateDir).SoundVolume-.4f)<.0001f&&_settingsSliderDrag is null);
        Step("Settings18 press source right boundary185",()=>Pointer(185,true,true));Wait("Settings18 more held paint");
        Check("Settings18 native strict more region applies one tenth",()=>_shellSettings.SoundVolume==.5f&&_settingsSliderPaint.More&&_settingsSliderPaint.Down);
        Step("Settings18 release more",()=>Pointer(185,false,false));
        Step("Settings18 drag through production pointer router",()=>
        {
            Pointer(100,true,true);Pointer(66.4f,false,true);Pointer(66.4f,false,false);
        });
        Wait("Settings18 intermediate source thumb paints");
        Check("Settings18 source pointer reaches quantized Sound30",()=>MathF.Abs(_shellSettings.SoundVolume-.3f)<.0001f&&MathF.Abs(ShellSettings.Load(_options.StateDir).SoundVolume-.3f)<.0001f);
        Check("Settings18 actual intermediate thumb uses source66.4 centre",()=>MathF.Abs(_settingsSliderPaint.ThumbCentre-66.4f)<.0001f);
        Capture("settings18-sound-30");
        bool sound3D=false;
        Step("Settings18 click actual checkbox",()=>{sound3D=_shellSettings.Sound3D;LayoutShellControls();ShellSyntheticClick("set-3d");});
        Wait("Settings18 checkbox off paints");
        Check("Settings18 actual checkbox applies and persists",()=>_shellSettings.Sound3D!=sound3D&&ShellSettings.Load(_options.StateDir).Sound3D==_shellSettings.Sound3D);
        Capture("settings18-sound-checkbox-opposite");
        Step("Settings18 restore checkbox",()=>ShellSyntheticClick("set-3d"));
        Step("Settings18 actual Video category",()=>{ShellSyntheticClick("settings-tab-3");LayoutShellControls();ApplySettingsSliderValue("set-res-scaling",1,false);});
        Wait("Settings18 Video paints");
        Step("Settings18 Video lower arrow",()=>Pointer(8,true,true));Wait("Settings18 Video held paint");
        Check("Settings18 Video lower arrow selects source setting2",()=>_shellSettings.ResolutionScaling==.5f&&_settingsSliderPaint.Less);
        Step("Settings18 Video release",()=>Pointer(8,false,false));
        Check("Settings18 Video release persists source setting2",()=>ShellSettings.Load(_options.StateDir).ResolutionScaling==.5f);
        Step("Settings18 Video drag to source minimum",()=>{Pointer(100,true,true);Pointer(-50,false,true);Pointer(-50,false,false);});
        Wait("Settings18 Video minimum paints");
        Check("Settings18 captured drag outside clamps source minimum",()=>_shellSettings.ResolutionScaling==0&&_settingsSliderPaint.ThumbCentre==20&&_settingsSliderDrag is null);
        Capture("settings18-video-minimum");
        Check("Settings18 original restart note remains drawn",()=>_settingsTextDrawn.Contains(SettingsVideoRestartNote));
        Step("Settings18 cancel restores original preferences",()=>CloseNativeSettings(false));
        Check("Settings18 normal modal closes and capture retires",()=>!_shellSettingsOpen&&_settingsSliderDrag is null);
    }
}
