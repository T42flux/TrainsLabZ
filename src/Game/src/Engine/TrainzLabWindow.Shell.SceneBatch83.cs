using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildSceneBatch83Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        float[] Matrix(Matrix4 m)=>[m.Row0.X,m.Row0.Y,m.Row0.Z,m.Row0.W,
            m.Row1.X,m.Row1.Y,m.Row1.Z,m.Row1.W,m.Row2.X,m.Row2.Y,m.Row2.Z,m.Row2.W,
            m.Row3.X,m.Row3.Y,m.Row3.Z,m.Row3.W];
        string Draws()=>JsonSerializer.Serialize(_scene!.Consists.Select(c=>c.Parts.Select(p=>new
        {model=Matrix(p.Model),minimum=new[]{p.WorldMin.X,p.WorldMin.Y,p.WorldMin.Z},
            maximum=new[]{p.WorldMax.X,p.WorldMax.Y,p.WorldMax.Z},p.Hidden,
            instances=p.SourceInstanceModels?.Select(Matrix),
            rendered=_scene.VehicleAnimationDrawInstances(p)?.Select(i=>new{model=Matrix(i.Model),i.Opacity})})));
        Step("load real source animation and physical owners",()=>BeginShellLoad(
            _shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual GPU resource admission",done:()=>_shellState==ShellStateKind.Driver&&
            _sim!.NativeVehicleAnimations.Values.All(m=>m.Ready),max:4800);
        Step("compare catch-up attachment publication",()=>
        {
            PauseShell("catch-up comparison");
            var car=_sim!.Trains.SelectMany(t=>t.Vehicles).First(v=>v.Spec.Traincar=="-1:100051");
            var train=_sim.Trains.Single(t=>t.Vehicles.Contains(car));
            SelectActiveTrain(_sim.Trains.IndexOf(train),car.SourceKey);SetDriverDcc(.7f);
            var model=_sim.VehicleAnimation(car)!;
            if(!_sim.TryNativeMeshAnimation(car,NativeMeshAnimationOperation.SetVisible,"fan-0",0,
                BitConverter.SingleToUInt32Bits(1f),out _,out string? refusal))throw new InvalidDataException(refusal);
            long nativeBefore=_scene!.NativeActorPublications,partsBefore=_scene.NativePartPublications83;
            long physicsBefore=_sim.NativeWorld!.CompletedFrames,readbackBefore=_nativeSession!.Readback.PublishedFrames;
            _scene.BeginNativePartBatch83();
            try
            {
                ResumeShell("catch-up fixed frames");
                for(int i=0;i<8;i++)
                {
                    _clock+=1d/60;_nativeSession.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
                    _sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
                }
                RecordShellCheck("GPU attachments wait until catch-up flush",_scene.NativePartPublications83==partsBefore,null);
                RecordShellCheck("all eight real physics and readback frames remain immediate",
                    _sim.NativeWorld.CompletedFrames==physicsBefore+8&&_nativeSession.Readback.PublishedFrames==readbackBefore+8,null);
                RecordShellCheck("logical actor metadata remains current before GPU flush",
                    _sim.Trains.SelectMany(t=>t.Vehicles).All(v=>_nativeSession.Readback.CarOf(v) is not{} readback||
                        _scene.NativePublishedPose(v.SourceConsistIndex,v.SourceVehicleIndex) is{} published&&
                        published.Position==readback.PublishedPosition),null);
            }
            finally{_scene.EndNativePartBatch83();PauseShell("catch-up final frame");}
            long actors=_scene.NativeActorPublications-nativeBefore,parts=_scene.NativePartPublications83-partsBefore;
            RecordShellCheck("eight source actor publications share one final GPU update per car",actors>0&&parts*8==actors,
                "source="+actors+" GPU="+parts);
            string batched=Draws(),animation=JsonSerializer.Serialize(model.Capture());
            _nativeSession.Readback.Publish(0);
            RecordShellCheck("final body bogie instance opacity and bounds equal immediate publication",Draws()==batched,null);
            RecordShellCheck("comparison does not advance source animation clocks",JsonSerializer.Serialize(model.Capture())==animation,null);
            _scene.PollVehicleAnimationResources();
            RecordShellCheck("actual source fan fade remains partial",model.PartInstanceOpacities(model.MeshSlots["fan-0"].Definition.Parts[0])!.Any(a=>a>0&&a<1),null);
            _shellPendingCapture="scene-batch83-final";
        },()=>_shellPendingCapture is null);
    }
}
