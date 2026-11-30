using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record SourceMemberLights78(string Vehicle,bool Headlight,bool Highbeam);
    private sealed record SourceCommandReceipt78(string Map,string Driver,string Vehicle,string SaveSha256,bool Headlight,bool Highbeam,uint Priority,SourceMemberLights78[] Members);
    private void BuildSourceCommands78Scenario(bool cold,string? onlyMap=null)
    {
        Directory.CreateDirectory(_options.StateDir??".");
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)=>
            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void TapLabel(string label)=>Step("ordinary source menu pointer "+label,()=>
        {
            static string Normal(string text)=>text.Trim().TrimEnd('>').Trim();
            for(int attempt=0;attempt<12;attempt++)
            {
                LayoutShellControls();
                var control=_shellControls.LastOrDefault(c=>
                    (c.Id.StartsWith("cmd-menu-",StringComparison.Ordinal)||c.Id.StartsWith("cmd-sub-",StringComparison.Ordinal))&&
                    Normal(c.Text)==Normal(label));
                if(control is not null){ShellSyntheticClick(control.Id);return;}
                if(_commandPanels78.Count==0)break;
                var panel=_commandPanels78[^1];
                var from=new Vector2(panel.X+panel.W*.85f,panel.Y+panel.H*.8f);
                var to=new Vector2(from.X,panel.Y+panel.H*.2f);
                HandleUiPointer(from,true,true);HandleUiPointer(to,false,true);HandleUiPointer(to,false,false);
            }
            throw new InvalidDataException("The actual visible source command row was not reachable: "+label);
        });
        foreach(var profile in new[]{("outback-australia","447264-100021"),("british-midlands","447264-100011"),("usa-city-and-country","447264-100007")})
        {
            if(onlyMap is not null&&profile.Item1!=onlyMap)continue;
            string map=profile.Item1,uid=profile.Item2,metadata=Path.Combine(_options.StateDir??".","source-command78-"+map+".json");
            DriverAssignment? actor=null;Train? train=null;SourceCommandReceipt78? saved=null;
            bool priorHeadlight=false,priorHighbeam=false;
            uint priorPriority=0;SourceMemberLights78[] priorMembers=[];
            double commandSimClock=0,commandVmClock=0,commandRuleClock=0;
            long commandFrameBoundary=0;
            void Check(string name,Func<bool> test,Func<string?>? detail=null)=>Step("assert "+name+" "+map,()=>RecordShellCheck(name+" "+map,test(),
                detail?.Invoke()??JsonSerializer.Serialize(new{notice=_driverNotice,host=_gslHost?.Status,actor=actor?.IdentityKey,player=actor?.OwnerPlayer,commands=actor?.Commands.Count,
                    running=actor?.Running,index=actor?.Index,drawn=DriverOrderItems().Count})));
            Step("load actual source command route "+map,()=>BeginShellLoad(_shellMenu!.Sessions(map).Single(s=>s.AuthoredProfileId==uid)));
            Step("wait source command runtime "+map,done:()=>_shellState==ShellStateKind.Driver&&_gslHost is{Available:true},max:4800);
            Step("wait original DriverSetup completion "+map,done:()=>
            {
                using var state=JsonDocument.Parse(_gslHost!.CaptureSessionRuntime());
                var rows=state.RootElement.GetProperty("ruleStates").EnumerateArray().Where(r=>r.GetProperty("className").GetString()=="DriverSetupRule").ToArray();
                return rows.Length==1&&(rows[0].GetProperty("fields").GetProperty("stateFlags").GetInt32()&2)!=0;
            });
            Step("pause source command input "+map,()=>PauseShell("source command acceptance"));
            if(cold)
            {
                Step("restore unchanged normal source command save "+map,()=>
                {
                    saved=JsonSerializer.Deserialize<SourceCommandReceipt78>(File.ReadAllText(metadata))??throw new InvalidDataException("Missing original command receipt.");
                    if(saved.Map!=map||Hash()!=saved.SaveSha256)throw new InvalidDataException("Command save identity differs.");
                    LoadShellSession();actor=_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==saved.Driver);
                    train=_sim.Trains.Single(t=>ReferenceEquals(t.Driver,actor));SelectActiveTrain(train.ConsistIndex,saved.Vehicle);
                });
                Check("fresh command restore installs actual source graph",()=>_nativeSession is{Suspended:false,Origin:NativeNormalSessionOrigin.Restored}&&actor is{SourceVmOwned:true,OwnerPlayer:"@localhost"});
                Check("fresh command restore keeps exact original Wait owner",()=>actor!.Commands.Count==1&&actor.Commands[0].Kuid=="-3:10090"&&!actor.Running);
                Check("fresh command restore keeps paused Details physical lights",()=>train!.Headlight==saved!.Headlight&&train.Highbeam==saved.Highbeam&&
                    train.Vehicles.Select(v=>new SourceMemberLights78(v.SourceKey,v.HeadlightPower,v.Highbeam)).SequenceEqual(saved.Members));
                Check("fresh command restore keeps original Details priority",()=>train!.Physics.EngineControls.Graph.State.TrainPriorityNumber==saved!.Priority);
            }
            else
            {
                Step("choose actual source driver and clear through its original queue owner "+map,()=>
                {
                    train=_sim!.Trains.First(t=>!t.Consumed&&t.Driver is{SourceVmOwned:true}&&t.Vehicles.Any(v=>v.Spec.OriginalDccDisabledByte==0));
                    actor=train.Driver;SelectActiveTrain(train.ConsistIndex,actor!.VehicleKey);
                    if(!_gslHost!.ClearDriverQueue(actor,out string? error))throw new InvalidDataException(error);
                    // DriverSetup may leave its actual owner running. This
                    // declared stopped-schedule fixture uses the original
                    // SetRunningCommands consumer; Clear itself preserves it.
                    if(!_gslHost.SetDriverRunning(actor,false,out error))throw new InvalidDataException(error);
                });
            }
            Step("open original command arrow menu "+map,OpenDriverCommandMenu);
            Check("actual popup captures the canonical selected driver",()=>_driverCommandMenuOpen&&ReferenceEquals(_commandMenuDriver78,actor)&&_commandPanels78.Count==1);
            Check("source command tree obeys all original builder availability predicates",()=>
            {
                var labels=_commandPanels78[0].Rows.Select(r=>r.Label).ToArray();
                bool Has(string name)=>labels.Any(label=>label.Trim().TrimEnd('>').Trim()==name);
                // Original NavigateTo.AddCommandMenuItem returns for an empty
                // World.GetIndustryList. Original DNIm placements and executed
                // canonical producers give Outback0/British1/USA2. The prior
                // unconditional eleven-row assertion was wrong for Outback.
                return Has("Navigate To")== (map!="outback-australia")&&
                    new[]{"Navigate To Trackmark","Navigate Via Trackmark","Drive Schedule","Load","Unload","Couple","Decouple","Run Around Train","Wait for","Notify"}.All(Has);
            });
            Step("capture source command tree "+map,()=>CaptureUiReference74("commands78-"+map+(cold?"-cold":"-main")));
            TapLabel("Assign To Player");
            Check("original offline player list has local client and None",()=>_commandPanels78.Count==2&&
                _commandPanels78[1].Rows.Select(r=>r.Label).SequenceEqual(new[]{"@localhost","<none>"}));
            if(cold)
            {
                Check("fresh player submenu selects actual restored client",()=>_commandPanels78[1].Rows.Single(r=>r.Label=="@localhost").Selected);
                Step("close restored command popup",CloseDriverCommandMenu);
                Check("cold input file stays byte exact",()=>Hash()==saved!.SaveSha256);
            }
            else
            {
                TapLabel("@localhost");
                Check("player click commits canonical instance property",()=>!_driverCommandMenuOpen&&actor is{OwnerPlayer:"@localhost"}&&actor.Commands.Count==0);
                Step("open actual Wait builder "+map,OpenDriverCommandMenu);TapLabel("Wait for");
                Check("Wait submenu retains all ten original durations",()=>_commandPanels78.Count==2&&_commandPanels78[1].Rows.Count(r=>!r.Separator)==10);
                Step("capture original Wait choices "+map,()=>CaptureUiReference74("commands78-"+map+"-wait"));
                // The first source item is selected via its ordinary hit target;
                // its properties are produced by the original compiled handler.
                Step("click original five-second Wait "+map,()=>
                {
                    commandSimClock=_clock;commandVmClock=_gslHost!.LastAcknowledgedVmClock;commandRuleClock=_shellRuleTimer;
                    LayoutShellControls();var row=_shellControls.First(c=>c.Id.StartsWith("cmd-sub-1-",StringComparison.Ordinal));ShellSyntheticClick(row.Id);
                    commandFrameBoundary=_gslHost.FramesSent;
                });
                // Native World43c014 still services GSContext with dt0 when
                // paused. The ordinary shell pump must deliver this handler.
                Step("deliver the original queued menu event while paused "+map,
                    done:()=>actor!.Commands.Count==1&&_gslHost!.FramesAcknowledged>commandFrameBoundary||_gslHost is not{Available:true});
                Check("original first Wait publishes real queue and enables its original observer",()=>!_driverCommandMenuOpen&&actor!.Commands.Count==1&&actor.Commands[0].Kuid=="-3:10090"&&actor.Running&&DriverOrderItems().Count==1);
                Check("paused source event delivery freezes all elapsed clocks",()=>_shellState==ShellStateKind.Paused&&_clock==commandSimClock&&
                    _gslHost!.LastAcknowledgedVmClock==commandVmClock&&_shellRuleTimer==commandRuleClock);
                Check("actual original random command confirmation reaches its exact source recording",()=>_worldRawSounds is{}sound&&sound.Observations.Any(o=>o.Request.AssetKuid=="-3:10219"&&
                    new[]{("squelch_longer.mp3","a6966f72500f42a8e63323bfbe0746148bc7396369009777665c8c1f7439b6ce"),
                        ("squelch_short.mp3","2f8b3943e9de9e2f0986858a2df13705c2c74192e33d9965e94c476d96edbc08"),
                        ("squelch_shorter.mp3","73b4f5a349be740711275c518996b2d54fed4cfd381e52e53fa0643d6fc00db6")}
                        .Any(sample=>sample.Item1==o.Request.Filename&&sample.Item2==o.SampleSha256))&&_gslHost is{Available:true});
                Step("open running source queue stop action "+map,OpenDriverCommandMenu);TapLabel("Stop Train");
                Check("original Stop Train leaves its scheduled command stopped",()=>!actor!.Running&&actor.Commands.Count==1);
                Step("open source selected vehicle details "+map,OpenDriverCommandMenu);TapLabel("View Details...");
                Check("actual source Details body names selected canonical vehicle",()=>_vehicleDetails78 is not null&&_vehicleDetails78.Vehicle==actor!.VehicleKey&&_vehicleDetailsPaint78.Count>0);
                Step("capture original source Details client "+map,()=>
                {
                    CaptureUiReference74("commands78-"+map+"-details");
                    File.WriteAllText(Path.Combine(_options.StateDir??".","source-details78-"+map+".json"),JsonSerializer.Serialize(new{
                        page=_vehicleDetails78,paint=_vehicleDetailsPaint78.Select(p=>new{p.X,p.Y,p.W,p.H,p.Text,p.Link,p.Image,
                            Ink=new{p.Ink.X,p.Ink.Y,p.Ink.Z,p.Ink.W},p.Flags,p.Rectangle}),driverDensity=DriverDp,referenceDensity=2.4f,scroll=_vehicleDetailsScroll78,
                        vehicle=actor!.VehicleKey,htmlScope="Actual original Train.UpdateViewDetails body selected through the ordinary command menu; explicit normal runtime diagnostic, not original-device raster parity."},
                        new JsonSerializerOptions{IncludeFields=true,WriteIndented=true}));
                });
                Step("click actual paused Details headlight link "+map,()=>
                {
                    // Train.BrowserClick toggles the original getter exposed
                    // in this page. Initially mixed vehicle lights need not
                    // equal the desktop manager's aggregate boolean.
                    string shown=string.Concat(_vehicleDetailsPaint78.Where(p=>p.Link=="live://property/headlightstate").Select(p=>p.Text)).Trim().ToLowerInvariant();
                    if(shown is not("yes" or "no"))throw new InvalidDataException("Unexpected original Details light state: "+shown);
                    priorHeadlight=shown=="yes";priorHighbeam=train!.Highbeam;
                    priorMembers=train.Vehicles.Select(v=>new SourceMemberLights78(v.SourceKey,v.HeadlightPower,v.Highbeam)).ToArray();LayoutShellControls();
                    ShellSyntheticClick(_shellControls.First(c=>c.Id.StartsWith("vehicle-details78-link-",StringComparison.Ordinal)&&c.Text=="live://property/headlightstate").Id);
                });
                Check("paused Details headlight publishes immediately to canonical members",()=>_shellState==ShellStateKind.Paused&&train!.Headlight!=priorHeadlight&&
                    train.Vehicles.All(v=>v.HeadlightPower==train.Headlight)&&train.Highbeam==priorHighbeam&&
                    train.Vehicles.Select(v=>(v.SourceKey,v.Highbeam)).SequenceEqual(priorMembers.Select(v=>(v.Vehicle,v.Highbeam))),
                    ()=>JsonSerializer.Serialize(new{priorHeadlight,priorHighbeam,headlight=train!.Headlight,highbeam=train.Highbeam,
                        priorMembers,members=train.Vehicles.Select(v=>new SourceMemberLights78(v.SourceKey,v.HeadlightPower,v.Highbeam)),
                        controls=_gslHost!.Controls.Select(c=>new{c.Index,c.NativeIdentity,c.Headlight,c.Highbeam}),
                        parsed=_gslHost.LastControlParseDiagnostic78,skipped=_gslHost.LastSkippedControlDiagnostic78,
                        application=_lastDetailsApplicationDiagnostic78,state=_shellState.ToString()}));
                Step("click actual paused Details priority link "+map,()=>
                {
                    priorPriority=train!.Physics.EngineControls.Graph.State.TrainPriorityNumber;LayoutShellControls();
                    ShellSyntheticClick(_shellControls.First(c=>c.Id.StartsWith("vehicle-details78-link-",StringComparison.Ordinal)&&c.Text=="live://property/priority-number").Id);
                });
                Check("paused Details priority uses original canonical owner",()=>_shellState==ShellStateKind.Paused&&
                    train!.Physics.EngineControls.Graph.State.TrainPriorityNumber!=priorPriority&&train.Physics.EngineControls.Graph.State.TrainPriorityNumber is>=1 and<=3);
                Step("close modeless source details",CloseSourceVehicleDetails78);
                Step("save exact original queue and player through ordinary session path "+map,()=>
                {
                    SelectDriverCamera("Chase view");
                    if(!SaveShellSession())throw new InvalidDataException("Command save refused: "+_shellMessage);
                    saved=new(map,actor!.IdentityKey,actor.VehicleKey!,Hash(),train!.Headlight,train.Highbeam,train.Physics.EngineControls.Graph.State.TrainPriorityNumber,
                        train.Vehicles.Select(v=>new SourceMemberLights78(v.SourceKey,v.HeadlightPower,v.Highbeam)).ToArray());File.WriteAllText(metadata,JsonSerializer.Serialize(saved));
                });
                Step("change current player before restoring the saved candidate "+map,()=>
                {
                    if(!_gslHost!.SetDriverPlayer78(actor!,"",out string? error))throw new InvalidDataException(error);
                    LoadShellSession();actor=_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==saved!.Driver);
                    train=_sim.Trains.Single(t=>ReferenceEquals(t.Driver,actor));SelectActiveTrain(train.ConsistIndex,saved!.Vehicle);
                });
                Check("same-process restore validates saved player against detached candidate",()=>_nativeSession is{Suspended:false,Origin:NativeNormalSessionOrigin.Restored}&&
                    actor is{OwnerPlayer:"@localhost"}&&Hash()==saved!.SaveSha256);
            }
            Check("command route retains strict source runtime",()=>_gslHost is{Available:true,NativeDriverCallsRefused:0,NativeControlIdentityRefusals:0}&&_gslHost.VmErrors.Count==0);
            Step("return after actual command route "+map,ReturnToMenu);
        }
        string Hash()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ShellSavePath))).ToLowerInvariant();
    }
}
