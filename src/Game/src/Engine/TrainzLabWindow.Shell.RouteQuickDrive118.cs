using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record RouteQuickReceipt118(int Process,string Assembly,string SaveSha,string Map,string Slot,
        string Identity,int Cars,string[] Vehicles,uint[] Managers,string Drivers,string Vm,string Native,string Camera,double Clock);

    // One route per process. Root invokes each phase with --map and isolated
    // state/logs; no aggregate four-world lifetime or borrowed profile load.
    private void BuildRouteQuickDrive118Scenario(string phase)
    {
        string map=_options.MapId??"outback-australia";
        string[] routes=["outback-australia","british-midlands","usa-city-and-country","black-forest"];
        string directory=_options.StateDir??throw new InvalidDataException("Route QuickDrive118 requires isolated --state-dir.");
        bool cold=phase=="reader";
        Action? actualRoutesQuickCallback=null;
        Train? appended=null;DriverAssignment? sourceDriver=null;
        bool reusedSameOwners=false;long begunBefore=0;
        int adoptionCount=0;bool adopted=false;
        var json=new JsonSerializerOptions{WriteIndented=true,MaxDepth=256};
        void Require(bool value,string reason){if(!value)throw new InvalidDataException(reason);}
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=4800)
            =>_shellSteps.Enqueue(new(){Name="route-quick118 "+map+" "+name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,Func<bool> predicate)=>Step("assert "+name,()=>
        {
            bool ok=predicate();RecordShellCheck("route-quick118 "+map+" "+name,ok,
                JsonSerializer.Serialize(new{phase,notice=_driverNotice,message=_shellMessage,refusal=_sim?.NativeWorldRefusal,host=_gslHost?.Status}));
            Require(ok,"Natural route acceptance stopped at its first failed contract: "+name);
        });
        void Click(string id)=>Step("click "+id,()=>ShellSyntheticClick(id));
        string HashFile(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        string Save(string kind)=>Path.GetFullPath(Path.Combine(PlayerDataLayout98.Saves(directory),map,"route-quick118-"+kind+".json"));
        string Receipt(string kind)=>Path.Combine(directory,"route-quick118-"+map+"-"+kind+".receipt.json");
        void Write(string name,object value)=>File.WriteAllText(Path.Combine(directory,"route-quick118-"+map+"-"+name+".json"),JsonSerializer.Serialize(value,json));
        string Canonical(object? value)
        {
            var element=JsonSerializer.SerializeToElement(value,json);
            using var bytes=new MemoryStream();
            using(var writer=new Utf8JsonWriter(bytes))WriteCanonical(writer,element);
            return Convert.ToHexString(SHA256.HashData(bytes.ToArray())).ToLowerInvariant();
        }
        void WriteCanonical(Utf8JsonWriter writer,JsonElement value)
        {
            if(value.ValueKind==JsonValueKind.Object){writer.WriteStartObject();foreach(var member in value.EnumerateObject().OrderBy(p=>p.Name,StringComparer.Ordinal)){writer.WritePropertyName(member.Name);WriteCanonical(writer,member.Value);}writer.WriteEndObject();}
            else if(value.ValueKind==JsonValueKind.Array){writer.WriteStartArray();foreach(var child in value.EnumerateArray())WriteCanonical(writer,child);writer.WriteEndArray();}
            else value.WriteTo(writer);
        }
        string Drivers(IEnumerable<DriverAssignment> drivers)=>Canonical(drivers.OrderBy(d=>d.IdentityKey,StringComparer.Ordinal)
            .Select(d=>new{d.IdentityKey,d.Kuid,d.VehicleKey,d.NativeScriptIdentity,d.Running,d.Index,d.Commands}));
        string CameraNow()=>Canonical(new{position=SourceRefIndex.ToArray(_camera!.Position),yaw=_camera.Yaw,pitch=_camera.Pitch,mode=_driverCameraMode,index=_consistIndex});
        string CameraSaved(SessionSnapshotDoc doc)=>Canonical(new{position=doc.Ui.CameraPosition,yaw=doc.Ui.CameraYaw,pitch=doc.Ui.CameraPitch,mode=doc.Ui.CameraMode,index=doc.Ui.ConsistIndex});
        uint[] Managers()=>_sim!.NativeWorld!.Managers.Select(m=>m.Clone?.ManagerIdentity??m.Train.NativeIdentity).OrderBy(id=>id).ToArray();
        string[] Vehicles()=>_sim!.NativeWorld!.MovementWorldOrder.Select(car=>car.SourceKey).OrderBy(key=>key,StringComparer.Ordinal).ToArray();
        bool ActualRouteDomain()
        {
            if(_scene?.Assets.RouteQuickDrive115 is not{}identity||_gslHost is not{Available:true,IsInProcess83:true} host||
                _sim is null||_nativeSession is not{Suspended:false}||host.CurrentSession is not null||
                !ReferenceEquals(_nativeSession.World,_sim)||_scene.Assets.AuthoredSession is not null||_shellSession?.RouteQuickDrive115!=true||
                _shellSession.AuthoredProfileId is not null||host.RouteQuickDrive115!=identity)return false;
            identity.Validate(_scene.Assets);
            if(host.DirectSessionRuntime83 is not{}runtime||!runtime.Sessions.TryGetValue(identity.RuntimeId,out var session))return false;
            string[] classes=["DriverSetupRule","DriverCommandRule","CleanUpDerailedTrains","QuickDrive","ConsistDataHandler"];
            string[] assets=["-16:2025","-3:10057","60850:89003","401543:1184","401543:1180"];
            return identity.MapId==map&&identity.NativeDefaultsSha256==NativeRouteQuickDriveIdentity115.NativeDefaultsCodeSha256&&
                session.Entry.Kuid.Length==0&&session.Entry.DataPath.Length==0&&session.Entry.SourceSha256==identity.NativeDefaultsSha256&&
                session.Entry.DataSha256==identity.Hash&&session.Entry.Roots.SequenceEqual(new[]{0,1,2,3,4})&&session.Rules.Count==5&&
                session.Rules.Values.OrderBy(r=>r.RuleIndex).Select(r=>r.ClassName).SequenceEqual(classes)&&
                Enumerable.Range(0,5).All(i=>session.Entry.Rule(i)?.ResolvedScriptAsset==assets[i])&&
                !session.Rules.Values.Any(r=>r.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)&&
                runtime.Sessions.Values.Where(s=>s.Entry.Kuid.Length>0).All(s=>s.ActivationOrder.Count==0);
        }
        RouteQuickReceipt118 SavedReceipt(SessionSnapshotDoc doc,string kind,string path)=>new(Environment.ProcessId,
            HashFile(typeof(TrainzLabWindow).Assembly.Location),HashFile(path),map,kind,doc.Identity.RouteQuickDrive115!.Hash,
            doc.Trains.Sum(t=>t.Vehicles.Count),Vehicles(),Managers(),Drivers(doc.Trains.Where(t=>t.Driver is not null).Select(t=>t.Driver!).Concat(doc.UnassignedDrivers)),
            Canonical(InProcessCheckpoint83.ReadVerifiedDocument(doc.VmStatics!).Sections),Canonical(doc.Native),CameraSaved(doc),doc.SimClock);
        void ArmBoundary(SessionSnapshotDoc expected,RouteQuickReceipt118 receipt,string name)
        {
            adoptionCount=0;adopted=false;
            _runaroundRestoreAdopted93=()=>
            {
                adoptionCount++;Require(_lastShellRestoreSucceeded83,"Actual ordinary route restore refused: "+_shellMessage);
                Require(ActualRouteDomain(),"Restored Window borrowed a profile or lost its five source default services.");
                string actualStatics=_gslHost!.SaveStatics()??throw new InvalidDataException("Actual Window SaveStatics readback refused.");
                var checkpoint=InProcessCheckpoint83.ReadVerifiedDocument(actualStatics);
                string native=Canonical(_nativeSession!.CaptureContinuation(_scene!.Assets.NativeVehicleInitialInputs!.Sha256));
                RecordShellCheck(name+" exact native current continuation",native==receipt.Native,null);
                RecordShellCheck(name+" exact full selected host sections",Canonical(checkpoint.Sections)==receipt.Vm,null);
                RecordShellCheck(name+" source clock has not advanced",_clock==receipt.Clock&&checkpoint.Clock==receipt.Clock,null);
                RecordShellCheck(name+" actual zero/nonzero physical owners",Vehicles().Length==receipt.Cars&&Vehicles().SequenceEqual(receipt.Vehicles)&&Managers().SequenceEqual(receipt.Managers),null);
                RecordShellCheck(name+" exact source driver and queue identities",Drivers(_sim!.NativeDrivers.Drivers.Where(d=>d.SourceVmOwned))==receipt.Drivers,null);
                RecordShellCheck(name+" exact saved camera",CameraNow()==receipt.Camera,null);
                RecordShellCheck(name+" same route/native factory identity",_scene!.Assets.RouteQuickDrive115!.Hash==receipt.Identity&&expected.Identity.SessionKuid is null,null);
                Write(name,new{process=Environment.ProcessId,adoptionCount,clock=_clock,nativeFrame=_nativeSession.FrameCount.Value,
                    receipt,actualVm=Canonical(checkpoint.Sections),actualNative=native,actualVehicles=Vehicles(),actualManagers=Managers()});
                adopted=true;
            };
        }
        void SaveAndWarm(string kind)
        {
            SessionSnapshotDoc? saved=null;RouteQuickReceipt118? receipt=null;TrainSim? prior=null;
            Step("prepare "+kind+" real menu save",()=>
            {
                PauseShell("route QuickDrive118 "+kind+" save");_browserSaveOverride=Save(kind);
                Require(!File.Exists(Save(kind))&&!File.Exists(Receipt(kind)),"Preserve prior route evidence; use a fresh isolated state directory.");
            });
            Click("pause-save");
            Step("accept "+kind+" actual save-name dialog",()=>
            {
                Require(_driverSaveNameOpen,"Save Game did not open its actual naming dialog.");
                _driverSaveName="Natural route QuickDrive118 "+map+" "+kind;ShellSyntheticClick("save-name-accept");
                Require(File.Exists(Save(kind))&&_shellMessage=="Session saved.","Actual Window menu save refused: "+_shellMessage);
                saved=SnapshotStore.Load(Save(kind),out string error)??throw new InvalidDataException(error);
                Require(saved.Native is not null&&saved.VmStatics is not null&&saved.Identity.RouteQuickDrive115 is not null&&saved.Identity.SessionKuid is null,
                    "Actual save omitted route/native/full-host ownership.");
                Require(!saved.Identity.FileSha256.Keys.Any(key=>key.EndsWith("source_session.json",StringComparison.OrdinalIgnoreCase)),"Route save borrowed authored population evidence.");
                receipt=SavedReceipt(saved,kind,Save(kind));File.WriteAllText(Receipt(kind),JsonSerializer.Serialize(receipt,json));
            });
            Step("warm "+kind+" through actual normal loader",()=>
            {
                prior=_sim;ArmBoundary(saved!,receipt!,"warm-"+kind);LoadShellSession();
            });
            Check("warm "+kind+" adoption occurs once in a replacement native world",()=>adopted&&adoptionCount==1&&!ReferenceEquals(prior,_sim)&&_nativeSession?.Origin==NativeNormalSessionOrigin.Restored);
            Check("warm "+kind+" exact input file preserved",()=>HashFile(Save(kind))==receipt!.SaveSha);
            Step("release "+kind+" observer",()=>{_runaroundRestoreAdopted93=null;_browserSaveOverride=null;});
        }
        void OptionalCapture(string label)
        {
            if(Environment.GetEnvironmentVariable("TRAINZLAB_ROUTE_QUICK118_CAPTURE")!="1")return;
            Step("capture "+label,()=>CaptureUiReference74("route-quick118-"+map+"-"+label));
        }
        void DismissTwoGuides(bool required)
        {
            if(required)Check("natural welcome owns one pending directions page",()=>_quickDriveOpen&&_quickDriveTipAutoShown&&_quickDriveTipOpen&&
                _quickDriveHelpPage111==QuickDriveHelpPage111.Welcome&&_quickDriveHelpQueue111.Count==1&&
                _quickDriveHelpQueue111.Peek().Page==QuickDriveHelpPage111.Placement&&!_quickDriveHelpQueue111.Peek().ShowOpenInstruction);
            if(required)OptionalCapture("natural-welcome");
            Step("actual welcome arrow",()=>{if(_quickDriveTipOpen&&_quickDriveHelpPage111==QuickDriveHelpPage111.Welcome)ShellSyntheticClick("quick-tip-accept");});
            if(required)Check("natural second guide omits reopen instruction",()=>_quickDriveTipOpen&&_quickDriveHelpPage111==QuickDriveHelpPage111.Placement&&
                !_quickDriveHelpShowOpen111&&_quickDriveHelpQueue111.Count==0);
            if(required)OptionalCapture("natural-directions");
            Step("actual directions confirm",()=>{if(_quickDriveTipOpen&&_quickDriveHelpPage111==QuickDriveHelpPage111.Placement)ShellSyntheticClick("quick-tip-accept");});
            Check("guide dismissal leaves real New train page",()=>_quickDriveOpen&&!_quickDriveTipOpen&&_quickDriveTab==2);
        }
        void CloseMain()
        {
            Click("quick-ok");
            Step("accept independent real close-help page",()=>{if(_quickDriveTipOpen&&_quickDriveHelpPage111==QuickDriveHelpPage111.Reopen)ShellSyntheticClick("quick-tip-accept");});
            Check("main/close-help release ownership",()=>!_quickDriveOpen&&!_quickDriveTipOpen&&!QuickDrivePlacementOpen);
        }
        Step("admit isolated ordinary-cadence route input",()=>
        {
            Require(routes.Contains(map,StringComparer.Ordinal),"--map must identify one of the four actual routes.");
            Require(Environment.GetEnvironmentVariable("TRAINZLAB_MISSION_FAST83")!="1","Natural route QuickDrive118 requires ordinary cadence.");
            Require(phase is "writer" or "reader","Unknown route QuickDrive118 phase.");
            Directory.CreateDirectory(directory);_shellSettings.AutoPauseOnFocusLoss=false;ShellFocusChanged(true);
            if(!cold)Require(!File.Exists(Path.Combine(directory,"source-help-popups111.json")),"Natural welcome gate requires fresh isolated popup preferences.");
        });
        if(cold)
        {
            void ReadSlot(string kind)
            {
                SessionSnapshotDoc? saved=null;RouteQuickReceipt118? receipt=null;
                Step("verify exact retained cold "+kind+" input",()=>
                {
                    Require(_scene is null&&_sim is null,"Cold reader must begin without a borrowed live world.");
                    receipt=JsonSerializer.Deserialize<RouteQuickReceipt118>(File.ReadAllText(Receipt(kind)))??throw new InvalidDataException("Missing route writer receipt.");
                    Require(receipt.Process!=Environment.ProcessId&&receipt.Assembly==HashFile(typeof(TrainzLabWindow).Assembly.Location)&&receipt.Map==map&&receipt.Slot==kind&&receipt.SaveSha==HashFile(Save(kind)),"Cold input process, assembly, route or bytes differ.");
                    saved=SnapshotStore.Load(Save(kind),out string error)??throw new InvalidDataException(error);ArmBoundary(saved,receipt,"cold-"+kind);
                });
                Click("main-saved");
                Step("select exact real saved "+kind+" row",()=>
                {
                    int index=_browserSaves.FindIndex(row=>Path.GetFullPath(row.Path).Equals(Save(kind),StringComparison.OrdinalIgnoreCase));
                    Require(index>=0,"The ordinary Saved Sessions browser did not enumerate the exact writer file.");ShellSyntheticClick("saved-row-"+index);
                });
                Click("saved-resume");
                Step("wait actual saved-browser "+kind+" adoption",done:()=>
                {
                    if(_shellState==ShellStateKind.Error||_shellMessage.StartsWith("Load refused:",StringComparison.Ordinal))throw new InvalidDataException(_shellMessage);
                    return _shellState==ShellStateKind.Paused&&adopted&&_lastShellRestoreSucceeded83;
                },max:6000);
                Check("cold "+kind+" adoption occurs once with actual restored ownership",()=>adoptionCount==1&&ActualRouteDomain()&&_nativeSession?.Origin==NativeNormalSessionOrigin.Restored);
                Check("cold "+kind+" reader leaves writer bytes unchanged",()=>HashFile(Save(kind))==receipt!.SaveSha);
                Step("release cold "+kind+" observer",()=>_runaroundRestoreAdopted93=null);
            }
            ReadSlot("zero");Step("ordinary return before fleet read",ReturnToMenu);ReadSlot("fleet");
            return;
        }
        Click("main-routes");Click("route-"+map);
        Step("retain actual Routes QuickDrive callback",()=>actualRoutesQuickCallback=_shellControls.Single(c=>c.Id=="routes-quick").OnClick);
        Click("routes-quick");
        Step("wait genuine default factory source startup",done:()=>
        {
            if(_shellState==ShellStateKind.Error)throw new InvalidDataException(_shellMessage);
            if(_shellState!=ShellStateKind.Driver||_scene?.Assets.RouteQuickDrive115 is not{} identity||_gslHost?.DirectSessionRuntime83 is not{} runtime||!runtime.Sessions.TryGetValue(identity.RuntimeId,out var session))return false;
            if(session.Rules.Values.Any(r=>r.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused))throw new InvalidDataException("A real route default rule faulted/refused.");
            return session.Rules.Count==5&&session.Rules.Values.Single(r=>r.RuleIndex==0).State==CompiledSessionRuleState83.Ended;
        },max:6000);
        Check("actual route/default identity and ordered five native services",ActualRouteDomain);
        Check("fresh route is genuinely zero cars/managers/drivers",()=>_scene!.Assets.Consists.Count==0&&_scene.Consists.Count==0&&_sim!.Trains.Count==0&&
            _sim.NativeWorld!.MovementWorldOrder.Count==0&&_sim.NativeWorld.Managers.Count==0&&_sim.NativeDrivers.Drivers.Count==0);
        Check("native defaults are real DCC/help/eleven command assets",()=>_sim!.NativeDriverMode==0&&_quickDriveTipsEnabled&&_sim.DriverCommandAssets.Used.SequenceEqual(DriverCommandAssetAvailability.OriginalDefaults)&&
            Math.Abs(_environment.TimeOfDayHours-10)<.01&&_environment.Rate==1&&QuickDriveEditingPolicyAllows111&&_compiledControlSelectionCheckpoint83 is null);
        DismissTwoGuides(true);
        CloseMain();SaveAndWarm("zero");
        Click("hud-quickdrive");Click("quickdrive-menu-entry");DismissTwoGuides(false);
        Click("quick-newtrain-0");
        Check("installed original consist opens actual placement owner",()=>QuickDrivePlacementCatching&&_quickDrivePlacementConsist is not null&&_quickDrivePlacementRoute is null);
        Step("declared source-track click through real append handler",()=>
        {
            var route=_sim!.AuthoredGeometry!.Route;
            foreach(var edge in route.Source.Links.Keys.OrderByDescending(key=>route.Route.TryLength((int)key,out float length)?length:0))
            {
                if(!route.Route.TryLength((int)edge,out float length))continue;
                var coordinate=new NativeTrackCoordinate((int)edge,length*.75f,false);
                try{_=NativeQuickDrivePlacement.Prepare(_sim,_scene!.Assets,_quickDrivePlacementConsist!,_quickDriveVehicleTemplates!,coordinate);}
                catch(InvalidDataException){continue;}
                HandleQuickDrivePlacementTrackClick(coordinate);appended=_quickDriveLastPlacedTrain;break;
            }
            Require(appended is{Consumed:false,Driver:not null},"Real source track placement did not append its source consist/driver: "+_driverNotice);
            sourceDriver=appended.Driver;
        });
        Check("append admits actual source cars with no borrowed seed",()=>_sim!.Trains.Count==1&&_sim.NativeWorld!.Managers.Count==1&&
            appended!.Vehicles.Count==_sim.NativeWorld.MovementWorldOrder.Count&&appended.Vehicles.All(_sim.ValidateQuickDriveVehicleOrigin)&&sourceDriver!.SourceVmOwned&&
            sourceDriver.VehicleKey is{} vehicle&&appended.Vehicles.Any(car=>car.SourceKey==vehicle));
        Click("quick-placement-close");
        Step("resume ordinary OperationsComplete delivery",()=>ResumeShell("natural route placement completion"));
        Step("wait genuine placement completion",done:()=>!_quickDriveReopenPending&&_quickDriveOpen,max:2400);
        CloseMain();
        Step("normal source driver Wait request",()=>
        {
            begunBefore=_gslHost!.InProcessDriverCommandsBegun83;MutateDriverQueue(sourceDriver!,"wait");MutateDriverQueue(sourceDriver!,"running");
            Require(sourceDriver!.Commands.Count==1&&sourceDriver.Commands[0].Kuid=="-3:10090","Normal source Wait request was refused.");
        });
        Step("wait actual source Begin then pause without clock injection",done:()=>
        {
            if(sourceDriver!.Refusal is not null)throw new InvalidDataException(sourceDriver.Refusal);
            if(_gslHost!.InProcessDriverCommandsBegun83<=begunBefore||!_gslHost.EnsureCompiledAi()!.Capture().Instances.Any(i=>i.Request.DriverKey==sourceDriver.IdentityKey))return false;
            PauseShell("save real pending source Wait");return true;
        },max:1800);
        SaveAndWarm("fleet");
        Step("same-route actual button callback preserves existing world",()=>
        {
            var beforeSim=_sim;var beforeWorld=_sim!.NativeWorld;var beforeNative=_nativeSession;var beforeHost=_gslHost;var beforeRuntime=_gslHost!.DirectSessionRuntime83;
            double beforeClock=_clock;uint[] beforeManagers=Managers();
            Require(actualRoutesQuickCallback is not null,"The real Routes callback was not retained.");
            // Explicit direct callback-owner boundary, not a browser traversal:
            // normal SetShellState(Routes) unloads the world on this desktop.
            actualRoutesQuickCallback();
            reusedSameOwners=ReferenceEquals(beforeSim,_sim)&&ReferenceEquals(beforeWorld,_sim?.NativeWorld)&&ReferenceEquals(beforeNative,_nativeSession)&&
                ReferenceEquals(beforeHost,_gslHost)&&ReferenceEquals(beforeRuntime,_gslHost?.DirectSessionRuntime83)&&_clock==beforeClock&&Managers().SequenceEqual(beforeManagers);
            PauseShell("record same-world callback reuse");
        });
        Check("same route does not create a second world or native default runtime",()=>reusedSameOwners&&ActualRouteDomain());
        Check("real source owners remain fault-free",()=>_gslHost is{Available:true,NativeDriverCallsRefused:0,NativeControlIdentityRefusals:0}&&_gslHost.VmErrors.Count==0);
    }
}
