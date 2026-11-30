using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildCabFireBoxScenario(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        TrainVehicle? car=null;CabControlRuntime.Control? control=null;NativeCabFireBox? fire=null;
        string? expected=null;Dictionary<int,float[]> sourceVertices=[];long before=0;
        void Bind()
        {
            var train=_sim!.Trains.Single(t=>t.Vehicles.Any(v=>v.Spec.Traincar=="523:10070"));
            car=train.Vehicles.Single(v=>v.Spec.Traincar=="523:10070");
            SelectActiveTrain(_sim.Trains.IndexOf(train));SelectDriverCamera("Internal View");UpdateInteriorCamera();
            control=_sim.CabControlsFor(car)!.Controls.Values.Single(c=>c.Kind=="firebox");fire=control.FireVisual!;
        }
        void Advance(int frames)
        {
            ResumeShell("source FireBox fixed frame");
            for(int i=0;i<frames;i++)
            {
                _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
                _sim!.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
            }
            PauseShell("source FireBox verification");
        }
        Step("load actual original BigBoy source profile",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual source USA world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step(cold?"restore original cab continuation in fresh process":"select actual original BigBoy interior",()=>
        {
            PauseShell("FireBox resource binding");
            if(cold)
            {
                var saved=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
                var state=saved.Native!.World.CabControls!.SelectMany(c=>c.Controls).Single(c=>c.FireVisual is not null).FireVisual!;
                expected=JsonSerializer.Serialize(state);var previous=_sim;LoadShellSession();
                RecordShellCheck("fresh FireBox load replaces physical world",!ReferenceEquals(previous,_sim),_shellMessage);
            }
            Bind();
            if(cold)
            {
                RecordShellCheck("cold FireBox clock restored before GPU reacquisition",JsonSerializer.Serialize(fire!.Capture())==expected,null);
                RecordShellCheck("cold logical state cannot admit model resources",!fire!.ResourcesAdmitted,null);
            }
        });
        Step("wait for all four actual cab GPU resources",done:()=>fire is {ResourcesAdmitted:true},max:900);
        Step("verify original source ownership and committed animation",()=>
        {
            var cab=_scene!.CabFor(InteriorCameraKuid)!;
            var parts=cab.Parts.Where(p=>p.ControlName is "firebox" or "fire" or "coal" or "fireglow").ToArray();
            RecordShellCheck("source interior has all four original FireBox mesh slots",parts.Length==4&&parts.Select(p=>p.ControlName).Distinct().Count()==4,InteriorCameraKuid);
            RecordShellCheck("actual FireBox models and textures are GPU resident",parts.All(p=>p.Mesh.IsGpuResident&&p.Material.Texture is {IsGpuResident:true}),null);
            sourceVertices=parts.ToDictionary(p=>p.MeshId,p=>(float[])p.SourceGeometry.Vertices.Clone());
            if(cold)RecordShellCheck("GPU admission preserves restored FireBox clock",JsonSerializer.Serialize(fire!.Capture())==expected,null);
            before=fire!.Updates;string stationary=JsonSerializer.Serialize(fire.Capture());
            for(int i=0;i<120;i++)UpdateInteriorCamera();
            RecordShellCheck("camera redraws do not advance FireBox simulation clocks",fire.Updates==before&&JsonSerializer.Serialize(fire.Capture())==stationary,null);
            // Declared values enter the same typed setter sink used by compiled
            // cab callbacks; this does not claim their thermal producer parity.
            control!.SetNamedValue("fire-life",.625f);control.SetNamedValue("steam-piston-cycle",1.2f);
            Advance(37);
            RecordShellCheck("FireBox advances once per actual committed physics frame",fire.Updates==before+37,null);
            RecordShellCheck("original flame and coal atlas clocks change",fire.FlameFrame!=0&&fire.CoalFrame==5,null);
            UpdateInteriorCamera();cab.PlaceAt(_scene.CurrentCabView!.Model,_scene.CurrentCabView.BodyForward,_scene.CurrentCabView.Host,_scene.CurrentCabView.Controls);
            RecordShellCheck("actual draw occurrences receive source material colour",parts.All(p=>p.AnimatedColor==((p.ControlName=="fireglow")?fire.Glow:fire.Color)),null);
            RecordShellCheck("atlas updates do not mutate shared original geometry",parts.All(p=>p.SourceGeometry.Vertices.SequenceEqual(sourceVertices[p.MeshId])),null);
            RecordShellCheck("flame and coal use occurrence-owned buffers while glow UV stays authored",parts.Where(p=>p.ControlName is "fire" or "coal").All(p=>p.AnimationVertices is not null&&p.AnimationFrame==(p.ControlName=="fire"?fire.FlameFrame:fire.CoalFrame))&&parts.Single(p=>p.ControlName=="fireglow").AnimationVertices is null,null);
            if(!cold)
            {
                expected=JsonSerializer.Serialize(fire.Capture());
                RecordShellCheck("ordinary save captures actual FireBox clock",SaveShellSession(),_shellMessage);
                var previous=_sim;LoadShellSession();RecordShellCheck("ordinary FireBox load replaces world",!ReferenceEquals(previous,_sim),_shellMessage);
                Bind();RecordShellCheck("ordinary FireBox clock restored exactly",JsonSerializer.Serialize(fire!.Capture())==expected,null);
                RecordShellCheck("ordinary restore reacquires rather than saves GPU readiness",!fire!.ResourcesAdmitted,null);
            }
        });
        Step("wait for restored source FireBox resource admission",done:()=>fire is {ResourcesAdmitted:true},max:900);
        Step("record finite normal FireBox evidence",()=>
        {
            File.WriteAllText(Path.Combine(_options.StateDir??".","firebox-normal.json"),JsonSerializer.Serialize(new{car=car!.SourceKey,interior=InteriorCameraKuid,state=fire!.Capture(),
                boundary="Actual source BigBoy interior/normal Scene GPU draw consumers and PC typed save continuation. Original frame arithmetic is independently executed on declared captured native quad models. Original BigBoy resource-task acquisition and whole cab visual/audible parity remain separate."},new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
