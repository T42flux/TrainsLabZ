using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private static readonly JsonSerializerOptions CommandCheckJson=new()
    {WriteIndented=true,NumberHandling=JsonNumberHandling.AllowNamedFloatingPointLiterals};

    private string CommandMembershipState()
        =>JsonSerializer.Serialize(new
        {
            Native=_sim!.CaptureNativeContinuationState("command-transaction-check"),
            Generation=_sim.MembershipGeneration,
            Trains=_sim.Trains.Select(t=>new
            {
                t.ConsistIndex,t.NativeIdentity,t.Name,t.Consumed,t.Direction,t.Speed,t.Distance,
                t.Throttle,t.Brake,t.ControlOwner,Driver=t.Driver,
                Members=t.Vehicles.Select(v=>new{v.SourceKey,v.NativeIdentity,v.Pose,v.Reversed}),
            }),
        },CommandCheckJson);

    private void RetainCommandCheckState(string name,string state)
    {
        if(_options.ShellCaptureDir is not string dir)return;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,name+".json"),state);
    }
    private static string CommandCheckHash(string text)
        =>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    // Register as --shell-scenario command-ownership. Every mutation/refusal comparison
    // occurs within one scenario step, so no simulation tick can hide a changed field.
    private void BuildCommandOwnershipScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new ShellStep{Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load British command ownership fixture",()=>BeginShellLoad(
            _shellMenu!.Sessions("british-midlands").First()));
        Step("wait for command world",null,()=>_shellState==ShellStateKind.Driver,4800);
        Step("target-aware queued decouple positive and refusal cases",()=>
        {
            var targets=_sim!.Trains.Where(t=>!t.Consumed&&t.Vehicles.Count>=3&&
                t.ControlOwner==TrainControlOwner.Manual&&MathF.Abs(t.Speed)<=.01f)
                .OrderByDescending(t=>t.Vehicles.Count).Take(2).ToArray();
            if(targets.Length<2)throw new ShellPrerequisiteException("Need two stopped manual multi-car trains.");
            var a=targets[0];var b=targets[1];
            DriverAssignment Queue(Train target,string id,JsonElement? properties=null)
            {
                var driver=new DriverAssignment{Name=id,Kuid=id,VehicleKey=target.Vehicles[0].SourceKey,
                    Running=true,Commands=new(){new(){Kuid="-3:10082",Label="Decouple target",
                        Properties=properties??JsonSerializer.SerializeToElement(new{})}}};
                target.Driver=driver;return driver;
            }
            // Exercise both ownership directions in the same fresh loaded world.
            foreach(var pair in new[]{(Selected:a,Queued:b),(Selected:b,Queued:a)})
            {
                var selected=pair.Selected;var queued=pair.Queued;
                SelectActiveTrain(_sim.Trains.IndexOf(selected));
                int selectedCount=selected.Vehicles.Count,queuedCount=queued.Vehicles.Count;
                var driver=Queue(queued,"queued-"+queued.ConsistIndex);
                string properties=driver.Commands[0].Properties.GetRawText();
                TickDriverQueues();
                RecordShellCheck("remote queue opens markers only on its own train",
                    ReferenceEquals(DecoupleTargetTrain,queued)&&DecoupleModeActive&&
                    selected.Vehicles.Count==selectedCount&&queued.Vehicles.Count==queuedCount&&driver.Index==0,
                    $"selected={selected.ConsistIndex} queued={queued.ConsistIndex} index={driver.Index}");
                TickDriverQueues();
                RecordShellCheck("pending queue entry is idempotent and retains command properties",
                    driver.Index==0&&DecoupleModeActive&&driver.Commands[0].Properties.GetRawText()==properties,null);
                SelectActiveTrain(_sim.Trains.IndexOf(queued));
                SelectActiveTrain(_sim.Trains.IndexOf(selected));
                RecordShellCheck("selection changes cannot redirect queued markers",
                    ReferenceEquals(DecoupleTargetTrain,queued)&&driver.Index==0,null);
                int generation=_sim.MembershipGeneration;
                SplitAtCouplerMarker(1);
                RecordShellCheck("remote target split completes and advances exactly that queue",
                    selected.Vehicles.Count==selectedCount&&queued.Vehicles.Count==1&&
                    driver.Index==1&&!DecoupleModeActive&&_sim.MembershipGeneration==generation+1,
                    $"selectedCars={selected.Vehicles.Count} queuedCars={queued.Vehicles.Count} " +
                    $"queueIndex={driver.Index} result={LastDriverCommandResult}");
            }
            var candidate=_sim.Trains.Where(t=>!t.Consumed&&t.Vehicles.Count>=3&&
                t.ControlOwner==TrainControlOwner.Manual).OrderByDescending(t=>t.Vehicles.Count).First();
            SelectActiveTrain(_sim.Trains.IndexOf(candidate));
            var d=Queue(candidate,"manual-already-open");d.Running=false;
            EnterDecoupleMode();
            string pending=ExecuteDriverCommand(candidate,d,"-3:10082");
            RecordShellCheck("selected train with manual markers already open remains open and pending",
                DecoupleModeActive&&ReferenceEquals(DecoupleTargetTrain,candidate)&&d.Index==0&&pending==DriverCommandPending,null);
            ExitDecoupleMode();
            RecordShellCheck("cancelled queued decouple preserves its position",
                d.Index==0&&!d.Running&&d.Refusal is not null,null);
            foreach(string refusalCase in new[]{"no-driver","script-owner","unknown-property","missing-named-vehicle"})
            {
                d=Queue(candidate,"refusal-"+refusalCase);d.Running=false;
                if(refusalCase=="no-driver")candidate.Driver=null;
                if(refusalCase=="script-owner")candidate.RestoreControlOwner("Script",0);
                if(refusalCase=="unknown-property")d.Commands[0].Properties=JsonSerializer.SerializeToElement(new{unrecovered=1});
                if(refusalCase=="missing-named-vehicle")d.Commands[0].Properties=JsonSerializer.SerializeToElement(new{vehicleName="absent"});
                string before=CommandMembershipState();
                string reason=ExecuteDriverCommand(candidate,d,"-3:10082");
                string after=CommandMembershipState();
                RecordShellCheck("refused "+refusalCase+" leaves mode, membership, identity and driver queue unchanged",
                    reason.Length>0&&reason!=DriverCommandPending&&!DecoupleModeActive&&before==after,
                    $"reason={reason} before={CommandCheckHash(before)} after={CommandCheckHash(after)}");
                candidate.RestoreControlOwner("Manual",0);candidate.Driver=d;
            }
            d=Queue(candidate,"named-vehicle",JsonSerializer.SerializeToElement(new{vehicleName=candidate.Vehicles[1].Name}));
            // Duplicate names are deliberately refused; use one unique car name for this fixture.
            var unique=candidate.Vehicles.GroupBy(v=>v.Name).FirstOrDefault(g=>g.Count()==1)?.Single();
            if(unique is not null)
            {
                d.Commands[0].Properties=JsonSerializer.SerializeToElement(new{vehicleName=unique.Name});
                string result=ExecuteDriverCommand(candidate,d,"-3:10082");
                int index=candidate.Vehicles.IndexOf(unique);
                RecordShellCheck("authored vehicleName is retained and restricts candidates to adjacent couplings",
                    result==DriverCommandPending&&Enumerable.Range(1,candidate.Vehicles.Count-1)
                        .All(cut=>QueuedDecoupleAllowsCut(candidate,cut)==(cut==index||cut==index+1)),
                    $"vehicle={unique.Name} index={index}");
                ExitDecoupleMode();
            }
            else RecordShellCheck("unique named vehicle fixture exists",false,"No uniquely named vehicle; positive property test not exercised.");
        });
    }

    // Register separately as --shell-scenario native-split-transaction so queue/UI setup
    // cannot make the external split invalidation pass accidentally.
    private void BuildNativeSplitTransactionScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=900)
            =>_shellSteps.Enqueue(new ShellStep{Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load native split transaction fixture",()=>BeginShellLoad(
            _shellMenu!.Sessions("british-midlands").First()));
        Step("wait for native split world",null,()=>_shellState==ShellStateKind.Driver,4800);
        Step("inject native split failures and verify rollback, then complete an external split",()=>
        {
            var train=_sim!.Trains.Where(t=>!t.Consumed&&t.Vehicles.Count>=3&&
                t.ControlOwner==TrainControlOwner.Manual&&MathF.Abs(t.Speed)<=.01f)
                .OrderByDescending(t=>t.Vehicles.Count).First();
            SelectActiveTrain(_sim.Trains.IndexOf(train));
            var driver=new DriverAssignment{Name="split-driver",Kuid="split-driver",VehicleKey=train.Vehicles[^1].SourceKey,
                Commands=new(){new(){Kuid="-3:10090",Label="Wait",Properties=JsonSerializer.SerializeToElement(new{timetowait=5})}}};
            train.Driver=driver;
            var roster=_sim.Trains.ToArray();var members=train.Vehicles.ToArray();
            var nativeManager=train.NativeManager;var nativeWorld=_sim.NativeWorld;
            var membership=_sim.ManagerMembership;var physical=_sim.PhysicalMembership;
            var geometry=members.Select(v=>v.SourceGeometry).ToArray();
            var dynamics=members.Select(v=>v.Dynamics).ToArray();
            int generation=_sim.MembershipGeneration;uint ceiling=_sim.IdentityPool!.Ceiling;
            foreach(string stage in new[]{"after-endpoint","after-flush","after-rejoin", "before-manager-install",
                "after-manager-install","after-membership-publish"})
            {
                bool injected=false;string before=CommandMembershipState();
                RetainCommandCheckState(stage+"-before",before);
                _sim.NativeSplitFault=point=>{if(point==stage){injected=true;throw new InvalidOperationException("injected "+stage);}};
                bool ok;Train? detached;string reason;
                try{ok=_sim.TryNativeSplit(train,1,out detached,out reason);}
                finally{_sim.NativeSplitFault=null;}
                string after=CommandMembershipState();RetainCommandCheckState(stage+"-after",after);
                RecordShellCheck("native split "+stage+" restores serialized state on refusal",
                    injected&&!ok&&detached is null&&before==after,
                    $"injected={injected} ok={ok} reason={reason} before={CommandCheckHash(before)} after={CommandCheckHash(after)}");
                RecordShellCheck("native split "+stage+" retains existing owner object identities",
                    roster.SequenceEqual(_sim.Trains)&&members.SequenceEqual(train.Vehicles)&&ReferenceEquals(train.Driver,driver)&&
                    ReferenceEquals(nativeManager,train.NativeManager)&&ReferenceEquals(nativeWorld,_sim.NativeWorld)&&
                    ReferenceEquals(membership,_sim.ManagerMembership)&&ReferenceEquals(physical,_sim.PhysicalMembership)&&
                    members.Select(v=>v.SourceGeometry).SequenceEqual(geometry)&&members.Select(v=>v.Dynamics).SequenceEqual(dynamics)&&
                    _sim.MembershipGeneration==generation&&_sim.IdentityPool.Ceiling==ceiling,null);
            }
            _autoCoupleArmed=true;_autoCoupleGeneration=_sim.MembershipGeneration;
            bool accepted=_sim.TryNativeSplit(train,1,out Train? split,out string detail);
            RecordShellCheck("external native split succeeds with exactly one membership generation",
                accepted&&split is not null&&_sim.MembershipGeneration==generation+1&&
                _sim.IdentityPool.Ceiling==ceiling+1&&ReferenceEquals(split.Driver,driver)&&train.Driver is null,
                $"accepted={accepted} generation={_sim.MembershipGeneration-generation} detail={detail}");
            TickAutoCouple();
            RecordShellCheck("external native split disarms armed contact recoupling without marker UI",
                !_autoCoupleArmed&&_autoCoupleGeneration==_sim.MembershipGeneration,null);
            RetainCommandCheckState("accepted-split",CommandMembershipState());
        });
    }
}
