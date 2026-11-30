using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Test-only orchestration. Every world, selected-session, Window, presentation,
    // checkpoint, audio and actor owner is installed by the ordinary shell lifecycle.
    // No SaveStatics section is replaced/removed; no time, packet or arrival is injected.
    private void BuildFullWindowCold111Scenario(bool cold=false)
    {
        const string profile="447264-100021";
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        string directory=_options.StateDir??throw new InvalidDataException("Full-window cold111 requires isolated --state-dir.");
        string save=Path.GetFullPath(Environment.GetEnvironmentVariable("TRAINZLAB_MISSION_SAVE83")??
            Path.Combine(directory,"saves","outback-australia","migration111.json"));
        string driverKey="",vehicle="",properties="";uint oldManager=0,newManager=0,actor=0,due=0;
        ulong oldRequest=0,boundaryFrame=0,movementFrame=0;long begun=0,completed=0;
        bool adoptionObserved=false,reissued=false,early=false;int adoptionCallbacks=0;
        ulong? observedAiFrame=null;int completeDeliveryCount=0;var completeDeliveries=new List<object>();
        double waitStarted=0;int startEdge=0;float startDistance=0;
        var jsonOptions=new JsonSerializerOptions{WriteIndented=true,MaxDepth=256};
        Directory.CreateDirectory(directory);
        string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        void Write(string name,object value)=>File.WriteAllText(Path.Combine(directory,name+".json"),JsonSerializer.Serialize(value,jsonOptions));
        JsonElement Json(object? value)=>JsonSerializer.SerializeToElement(value,jsonOptions);
        object Field(object owner,string name)=>owner.GetType().GetField(name,flags)?.GetValue(owner)??
            owner.GetType().GetProperty(name,flags)?.GetValue(owner)??throw new MissingMemberException(name);
        object Call(object owner,string method)=>owner.GetType().GetMethod(method,flags)!.Invoke(owner,null)!;
        IDictionary Retries()=>(IDictionary)Field(_gslHost!,"directScheduleReissues83");
        IDictionary Domains()=>(IDictionary)Field(_gslHost!,"inProcessDriverDomains83");
        DriverAssignment Driver()=>_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==driverKey);
        TrainVehicle Car()=>_sim!.NativeWorld!.MovementWorldOrder.Single(c=>c.SourceKey==vehicle);
        ulong Frame()=>_nativeSession!.FrameCount.Value;
        // Drained is the CURRENT AI tick batch, cleared by CompiledAiRuntime83.Tick.
        // Observe it at each ordinary resumed outer update, once per actual AI
        // ordinal. Retain repeated sequence deliveries on different ordinals so
        // a duplicated delivery fails; never deduplicate the event identity.
        void ObserveCompleteDelivery()
        {
            var ai=_gslHost!.EnsureCompiledAi()!.Capture();
            if(observedAiFrame==ai.Frame)return;
            observedAiFrame=ai.Frame;
            foreach(var delivery in ai.Drained.Where(e=>e.Source==oldManager&&e.Destination==0&&e.Major=="Schedule"&&e.Minor=="Complete"))
            {
                completeDeliveryCount++;uint postedClock=_sim!.SourcePostedRouter!.Posted.ClockWord;
                if(postedClock<due)early=true;
                completeDeliveries.Add(new{ai.Frame,ai.Clock,delivery.Sequence,delivery.Source,delivery.Destination,
                    delivery.Major,delivery.Minor,postedClock,due,oldRequest});
            }
        }
        void Check(string label,bool ok,string? detail=null)=>RecordShellCheck(label,ok,detail);
        void Require(bool ok,string reason){if(!ok)throw new InvalidDataException(reason);}
        string HostCheckpoint()=>_gslHost!.SaveStatics()??throw new InvalidDataException("Real Window SaveStatics refused.");
        JsonElement Contract(string checkpoint)
        {
            var verified=InProcessCheckpoint83.ReadVerifiedDocument(checkpoint);
            return Json(new{clock=_clock,driver=Driver(),retry=Retries()[driverKey],
                requests=Call(_gslHost!,"CaptureInProcessRequests83"),ai=_gslHost!.EnsureCompiledAi()!.Capture(),
                native=_nativeSession!.CaptureContinuation(_scene!.Assets.NativeVehicleInitialInputs!.Sha256),
                host=verified});
        }
        void CheckFullHost(string checkpoint,string prefix)
        {
            var document=InProcessCheckpoint83.ReadVerifiedDocument(checkpoint);
            string[] required=["host-timeline","host-runtime","host-output","driver-players","request-lifecycle",
                "achievements","session-domain","presentation","industries","vehicle-pfx","native-track-graph",
                "signal-query","portals","legacy-lifecycle","signals","rules","sessions","ai","commands","triggers",
                "host-junctions","crossings"];
            Check(prefix+" preserves every required selected-session host owner",required.All(document.Sections.ContainsKey),
                string.Join(",",document.Sections.Keys));
            Check(prefix+" owns the real Window presentation provider",ReferenceEquals(_compiledPresentationHost83,_gslHost)&&
                _gslHost!.InProcessWindowRequest83 is not null&&document.Sections["presentation"].Schema=="trainzlab-direct-presentation/1"&&
                document.Sections["presentation"].State.GetRawText().Contains("HudPanels",StringComparison.OrdinalIgnoreCase));
            Check(prefix+" owns actual scene renderer audio and selected source session",_scene is not null&&_renderer is not null&&
                _camera is not null&&_audio is not null&&_gslHost!.CurrentSession is{Id:profile,Active:true,LifecycleStarted:true});
        }
        void CompareAdopted(JsonElement expected)
        {
            string checkpoint=HostCheckpoint();var actual=Contract(checkpoint);Write("cold-adopted-contract",actual);
            File.WriteAllText(Path.Combine(directory,"cold-adopted-host.json"),checkpoint);
            foreach(string key in new[]{"clock","driver","retry","requests","ai","native"})
                Check("cold boundary retains exact "+key,Canonical(expected.GetProperty(key))==Canonical(actual.GetProperty(key)),key);
            var source=expected.GetProperty("host").GetProperty("Sections");
            var adopted=actual.GetProperty("host").GetProperty("Sections");
            Check("cold boundary retains full host owner inventory",source.EnumerateObject().Select(p=>p.Name).SequenceEqual(adopted.EnumerateObject().Select(p=>p.Name)));
            foreach(var section in source.EnumerateObject())
                Check("cold boundary retains host owner "+section.Name,adopted.TryGetProperty(section.Name,out var value)&&Canonical(section.Value)==Canonical(value),section.Name);
            CheckFullHost(checkpoint,"cold boundary");
        }
        string Canonical(JsonElement value)
        {
            using var output=new MemoryStream();
            using(var writer=new Utf8JsonWriter(output))CanonicalWrite(writer,value);
            return Convert.ToHexString(SHA256.HashData(output.ToArray())).ToLowerInvariant();
        }
        void CanonicalWrite(Utf8JsonWriter writer,JsonElement value)
        {
            if(value.ValueKind==JsonValueKind.Object){writer.WriteStartObject();foreach(var p in value.EnumerateObject().OrderBy(p=>p.Name,StringComparer.Ordinal)){writer.WritePropertyName(p.Name);CanonicalWrite(writer,p.Value);}writer.WriteEndObject();}
            else if(value.ValueKind==JsonValueKind.Array){writer.WriteStartArray();foreach(var child in value.EnumerateArray())CanonicalWrite(writer,child);writer.WriteEndArray();}
            else value.WriteTo(writer);
        }
        void ReadReceipt()
        {
            using var receipt=JsonDocument.Parse(File.ReadAllText(save+".receipt.json"));var r=receipt.RootElement;
            Check("cold reader is a separate process",r.GetProperty("process").GetInt32()!=Environment.ProcessId);
            Check("cold reader uses exact full Window save",r.GetProperty("saveSha256").GetString()==Sha(save));
            Check("cold reader uses exact saved contract",r.GetProperty("contractSha256").GetString()==Sha(save+".contract.json"));
            Check("cold reader uses same frozen assembly",r.GetProperty("assemblySha256").GetString()==Sha(typeof(TrainzLabWindow).Assembly.Location));
            driverKey=r.GetProperty("driverKey").GetString()!;vehicle=r.GetProperty("vehicle").GetString()!;
            oldManager=r.GetProperty("oldManager").GetUInt32();newManager=r.GetProperty("newManager").GetUInt32();
            actor=r.GetProperty("actor").GetUInt32();oldRequest=r.GetProperty("oldRequest").GetUInt64();
            begun=r.GetProperty("begun").GetInt64();completed=r.GetProperty("completed").GetInt64();
            due=r.GetProperty("due").GetUInt32();properties=r.GetProperty("properties").GetString()!;
        }
        void Step(string label,Action? run=null,Func<bool>? done=null,int max=6000)
            =>_shellSteps.Enqueue(new(){Name=label,Run=run,Done=done,MaxFrames=max});
        void Capture(string label)=>Step("capture "+label,()=>_shellPendingCapture=label,()=>_shellPendingCapture is null);

        Step("load actual selected Free Drive through real Window",()=>
        {
            Require(Environment.GetEnvironmentVariable("TRAINZLAB_MISSION_FAST83")!="1","Full-window cold111 uses ordinary wall-time cadence.");
            _shellSettings.AutoPauseOnFocusLoss=false;ShellFocusChanged(true);
            if(cold)
            {
                ReadReceipt();_browserPendingRestore=save;
                _runaroundRestoreAdopted93=()=>
                {
                    adoptionCallbacks++;Require(_lastShellRestoreSucceeded83,"Full Window restore refused: "+_shellMessage);
                    using var source=JsonDocument.Parse(File.ReadAllText(save+".contract.json"));
                    CompareAdopted(source.RootElement);boundaryFrame=Frame();adoptionObserved=true;
                    Write("cold-adoption-receipt",new{process=Environment.ProcessId,adoptionCallbacks,clock=_clock,nativeFrame=Frame(),
                        assemblySha256=Sha(typeof(TrainzLabWindow).Assembly.Location),saveSha256=Sha(save)});
                };
            }
            BeginShellLoad(_shellMenu!.Sessions("outback-australia").Single(s=>s.AuthoredProfileId==profile));
        });
        Step("wait actual selected-profile and complete Window restore",done:()=>
        {
            if(_shellState==ShellStateKind.Error||_shellMessage.StartsWith("Load refused:",StringComparison.Ordinal))throw new InvalidDataException(_shellMessage);
            if(cold)return _shellState==ShellStateKind.Paused&&_lastShellRestoreSucceeded83;
            if(_shellState!=ShellStateKind.Driver||_gslHost?.DirectSessionRuntime83 is not{}runtime||!runtime.Sessions.TryGetValue(profile,out var session))return false;
            var setup=session.Rules.Values.Single(r=>r.ClassName=="DriverSetupRule");
            if(setup.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)throw new InvalidDataException(setup.LastError);
            return setup.State==CompiledSessionRuleState83.Ended;
        });
        if(!cold)
        {
            // Ordinary startup help/browser owns input before the Main Menu.
            // Follow its real callbacks while paused; never clear its FIFO,
            // suppress help, change source rules or bypass the naming dialog.
            Step("pause actual startup before normal modal callbacks",()=>PauseShell("full-window ordinary startup modal navigation"));
            Step("accept actual initial source help before menu save",done:()=>
            {
                if(!_quickDriveTipOpen)return _quickDriveHelpQueue111.Count==0;
                LayoutShellControls();ShellSyntheticClick("quick-tip-accept");
                return !_quickDriveTipOpen&&_quickDriveHelpQueue111.Count==0;
            },max:30);
            Step("close actual startup browser through its ordinary button",done:()=>
            {
                if(!_quickDriveOpen&&!_quickDriveMinimized)return true;
                LayoutShellControls();ShellSyntheticClick(_quickDriveMinimized?"quickdrive-restore":"quick-close");
                return !_quickDriveOpen&&!_quickDriveMinimized;
            },max:30);
            Step("accept source help queued by actual startup browser close",done:()=>
            {
                if(!_quickDriveTipOpen)return _quickDriveHelpQueue111.Count==0;
                LayoutShellControls();ShellSyntheticClick("quick-tip-accept");
                return !_quickDriveTipOpen&&_quickDriveHelpQueue111.Count==0;
            },max:30);
            Step("genuine NSW split source Begin and native coupling",()=>
            {
                PauseShell("full-window migrated-driver setup");
                Require(_nativeSession is{Suspended:false}&&_gslHost is{IsInProcess83:true},"Actual native/direct Window owners are required.");
                var application=_sim!.Trains.Single(t=>!t.Consumed&&t.Vehicles.Any(c=>c.Name=="NSW SRA 44 Class 1"));
                var target=_sim.QuickDriveRouteTargets().Single(t=>ReferenceEquals(t.Manager,application));
                Require(_sim.TrySplitQuickDriveRouteConsist(target,1,out string reason),reason);
                var clone=_sim.ActiveCloneManagers.Single();oldManager=clone.ManagerIdentity;var members=clone.Members.ToArray();
                var locomotive=members.First(c=>c.Spec.Powered);vehicle=locomotive.SourceKey;
                Require(_gslHost!.CreateDriver("-3:10229",out var driver,out string? error)&&driver is not null,error??"CreateDriver failed.");
                Require(_gslHost.SetDriverLocation(driver!,vehicle,out error),error??"SetDriverLocation failed.");
                driverKey=driver!.IdentityKey;actor=driver.NativeScriptIdentity!.Value;
                var route=_gslHost.RouteObjects.First(o=>o.Kind=="trackmark"&&o.Kuid!="-3:10124");
                var command=new DriverCommandState{Kuid="-3:10149",Properties=JsonSerializer.SerializeToElement(new{trackmarkName=route.MapName??route.Name})};
                Require(_gslHost.SetDriverQueue(driver,new[]{command},false,out error)&&_gslHost.SetDriverRunning(driver,true,out error),error??"Actual driver queue refused.");
                _gslHost.TickInProcessDriverQueues83(_clock);
                oldRequest=_gslHost.EnsureCompiledAi()!.Capture().Instances.Single(i=>i.Request.DriverKey==driverKey).Request.Id;
                Check("actual source Begin owns old split clone request",Domains().Contains(driverKey)&&driver.Running&&driver.Refusal is null);
                var boundary=members.First(car=>new[]{car.SourceGeometry!.Motion.Front,car.SourceGeometry.Motion.Rear}.Any(peer=>peer is not null&&!members.Any(c=>ReferenceEquals(c.SourceGeometry!.Motion,peer))));
                var motion=boundary.SourceGeometry!.Motion;int end=motion.Front is not null&&!members.Any(c=>ReferenceEquals(c.SourceGeometry!.Motion,motion.Front))?1:2;
                Require(_sim.TryNativeCoupleEnd(boundary,end,out reason),reason);
                var current=_sim.NativeWorld!.Managers.Single(m=>m.Members.Contains(locomotive));newManager=current.Clone?.ManagerIdentity??current.Train.NativeIdentity;
                Check("native couple migrates source vehicle into actual application manager",newManager!=oldManager&&current.Clone is null&&clone.Members.Count==0);
                waitStarted=_clock;ResumeShell("native old-empty Cleanup producer");
            });
            Step("observe real Cleanup pending100ms then pause",done:()=>
            {
                Require(Driver().Running&&Driver().Refusal is null,"Driver failed before genuine Cleanup retry: "+Driver().Refusal);
                if(!Retries().Contains(driverKey)){Require(_clock-waitStarted<2,"Actual Cleanup did not publish its retry.");return false;}
                PauseShell("hold genuine pending100ms completion for full menu save");
                var retry=Json(Retries()[driverKey]);due=retry.GetProperty("Due").GetUInt32();
                begun=_gslHost!.InProcessDriverCommandsBegun83;completed=_gslHost.InProcessDriverCommandsCompleted83;
                properties=JsonSerializer.Serialize(Driver().Commands.Single().Properties);
                Check("actual Cleanup posts pending100ms with original manager",!Domains().Contains(driverKey)&&retry.GetProperty("Manager").GetUInt32()==oldManager&&
                    retry.GetProperty("MigratedManager104").GetUInt32()==newManager&&!retry.GetProperty("Ready").GetBoolean()&&_sim!.SourcePostedRouter!.Posted.ClockWord<due);
                _browserSaveOverride=save;Require(!File.Exists(save),"Preserve existing evidence; use a fresh save path.");
                return true;
            });
            Step("open actual Save Game naming dialog",()=>ShellSyntheticClick("pause-save"));
            Step("accept actual Save Driver Session and capture all owners",()=>
            {
                Require(_driverSaveNameOpen,"Real Save Game action did not open naming dialog.");
                _driverSaveName="Migrated source driver full Window111";ShellSyntheticClick("save-name-accept");
                Require(File.Exists(save)&&_shellMessage=="Session saved.","Real menu save refused: "+_shellMessage);
                var doc=SnapshotStore.Load(save,out string error)??throw new InvalidDataException(error);
                Require(doc.VmStatics is not null&&doc.Native is not null,"Full menu save omitted native/host continuation.");
                CheckFullHost(doc.VmStatics!,"menu save");
                Check("menu save retains genuine pending retry and active-empty clone",Retries().Contains(driverKey)&&!Json(Retries()[driverKey]).GetProperty("Ready").GetBoolean()&&
                    doc.Native!.Clones.Any(c=>c.ManagerIdentity==oldManager&&c.Members.Count==0));
                var contract=Contract(doc.VmStatics);File.WriteAllText(save+".contract.json",JsonSerializer.Serialize(contract,jsonOptions));
                File.WriteAllText(save+".receipt.json",JsonSerializer.Serialize(new{process=Environment.ProcessId,save,saveSha256=Sha(save),
                    contractSha256=Sha(save+".contract.json"),assemblySha256=Sha(typeof(TrainzLabWindow).Assembly.Location),
                    driverKey,vehicle,oldManager,newManager,actor,oldRequest,begun,completed,due,properties,clock=_clock,nativeFrame=Frame()},jsonOptions));
                File.WriteAllText(Path.Combine(directory,"saved-host.json"),doc.VmStatics);Write("saved-contract",contract);boundaryFrame=Frame();
            });
            Capture("full-window111-pending-save");
        }
        else
        {
            Step("require exactly one successful full Window adoption observer",()=>
            {
                Check("full Window boundary observer runs once",adoptionObserved&&adoptionCallbacks==1);
                Require(adoptionObserved&&adoptionCallbacks==1,"No exact full Window adoption observation.");
                Check("legitimate paused service retains native frame and genuine retry",Frame()==boundaryFrame&&Retries().Contains(driverKey)&&
                    _sim!.SourcePostedRouter!.Posted.ClockWord<due);
            });
            Capture("full-window111-cold-adopted");
        }
        Step("resume real native pending completion",()=>{waitStarted=_clock;ResumeShell("continue migrated source driver full Window111");});
        Step("observe genuine once reissue and native old clone retirement",done:()=>
        {
            Require(_nativeSession is{Suspended:false}&&Driver().Running&&Driver().Refusal is null,"Native continuation failed: "+Driver().Refusal+" / "+_nativeSession?.SuspensionReason);
            ObserveCompleteDelivery();
            if(_sim!.SourcePostedRouter!.Posted.ClockWord<due&&_gslHost!.InProcessDriverCommandsBegun83!=begun)early=true;
            if(!Retries().Contains(driverKey))reissued=true;
            Require(_clock-waitStarted<3,"Genuine completion/reissue/old clone retirement was not reached.");
            if(!reissued||Frame()-boundaryFrame<36||_sim.ActiveCloneManagers.Any(c=>c.ManagerIdentity==oldManager))return false;
            PauseShell("record real completion/reissue/retirement boundary");return true;
        });
        Step("verify exact actor head once reissue and preserved old request",()=>
        {
            var ai=_gslHost!.EnsureCompiledAi()!.Capture();var next=ai.Instances.SingleOrDefault(i=>i.Request.DriverKey==driverKey&&i.Request.Id!=oldRequest);
            Check("genuine100ms Complete opens exactly one new Begin",!early&&reissued&&!Retries().Contains(driverKey)&&
                _sim!.SourcePostedRouter!.Posted.ClockWord>=due&&_gslHost.InProcessDriverCommandsBegun83==begun+1);
            Check("reissue preserves actor head properties and uses migrated manager",next is not null&&next.Request.ManagerIdentity==newManager&&
                Driver().NativeScriptIdentity==actor&&JsonSerializer.Serialize(Driver().Commands.Single().Properties)==properties&&_gslHost.InProcessDriverCommandsCompleted83==completed);
            Check("old request remains released on original clone manager",ai.Instances.Single(i=>i.Request.Id==oldRequest) is{State:CompiledAiState83.Released} old&&old.Request.ManagerIdentity==oldManager);
            ObserveCompleteDelivery();
            Check("actual old-manager Schedule Complete is drained exactly once",completeDeliveryCount==1,
                "observed="+completeDeliveryCount+"; per-ordinal batches retained in complete-deliveries.json");
            Write("complete-deliveries",new{completeDeliveryCount,completeDeliveries,qualification="Actual AI tick batches observed once per AI ordinal; no event identity deduplication or injected delivery."});
            Check("real old clone retirement preserves new running domain",!_sim!.ActiveCloneManagers.Any(c=>c.ManagerIdentity==oldManager)&&Domains().Contains(driverKey));
            Write("after-reissue-contract",Contract(HostCheckpoint()));
            startEdge=Car().SourceGeometry!.Coordinate.Edge;startDistance=Car().SourceGeometry!.Coordinate.Distance;movementFrame=Frame();
            ResumeShell("actual bounded locomotive movement111");
        });
        Step("continue ordinary native physics for at least600frames",done:()=>
        {
            Require(_nativeSession is{Suspended:false}&&Driver().Running&&Driver().Refusal is null,"Physical continuation failed: "+Driver().Refusal);
            ObserveCompleteDelivery();
            if(Frame()-movementFrame<600)return false;PauseShell("record bounded full Window native movement111");return true;
        });
        Step("verify actual locomotive movement and no duplicate Begin",()=>
        {
            var coordinate=Car().SourceGeometry!.Coordinate;
            Check("restored non-Runaround source locomotive physically advances",coordinate.Edge!=startEdge||MathF.Abs(coordinate.Distance-startDistance)>.1f,
                $"{startEdge}:{startDistance:R} -> {coordinate.Edge}:{coordinate.Distance:R}; native frames={Frame()-movementFrame}");
            Check("continued movement has no duplicate Begin or fabricated completion",_gslHost!.InProcessDriverCommandsBegun83==begun+1&&
                _gslHost.InProcessDriverCommandsCompleted83==completed&&Driver().Running&&Driver().Refusal is null);
            ObserveCompleteDelivery();
            Check("continued physical movement retains exactly one old-manager completion delivery",completeDeliveryCount==1,
                "observed="+completeDeliveryCount);
            Write("complete-deliveries",new{completeDeliveryCount,completeDeliveries,qualification="Actual AI tick batches observed once per AI ordinal across reissue, retirement and physical continuation; no event identity deduplication or injected delivery."});
            Write("final-contract",Contract(HostCheckpoint()));
            Write("continuation-result",new{cold,process=Environment.ProcessId,driverKey,vehicle,oldManager,newManager,oldRequest,actor,
                nativeFrame=Frame(),movementFrames=Frame()-movementFrame,clock=_clock,startEdge,startDistance,coordinate,
                begun=_gslHost.InProcessDriverCommandsBegun83,completed=_gslHost.InProcessDriverCommandsCompleted83,Driver().Running,Driver().Refusal,
                qualification="Actual selected-session Window lifecycle, full SaveStatics, native wall time and rendered scene. Bounded physical movement; natural destination completion and original parity are not claimed."});
        });
        Capture("full-window111-continued");
    }
}
