using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildVehicleMeshPendingScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        NativeVehicleAnimationModel? model=null;TrainVehicle? car=null;float originalPhase=0;
        Step("load real DD40 source profile before pending mesh API",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for real original model admission",done:()=>_shellState==ShellStateKind.Driver&&_sim!.NativeVehicleAnimations.Values.All(m=>m.Ready),max:4800);
        Step("ordinary restore creates real pending model owners",()=>
        {
            PauseShell("pending mesh resource API");RecordShellCheck("real initial body session saves",SaveShellSession(),_shellMessage);
            var previous=_sim;LoadShellSession();RecordShellCheck("ordinary pending world replaces previous owner",!ReferenceEquals(previous,_sim),_shellMessage);
            if(ReferenceEquals(previous,_sim))throw new InvalidDataException("Pending model replacement refused.");
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).First(v=>v.Spec.Traincar=="-1:100051");model=_sim.VehicleAnimation(car)!;
            RecordShellCheck("actual restored model has not yet been GPU admitted",!model.Ready&&model.MeshSlots.Values.All(s=>!s.Holder.ModifierAvailable),null);
            if(model.Ready)throw new InvalidDataException("Pending test reached a previously admitted model.");
            string clocks=JsonSerializer.Serialize(model.MeshSlots.Values.Select(s=>s.Holder.Animation).ToArray());
            void Api(NativeMeshAnimationOperation op,string slot,float value,float duration=0)
            {if(!_sim.TryNativeMeshAnimation(car,op,slot,op==NativeMeshAnimationOperation.SetState?(value!=0?1u:0u):BitConverter.SingleToUInt32Bits(value),BitConverter.SingleToUInt32Bits(duration),out _,out string? error))throw new InvalidDataException(error);}
            Api(NativeMeshAnimationOperation.SetState,"fan-0",1);
            Api(NativeMeshAnimationOperation.SetSpeed,"fan-1",2);
            Api(NativeMeshAnimationOperation.SetFrame,"fan-2",5);
            Api(NativeMeshAnimationOperation.SetFrame,"fan-3",7,.25f);
            var state=model.MeshSlots["fan-0"].Holder;
            RecordShellCheck("source unavailable state API is immediate frame-count target",state.FixedFrame==state.SpecificationFrameCount&&state.Remaining==0&&state.PendingModifierStores,null);
            RecordShellCheck("pending source APIs do not write unpublished modifier clocks",clocks==JsonSerializer.Serialize(model.MeshSlots.Values.Select(s=>s.Holder.Animation).ToArray()),null);
            RecordShellCheck("pending timed frame uses source zero current frame",model.MeshSlots["fan-3"].Holder is {FixedFrame:0,Remaining:.25f,Slope:28},null);
            RecordShellCheck("real save persists pending logical stores before GPU admission",SaveShellSession(),_shellMessage);
            RecordShellCheck("save synchronization did not fabricate resource readiness",!model.Ready,null);
        });
        Step("actual Scene admits pending source resources",done:()=>model is {Ready:true},max:600);
        Step("validate actual pending modifiers after admission",()=>
        {
            VerifyPendingMeshAdmission(model!);originalPhase=model!.MeshSlots["fan-1"].Holder.Animation!.Phase;
            long before=model.Updates;ResumeShell("pending source APIs after real model admission");
            for(int i=0;i<20;i++){_clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);_sim!.Advance(1f/60);_nativeSession.AfterFrame(1f/60);}
            PauseShell("pending body completion");_scene!.PollVehicleAnimationResources();
            RecordShellCheck("pending body resumes twenty actual native frames",model.Updates==before+20,null);
            RecordShellCheck("pending API speed survives configured loop default",model.MeshSlots["fan-1"].Holder.Animation!.Rate==2&&model.MeshSlots["fan-1"].Holder.Animation!.Phase!=originalPhase,null);
            RecordShellCheck("pending timed source holder reaches requested frame",model.MeshSlots["fan-3"].Holder.Remaining==0&&MathF.Abs(model.MeshSlots["fan-3"].Holder.FixedFrame-7)<.0001f,null);
            RecordShellCheck("pending fixed source state does not inherit saved loop rate",model.MeshSlots["fan-0"].Holder.Animation is {Rate:0,Flags:0x200},null);
        });
    }
    private void VerifyPendingMeshAdmission(NativeVehicleAnimationModel model)
    {
        var state=model.MeshSlots["fan-0"].Holder;var speed=model.MeshSlots["fan-1"].Holder;
        var frame=model.MeshSlots["fan-2"].Holder;var timed=model.MeshSlots["fan-3"].Holder;
        RecordShellCheck("actual GPU admission consumes pending logical API stores",model.Ready&&model.MeshSlots.Values.All(s=>s.Holder.ModifierAvailable&&!s.Holder.PendingModifierStores),null);
        RecordShellCheck("source pending state applies exact frame-count plus-one phase",state.FixedFrame==state.SpecificationFrameCount&&state.Remaining==0&&state.Animation is {Rate:0,Flags:0x200}&&state.Animation.Phase==(float)state.SpecificationFrameCount/(state.SpecificationFrameCount+1),null);
        RecordShellCheck("source pending speed2 applies instead of configured speed1",speed.Speed==2&&speed.FixedFrame==-1&&speed.Animation is {Rate:2,Flags:0x201},null);
        RecordShellCheck("source pending immediate frame retains target5",frame.FixedFrame==5&&frame.Remaining==0&&frame.Animation is {Rate:0,Flags:0x200}&&frame.Animation.Phase==5f/(frame.SpecificationFrameCount+1),null);
        RecordShellCheck("source pending timed stores survive real modifier creation",timed.FixedFrame==0&&timed.Remaining==.25f&&timed.Slope==28&&timed.Animation is {Rate:0,Flags:0x200,Phase:0},null);
    }
    private void BuildVehicleMeshPendingColdScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        NativeVehicleAnimationModel? model=null;
        Step("load actual source profile before fresh pending restore",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for real fresh source world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("fresh restore retains pending stores before GPU binding",()=>
        {
            PauseShell("pending mesh fresh process");var snapshot=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            var expected=snapshot.Native!.Vehicles.First(v=>v.Animation?.TraincarKuid=="-1:100051").Animation!;
            var previous=_sim;LoadShellSession();RecordShellCheck("fresh pending source world replaces previous owner",!ReferenceEquals(previous,_sim),_shellMessage);
            if(ReferenceEquals(previous,_sim))throw new InvalidDataException("Fresh pending restore refused.");
            var car=_sim!.Trains.SelectMany(t=>t.Vehicles).First(v=>v.Spec.Traincar=="-1:100051");model=_sim.VehicleAnimation(car)!;
            RecordShellCheck("fresh process restores exact pending owner snapshot",JsonSerializer.Serialize(model.Capture())==JsonSerializer.Serialize(expected),null);
            RecordShellCheck("fresh pending snapshot does not restore GPU readiness",!model.Ready&&model.MeshSlots.Values.All(s=>!s.Holder.ModifierAvailable),null);
        });
        Step("fresh actual Scene admits pending original body resources",done:()=>model is {Ready:true},max:600);
        Step("verify fresh pending source setters after genuine GPU admission",()=>VerifyPendingMeshAdmission(model!));
    }
}
