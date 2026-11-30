using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildVehicleVisibility83Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        TrainVehicle? car=null;NativeVehicleAnimationModel? model=null;int fanPart=0,renderFrames=0;
        string? saved=null;
        void Visible(string slot,bool visible,float duration)
        {
            if(!_sim!.TryNativeMeshAnimation(car!,NativeMeshAnimationOperation.SetVisible,slot,visible?1u:0u,
                BitConverter.SingleToUInt32Bits(duration),out _,out string? refusal))throw new InvalidDataException(refusal);
            _scene!.PollVehicleAnimationResources();
        }
        void Frames(int count)
        {
            ResumeShell("source slot fade fixed frames");
            for(int i=0;i<count;i++)
            {
                _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
                _sim!.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
            }
            PauseShell("source slot fade checkpoint");_scene!.PollVehicleAnimationResources();
        }
        void Resolve()
        {
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).First(v=>v.Spec.Traincar=="-1:100051");model=_sim.VehicleAnimation(car)!;
            fanPart=model.MeshSlots["fan-0"].Definition.Parts[0];
        }
        Step("load actual USA DD40 visibility profile",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual source GPU owners",done:()=>_shellState==ShellStateKind.Driver&&_sim!.NativeVehicleAnimations.Values.All(m=>m.Ready),max:4800);
        Step("inspect real source visibility instances",()=>
        {
            PauseShell("actual per-slot visibility");Resolve();
            RecordShellCheck("actual DD40 source table is bound",model!.Visibility is not null,null);
            RecordShellCheck("eight original fan instances have actual modifier resources",model.PartInstancePoses(fanPart)?.Count==8&&Enumerable.Range(0,8).All(i=>model.MeshSlots["fan-"+i].Holder.ModifierAvailable),null);
            var train=_sim!.Trains.Single(t=>t.Vehicles.Contains(car!));SelectActiveTrain(_sim.Trains.IndexOf(train),car!.SourceKey);
            SelectDriverCamera("Chase view");ResetDriverChase();Visible("fan-0",false,1);Frames(30);
            RecordShellCheck("source fade reaches half alpha in actual fixed-frame owner",model.PartInstanceOpacities(fanPart)!.Any(a=>MathF.Abs(a-.5f)<.00001f),null);
            string state=JsonSerializer.Serialize(model.Capture());long posed=model.PosePublications;
            for(int i=0;i<320;i++)_scene!.PollVehicleAnimationResources();
            RecordShellCheck("paused render polls do not advance source fades",JsonSerializer.Serialize(model.Capture())==state,null);
            RecordShellCheck("paused render polls do not republish source poses",model.PosePublications==posed,null);
        });
        Step("render actual partial-opacity source fan",done:()=>++renderFrames>=4);
        Step("verify GPU alpha consumer and capture",()=>
        {
            RecordShellCheck("GPU renderer consumes source occurrence opacity",_renderer!.VehiclePartialOpacityInstancesDrawn>0&&_renderer.VehicleOpacityTransparentDraws>0,
                "partial="+_renderer.VehiclePartialOpacityInstancesDrawn+" transparent="+_renderer.VehicleOpacityTransparentDraws);
            _shellPendingCapture="vehicle-visibility83-half";
        },()=>_shellPendingCapture is null);
        Step("finish actual fan fade",()=>
        {
            Frames(30);RecordShellCheck("source fade releases only one shared fan instance",model!.PartInstancePoses(fanPart)?.Count==7&&!model.MeshSlots["fan-0"].Holder.ModifierAvailable,null);
            Visible("default",false,0);
            RecordShellCheck("source parent hide releases eight fan modifiers",Enumerable.Range(0,8).All(i=>!model.MeshSlots["fan-"+i].Holder.ModifierAvailable)&&model.PartInstancePoses(fanPart)?.Count==0,null);
            Visible("default",true,0);
            RecordShellCheck("source parent show reacquires all source instances",model.PartInstancePoses(fanPart)?.Count==8&&Enumerable.Range(0,8).All(i=>model.MeshSlots["fan-"+i].Holder.ModifierAvailable),null);
            int bodyPart=model.Visibility!.Definition.Slots[0].Parts[0];Visible("default",false,1);
            var local=model.PartInstancePoses(bodyPart);Frames(15);
            RecordShellCheck("stationary body alpha keeps local pose identity",ReferenceEquals(local,model.PartInstancePoses(bodyPart)),null);
            var group=_scene!.Consists[car!.SourceConsistIndex];var draw=group.Parts[group.VehiclePartStarts[car.SourceVehicleIndex]+bodyPart];
            RecordShellCheck("Scene cache republishes alpha-only changes",_scene.VehicleAnimationDrawInstances(draw) is {Count:1} records&&MathF.Abs(records[0].Opacity-.75f)<.00001f,null);
            renderFrames=0;
        });
        Step("render stationary body partial alpha",done:()=>++renderFrames>=4);
        Step("capture stationary body opacity",()=>
        {
            RecordShellCheck("GPU consumes stationary body alpha-only publication",_renderer!.VehiclePartialOpacityInstancesDrawn>0,null);
            _shellPendingCapture="vehicle-visibility83-body-quarter";
        },()=>_shellPendingCapture is null);
        Step("save actual fan fade continuation",()=>
        {
            Visible("default",true,0);Visible("fan-0",false,1);Frames(15);saved=JsonSerializer.Serialize(model!.Capture());
            RecordShellCheck("ordinary save retains logical fade owner",SaveShellSession(),_shellMessage);
            File.WriteAllText(Path.Combine(_options.StateDir??".","vehicle-visibility83-live.json"),JsonSerializer.Serialize(new{car=car!.SourceKey,model=model.Capture(),boundary="Actual source table/Scene/renderer consumption; desktop fixed-frame and distance-sorted alpha adapter. No original-phone animation/raster or native task equivalence."},new JsonSerializerOptions{WriteIndented=true}));
        });
        Step("restore real per-slot fade continuation",()=>
        {
            var old=_sim;LoadShellSession();RecordShellCheck("fade restore replaces actual world",!ReferenceEquals(old,_sim),_shellMessage);Resolve();
            RecordShellCheck("logical fade and source clocks restore exactly",JsonSerializer.Serialize(model!.Capture())==saved,null);
        });
        Step("reacquire actual GPU resources",done:()=>model is {Ready:true},max:600);
        Step("verify source fade after real GPU reacquisition",()=>
        {
            RecordShellCheck("GPU reacquisition preserves saved fade and clocks",JsonSerializer.Serialize(model!.Capture())==saved,null);
            Frames(15);RecordShellCheck("restored fade continues to half alpha",model.PartInstanceOpacities(fanPart)!.Any(a=>MathF.Abs(a-.5f)<.00001f),null);
            _shellPendingCapture="vehicle-visibility83-restored-half";
        },()=>_shellPendingCapture is null);
    }
}
