using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Ordinary selected-profile startup, native wall time, ordinary save/load.
    // No positions, permits, arrivals, scores or terminal states are supplied.
    private Action? _runaroundRestoreAdopted93;
    // Test observer only: successful Load has installed every real owner, but
    // the ordinary paused GSContext service has not run yet. Clear on refusal.
    private void ObserveRunaroundRestoreAdoption93()
    {
        var observer=_runaroundRestoreAdopted93;_runaroundRestoreAdopted93=null;
        if(_lastShellRestoreSucceeded83)observer?.Invoke();
    }

    private void BuildRunaroundResume83Scenario(bool cold=false)
    {
        const string sid="447264-100021";
        const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        string driverKey="",locomotive="",target="";
        string[] original=[],locomotives=[];uint? actor=null;
        double started=0,lastSample=-1;long plansAtResume=0,begunAtResume=0,reissuesAtResume=0,maxReissues=0;
        bool pendingRetryAtResume=false;var samples=new List<object>();
        bool coldAdoptionObserved=false;int coldAdoptionCallbacks=0;
        NativeScriptRouter.State? coldAdoptedRouter=null;ulong coldNativeFrame=0;double coldClock=0;long coldAiNext93=0;
        string phase=Environment.GetEnvironmentVariable("TRAINZLAB_RUNAROUND_PHASE83")??"active";
        string SavePath()=>cold?Path.GetFullPath(Environment.GetEnvironmentVariable("TRAINZLAB_MISSION_SAVE83")??
            throw new InvalidDataException("Cold Run Around requires its ordinary save path.")):
            Path.Combine(_options.StateDir!,"mission-saves","runaround-"+phase+".json");
        string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        object? Call(object receiver,string method)=>receiver.GetType().GetMethod(method,flags)!.Invoke(receiver,null);
        object Field(object owner,string name)=>owner.GetType().GetField(name,flags)?.GetValue(owner)??
            owner.GetType().GetProperty(name,flags)?.GetValue(owner)??throw new MissingMemberException(name);
        IDictionary Domains()=>(IDictionary)Call(_gslHost!,"CaptureDirectDriverDomains83")!;
        IDictionary Runs()=>(IDictionary)Field(_gslHost!,"inProcessRunarounds83");
        DriverAssignment Driver()=>_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==driverKey);
        TrainVehicle Car(string key)=>_sim!.NativeWorld!.MovementWorldOrder.Single(c=>c.SourceKey==key);
        NativeProductionWorld.Manager Manager()=>_sim!.NativeWorld!.Managers.Single(m=>m.Members.Contains(Car(locomotive)));
        JsonElement Json(object? value)=>JsonSerializer.SerializeToElement(value);
        bool Handover(object? domain)
        {
            if(domain is null||!(bool)Field(domain,"Planned")||!(bool)Field(domain,"Issued"))return false;
            var steps=(CompiledAiStep83[])Field(domain,"Steps");int cursor=(int)Field(domain,"Cursor");
            if(cursor<0||cursor>=steps.Length||steps[cursor].Method!="DriverTakeJunction"||
                Json(domain).GetProperty("CoupleVehicle").GetString()!=target)return false;
            var manager=Manager();var state=manager.ManagerGraph.State;
            return state.ControlType==NativeTrainControl.Script&&state.Reverser==2&&state.Hold==0&&
                float.IsFinite(state.Scale)&&state.Scale>0&&state.Demand>0&&
                BitConverter.SingleToUInt32Bits(state.Demand)==BitConverter.SingleToUInt32Bits(MathF.Sqrt(2.3f/state.Scale))&&
                manager.Members.All(c=>c.SourceKey!=target);
        }
        JsonElement Contract()
        {
            var native=_nativeSession!.CaptureContinuation("");
            var request=Call(_gslHost!,"CaptureInProcessRequests83")!;
            string? Peer(NativeMotionVehicle? motion)=>motion is null?null:
                _sim!.NativeWorld!.MovementWorldOrder.Single(c=>ReferenceEquals(c.SourceGeometry!.Motion,motion)).SourceKey;
            return Json(new{
                driverKey,locomotive,target,original,locomotives,actor,phase,clock=_clock,
                driver=Driver(),domains=Domains(),runarounds=Runs(),
                executing=Field(request,"Executing"),begun=Field(request,"Begun"),completed=Field(request,"Completed"),
                scheduleReissues=request.GetType().GetProperty("ScheduleReissues84",flags)?.GetValue(request),
                domainSequence=Field(request,"DomainSequence"),ai=_gslHost!.EnsureCompiledAi()!.Capture(),
                signals=_gslHost.CompiledSignalRuntime83!.CaptureCheckpoint83(),
                ownership=native.World.DriverOwnership,graph=native.World.TrackGraph,
                router=native.World.SourceScriptRouter,clones=native.Clones,
                managers=native.Managers,referenceOwners=new{native.World.PermissionActive,native.World.PermissionUnrestricted,native.World.PermissionReferences,
                    native.World.DriverViewExternalOwner,native.World.DeferredOwnerCount,native.World.DeferredOwnerIdentities,native.World.DeferredOwners,
                    native.World.ManagerReleases,native.World.ManagerReleaseCount,native.World.ManagerReleaseCleanupMessages,
                    native.World.DeferredDispatchCount,native.World.DeferredRetireDispatches},
                physical=_sim!.NativeWorld!.Managers.OrderBy(m=>m.Clone?.ManagerIdentity??m.Train.NativeIdentity).Select(m=>new{
                    identity=m.Clone?.ManagerIdentity??m.Train.NativeIdentity,
                    members=m.Members.Select(c=>new{c.SourceKey,c.NativeIdentity,coordinate=c.SourceGeometry!.Coordinate,
                        c.SourceGeometry.Motion.FrontConnected,c.SourceGeometry.Motion.RearConnected,
                        front=Peer(c.SourceGeometry.Motion.Front),rear=Peer(c.SourceGeometry.Motion.Rear)}),
                    m.ManagerGraph.State.ControlType,m.ManagerGraph.State.Demand,m.ManagerGraph.State.Hold,m.ManagerGraph.State.Stop,
                    m.ManagerGraph.State.TargetObject,m.ManagerGraph.State.TargetArea,m.ManagerGraph.State.Advisory})
            });
        }
        void Write(string name,object value)=>File.WriteAllText(Path.Combine(_options.StateDir!,"runaround-resume-"+name+".json"),
            JsonSerializer.Serialize(value,new JsonSerializerOptions{WriteIndented=true}));
        void Evidence(string name)=>Write(name,new{contract=Contract(),samples});
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck(name,ok,detail);
        void Compare(JsonElement expected,string prefix)
        {
            var actual=Contract();Write(prefix+"-contract",actual);
            foreach(string key in new[]{"clock","driver","domains","runarounds","executing","begun","completed","scheduleReissues","domainSequence",
                "ai","signals","ownership","graph","router","clones","managers","referenceOwners","physical"})
                Check(prefix+" retains exact "+key,JsonSerializer.Serialize(expected.GetProperty(key))==JsonSerializer.Serialize(actual.GetProperty(key)),key);
            plansAtResume=_gslHost!.EnsureCompiledAi()!.Capture().Counters.Plans;
            begunAtResume=(long)Field(Call(_gslHost!,"CaptureInProcessRequests83")!,"Begun");
            var run=Runs()[driverKey]??throw new InvalidDataException("Adopted Run Around lost its source continuation.");
            reissuesAtResume=maxReissues=(long)Field(run,"Reissues83");
            pendingRetryAtResume=run.GetType().GetProperty("RestartAfter83")!.GetValue(run)is not null;
        }
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=120000)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load actual selected Free Drive for Run Around resume",()=>
        {
            Directory.CreateDirectory(_options.StateDir!);_shellSettings.AutoPauseOnFocusLoss=false;_shellFocus=true;
            if(cold)
            {
                _browserPendingRestore=SavePath();
                _runaroundRestoreAdopted93=()=>
                {
                    coldAdoptionCallbacks++;
                    using var source=JsonDocument.Parse(File.ReadAllText(SavePath()+".contract.json"));var expected=source.RootElement;
                    using var receipt=JsonDocument.Parse(File.ReadAllText(SavePath()+".receipt.json"));
                    Check("cold Run Around uses exact retained ordinary save",receipt.RootElement.GetProperty("saveSha256").GetString()==Sha(SavePath()));
                    Check("cold Run Around uses exact retained adoption contract",receipt.RootElement.GetProperty("contractSha256").GetString()==Sha(SavePath()+".contract.json"));
                    Check("cold Run Around uses same frozen game assembly",receipt.RootElement.GetProperty("assemblySha256").GetString()==Sha(typeof(TrainzLabWindow).Assembly.Location));
                    driverKey=expected.GetProperty("driverKey").GetString()!;locomotive=expected.GetProperty("locomotive").GetString()!;
                    target=expected.GetProperty("target").GetString()!;actor=expected.GetProperty("actor").GetUInt32();
                    original=expected.GetProperty("original").EnumerateArray().Select(x=>x.GetString()!).ToArray();
                    locomotives=expected.GetProperty("locomotives").EnumerateArray().Select(x=>x.GetString()!).ToArray();
                    phase=expected.GetProperty("phase").GetString()!;
                    Check("Run Around fresh-process browser adoption succeeds",_lastShellRestoreSucceeded83);
                    Compare(expected,"cold adoption");Evidence("cold-resumed");
                    coldAdoptedRouter=_sim!.SourcePostedRouter!.Capture();coldNativeFrame=_nativeSession!.FrameCount.Value;coldClock=_clock;
                    coldAiNext93=_gslHost!.CompiledAiTicked;
                    var savedAi=expected.GetProperty("ai");long expectedNext=savedAi.GetProperty("ClockInitialized").GetBoolean()?checked((long)savedAi.GetProperty("Frame").GetUInt64()+1):0;
                    Check("cold adoption restores next saved AI host ordinal",coldAiNext93==expectedNext,"expected="+expectedNext+" actual="+coldAiNext93);
                    coldAdoptionObserved=true;
                };
            }
            BeginShellLoad(_shellMenu!.Sessions("outback-australia").Single(s=>s.AuthoredProfileId==sid));
        });
        Step("wait actual selected-profile driver lifecycle",done:()=>
        {
            if(_shellState==ShellStateKind.Error||_shellMessage.StartsWith("Load refused:"))throw new InvalidDataException(_shellMessage);
            if(cold)return _shellState==ShellStateKind.Paused&&_lastShellRestoreSucceeded83;
            if(_shellState!=ShellStateKind.Driver||_gslHost?.DirectSessionRuntime83 is not{}runtime||!runtime.Sessions.TryGetValue(sid,out var session))return false;
            var setup=session.Rules.Values.Single(r=>r.ClassName=="DriverSetupRule");
            if(setup.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)throw new InvalidDataException(setup.LastError);
            return setup.State==CompiledSessionRuleState83.Ended;
        });
        if(!cold)
        {
            Step("request real source Run Around",()=>
            {
                PauseShell("Run Around resume setup");
                var train=_sim!.Trains.Single(t=>!t.Consumed&&t.Name=="VR S blue 1");
                var car=train.Vehicles.First(c=>c.Spec.OriginalDccDisabledByte==0);locomotive=car.SourceKey;
                var driver=train.Driver;string? error=null;
                if(driver is not{SourceVmOwned:true})
                {
                    if(!_gslHost!.CreateDriver("-3:10229",out driver,out error)||driver is null||
                        !_gslHost.SetDriverLocation(driver,car.SourceKey,out error))throw new InvalidDataException(error);
                }
                driverKey=driver.IdentityKey;actor=driver.NativeScriptIdentity;
                var owner=Manager();original=owner.Members.Select(c=>c.SourceKey).ToArray();
                target=original[0]==locomotive?original[^1]:original[0];
                locomotives=owner.Members.Where(c=>_gslHost!.GetType().GetMethod("DirectPartOfLocomotive83",flags)!.Invoke(_gslHost,new object[]{c})is true).Select(c=>c.SourceKey).ToArray();
                if(!_gslHost!.SetDriverQueue(driver,new[]{new DriverCommandState{Kuid="-3:10083",Label="Run Around",Properties=JsonSerializer.SerializeToElement(new{})}},false,out error)||
                    !_gslHost.SetDriverRunning(driver,true,out error))throw new InvalidDataException(error);
                var row=CurrentDriverRosterRows().Single(r=>r.Driver.IdentityKey==driverKey);SelectRosterTarget(row.Target);SelectDriverCamera("Chase view");
                started=_clock;ResumeShell("Run Around ordinary save acceptance");
            });
            Step("reach genuine active physical Run Around checkpoint",done:()=>
            {
                if(!Driver().Running||Driver().Refusal is not null){Evidence("before-save-failed");throw new InvalidDataException("Run Around ended before requested physical checkpoint.");}
                if(_clock-started>240){Evidence("checkpoint-not-reached");throw new InvalidDataException("Requested Run Around checkpoint was not physically reached: "+phase);}
                if(Runs()[driverKey] is not{}run||(int)Field(run,"Phase")!=2)return false;
                var domains=Domains();var domain=domains[driverKey];
                return phase switch{
                    "handover"=>Handover(domain),
                    "cleanup"=>run.GetType().GetProperty("RestartAfter83")!.GetValue(run)is not null,
                    "reverse"=>domain is not null&&(bool)Field(domain,"TurnaroundStopping"),
                    "entry"=>domain is not null&&Json(domain).TryGetProperty("JunctionEntries83",out var entries)&&entries.GetArrayLength()>0,
                    "active"=>domain is not null&&(bool)Field(domain,"Planned")&&(bool)Field(domain,"Issued")&&
                        ((uint[])Field(domain,"Permits")).Length>0&&Manager().Members.Count<original.Length,
                    _=>throw new InvalidDataException("Unknown physical checkpoint phase: "+phase)};
            });
            Step("ordinary save and warm native adoption during Run Around",()=>
            {
                PauseShell("ordinary Run Around checkpoint");Evidence("before-save");
                _browserSaveOverride=SavePath();
                if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                var expected=Contract();File.WriteAllText(SavePath()+".contract.json",JsonSerializer.Serialize(expected,new JsonSerializerOptions{WriteIndented=true}));
                File.WriteAllText(SavePath()+".receipt.json",JsonSerializer.Serialize(new{
                    saveSha256=Sha(SavePath()),contractSha256=Sha(SavePath()+".contract.json"),
                    assemblySha256=Sha(typeof(TrainzLabWindow).Assembly.Location)},new JsonSerializerOptions{WriteIndented=true}));
                var old=_sim;LoadShellSession();Check("Run Around warm load adopts a fresh world",!ReferenceEquals(old,_sim));
                if(ReferenceEquals(old,_sim))throw new InvalidDataException(_shellMessage);
                Compare(expected,"warm adoption");Evidence("warm-resumed");started=_clock;ResumeShell("continue ordinary saved Run Around");
            });
        }
        else
        {
            Step("verify boundary observation and legitimate paused service",()=>
            {
                Check("cold adoption observer ran exactly once",coldAdoptionObserved&&coldAdoptionCallbacks==1);
                if(!coldAdoptionObserved||coldAdoptedRouter is null)throw new InvalidDataException("The successful Load adoption boundary was not observed.");
                // Derive only packet promotion from a detached copy of the
                // saved router. The actual paused source handlers stay enabled.
                using var expectedRouter=NativeScriptRouter.Restore(coldAdoptedRouter);
                expectedRouter.AdvancePostedPackets(0);
                var ready=expectedRouter.Pending.Where(d=>d.Sequence>coldAdoptedRouter.Sequence).ToArray();
                var actualAi=_gslHost!.EnsureCompiledAi()!.Capture();var current=_sim!.SourcePostedRouter!.Capture();
                bool Once(NativeScriptRouter.Delivery d)=>actualAi.Drained.Count(e=>e.Sequence==d.Sequence&&e.Source==d.Message.Source&&e.Destination==d.Message.Destination&&e.Major==d.Message.Major&&e.Minor==d.Message.Minor)==1;
                Check("legitimate paused service delivers adopted ready packets exactly once",ready.All(Once)&&current.Acknowledged>=expectedRouter.Sequence,
                    "ready="+ready.Length+" adopted="+coldAdoptedRouter.Sequence+" acknowledged="+current.Acknowledged);
                Check("paused source servicing retains native frame and simulation clock",_nativeSession!.FrameCount.Value==coldNativeFrame&&_clock==coldClock);
                Check("paused AI servicing advances restored ordinal without rewind",_gslHost.CompiledAiTicked>coldAiNext93&&actualAi.Frame==(ulong)(_gslHost.CompiledAiTicked-1));
                Evidence("cold-before-resume");started=_clock;ResumeShell("continue cold saved physical Run Around");
            });
        }
        Step("continue real resumed Run Around to physical target",done:()=>
        {
            if(_nativeSession is not{Suspended:false}||_sim?.NativeWorld is null)throw new InvalidDataException("Run Around resume lost its installed native world.");
            if(Runs()[driverKey] is{}run)maxReissues=Math.Max(maxReissues,(long)Field(run,"Reissues83"));
            if(_clock-lastSample>=1){lastSample=_clock;samples.Add(new{clock=_clock,Driver().Running,Driver().Refusal,coordinate=Car(locomotive).SourceGeometry!.Coordinate,domains=Domains(),runarounds=Json(Runs())});}
            return !Driver().Running||_clock-started>=420;
        });
        Step("record actual resumed Run Around physical result",()=>
        {
            Evidence("finished");var driver=Driver();var manager=Manager();var targetMotion=Car(target).SourceGeometry!.Motion;
            bool opposite=locomotives.Select(Car).Any(c=>c.SourceGeometry is{}g&&
                (g.Motion.FrontConnected&&ReferenceEquals(g.Motion.Front,targetMotion)||g.Motion.RearConnected&&ReferenceEquals(g.Motion.Rear,targetMotion)));
            Check("saved Run Around preserves source driver actor",driver.NativeScriptIdentity==actor&&driver.VehicleKey==locomotive);
            Check("saved Run Around consumes original queue on native success",!driver.Running&&driver.Commands.Count==0&&driver.Refusal is null,driver.Refusal);
            Check("saved Run Around rejoins exact original vehicle identities",manager.Members.Select(c=>c.SourceKey).Order().SequenceEqual(original.Order()));
            Check("saved Run Around couples source opposite-end target",opposite,target);
            Check("saved Run Around never begins a duplicate command",(long)Field(Call(_gslHost!,"CaptureInProcessRequests83")!,"Begun")==begunAtResume);
            // A genuine failed source schedule may reissue. A retry already
            // pending in the save has not submitted its next plan yet.
            long expectedPlans=plansAtResume+maxReissues-reissuesAtResume+(pendingRetryAtResume?1:0);
            Check("saved Run Around plans exactly once per genuine source retry",_gslHost!.EnsureCompiledAi()!.Capture().Counters.Plans==expectedPlans,
                "saved="+plansAtResume+" retries="+(maxReissues-reissuesAtResume)+" savedPending="+pendingRetryAtResume);
            Check("saved Run Around retains actual selected-session lifecycle",_gslHost.CurrentSession is{Active:true,LifecycleStarted:true});
            Check("saved Run Around retains native simulation",_nativeSession is{Suspended:false}&&_sim!.NativeWorld is not null);
        });
    }
}
