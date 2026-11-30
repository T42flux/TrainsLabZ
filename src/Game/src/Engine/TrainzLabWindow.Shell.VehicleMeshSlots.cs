using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildVehicleMeshSlotsScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        TrainVehicle? car=null;Train? train=null;NativeVehicleAnimationModel? model=null;
        string? saved=null;long draws=0;int renderFrames=0;Vector3 beforePosition=default;
        IReadOnlyList<Matrix4>? stoppedPoses=null;
        uint Api(NativeMeshAnimationOperation operation,string name,uint value=0,uint duration=0)
        {
            if(!_sim!.TryNativeMeshAnimation(car!,operation,name,value,duration,out uint result,out string? reason))throw new InvalidDataException(reason);
            return result;
        }
        Step("load original BigBoy and Centennial body animation profile",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual source model GPU admission",done:()=>_shellState==ShellStateKind.Driver&&_sim!.NativeVehicleAnimations.Values.All(m=>m.Ready),max:4800);
        Step("verify exact DD40 body slots and attachments",()=>
        {
            PauseShell("source body mesh instances");car=_sim!.Trains.SelectMany(t=>t.Vehicles).First(v=>v.Spec.Traincar=="-1:100051");
            train=_sim.Trains.Single(t=>t.Vehicles.Contains(car));model=_sim.VehicleAnimation(car)!;
            RecordShellCheck("actual DD40 owns eight fans and one spinning light",model.Ready&&model.MeshSlots.Count==9&&Enumerable.Range(0,8).All(i=>model.MeshSlots.ContainsKey("fan-"+i))&&model.MeshSlots.ContainsKey("spinninglight"),null);
            var fans=Enumerable.Range(0,8).Select(i=>model.MeshSlots["fan-"+i]).ToArray();
            RecordShellCheck("all eight fans retain distinct native animation holders",fans.Select(s=>s.Holder).Distinct().Count()==8&&fans.Select(s=>s.Holder.Animation).Distinct().Count()==8,null);
            RecordShellCheck("authored DD40 attachment frames are distinct",fans.Select(s=>s.Definition.Attachment).Distinct().Count()==8&&fans.All(s=>s.Definition.AutoCreate&&s.Definition.LoopSpeed==1),null);
            RecordShellCheck("source mesh frame and frame-count getters read actual shared holders",
                Api(NativeMeshAnimationOperation.GetFrame,"fan-0")==BitConverter.SingleToUInt32Bits(fans[0].Holder.GetFrame())&&
                Api(NativeMeshAnimationOperation.GetFrameCount,"fan-0")==BitConverter.SingleToUInt32Bits((float)fans[0].Holder.SpecificationFrameCount),null);
            string unknownBefore=JsonSerializer.Serialize(model.Capture());
            Api(NativeMeshAnimationOperation.SetFrame,"missing-original-slot",BitConverter.SingleToUInt32Bits(7));
            RecordShellCheck("original nonempty unknown mesh names return zero and commit no shadow state",
                Api(NativeMeshAnimationOperation.GetFrame,"missing-original-slot")==0&&Api(NativeMeshAnimationOperation.GetFrameCount,"missing-original-slot")==0&&unknownBefore==JsonSerializer.Serialize(model.Capture()),null);
            int part=fans[0].Definition.Parts[0];var group=_scene!.Consists[car.SourceConsistIndex];var draw=group.Parts[group.VehiclePartStarts[car.SourceVehicleIndex]+part];
            RecordShellCheck("one immutable fan geometry has exactly eight Scene instances",draw.SourceInstanceModels is {Count:8}&&draw.Mesh.IsGpuResident&&draw.Material.Texture is {IsGpuResident:true},null);
            RecordShellCheck("fan culling bounds contain every actual instance corner",BodySlotBoundsContainAll(draw),null);
            string paused=JsonSerializer.Serialize(model.Capture());for(int i=0;i<320;i++)_scene.PollVehicleAnimationResources();
            RecordShellCheck("320 paused render polls preserve body slot clocks",paused==JsonSerializer.Serialize(model.Capture()),null);
            SelectActiveTrain(_sim.Trains.IndexOf(train),car.SourceKey);SelectDriverCamera("Chase view");ResetDriverChase();
            draws=_renderer!.SourceInstanceDrawCalls;
        });
        Step("render actual DD40 source mesh instances",done:()=>++renderFrames>=4);
        Step("verify configured loop and physical instance movement",()=>
        {
            RecordShellCheck("normal GPU renderer issues source instance mesh draws",_renderer!.SourceInstanceDrawCalls>draws,"draws="+(_renderer.SourceInstanceDrawCalls-draws));
            var fan=model!.MeshSlots["fan-0"];float phase=fan.Holder.Animation!.Phase;var pose=model.PartInstancePoses(fan.Definition.Parts[0])!.ToArray();
            long initial=model.Updates;bool changed=false;
            ResumeShell("source body configured loops");
            for(int i=0;i<17;i++)
            {
                _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);_sim!.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
                changed|=!model.PartInstancePoses(fan.Definition.Parts[0])!.SequenceEqual(pose);
            }
            PauseShell("source body stopped local clocks");_scene!.PollVehicleAnimationResources();
            RecordShellCheck("source body clocks advance once per committed native frame",model.Updates==initial+17,null);
            RecordShellCheck("configured loop speed changes actual fan bone matrices",changed&&fan.Holder.Animation.Phase!=phase,null);
            foreach(var slot in model.MeshSlots.Values)Api(NativeMeshAnimationOperation.SetSpeed,slot.Definition.Name,0);
            model.PublishPose();_scene.PollVehicleAnimationResources();stoppedPoses=model.PartInstancePoses(fan.Definition.Parts[0])!.ToArray();
            var group=_scene.Consists[car!.SourceConsistIndex];var draw=group.Parts[group.VehiclePartStarts[car.SourceVehicleIndex]+fan.Definition.Parts[0]];
            beforePosition=draw.SourceInstanceModels![0].Row3.Xyz;
            train!.Physics.Handbrake=false;train.Physics.StartupParkingBrake=false;train.Physics.TrainBrake=TrainBrakeLevel.Release;train.Physics.IndependentBrake=0;
            train.Brake=false;train.Throttle=true;train.RestoreNativeControl(NativeTrainControl.Manual,null);_sim!.NativeDriverMode=0;train.Physics.EngineControls.Graph.State.Mode=1;
            ResumeShell("source body actor translation with stopped fan clock");
            for(int i=0;i<90;i++){_clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);_sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);}
            PauseShell("source body motion acceptance");_scene.PollVehicleAnimationResources();
            RecordShellCheck("stopped fan animation keeps exact local instance matrices",model.PartInstancePoses(fan.Definition.Parts[0])!.SequenceEqual(stoppedPoses),null);
            RecordShellCheck("all source fan instances follow moving actual native actor",draw.SourceInstanceModels is {Count:8}&&Vector3.Distance(beforePosition,draw.SourceInstanceModels[0].Row3.Xyz)>0.0001f&&BodySlotBoundsContainAll(draw),"movement="+Vector3.Distance(beforePosition,draw.Model.Row3.Xyz));
            Api(NativeMeshAnimationOperation.SetFrame,"fan-0",BitConverter.SingleToUInt32Bits(5),BitConverter.SingleToUInt32Bits(.25f));
            ResumeShell("source body timed frame setter");
            for(int i=0;i<20;i++){_clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);_sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);}
            PauseShell("source body ordinary save");_scene.PollVehicleAnimationResources();
            RecordShellCheck("timed original holder reaches requested frame",fan.Holder.Remaining==0&&MathF.Abs(fan.Holder.FixedFrame-5)<.0001f,"frame="+fan.Holder.FixedFrame);
            Api(NativeMeshAnimationOperation.SetState,"fan-0",0);
            RecordShellCheck("source state API schedules the same actual timed holder",fan.Holder.Remaining>0&&fan.Holder.Slope<0,null);
            Api(NativeMeshAnimationOperation.SetFrame,"fan-0",BitConverter.SingleToUInt32Bits(5));
            saved=JsonSerializer.Serialize(model.Capture());
            RecordShellCheck("ordinary save includes all source mesh slot owners",SaveShellSession(),_shellMessage);
            File.WriteAllText(Path.Combine(_options.StateDir??".","vehicle-mesh-slots-live.json"),JsonSerializer.Serialize(new{car=car.SourceKey,model=model.Capture(),
                boundary="Actual original DD40 profile, exact source mesh-table/ATCH/KIN, real GPU geometry instances and committed native movement. Fixed60Hz scheduling is a desktop adapter; original task lifetime, fade/events/coronas and matched visuals remain separate."},new JsonSerializerOptions{WriteIndented=true}));
        });
        Step("ordinary restore replaces source body owners",()=>
        {
            var previous=_sim;LoadShellSession();RecordShellCheck("body restore replaces actual world",!ReferenceEquals(previous,_sim),_shellMessage);
            if(ReferenceEquals(previous,_sim))throw new InvalidDataException("Body instance restore refused.");
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).First(v=>v.Spec.Traincar=="-1:100051");model=_sim.VehicleAnimation(car)!;
            RecordShellCheck("ordinary body animation continuation is exact",JsonSerializer.Serialize(model.Capture())==saved,null);
        });
        Step("restored body model reacquires actual GPU resources",done:()=>model is {Ready:true},max:600);
        Step("restored body poses retain saved clocks",()=>RecordShellCheck("actual GPU reacquisition preserves all saved body clocks",JsonSerializer.Serialize(model!.Capture())==saved,null));
        Step("capture source DD40 body instances",()=>_shellPendingCapture="vehicle-mesh-slots-dd40",()=>_shellPendingCapture is null);
    }
    private static bool BodySlotBoundsContainAll(ConsistDraw draw)
    {
        if(draw.SourceInstanceModels is not {Count:>0} instances)return false;
        foreach(var matrix in instances)for(int i=0;i<8;i++)
        {
            Vector3 p=Vector3.TransformPosition(new((i&1)==0?draw.LocalMin.X:draw.LocalMax.X,(i&2)==0?draw.LocalMin.Y:draw.LocalMax.Y,(i&4)==0?draw.LocalMin.Z:draw.LocalMax.Z),matrix);
            if(p.X<draw.WorldMin.X-.0001f||p.Y<draw.WorldMin.Y-.0001f||p.Z<draw.WorldMin.Z-.0001f||p.X>draw.WorldMax.X+.0001f||p.Y>draw.WorldMax.Y+.0001f||p.Z>draw.WorldMax.Z+.0001f)return false;
        }
        return true;
    }
    private void BuildVehicleMeshSlotsColdScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        NativeVehicleAnimationModel.Snapshot? expected=null;NativeVehicleAnimationModel? model=null;TrainVehicle? car=null;
        Step("load actual profile for source body fresh restore",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for real fresh source world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("restore actual body slot clocks in fresh process",()=>
        {
            PauseShell("body animation fresh process");var snapshot=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            expected=snapshot.Native!.Vehicles.First(v=>v.Animation?.TraincarKuid=="-1:100051").Animation!;
            var previous=_sim;LoadShellSession();RecordShellCheck("fresh body restore replaces actual world",!ReferenceEquals(previous,_sim),_shellMessage);
            if(ReferenceEquals(previous,_sim))throw new InvalidDataException("Fresh body restore refused.");
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).First(v=>v.Spec.Traincar=="-1:100051");model=_sim.VehicleAnimation(car)!;
            RecordShellCheck("fresh body clocks and holders restore exactly",JsonSerializer.Serialize(model.Capture())==JsonSerializer.Serialize(expected),null);
        });
        Step("fresh restored body waits for real model GPU admission",done:()=>model is {Ready:true},max:600);
        Step("verify fresh actual source body instances",()=>
        {
            _scene!.PollVehicleAnimationResources();var fan=model!.MeshSlots["fan-0"];var group=_scene.Consists[car!.SourceConsistIndex];var draw=group.Parts[group.VehiclePartStarts[car.SourceVehicleIndex]+fan.Definition.Parts[0]];
            RecordShellCheck("fresh GPU admission preserves exact body owner clocks",JsonSerializer.Serialize(model.Capture())==JsonSerializer.Serialize(expected),null);
            RecordShellCheck("fresh actual source geometry still has eight fan instances",draw.SourceInstanceModels is {Count:8}&&BodySlotBoundsContainAll(draw),null);
            long before=model.Updates;ResumeShell("fresh body fixed-frame continuation");
            for(int i=0;i<30;i++){_clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);_sim!.Advance(1f/60);_nativeSession.AfterFrame(1f/60);}
            PauseShell("fresh body continuation complete");
            RecordShellCheck("fresh source body resumes exactly thirty native frames",model.Updates==before+30,null);
            RecordShellCheck("fresh stopped source holder preserves its requested frame",fan.Holder.Remaining==0&&MathF.Abs(fan.Holder.FixedFrame-5)<.0001f,null);
        });
    }
}
