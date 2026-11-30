using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Explicit acceptance selector only. Queue properties pass through the
    // normal canonical DriverCommands owner; no Commands.Add or image stub.
    private void BuildDriverRosterIcons83Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck(name,ok,detail);
        // Explicit test-only variant. The default selector remains USA;
        // a fresh isolated British run exercises its actual Portal actor.
        bool portalFixture=Environment.GetEnvironmentVariable("TRAINZLAB_ROSTER_PORTAL83")=="1";
        string route=portalFixture?"british-midlands":"usa-city-and-country";
        string profile=portalFixture?"447264-100011":"447264-100007";
        int sourceRosterCount=0;
        RouteDriverRosterRow[] rows=[];
        NativeIndustrySource83.Industry? industry=null;
        double pausedClock=0;
        string before="";
        object? captureMetadata=null;
        string QueueState()=>JsonSerializer.Serialize(rows.Select(row=>new{row.Driver.IdentityKey,row.Driver.Index,
            row.Driver.Running,commands=row.Driver.Commands.Select(c=>new{c.Kuid,c.Properties})}));
        string? TrainImage(RouteDriverRosterRow row)=>DriverTrainPreviewImage83(row.Vehicles.FirstOrDefault());
        void Source(bool ok,string? error)
        {if(!ok)throw new InvalidDataException(error??"Original driver queue consumer refused the UI fixture.");}
        Step("load normal source roster "+profile,()=>BeginShellLoad(_shellMenu!.Sessions(route)
            .Single(s=>s.AuthoredProfileId==profile)));
        Step("wait for source roster world",done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true},max:4800);
        Step("wait original roster DriverSetup",done:()=>
        {
            // The direct runtime exposes typed rule state; its diagnostic JSON
            // is rules[].complete, not the legacy VM ruleStates/fields stream.
            var runtime=_gslHost!.EnsureCompiledSessions();
            if(runtime is null||!runtime.Sessions.TryGetValue(profile,out var session))return false;
            var setup=session.Rules.Values.Where(r=>r.ClassName=="DriverSetupRule").ToArray();
            if(setup.Length!=1)throw new InvalidDataException("Expected exactly one actual source DriverSetup rule: "+profile);
            if(setup[0].State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)
                throw new InvalidDataException("Actual roster DriverSetup failed: "+setup[0].LastError);
            if(setup[0].State!=CompiledSessionRuleState83.Ended)return false;
            string stateDir=_options.StateDir??".";Directory.CreateDirectory(stateDir);
            File.WriteAllText(Path.Combine(stateDir,"driver-roster-icons83-runtime.json"),_gslHost!.CaptureSessionRuntime());
            return true;
        },max:4800);
        Step("prepare real paused drivers and source queues",()=>
        {
            _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;PauseShell("roster icon acceptance83");
            CloseDriverToolbarMenus();CloseQuickDrive();CloseDriverCommandMenu();
            _uiFixturePointer=new(1,1);_uiFixtureDown=false;
            Check("roster capture uses the matching600-unit logical height",
                MathF.Round(ShellUiH/DriverDp)==600,
                "Use --shell-size1600x763; do not capture a differently proportioned desktop pose as the original600-unit layout.");
            // Read only actual source-created rows. USA's selected population
            // has five eligible managers; the Portal run also admits a genuine
            // two-row roster without manufacturing another driver/header.
            var roster=CurrentDriverRosterRows();sourceRosterCount=roster.Length;
            if(roster.Length<(portalFixture?2:3))throw new InvalidDataException("Actual source roster is too small for the declared fixture: "+profile+" / "+roster.Length);
            rows=roster.Take(2).ToArray();
            if(rows.Length!=2||rows.Any(r=>!r.Driver.SourceVmOwned||r.Driver.NativeScriptIdentity is null))
                throw new InvalidDataException("Roster icon fixture requires two canonical original driver actors.");
            // Verified by the actual published NativeIndustrySource83.Load:
            // British has only a separately owned Portal; Outback has none.
            // Northhills is the original placed USA MultipleIndustryNew actor.
            industry=portalFixture
                ?_sim!.PortalSource83!.Industries.SingleOrDefault(i=>i.Name=="Portal 1"&&i.Kuid=="-3:10192")
                :_sim!.IndustrySource83!.Industries.SingleOrDefault(i=>i.Name=="Northhills Loading Track"&&i.Kuid=="-19:10165");
            if(industry is null)throw new InvalidDataException("The actual declared source industry/Portal is absent: "+profile);
            foreach(var row in rows)
            {
                Source(_gslHost!.ClearDriverQueue(row.Driver,out string? error),error);
                Source(_gslHost!.SetDriverRunning(row.Driver,false,out error),error);
            }
            Source(_gslHost!.AppendDriverCommand(rows[0].Driver,new(){Kuid="-3:10090",Label="Wait",
                Properties=JsonSerializer.SerializeToElement(new{timeToWait=5d})},out string? appendError),appendError);
            Source(_gslHost!.AppendDriverCommand(rows[1].Driver,new(){Kuid="-3:10058",Label="Navigate To",
                Properties=JsonSerializer.SerializeToElement(new{industryName=industry!.Name,trackName=""})},out appendError),appendError);
            foreach(var row in rows)Source(_gslHost!.SetDriverRunning(row.Driver,false,out string? error),error);
            SelectRosterTarget(rows[0].Target);SelectDriverCamera("Free roaming view");
            if(_driverRosterOpen)ToggleDriverRoster();
            LayoutShellControls();pausedClock=_clock;
        });
        Step("wait canonical queue readback",done:()=>rows.Length==2&&rows.All(r=>r.Driver.Commands.Count==1&&!r.Driver.Running));
        Step("check source icons and open actual roster",()=>
        {
            string targetImage=industry!.Kuid switch
            {
                "86311:45052"=>"hud_command_industry_86311_45052.png",
                "-19:10165"=>"hud_command_industry_n19_10165.png",
                "-3:10192"=>"hud_command_industry_n3_10192.png",
                _=>throw new InvalidDataException("The actual source image has no recovered binding."),
            };
            Check("first real source queue resolves original Wait asset",rows[0].Driver.Commands[0].Kuid=="-3:10090"&&
                DriverRosterCommandIcon83(rows[0].Driver)=="hud_command_n3_10090.png");
            Check("second real source queue resolves its actual Industry thumbnail",rows[1].Driver.Commands[0].Kuid=="-3:10058"&&
                DriverRosterCommandIcon83(rows[1].Driver)==targetImage,industry!.Name+" / "+industry!.Kuid);
            Check("all source roster icon assets were loaded by production preloader",
                Art("hud_command_n3_10090.png") is not null&&Art(targetImage) is not null&&
                Art("hud_command_57344_80001.png") is not null&&Art("hud_command_131986_1091.png") is not null&&Art("hud_command_n3_10213.png") is not null);
            before=QueueState();ToggleDriverRoster();
        });
        Step("wait for settled two-row source roster",done:()=>_driverRosterOpen&&_driverRosterVisibleRows==2&&
            _driverRosterMotion is{}motion&&motion.Position==_driverRosterOpenTarget&&motion.Velocity==0,max:1800);
        Step("capture actual queued roster at original viewport",()=>
        {
            string dir=_options.ShellCaptureDir??throw new InvalidDataException("Roster capture directory is required.");
            float position=_driverRosterMotion!.Position,velocity=_driverRosterMotion!.Velocity,edge=_driverRosterMotion!.Edge;
            CaptureShellReferenceFrame(Path.Combine(dir,"driver-roster-icons83.png"),3020,1440,()=>
            {
                _renderer!.ApplyEnvironment(EnvironmentPalette.Sample(_environment.TimeOfDayHours));
                BuildLampDraws();_renderer.Draw(_scene!,_camera!,3020f/1440,_wireframe,_debugFlat,_lampDraws);
            },()=>
            {
                DrawNativeDriverHud(3020,1440);
                captureMetadata=new{fixture=portalFixture?"british-portal":"usa-industry",profile,sourceRosterCount,
                    viewport=new[]{3020,1440},scale=DriverDp,logicalHeight=1440/DriverDp,
                    position=_driverRosterMotion!.Position,openTarget=_driverRosterOpenTarget,
                    headers=_driverRosterDrawnHeaderRects.Select(h=>new{h.Key,h.Value.X,h.Value.Y,h.Value.W,h.Value.H}),
                    rows=rows.Select((row,i)=>new{index=i,consist=row.Index,driver=row.Driver.IdentityKey,
                        row.Driver.Portrait,trainImage=TrainImage(row),trainAssetKuid=row.Vehicles.FirstOrDefault()?.Spec.Traincar,
                        trainInstanceName=row.Vehicles.FirstOrDefault()?.Name,command=row.Driver.Commands[0].Kuid,commandImage=DriverRosterCommandIcon83(row.Driver),
                        rect=_driverRosterDrawnRows.TryGetValue(row.Index,out var drawn)?new[]{0f,drawn.PlateY,drawn.PortraitY,drawn.TrainY}:null,
                        templateTargets=new{plate=new[]{-2f,344f+i*60,128f,64f},portrait=new[]{3f,354f+i*60,32f,32f},
                            command=new[]{35f,352f+i*60,33f,32f},train=new[]{2f,380f+i*60,64f,32f}}}),
                    industry=new{industry!.Name,industry!.Kuid},queueBefore=before,queueAfter=QueueState()};
            });
            Check("roster FBO observation preserves committed source motion",_driverRosterMotion!.Position==position&&
                _driverRosterMotion!.Velocity==velocity&&_driverRosterMotion!.Edge==edge);
            Check("actual roster painters leave canonical queues unchanged",QueueState()==before);
            Check("actual roster capture holds world elapsed time",_clock==pausedClock);
            Check("actual roster contains both source command tiles with its real header count",_driverRosterDrawnRows.Count==2&&
                _driverRosterDrawnHeaderRects.Count==(sourceRosterCount>2?2:0));
            Directory.CreateDirectory(_options.StateDir??".");
            File.WriteAllText(Path.Combine(_options.StateDir??".","driver-roster-icons83.json"),JsonSerializer.Serialize(new{
                schema="actual-driver-roster-icons83/1",metadata=captureMetadata,
                qualification="Published Game normal driver/industry owners, actual canonical queue API, production asset preloader and real3020x1440FBO. Explicit paused UI fixture uses authored source identities. No driver queue, resource or GetIcon return replacement; not original-phone raster or full animation acceptance."},new JsonSerializerOptions{WriteIndented=true}));
            _uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;
        });
    }
}
