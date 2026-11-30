using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildSourceDriverTicker83Scenario(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=2400)=>
            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done is null?null:()=>
            {
                if(_shellState==ShellStateKind.Error)throw new InvalidDataException(_shellMessage);
                if(_shellState is ShellStateKind.Driver or ShellStateKind.Paused && _gslHost is{Available:false} failed)
                    throw new InvalidDataException("Actual source ticker VM is unavailable: "+string.Join("; ",failed.VmErrors.Select(e=>e.Error)));
                return done();
            },MaxFrames=max});
        const string consumer="DriverModule:-16:10240:127";
        const string warning="Locomotive sanders are active.";
        int warningPaints=warning.Length;
        string metadata=Path.Combine(_options.StateDir??".","source-driver-ticker83-save.json");
        TrainVehicle? car=null;double started=0;int frames=0;string savedHash="";
        SourceDriverTicker83? page=null;var samples=new List<object>();
        void Check(string name,bool ok)=>RecordShellCheck(name,ok,_gslHost?.DriverTicker83?.Text);
        string SaveHash()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ShellSavePath))).ToLowerInvariant();
        void Resolve()
        {
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(c=>c.SourceKey=="0:2");
            var train=_sim.Trains.Single(t=>t.Vehicles.Contains(car));
            SelectActiveTrain(_sim.Trains.IndexOf(train),car.SourceKey);SelectDriverCamera("Chase view");
        }
        uint PhysicsModel()=>_sim!.Trains.Single(t=>t.Vehicles.Contains(car!)).Physics.EngineControls.Graph.State.Mode;
        void Click(string id){LayoutShellControls();ShellSyntheticClick(id);}
        void Sand(float value)
        {
            if(_sim!.SetNativeEngineSetting(car!,"sanding",value)!=NativeEngineQueryStatus.Success)
                throw new InvalidDataException("The real selected locomotive refused its native sanding setting.");
        }
        void Sample(string label)
        {
            page=_gslHost!.DriverTicker83;LayoutShellControls();
            var b=PlayerStatusBounds(ShellUiW,ShellUiH);
            samples.Add(new{label,page,worldMode=_sim!.NativeDriverMode,physicsModel=PhysicsModel(),paint=DriverTickerPaintCount83,bounds=new{b.X,b.Y,b.W,b.H},
                submitted=_gslHost.LastAuthoritativeSubmittedClock,acknowledged=_gslHost.LastAcknowledgedVmClock,
                controls=_shellControls.Select(c=>c.Id).ToArray(),messageWindow=_messageWindowVisible});
        }
        void WaitSubmittedFrame()=>Step("drain the already-submitted normal frame before measuring paused pumps",
            done:()=>_gslHost is{}host&&host.LastAcknowledgedVmClock>=host.LastAuthoritativeSubmittedClock&&
                (host.DriverTicker83 is null||host.DriverTicker83.Clock>=host.LastAuthoritativeSubmittedClock));
        Step("load actual source Local Freight ticker world",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100002")));
        Step("wait for real compiled instructions and selected ticker owner",done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true}&&SessionBrowserPages83.Any(),max:4800);
        Step("select actual powered SW7 and pause",()=>{Resolve();PauseShell("source ticker acceptance");});
        WaitSubmittedFrame();
        if(cold)
        {
            Step("restore ordinary visible ticker save in fresh process",()=>
            {
                using var doc=JsonDocument.Parse(File.ReadAllText(metadata));savedHash=doc.RootElement.GetProperty("sha256").GetString()!;
                if(SaveHash()!=savedHash)throw new InvalidDataException("Ticker save differs from the retained warm receipt.");
                LoadShellSession();Resolve();page=_gslHost!.DriverTicker83;
                var expected=JsonSerializer.Deserialize<SourceDriverTicker83>(doc.RootElement.GetProperty("page"))!;
                if(expected.Consumer!=consumer)throw new InvalidDataException("Cold Legacy gate requires its new warm save; historical Phone saves stay separate.");
                Check("fresh native-world restore retains original ticker text clock polls and selection",
                    page is{Visible:true,Consumer:consumer}&&page.Text==warning&&page.Clock==expected.Clock&&page.Polls==expected.Polls&&page.Selected==expected.Selected&&page.Rect.SequenceEqual(expected.Rect));
            });
            Step("verify restored native Cab mode without advancing the source clock",()=>Check("ordinary save restores original world Cab and manager model2",_sim!.NativeDriverMode==1&&PhysicsModel()==2));
            Step("paint source ticker after fresh native-world restore",done:()=>DriverTickerPaintCount83==warningPaints);
            Step("verify fresh source paint and input save",()=>
            {
                Check("fresh Game renderer consumes the exact Legacy warning including its period",DriverTickerPaintCount83==warningPaints);
                Check("fresh ticker continuation never rewrites its input save",SaveHash()==savedHash);Sample("cold-visible");CaptureUiReference74("driver-ticker83-cold");
            });
        }
        else
        {
            Step("set real sanders in original DCC mode while GS clock is paused",()=>
            {
                Check("authored world begins with DCC mode and no fabricated Cabin warning",_sim!.NativeDriverMode==0&&_gslHost!.DriverTicker83 is null or{Visible:false});
                Sand(1);started=_gslHost!.DriverTicker83?.Clock??_gslHost.LastAcknowledgedVmClock;
                page=_gslHost.DriverTicker83;frames=0;
            });
            Step("paused pumps preserve source warning deadline",done:()=>++frames>=4);
            Step("verify no paused warning synthesis and resume original Main",()=>
            {
                Check("paused DCC sanding does not fabricate a Cabin panel or warning",_gslHost!.DriverTicker83 is null or{Visible:false});
                if(page is not null)Check("paused service preserves source clock and poll count",_gslHost.DriverTicker83?.Clock==page.Clock&&_gslHost.DriverTicker83?.Polls==page.Polls);
                ResumeShell("Legacy DCC negative source polls");
            });
            Step("wait at least two real half-second Main intervals in DCC",done:()=>_gslHost!.LastAcknowledgedVmClock>=started+1.1,max:4800);
            Step("pause original DCC negative branch",()=>PauseShell("Legacy DCC has no Cabin ticker consumer"));
            WaitSubmittedFrame();
            Step("retain original DCC negative evidence",()=>
            {
                Check("original manager model1 does not synthesize the Phone DCC sanding warning",PhysicsModel()==1&&_gslHost!.DriverTicker83 is null or{Visible:false});
                Sample("dcc-negative");CaptureUiReference74("driver-ticker83-dcc-negative");
                var instructions=SessionBrowserPages83.Single();LayoutShellControls();
                ShellSyntheticClick(SessionBrowserControl83(instructions.Id,"footer-1"));
            });
            // Genuine routed callbacks must publish each page before the next
            // footer action. No extra VM update/clock advance is manufactured.
            Step("wait for original instruction page2",done:()=>SessionBrowserPages83.SingleOrDefault()?.File=="city_and_country_usa_local_freight_pg2.html");
            Step("advance original instruction page2",()=>
            {
                var instructions=SessionBrowserPages83.Single();LayoutShellControls();
                ShellSyntheticClick(SessionBrowserControl83(instructions.Id,"footer-1"));
            });
            Step("wait for original instruction page3",done:()=>SessionBrowserPages83.SingleOrDefault()?.File=="city_and_country_usa_local_freight_pg3.html");
            Step("finish original instruction page3",()=>
            {
                var instructions=SessionBrowserPages83.Single();LayoutShellControls();
                ShellSyntheticClick(SessionBrowserControl83(instructions.Id,"footer-1"));
            });
            Step("wait for original Done callback to hide its page",done:()=>!SessionBrowserPages83.Any());
            Step("take manual control through the actual Stop button before the Cab-only warning",()=>
            {
                // Local Freight can give this same locomotive an AI target.
                // Native580124 deliberately keeps AI managers in model1 even
                // with the world Cab byte set. Exercise the real player action;
                // never assign model2 or remove the original policy guard.
                var train=_sim!.Trains.Single(t=>t.Vehicles.Contains(car!));
                var before=train.Physics.EngineControls.Graph.State;
                _shellConsumerLog.Add("ticker Cab precondition: type="+before.ControlType+" mode="+before.Mode+" hold="+before.Hold+" force="+before.ForceEnabled);
                Click("hud-stop");
                Check("actual Stop action takes manual control before Cab-only ticker acceptance",train.ControlOwner==TrainControlOwner.Manual);
            });
            Step("open actual QuickDrive book menu",()=>Click("hud-quickdrive"));
            Step("open actual control chooser",()=>Click("quickdrive-menu-entry"));
            Step("select original Control Type page",()=>Click("quick-tab-0"));
            Step("choose Cab through its real card",()=>Click("quick-cab"));
            Step("accept native world Cab mode and resume original Main",()=>
            {
                Click("quick-ok");Check("real QuickDrive acceptance owns native world Cab byte",_sim!.NativeDriverMode==1);
                started=_gslHost!.DriverTicker83?.Clock??_gslHost.LastAcknowledgedVmClock;
                ResumeShell("original Legacy Cab source poll");
            });
            Step("wait for real model2 IdleCabinPanel sanding warning",done:()=>PhysicsModel()==2&&_gslHost?.DriverTicker83 is{Visible:true,Text:warning,Consumer:consumer},max:4800);
            Step("pause real source Cabin warning",()=>PauseShell("Legacy Cabin warning visible"));
            WaitSubmittedFrame();
            Step("capture the drained Legacy source warning baseline",()=>
            {
                page=_gslHost!.DriverTicker83;
                Check("warning belongs to original Legacy consumer and selected canonical locomotive",page is{Style:3,Selected:"0:2",Consumer:consumer}&&PhysicsModel()==2);
                Check("source warning follows positive ordinary GS time",page!.Clock>started);Sample("cab-visible");
            });
            Step("wait for actual Legacy ticker painter",done:()=>DriverTickerPaintCount83==warningPaints);
            Step("verify native frame geometry and independent history window",()=>
            {
                page=_gslHost!.DriverTicker83!;
                Check("original style3 rectangle uses native outer-equals-client fields",page.Rect.SequenceEqual(new[]{73,488,1065,512}));
                Check("actual renderer consumes exact original Legacy text including final period",DriverTickerPaintCount83==warningPaints);
                Check("noninteractive ticker creates no control or scroll owner",!_shellControls.Any(c=>c.Id.Contains("ticker",StringComparison.OrdinalIgnoreCase)));
                _messageWindowVisible=true;LayoutShellControls();
                Check("separate message history does not suppress source warning",PlayerStatusBannerVisible&&MessageWindowVisible);frames=0;Sample("history-visible");
                CaptureUiReference74("driver-ticker83-visible");
            });
            Step("paint original warning with history",done:()=>++frames>=4);
            Step("verify source-only timing and close independent history",()=>
            {
                Check("paused render and other windows preserve source clock and polls",_gslHost!.DriverTicker83!.Clock==page!.Clock&&_gslHost.DriverTicker83.Polls==page.Polls);
                Check("ticker remains drawn behind later history window",DriverTickerPaintCount83==warningPaints);
                _messageWindowVisible=false;
            });
            Step("capture unobscured warning and ordinary save",()=>
            {
                Check("original instruction Next and Done callbacks expose unobscured warning",!SessionBrowserPages83.Any());
                Sample("unobscured");CaptureUiReference74("driver-ticker83-unobscured");
                if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                savedHash=SaveHash();Directory.CreateDirectory(_options.StateDir??".");
                File.WriteAllText(metadata,JsonSerializer.Serialize(new{sha256=savedHash,page=_gslHost.DriverTicker83}));
                started=_gslHost.DriverTicker83.Clock;ResumeShell("source ticker fifteen-second rotation");
            });
            Step("wait through unchanged original fifteen-second ticker rotation",done:()=>_gslHost?.DriverTicker83 is{}p&&p.Clock>=started+15.1,max:6000);
            Step("verify unchanged source rotation retains active sanding warning",()=>
            {
                PauseShell("source rotation observed");Check("one active source warning survives its original rotation timer",_gslHost!.DriverTicker83 is{Visible:true,Text:warning});Sample("rotation");
            });
        }
        Step("remove warning through actual native sanders and source clock",()=>{Sand(0);ResumeShell("source ticker removal poll");});
        Step("wait for genuine source warning removal",done:()=>_gslHost?.DriverTicker83 is{Visible:false},max:2400);
        Step("pause after original source warning removal",()=>{PauseShell("source ticker removed");frames=0;});
        Step("paint hidden source ticker",done:()=>++frames>=3);
        Step("verify source removal and retain actual Game receipt",()=>
        {
            Check("real source last-warning removal hides frame and glyphs",!PlayerStatusBannerVisible&&DriverTickerPaintCount83==0);
            Check("ticker path retains strict native service and original VM owners",_gslHost is{Available:true,NativeDriverCallsRefused:0,NativeControlIdentityRefusals:0}&&_gslHost.VmErrors.Count==0);
            Sample("removed");string dir=_options.ShellCaptureDir??throw new InvalidOperationException("Capture directory required.");
            File.WriteAllText(Path.Combine(dir,"source-driver-ticker83.json"),JsonSerializer.Serialize(new{
                qualification="Actual Game original Legacy DriverModule -16:10240:127 component, DCC model1 negative and Cab model2 IdleCabinPanel warning/removal, native sanders, ordinary VM-clock scheduler, style3 renderer and save/fresh native-world continuation. No manually injected warnings or extra ticks. Full module/HUD lifecycle and original-device temporal/raster equivalence remain separate.",cold,samples},new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
