using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildVehicleAnimationScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        TrainVehicle? car=null;Train? train=null;string? saved=null;long updates=0;
        Step("load original USA BigBoy animation profile",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for original profile and actual GPU resources",done:()=>_shellState==ShellStateKind.Driver&&_sim!.NativeVehicleAnimations.Values.All(m=>m.Ready),max:4800);
        Step("verify actual per-physical-bogie model admission",()=>
        {
            PauseShell("source vehicle animation acceptance");
            train=_sim!.Trains.Single(t=>t.Vehicles.Any(v=>v.Spec.Traincar=="523:10070"));car=train.Vehicles.Single(v=>v.Spec.Traincar=="523:10070");
            var model=_sim.VehicleAnimation(car)??throw new InvalidDataException("No actual BigBoy model owner.");
            var list=_sim.BogeyList(car);
            RecordShellCheck("all original USA source models have actual GPU admission",_sim.NativeVehicleAnimations.Count>0&&_sim.NativeVehicleAnimations.Values.All(m=>m.Ready),"models="+_sim.NativeVehicleAnimations.Count);
            RecordShellCheck("BigBoy physical bogie list is not a rendered chunk list",list.Items.Count==model.Definition.Bogies.Count&&list.Items.Count<car.SourceParts.Count(p=>p.IsBogey),"bogies="+list.Items.Count);
            RecordShellCheck("all chunks of one physical bogie share its original clock",list.Items.All(i=>ReferenceEquals(i.Animation,model.Bogies[i.Ordinal].Animation))&&list.Items.Select(i=>i.Animation).Distinct().Count()==list.Items.Count,null);
            var group=_scene!.Consists[car.SourceConsistIndex];int start=group.VehiclePartStarts[car.SourceVehicleIndex],count=group.VehiclePartCounts[car.SourceVehicleIndex];
            RecordShellCheck("actual required BigBoy meshes and textures are uploaded",group.Parts.Skip(start).Take(count).All(d=>d.Mesh.IsGpuResident&&d.Material.Texture is {IsGpuResident:true}),null);
            updates=model.Updates;string before=JsonSerializer.Serialize(model.Capture());
            for(int i=0;i<320;i++)_scene.PollVehicleAnimationResources();
            RecordShellCheck("320 render polls do not advance simulation animation clocks",model.Updates==updates&&JsonSerializer.Serialize(model.Capture())==before,null);
            train.Physics.Handbrake=false;train.Physics.StartupParkingBrake=false;train.Physics.TrainBrake=TrainBrakeLevel.Release;train.Physics.IndependentBrake=0;
            train.Brake=false;train.RestoreNativeControl(NativeTrainControl.Manual,null);_sim.NativeDriverMode=1;train.Physics.EngineControls.Graph.State.Mode=2;
            var steam=_sim.SteamControl(car)!;steam.Automatic=true;
            _sim.SetNativeEngineSetting(car,"regulator",.75f);_sim.SetNativeEngineSetting(car,"reverser",.87f);steam.CutoffDemand=.65;
            steam.Thermal.Firebox[0]=steam.Thermal.Firebox[10]*.5;var supply=steam.Capture();supply.Controls[5]=0;steam.Restore(supply);
        });
        Step("advance actual physical Steam animation through normal owners",()=>
        {
            var model=_sim!.VehicleAnimation(car!)!;var initial=model.Capture();
            var before=model.Definition.Parts.Where(p=>p.Parent is not null).Select(p=>model.PartPose(p.Ordinal)).ToArray();
            ResumeShell("source animation physical updates");
            for(int i=0;i<180;i++)
            {
                _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
                _sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
            }
            PauseShell("source animation ordinary save");_scene!.PollVehicleAnimationResources();
            var after=model.Definition.Parts.Where(p=>p.Parent is not null).Select(p=>model.PartPose(p.Ordinal)).ToArray();
            RecordShellCheck("model clock advances once per committed native frame",model.Updates==updates+180,"updates="+(model.Updates-updates));
            RecordShellCheck("actual wheel owner supplies nonzero rate and phase",model.Bogies.Values.All(b=>b.Animation is { } a&&a.Rate!=0)&&model.Capture().Bogies.Any(b=>b.Phase!=initial.Bogies.Single(x=>x.Ordinal==b.Ordinal).Phase),null);
            RecordShellCheck("actual source bone matrices change while train runs",!before.SequenceEqual(after),null);
            var draw=_scene.Consists[car!.SourceConsistIndex];int start=draw.VehiclePartStarts[car.SourceVehicleIndex];
            RecordShellCheck("actual native readback publishes every dynamic bone occurrence",model.Definition.Parts.Where(p=>p.Parent is not null).All(p=>draw.Parts[start+p.Ordinal].BoneMatrix==model.PartPose(p.Ordinal)),null);
            saved=JsonSerializer.Serialize(model.Capture());
            RecordShellCheck("ordinary session saves actual animation clocks",SaveShellSession(),_shellMessage);
            File.WriteAllText(Path.Combine(_options.StateDir??".","vehicle-animation-live.json"),JsonSerializer.Serialize(new{car=car.SourceKey,model=model.Capture(),
                boundary="Actual original USA profile and physicalSteam, actual uploaded Scene meshes/textures, source scalar/KIN/bone operations. Fixed60Hz post-frame task is an explicit desktop adapter; original970248 scheduler, fade and matched visual parity remain separate."},new JsonSerializerOptions{WriteIndented=true}));
        });
        Step("ordinary restore commits animation ownership",()=>
        {
            var previous=_sim;LoadShellSession();RecordShellCheck("ordinary animation restore replaces world",!ReferenceEquals(previous,_sim),_shellMessage);
            if(ReferenceEquals(previous,_sim))throw new InvalidDataException("Animation restore refused.");
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.Spec.Traincar=="523:10070");
            RecordShellCheck("ordinary animation clock restore is exact",JsonSerializer.Serialize(_sim.VehicleAnimation(car)!.Capture())==saved,null);
        });
        Step("restored actual model reacquires its GPU admission",done:()=>_sim!.VehicleAnimation(car!) is {Ready:true},max:600);
        Step("restored animation remains paused and keeps exact phases",()=>RecordShellCheck("GPU reacquisition does not reset or advance restored clocks",JsonSerializer.Serialize(_sim!.VehicleAnimation(car!)!.Capture())==saved,null));
        Step("capture actual animated train",()=>_shellPendingCapture="vehicle-animation-source-bigboy",()=>_shellPendingCapture is null);
    }

    private void BuildVehicleAnimationColdScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        NativeVehicleAnimationModel.Snapshot? expected=null;TrainVehicle? car=null;
        Step("load actual profile for fresh-process animation restore",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual fresh source world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("fresh process restores source model clocks",()=>
        {
            PauseShell("source animation fresh process");
            var snapshot=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            expected=snapshot.Native!.Vehicles.Single(v=>v.Animation?.TraincarKuid=="523:10070").Animation!;
            var previous=_sim;LoadShellSession();RecordShellCheck("fresh animation restore replaces world",!ReferenceEquals(previous,_sim),_shellMessage);
            if(ReferenceEquals(previous,_sim))throw new InvalidDataException("Fresh animation restore refused.");
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.Spec.Traincar=="523:10070");
            RecordShellCheck("fresh physical bogie clocks restore exactly",JsonSerializer.Serialize(_sim.VehicleAnimation(car)!.Capture())==JsonSerializer.Serialize(expected),null);
        });
        Step("fresh restored model waits for actual GPU resources",done:()=>_sim!.VehicleAnimation(car!) is {Ready:true},max:600);
        Step("fresh source animation continues from saved phase",()=>
        {
            var model=_sim!.VehicleAnimation(car!)!;RecordShellCheck("fresh GPU admission preserves saved clocks",JsonSerializer.Serialize(model.Capture())==JsonSerializer.Serialize(expected),null);
            long before=model.Updates;ResumeShell("source fresh animation continuation");
            for(int i=0;i<30;i++){_clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);_sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);}
            PauseShell("source fresh animation complete");
            RecordShellCheck("fresh actual model resumes once per fixed native frame",model.Updates==before+30,null);
            RecordShellCheck("fresh actual bone phases continue from saved values",model.Capture().Bogies.Any(b=>b.Phase!=expected!.Bogies.Single(x=>x.Ordinal==b.Ordinal).Phase),null);
        });
    }

    private void BuildVehicleAnimationRoutesScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        foreach(string route in new[]{"outback-australia","british-midlands","usa-city-and-country"})
        {
            Step("load actual animation route "+route,()=>BeginShellLoad(_shellMenu!.Sessions(route).First()));
            Step("wait for all actual route model resources "+route,done:()=>_shellState==ShellStateKind.Driver&&
                _sim!.NativeVehicleAnimations.Count>0&&_sim.NativeVehicleAnimations.Values.All(m=>m.Ready),max:4800);
            Step("verify actual native animation ownership "+route,()=>
            {
                PauseShell("three-route animation resources");var sim=_sim!;var scene=_scene!;
                var models=sim.NativeVehicleAnimations;
                RecordShellCheck(route+": all actual source cars own a ready model",models.Count==sim.Trains.SelectMany(t=>t.Vehicles).Count()&&models.Values.All(m=>m.Ready),"models="+models.Count);
                RecordShellCheck(route+": every physical bogie has one retained owner",models.All(p=>sim.BogeyList(p.Key).Items.Count==p.Value.Definition.Bogies.Count),null);
                string paused=JsonSerializer.Serialize(models.OrderBy(p=>p.Key.SourceKey).Select(p=>p.Value.Capture()));
                for(int i=0;i<320;i++)scene.PollVehicleAnimationResources();
                RecordShellCheck(route+": render polling preserves every paused clock",paused==JsonSerializer.Serialize(models.OrderBy(p=>p.Key.SourceKey).Select(p=>p.Value.Capture())),null);
                // Original body mesh-table KINs (fans etc.) are independent of
                // physical-bogie animation. Absence of a wheel KIN does not
                // make that body static. Keep those source owners exercised.
                var noWheelKin=models.Values.Where(m=>m.Bogies.Values.All(b=>b.Animation is null)).ToArray();
                var staticModels=noWheelKin.Where(m=>m.MeshSlots.Count==0).ToArray();
                var staticPoses=staticModels.Select(m=>m.Definition.Parts.Select(p=>m.PartPose(p.Ordinal)).ToArray()).ToArray();
                var bodyClocks=noWheelKin.Where(m=>m.MeshSlots.Count>0).Select(m=>new{Model=m,Before=m.Capture()}).ToArray();
                var initial=models.ToDictionary(p=>p.Key,p=>p.Value.Updates);
                var train=sim.Trains.First(t=>t.Vehicles.Any(v=>v.Spec.Powered));
                train.Physics.Handbrake=false;train.Physics.StartupParkingBrake=false;train.Physics.TrainBrake=TrainBrakeLevel.Release;
                train.Physics.IndependentBrake=0;train.Brake=false;train.Throttle=true;train.RestoreNativeControl(NativeTrainControl.Manual,null);
                sim.NativeDriverMode=0;train.Physics.EngineControls.Graph.State.Mode=1;
                ResumeShell("actual three-route animation motion");
                for(int i=0;i<30;i++){_clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);}
                PauseShell("actual three-route animation checks");scene.PollVehicleAnimationResources();
                RecordShellCheck(route+": source animation clocks step once per native frame",models.All(p=>p.Value.Updates==initial[p.Key]+30),null);
                RecordShellCheck(route+": models without authored animation stay at their original local rest poses",staticModels.Select((m,i)=>m.Definition.Parts.Select(p=>m.PartPose(p.Ordinal)).SequenceEqual(staticPoses[i])).All(x=>x),"staticModels="+staticModels.Length);
                RecordShellCheck(route+": original body KIN clocks remain independent of absent wheel KINs",
                    bodyClocks.All(p=>p.Model.Capture().MeshSlots!.All(slot=>
                        slot.Clock.Age>p.Before.MeshSlots!.Single(old=>old.Name==slot.Name).Clock.Age)),"bodyModels="+bodyClocks.Length);
                Directory.CreateDirectory(_options.StateDir!);
                File.WriteAllText(Path.Combine(_options.StateDir!,route+"-animation-owner-scope83.json"),JsonSerializer.Serialize(new{
                    staticModels=staticModels.Select(m=>m.Definition.Kuid),
                    independentBodyOwners=bodyClocks.Select(p=>new{p.Model.Definition.Kuid,before=p.Before.MeshSlots,after=p.Model.Capture().MeshSlots}),
                    qualification="Original body mesh-table KIN clocks are separate from bogie KIN availability. Static-pose test applies only when neither source owner has an animation."},new JsonSerializerOptions{WriteIndented=true}));
                RecordShellCheck(route+": advancing source models retains actual GPU admission",models.Values.All(m=>m.Ready),null);
            });
        }
    }
}
