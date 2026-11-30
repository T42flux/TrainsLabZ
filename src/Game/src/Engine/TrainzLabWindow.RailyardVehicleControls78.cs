using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void LayoutRailyardVehicleControls78(float w,float h)
    {
        if (_railyardPreview is not { } preview) return;
        var resource = preview.Controls;
        void Button(string id,int slot,bool visible,Action action)
        {
            if(!visible)return;
            var r=RailyardVehicleCell87(slot,w,h);
            AddControl(new(){Id=id,X=r.X,Y=r.Y,W=r.W,H=r.H,HitOnly=true,OnClick=action});
        }
        Button("railyard-lights",0,resource?.HasLights == true,preview.ToggleLights);
        Button("railyard-horn",1,resource?.HasHorn == true,preview.SoundHorn);
        Button("railyard-pantograph",2,preview.HasPantographControl98,preview.CyclePantograph);
    }
    private void DrawRailyardVehicleControls78(float w,float h)
    {
        if (_ui is null || _railyardPreview is not { } preview) return;
        var resource = preview.Controls;
        void Button(string id,string sprite,int slot,bool visible)
        {
            if(!visible)return;
            var r=RailyardVehicleCell87(slot,w,h);
            var control=_shellControls.FirstOrDefault(c=>c.Id==id);
            string state=control is not null&&UiDown(control)?"on":"off";
            if(Art("hud_ry_"+sprite+"_"+state+".png") is {} image)
                _ui.Image(image,r.X,r.Y,r.W,r.H,Vector4.One);
        }
        Button("railyard-lights","lights",0,resource?.HasLights == true);
        Button("railyard-horn","horn",1,resource?.HasHorn == true);
        Button("railyard-pantograph","pants",2,preview.HasPantographControl98);
    }
    private void UpdateRailyardVehicleControls78()
    {
        if(_railyardPreview is not {} preview)return;
        preview.SoundVolume=_shellSettings.SoundVolume;
        preview.SpatialSound=_shellSettings.Sound3D;
        if(!_shellFocus)preview.StopHorn(true);
    }
    private void BuildRailyardVehicleControls78Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)=>
            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,Func<bool> pass,Func<string>? detail=null)=>
            Step("assert "+name,()=>RecordShellCheck(name,pass(),detail?.Invoke()));
        void Down(string id)=>Step("ordinary pointer down "+id,()=>
        {
            var c=_shellControls.Single(c=>c.Id==id);var p=new Vector2(c.X+c.W/2,c.Y+c.H/2);
            _uiFixturePointer=p;_uiFixtureDown=true;HandleUiPointer(p,true,true);
        });
        void Up(string id)=>Step("ordinary pointer release "+id,()=>
        {
            var c=_shellControls.Single(c=>c.Id==id);var p=new Vector2(c.X+c.W/2,c.Y+c.H/2);
            _uiFixtureDown=false;HandleUiPointer(p,false,false);_uiFixtureDown=null;_uiFixturePointer=null;
        });
        void Tap(string id){Down(id);Up(id);}
        void Select(string kuid)=>Step("fixture chooses installed model "+kuid,()=>
            SelectRailyard(_railyardCatalog!.Entries.Single(e=>e.Kuid==kuid)));
        void Capture(string name)=>Step("capture actual vehicle controls "+name,()=>
            CaptureShellReferenceFrame(Path.Combine(_options.ShellCaptureDir!,name+".png"),3020,1440,
                ()=>_railyardRenderer!.DrawRailyard(_railyardPreview!,3020f/1440),()=>DrawRailyard(3020,1440)));
        RailyardPreview? retired=null;int requests=0,releases=0;
        Step("focus actual Railyard controls fixture",()=>ShellFocusChanged(true));
        Tap("main-railyard");
        Step("wait actual resource-owned Railyard",null,()=>_railyardPreview is not null,4800);
        Check("vehicle controls retain no Scene TrainSim or VM",()=>_scene is null&&_sim is null&&_gslHost is null);
        Check("all102 control identities have independent original resource predicates",()=>
            _railyardCatalog!.VehicleControls.Vehicles.Count==102&&
            _railyardCatalog.VehicleControls.Vehicles.Values.Count(v=>v.HasLights)==33&&
            _railyardCatalog.VehicleControls.Vehicles.Values.Count(v=>v.HasHorn)==37&&
            _railyardCatalog.VehicleControls.Vehicles.Values.All(v=>!v.HasPantograph));
        Check("all six exact authored vehicle control cells are loaded",()=>
            new[]{"horn","lights","pants"}.All(n=>new[]{"off","on"}.All(s=>Art("hud_ry_"+n+"_"+s+".png") is {Width:64,Height:32})));
        Select("-1:100159");
        Check("source Baggage has no light horn or pantograph controls",()=>
            !_shellControls.Any(c=>c.Id is "railyard-lights" or "railyard-horn" or "railyard-pantograph")&&
            _railyardPreview!.Controls is {HasLights:false,HasHorn:false,HasPantograph:false});
        Select("-1:100871");
        Check("source SD40 exposes actual lights and exact per-car horn only",()=>
            _shellControls.Any(c=>c.Id=="railyard-lights")&&_shellControls.Any(c=>c.Id=="railyard-horn")&&
            !_shellControls.Any(c=>c.Id=="railyard-pantograph")&&
            _railyardPreview!.Controls is {HasLights:true,Horn:"horn_hs_523_54610",HasPantograph:false});
        Check("SD40 four source emitters begin powered off",()=>
            _railyardPreview!.Controls!.Emitters.Count==4&&!_railyardPreview.HeadlightPower);
        Capture("railyard78-sd40-controls-off");
        Down("railyard-lights");
        Check("light pointer press uses pressed authored state before action",()=>
            UiDown(_shellControls.Single(c=>c.Id=="railyard-lights"))&&!_railyardPreview!.HeadlightPower);
        Capture("railyard78-sd40-lights-pressed");
        Up("railyard-lights");
        Check("release toggles actual headlight power and original front targets",()=>
            _railyardPreview!.HeadlightPower&&_railyardPreview.LightChanges==1&&
            _railyardPreview.Headlights.Count==4&&_railyardPreview.Headlights.Count(l=>l.Intensity>0)==2&&
            _railyardPreview.Headlights.All(l=>l.TexturePath==_railyardCatalog!.VehicleControls.CoronaPath&&l.Corona is not null));
        Capture("railyard78-sd40-headlights-on");
        Check("actual renderer advances source corona alpha",()=>_railyardPreview!.Headlights.Any(l=>l.Corona!.Alpha>0));
        Tap("railyard-info");
        Check("vehicle controls survive original Info child replacement",()=>
            _railyardInfo&&_shellControls.Any(c=>c.Id=="railyard-lights")&&_shellControls.Any(c=>c.Id=="railyard-horn"));
        Capture("railyard78-sd40-info-controls");
        Tap("railyard-lights");
        Check("second light release clears actual source targets",()=>!_railyardPreview!.HeadlightPower&&
            _railyardPreview.LightChanges==2&&_railyardPreview.Headlights.All(l=>l.Intensity==0));
        Down("railyard-horn");
        Check("horn pointer press uses original on cell without early sound",()=>
            UiDown(_shellControls.Single(c=>c.Id=="railyard-horn"))&&_railyardPreview!.HornRequests==0);
        Capture("railyard78-sd40-horn-pressed");
        Up("railyard-horn");
        Check("ordinary horn release starts exact original audio resource",()=>
            _railyardPreview!.HornRequests==1&&_railyardPreview.HornRemaining>0&&
            _railyardPreview.Audio is {Enabled:true,PlayFailed:0} audio&&
            audio.ResolveHornForTraincar("-1:100871")=="horn_hs_523_54610"&&
            audio.LiveVoices().Any(v=>v.Tag is {} tag&&tag.StartsWith("horn:railyard",StringComparison.Ordinal)&&v.IsPlaying&&v.Gain>0),
            ()=>_railyardPreview!.Audio?.VoiceDump()??"No real audio host");
        Step("source one-second countdown ends through actual release",null,()=>
            _railyardPreview!.HornRemaining<=0&&_railyardPreview.HornReleases==1);
        Check("original horn release reaches source audio voice owner",()=>
            _railyardPreview!.Audio!.HornEvents.Any(e=>e.Action is "release" or "release-headless"));
        Step("wait authored release to retire actual horn voices",null,()=>_railyardPreview!.Audio!.ActiveHornVoices==0,1800);
        Tap("railyard-horn");
        Step("capture current horn ownership before focus loss",()=>{requests=_railyardPreview!.HornRequests;releases=_railyardPreview.HornReleases;ShellFocusChanged(false);});
        Step("observe next normal focus cleanup",null,()=>_railyardPreview!.HornRemaining==0);
        Check("focus loss immediately retires the actual preview horn",()=>
            requests==2&&_railyardPreview!.HornReleases==releases+1&&_railyardPreview.Audio!.ActiveHornVoices==0);
        Step("restore normal focus",()=>ShellFocusChanged(true));
        Tap("railyard-horn");
        Select("-1:100159");
        Check("selection retires sound and power through preview resource owner",()=>
            _railyardPreview!.HornRemaining==0&&!_railyardPreview.HeadlightPower&&
            _railyardPreview.Audio!.ActiveHornVoices==0&&!_shellControls.Any(c=>c.Id=="railyard-horn"));
        Step("retain preview solely for post-disposal assertions",()=>retired=_railyardPreview);
        Tap("railyard-back");
        Check("exit disposes real preview sound and emitter owners",()=>
            _shellState==ShellStateKind.MainMenu&&_railyardPreview is null&&
            retired is {Audio:null}&&retired.Headlights.Count==0);
    }
}
