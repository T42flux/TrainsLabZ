using OpenTK.Mathematics;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildDriverRosterAnimation76Scenario()
    {
        void Step(string label,Action? action=null,Func<bool>? done=null,int max=900)=>_shellSteps.Enqueue(new(){Name=label,Run=action,Done=done,MaxFrames=max});
        void Check(string label,bool pass,string? detail=null)=>RecordShellCheck(label,pass,detail);
        var samples=new List<object>();
        double pausedClock=0;float closed=0;int selected=-1;
        void Sample(string phase)=>samples.Add(new{phase,frame=_shellFrame,viewport=new[]{ShellUiW,ShellUiH},wallClock=_shellWall.Elapsed.TotalSeconds,worldClock=_clock,
            open=_driverRosterOpen,position=_driverRosterMotion?.Position,velocity=_driverRosterMotion?.Velocity,edge=_driverRosterMotion?.Edge,
            openTarget=_driverRosterOpenTarget,visibleRows=_driverRosterVisibleRows,offset=DriverRosterMotionOffset,
            controls=_shellControls.Where(c=>c.Id.StartsWith("driver-roster-")).Select(c=>new{c.Id,c.X,c.Y,c.W,c.H}).ToArray(),
            paintedHeaders=_driverRosterDrawnHeaderRects.Select(r=>new{id=r.Key,r.Value.X,r.Value.Y,r.Value.W,r.Value.H}).ToArray(),
            paintedRows=_driverRosterDrawnRows.Select(r=>new{consist=r.Key,plateY=r.Value.PlateY,portraitY=r.Value.PortraitY,trainY=r.Value.TrainY}).ToArray()});
        void Capture(string name)
        {
            string directory=_options.ShellCaptureDir??throw new InvalidOperationException("Roster capture directory is required.");
            float before=_driverRosterMotion!.Position,velocity=_driverRosterMotion.Velocity,edge=_driverRosterMotion.Edge;
            CaptureShellReferenceFrame(Path.Combine(directory,name+".png"),3020,1440,()=>
            {
                _renderer!.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                BuildLampDraws();_renderer.Draw(_scene!,_camera!,3020f/1440,_wireframe,_debugFlat,_lampDraws);
            },()=>
            {
                DrawNativeDriverHud(3020,1440);
                Check("roster painter and moving hit rectangles agree "+name,PaintedHitRectsAgree());
                var up=_driverRosterDrawnHeaderRects.GetValueOrDefault("driver-roster-up");
                var down=_driverRosterDrawnHeaderRects.GetValueOrDefault("driver-roster-down");
                float gap=_driverRosterDrawnRows.Values.Min(r=>r.PlateY)-down.Y-down.H;
                Check("actual roster header consumes original24+24 rectangles and2-unit gap "+name,
                    _driverRosterDrawnHeaderRects.Count==2&&up.H==24*DriverDp&&down.H==24*DriverDp&&
                    MathF.Abs(down.Y-up.Y-up.H)<.001f&&MathF.Abs(gap-2*DriverDp)<.001f);
                Sample(name+"-3020");
            });
            Check("reference layout queries preserve roster motion "+name,
                _driverRosterMotion.Position==before&&_driverRosterMotion.Velocity==velocity&&_driverRosterMotion.Edge==edge);
        }
        bool PaintedHitRectsAgree()
        {
            var controls=_shellControls.Where(c=>c.Id.StartsWith("driver-roster-select-")).ToArray();
            return controls.Length==_driverRosterVisibleRows&&controls.All(c=>
            {
                int index=int.Parse(c.Id["driver-roster-select-".Length..]);
                return _driverRosterDrawnRows.TryGetValue(index,out var row)&&MathF.Abs(c.Y-row.PortraitY)<.001f;
            });
        }
        void SelectMovingRow()
        {
            Check("row click occurs at a committed partial source pose",_driverRosterMotion!.Position>_driverRosterOpenTarget&&_driverRosterOpen);
            LayoutShellControls();var row=_shellControls.First(c=>c.Id.StartsWith("driver-roster-select-"));
            selected=int.Parse(row.Id["driver-roster-select-".Length..]);
            _uiFixturePointer=new(row.X+row.W/2,row.Y+row.H/2);_uiFixtureDown=true;
            HandleUiPointer(_uiFixturePointer.Value,true,true);_uiFixtureDown=false;HandleUiPointer(_uiFixturePointer.Value,false,false);
            Check("moving row selects its own existing train without collapsing roster",_consistIndex==selected&&_driverRosterOpen);
            _uiFixturePointer=new(1,1);_uiPressedControl=null;Sample("partial-pose-click");
        }
        Step("load normal roster route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for normal roster world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("open roster while actual world is paused",()=>
        {
            _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("roster motion76");
            // The route's initial active train may be driverless. Exercise
            // the real assignment consumer with existing source catalogue
            // identities, as an explicit UI fixture rather than an authored
            // session-state claim.
            while(DriverRosterTrains().Length<3)
            {
                var train=_sim!.Trains.First(t=>!t.Consumed&&t.Driver is null&&
                    t.Vehicles.Any(v=>v.Spec.OriginalDccDisabledByte==0));
                var driver=_driverCatalog.First(d=>!_sim.Trains.Any(t=>t.Driver?.Kuid==d.Kuid));
                AssignDriver(train,driver);
                if(train.Driver is null)throw new InvalidOperationException(_driverNotice);
            }
            SelectActiveTrain(_sim!.Trains.IndexOf(DriverRosterTrains()[0]));
            _uiFixturePointer=new(1,1);_uiFixtureDown=false;SelectDriverCamera("Free roaming view");
            LayoutShellControls();pausedClock=_clock;closed=_driverRosterMotion!.Position;
            Check("normal UI fixture has source-identity drivers for two rows and paging header",DriverRosterTrains().Length>=3,"Existing source catalogue drivers are assigned through the real consumer only when the normal route has fewer than three; not an original authored-session assignment claim.");
            Check("closed roster has no row hit targets",_driverRosterVisibleRows==0&&!_shellControls.Any(c=>c.Id.StartsWith("driver-roster-select-")));
            ToggleDriverRoster();
        });
        Step("capture opening roster during original displacement",done:()=>
        {
            if(_driverRosterVisibleRows<1||_driverRosterMotion!.Position<=_driverRosterOpenTarget||_driverRosterDrawnRows.Count==0)return false;
            Check("paused world does not stop roster UI motion",_clock==pausedClock&&_driverRosterMotion.Position<closed);
            Capture("driver-roster-opening");
            Sample("opening");SelectMovingRow();return true;
        });
        Step("wait for two settled roster rows",done:()=>_driverRosterMotion!.Position==_driverRosterOpenTarget&&_driverRosterMotion.Velocity==0&&_driverRosterVisibleRows==2);
        Step("capture original roster open target",()=>{Capture("driver-roster-open");Sample("open");});
        Step("begin closing original roster",()=>ToggleDriverRoster());
        Step("interrupt closing without snapping",done:()=>
        {
            if(_driverRosterMotion!.Position<=_driverRosterOpenTarget||_driverRosterVisibleRows==0)return false;
            float position=_driverRosterMotion.Position,velocity=_driverRosterMotion.Velocity;
            Check("closing rows are painted while their hit targets are retired",_driverRosterDrawnRows.Count>0&&!_shellControls.Any(c=>c.Id.StartsWith("driver-roster-select-")));
            Check("closing paging headers remain painted without accepting hits",_driverRosterDrawnHeaderRects.Count==2&&!_shellControls.Any(c=>c.Id.StartsWith("driver-roster-")));
            Sample("closing");ToggleDriverRoster();
            Check("reopening retains source position and velocity",_driverRosterMotion.Position==position&&_driverRosterMotion.Velocity==velocity&&_driverRosterOpen);
            return true;
        });
        Step("wait for reopened roster",done:()=>_driverRosterMotion!.Position==_driverRosterOpenTarget&&_driverRosterMotion.Velocity==0);
        Step("close roster completely",()=>ToggleDriverRoster());
        Step("wait for original closed target",done:()=>_driverRosterMotion!.Position==_driverRosterMotionHeight-104&&_driverRosterMotion.Velocity==0&&_driverRosterVisibleRows==0);
        Step("verify closed roster and write motion receipt",()=>
        {
            Check("closed source target retires rows and hit rectangles",_driverRosterDrawnRows.Count==0&&!_shellControls.Any(c=>c.Id.StartsWith("driver-roster-select-")));
            Check("entire roster transition kept physics paused",_clock==pausedClock);
            Sample("closed");File.WriteAllText(Path.Combine(_options.StateDir??".","driver-roster-motion76.json"),JsonSerializer.Serialize(new{
                qualification="Actual normal desktop adapter consumes original scalar transition with existing two-row geometry. Full original Android event lifetime, scrolling raster and tap oval remain separate.",samples},new JsonSerializerOptions{WriteIndented=true}));
            _uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;
        });
    }

}
