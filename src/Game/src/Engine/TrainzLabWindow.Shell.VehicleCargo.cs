using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void AdvanceCargoScenarioFrames(int frames)
    {
        ResumeShell("source physical cargo transition");
        for(int i=0;i<frames;i++)
        {
            _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
            _sim!.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
        }
        PauseShell("source cargo transition checkpoint");_scene!.PollVehicleAnimationResources();
    }
    private void BuildVehicleCargoScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        TrainVehicle? car=null;NativeVehicleAnimationModel? model=null;NativeProductInventory.Queue? queue=null;
        NativeVehicleAnimationModel.MeshSlot? slot=null;string? saved=null,productsSaved=null;long draws=0;int rendered=0;
        Step("load real USA authored cargo and tender population",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual cargo model GPU resources",done:()=>_shellState==ShellStateKind.Driver&&_sim!.NativeVehicleAnimations.Values.All(m=>m.Ready),max:4800);
        Step("quantity mutation drives real admitted source cargo",()=>
        {
            PauseShell("source animated cargo");
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).Where(v=>_sim.VehicleAnimation(v)!.MeshSlots.Values.Any(s=>s.Definition.Queues.Count>0))
                .OrderBy(v=>v.Spec.Traincar=="523:10114"?0:1).First();
            model=_sim.VehicleAnimation(car)!;slot=model.MeshSlots.Values.First(s=>s.Definition.Queues.Count>0);
            queue=car.Dynamics!.Products!.Queues.Single(q=>q.Name==slot.Definition.Queues.Single());
            RecordShellCheck("physical source inventory and admitted cargo slot are bound",model.Ready&&slot.Holder.ModifierAvailable&&model.Capture().CargoQueues!.Single(q=>q.Name==queue.Name).Initialized,null);
            var poses=model.PartInstancePoses(slot.Definition.Parts[0])!.ToArray();float current=slot.Holder.FixedFrame;
            uint quantity=queue.Quantity==queue.Capacity/2?queue.Capacity/3:queue.Capacity/2;
            queue.Quantity=quantity;float target=NativeProductMeshAnimation.Target(quantity,queue.Capacity,slot.Holder.SpecificationFrameCount);
            RecordShellCheck("actual quantity mutation publishes exact source target and duration",slot.Holder.Remaining==1&&slot.Holder.Slope==target-current,new{quantity,target,current,slot.Holder.Slope}.ToString());
            AdvanceCargoScenarioFrames(15);
            RecordShellCheck("cargo height transition advances without per-frame restart",slot.Holder.Remaining>0&&slot.Holder.Remaining<.76f&&slot.Holder.Remaining>.74f,"remaining="+slot.Holder.Remaining);
            RecordShellCheck("actual cargo KIN publishes changed source matrices",!model.PartInstancePoses(slot.Definition.Parts[0])!.SequenceEqual(poses),null);
            double expectedMass=(double)(car.Spec.MassKg+(float)car.Dynamics.Products.Mass());
            RecordShellCheck("the same quantity drives native physical gross mass",Math.Abs(_sim.MotionSample(car).MassKg-expectedMass)<.001,"actual="+_sim.MotionSample(car).MassKg+" expected="+expectedMass);
            string before=JsonSerializer.Serialize(model.Capture());queue.Quantity=queue.Quantity;
            RecordShellCheck("no-op quantity preserves actual timed cargo owner",JsonSerializer.Serialize(model.Capture())==before,null);
            var train=_sim.Trains.Single(t=>t.Vehicles.Contains(car));int cut=Math.Max(1,train.Vehicles.IndexOf(car));
            if(train.Vehicles.Count<2)throw new InvalidDataException("Source cargo population has no physical split pair.");
            var left=train.Vehicles[cut-1];var right=train.Vehicles[cut];var inventory=car.Dynamics.Products;
            bool split=_sim.TryNativeSplit(train,cut,out var detached,out string splitReason);
            RecordShellCheck("real cargo consist admits native split",split&&detached is not null,splitReason);
            if(!split||detached is null)throw new InvalidDataException(splitReason);
            RecordShellCheck("native split retains physical cargo model and inventory",ReferenceEquals(model,_sim.VehicleAnimation(car))&&ReferenceEquals(inventory,car.Dynamics.Products)&&JsonSerializer.Serialize(model.Capture())==before,null);
            _sim.LiveVehicleContacts!.Refresh(1f/60);var motion=left.SourceGeometry!.Motion;
            int end=ReferenceEquals(motion.Front,right.SourceGeometry!.Motion)?1:ReferenceEquals(motion.Rear,right.SourceGeometry.Motion)?2:0;
            if(end==0)throw new InvalidDataException("Native contact search did not retain the source cargo pair.");
            bool joined=_sim.TryNativeCoupleEnd(left,end,out string joinReason);
            RecordShellCheck("real cargo pair admits source contact rejoin",joined,joinReason);if(!joined)throw new InvalidDataException(joinReason);
            RecordShellCheck("rejoined cargo retains its unfinished transition",ReferenceEquals(model,_sim.VehicleAnimation(car))&&ReferenceEquals(inventory,car.Dynamics.Products)&&JsonSerializer.Serialize(model.Capture())==before,null);
            train=_sim.Trains.Single(t=>t.Vehicles.Contains(car));SelectActiveTrain(_sim.Trains.IndexOf(train),car.SourceKey);SelectDriverCamera("Chase view");ResetDriverChase();
            var group=_scene!.Consists[car.SourceConsistIndex];var draw=group.Parts[group.VehiclePartStarts[car.SourceVehicleIndex]+slot.Definition.Parts[0]];
            RecordShellCheck("actual Scene cargo part uses admitted source instances",draw.SourceInstanceModels is {Count:>0}&&draw.Mesh.IsGpuResident&&BodySlotBoundsContainAll(draw),null);
            draws=_renderer!.SourceInstanceDrawCalls;saved=JsonSerializer.Serialize(model.Capture());productsSaved=JsonSerializer.Serialize(inventory.Capture());
            RecordShellCheck("ordinary save captures in-progress cargo and physical products",SaveShellSession(),_shellMessage);
            File.WriteAllText(Path.Combine(_options.StateDir??".","vehicle-cargo-live.json"),JsonSerializer.Serialize(new{car=car.SourceKey,queue=queue.Name,slot=slot.Definition.Name,quantity=queue.Quantity,target,model=model.Capture(),products=inventory.Capture(),
                boundary="Actual authored physical cargo, source quantity target, fixed-frame animation, native mass, split/contact rejoin and real Scene/GPU admission. PC typed continuation preserves timed owners; product item/texture branches and matched original visuals remain separate."},new JsonSerializerOptions{WriteIndented=true}));
        });
        Step("draw actual admitted source cargo",done:()=>++rendered>=4);
        Step("verify normal renderer and ordinary cargo restoration",()=>
        {
            RecordShellCheck("normal renderer executes admitted source instances",_renderer!.SourceInstanceDrawCalls>draws,null);
            var previous=_sim;LoadShellSession();RecordShellCheck("cargo ordinary restore replaces world",!ReferenceEquals(previous,_sim),_shellMessage);
            if(ReferenceEquals(previous,_sim))throw new InvalidDataException("Cargo ordinary restore refused.");
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==car!.SourceKey);model=_sim.VehicleAnimation(car)!;
            RecordShellCheck("ordinary cargo model and timed stores restore exactly",JsonSerializer.Serialize(model.Capture())==saved&&!model.Ready,null);
            RecordShellCheck("ordinary cargo physical products restore exactly",JsonSerializer.Serialize(car.Dynamics!.Products!.Capture())==productsSaved,null);
        });
        Step("ordinary cargo reacquires real GPU resources",done:()=>model is {Ready:true},max:600);
        Step("ordinary cargo reacquisition preserves timed continuation",()=>RecordShellCheck("ordinary cargo GPU readmission does not reset source transition",JsonSerializer.Serialize(model!.Capture())==saved,null));
    }
    private void BuildVehicleCargoColdScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        NativeVehicleAnimationModel? model=null;TrainVehicle? car=null;string? expected=null;string slotName="";float target=0;
        Step("load actual authored population before fresh cargo restore",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual fresh source cargo world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("fresh restore preserves physical cargo products and timed owner",()=>
        {
            PauseShell("fresh cargo continuation");using var saved=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.StateDir??".","vehicle-cargo-live.json")));
            string id=saved.RootElement.GetProperty("car").GetString()!;slotName=saved.RootElement.GetProperty("slot").GetString()!;target=saved.RootElement.GetProperty("target").GetSingle();
            var snapshot=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);var row=snapshot.Native!.Vehicles.Single(v=>v.Id==id);
            expected=JsonSerializer.Serialize(row.Animation);var previous=_sim;LoadShellSession();
            RecordShellCheck("fresh cargo restore replaces actual world",!ReferenceEquals(previous,_sim),_shellMessage);if(ReferenceEquals(previous,_sim))throw new InvalidDataException("Fresh cargo restore refused.");
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==id);model=_sim.VehicleAnimation(car)!;
            RecordShellCheck("fresh physical cargo owner restores exact pending transition",!model.Ready&&JsonSerializer.Serialize(model.Capture())==expected,null);
            var actual=JsonSerializer.Serialize(car.Dynamics!.Products!.Capture());var productState=JsonSerializer.Deserialize<NativeProductInventory.Snapshot>(saved.RootElement.GetProperty("products").GetRawText())!;
            RecordShellCheck("fresh physical cargo product inventory is exact",actual==JsonSerializer.Serialize(productState),null);
        });
        Step("fresh cargo model waits for actual GPU admission",done:()=>model is {Ready:true},max:600);
        Step("fresh cargo resumes actual native animation and mass",()=>
        {
            RecordShellCheck("fresh cargo GPU admission preserves full timed snapshot",JsonSerializer.Serialize(model!.Capture())==expected,null);
            AdvanceCargoScenarioFrames(60);var holder=model.MeshSlots[slotName].Holder;
            RecordShellCheck("fresh cargo transition reaches original quantity target",holder.Remaining==0&&MathF.Abs(holder.FixedFrame-target)<.0001f,"actual="+holder.FixedFrame+" target="+target);
            double expectedMass=(double)(car!.Spec.MassKg+(float)car.Dynamics!.Products!.Mass());
            RecordShellCheck("fresh cargo quantity remains the physical mass producer",Math.Abs(_sim!.MotionSample(car).MassKg-expectedMass)<.001,null);
        });
    }
}
