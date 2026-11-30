using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildUiMotion83Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=2400)=>
            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool passed,string? detail=null)=>RecordShellCheck(name,passed,detail);
        void Click(string id)
        {
            LayoutShellControls();var c=_shellControls.Single(c=>c.Id==id);
            _uiFixturePointer=new(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=true;HandleUiPointer(UiPointer,true,true);
            _uiFixtureDown=false;HandleUiPointer(UiPointer,false,false);_uiFixturePointer=new(-10,-10);
        }
        var samples=new List<object>();bool partial=false;double started=0;float width=0;
        Step("start real original menu entrance",()=>
        {
            if(_shellSettingsOpen)CloseNativeSettings(false);ResetSourceAchievements78();ResetSourceVehicleDetails78();
            _browserSaved=_browserExtraContent78=_browserPopup=false;ResetSimulatorMenuTransition83();
            SetShellState(ShellStateKind.MainMenu,"ui-motion83");LayoutShellControls();
            Check("original entrance begins transparent at its real tile rectangles",_simulatorMenuMotion83!.All(m=>m.Opacity==0&&m.Remaining==NativeGameplayMenuMotion83.Duration));
        });
        Step("verify real settled entrance and start Routes whoosh",()=>
        {
            Check("actual entrance paints all five source images",_simulatorMenuPaint83.Count==5&&_simulatorMenuPaint83.Values.All(p=>p.Opacity==1&&p.FrameOpacity==1));
            width=MenuTileW(ShellUiW);started=_shellWall.Elapsed.TotalSeconds;Click("main-routes");
            Check("ordinary Routes release waits before changing screen",_shellState==ShellStateKind.MainMenu&&_simulatorMenuActivate83 is not null);
        },()=>
        {
            if(_simulatorMenuActivate83 is not null)
            {
                if(_simulatorMenuPaint83.TryGetValue(1,out var p)&&p.W>width&&p.W<ShellUiW)
                {
                    samples.Add(new{seconds=_shellWall.Elapsed.TotalSeconds-started,x=p.X,y=p.Y,width=p.W,height=p.H,opacity=p.Opacity,frameOpacity=p.FrameOpacity});
                    if(!partial && p.W>width+(ShellUiW-width)*.25f && p.W<width+(ShellUiW-width)*.85f)
                    {
                        partial=true;LayoutShellControls();
                        Check("moving body has one input owner and no stale tile actions",_shellControls.Any(c=>c.Id=="simulator-menu-transition83")&&!_shellControls.Any(c=>c.Id=="main-routes"));
                        var before=_simulatorMenuMotion83!.Select(m=>(m.Rectangle,m.Remaining,m.Opacity,m.FrameOpacity)).ToArray();
                        CaptureUiReference74("simulator-whoosh-partial83");
                        Check("reference capture cannot advance the actual menu animation",before.SequenceEqual(_simulatorMenuMotion83.Select(m=>(m.Rectangle,m.Remaining,m.Opacity,m.FrameOpacity))));
                    }
                }
                return false;
            }
            Check("actual source whoosh has a measured intermediate pose",partial&&samples.Count>0);
            Check("Routes callback commits only after source motion completion",_shellState==ShellStateKind.Routes&&_simulatorMenuMotion83![1].Remaining==0&&_simulatorMenuMotion83[1].Rectangle==new NativeGameplayMenuMotion83.Rect(0,0,1,1));
            return true;
        });
        Step("return through actual Routes back action",()=>Click("routes-back"));
        Step("verify contraction and actual Mouse cancellation",()=>
        {
            Check("all live grid endpoints settle after returning",_shellState==ShellStateKind.MainMenu&&!_browserSaved&&_simulatorMenuMotion83!.All(m=>m.Opacity==1&&m.FrameOpacity==1&&m.Remaining==0));
            Click("main-saved");CancelSimulatorMenuTransition83();
        });
        Step("verify canceled callback and open actual Saved page",()=>
        {
            Check("canceled whoosh cannot open a stale page",_shellState==ShellStateKind.MainMenu&&!_browserSaved&&_simulatorMenuActivate83 is null);
            Click("main-saved");
        });
        Step("verify source Saved delay and return",()=>
        {Check("ordinary Saved callback follows actual animation",_browserSaved&&_shellState==ShellStateKind.MainMenu);Click("saved-back");});
        Step("finish normal UI motion receipt",()=>
        {
            Check("return keeps all five installed actions live",_shellControls.Count(c=>c.Id.StartsWith("main-")&&c.Enabled)==5&&_shellControls.Any(c=>c.Id=="main-tutorials"&&c.Enabled));
            CaptureUiReference74("simulator-motion-settled83");
            string dir=_options.ShellCaptureDir??throw new InvalidOperationException("Capture directory required");
            File.WriteAllText(Path.Combine(dir,"simulator-motion83.json"),JsonSerializer.Serialize(new{qualification="Actual normal input, render-delta source motion and delayed original page callbacks. Same-state original phone temporal/raster parity remains separate.",samples},new JsonSerializerOptions{WriteIndented=true}));
            _uiFixturePointer=null;_uiFixtureDown=null;
        });
    }
    private void BuildSourceMessagesOverflow83Scenario()
    {
        // Reuse the actual world, native twenty-notification history, ordinary
        // tools action and save consumers; subsequent inputs target that window.
        BuildSourceMessages78Scenario(false);
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)=>
            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool passed)=>RecordShellCheck(name,passed,null);
        NativeDriverMessageHistory.Snapshot? history=null;var samples=new List<object>();
        void Pointer(PointerPhase phase,Vector2 point,PointerSource source)
        {
            _uiFixturePointer=null;_uiFixtureDown=null;_pointerRouter.FixtureMode=true;
            _pointerRouter.EnqueueFixture(phase,point*(_ui?.Scale??1),source);_pointerRouter.Poll(_shellWall.Elapsed.TotalSeconds);
            HandleUiPointer(UiPointer,phase==PointerPhase.Down,phase!=PointerPhase.Up&&phase!=PointerPhase.Cancel);
        }
        Step("observe actual source overflow painter",()=>
        {
            LayoutShellControls();PrepareSourceMessages78(DriverDp);history=_sim!.DriverMessageEvents.History.Capture();
            Check("actual twenty-message owner has real source scrollbar",_sourceMessagesMax78>0&&_shellControls.Any(c=>c.Id=="source-messages-scroll78"));
            float y=MessageWindowBounds(ShellUiW,ShellUiH).Item2;
            _shellClickConsumed=false;UpdateSourceMessagesWheel78(new(90*DriverDp,y+20*DriverDp),-1);
            Check("declared wheel event uses original range and is consumed",_sourceMessagesScroll78==9.6f&&_shellClickConsumed);
            float value=_sourceMessagesScroll78;UpdateSourceMessagesWheel78(new(90*DriverDp,y+20*DriverDp),-1);
            Check("consumed wheel is never processed twice",_sourceMessagesScroll78==value);
        });
        foreach(var source in new[]{PointerSource.Mouse,PointerSource.Touch})
        {
            Step("drag real Messages thumb via "+source,()=>
            {
                _sourceMessagesScroll78=0;LayoutShellControls();var c=_shellControls.Single(c=>c.Id=="source-messages-scroll78");
                Pointer(PointerPhase.Down,new(c.X+8*DriverDp,c.Y+20*DriverDp),source);
                Check(source+" starts actual thumb capture",_sourceMessagesCaptured78&&_sourceMessagesThumbDrag78&&_pointerRouter.Source==source);
                Pointer(PointerPhase.Move,new(c.X+8*DriverDp,c.Y+100*DriverDp),source);
                Check(source+" outside thumb drag reaches exact bottom",_sourceMessagesScroll78==_sourceMessagesMax78&&_shellClickConsumed);
                CaptureUiReference74("messages-overflow-bottom83-"+source);
                Pointer(PointerPhase.Move,new(c.X+8*DriverDp,c.Y-100*DriverDp),source);
                Check(source+" captured outside reversal reaches exact top",_sourceMessagesScroll78==0);
                Pointer(PointerPhase.Up,new(c.X+8*DriverDp,c.Y-100*DriverDp),source);
                Check(source+" release clears actual captured owner",!_sourceMessagesCaptured78&&_uiPressedControl is null);
                samples.Add(new{source=source.ToString(),maximum=_sourceMessagesMax78,scroll=_sourceMessagesScroll78});
            });
        }
        Step("verify preserved Messages history after source input",()=>
        {
            var after=_sim!.DriverMessageEvents.History.Capture();Check("scroll and pointer gestures preserve exact native history bytes",after.Lines==history!.Lines&&after.Utf8.SequenceEqual(history.Utf8));
            string dir=_options.ShellCaptureDir??throw new InvalidOperationException("Capture directory required");
            File.WriteAllText(Path.Combine(dir,"messages-overflow83.json"),JsonSerializer.Serialize(new{qualification="Actual normal window/painter and common Mouse/Touch router; wheel delta is explicitly supplied to its production consumer. This is not original device event/raster acceptance.",samples},new JsonSerializerOptions{WriteIndented=true}));
            _pointerRouter.Clear();_pointerRouter.FixtureMode=false;_uiFixturePointer=null;_uiFixtureDown=null;
        });
    }
}
