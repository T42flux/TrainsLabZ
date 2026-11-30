using System.Reflection;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildNativeDerailWarningScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load actual USA source derail-warning world",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for source derail-warning world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("original moving-car SecondPost geometry admits actual source actor",()=>
        {
            PauseShell("source derail-warning declared input");
            var geometry=_sim!.AuthoredGeometry!.Geometry;
            var selection=_sim.Trains.SelectMany(t=>t.Vehicles).Where(v=>v.SourceGeometry!.Coordinate.Edge>=0)
                .Select(car=>new{Car=car,Angle=NativeVehicleDerailWarning.Angle(
                    geometry.Point(car.SourceGeometry!,NativeVehiclePoint.Centre).Coordinates,
                    geometry.Point(car.SourceGeometry!,NativeVehiclePoint.FrontCoupler).Coordinates,
                    geometry.Point(car.SourceGeometry!,NativeVehiclePoint.RearCoupler).Coordinates)})
                .OrderByDescending(v=>v.Angle).First(v=>v.Angle>0);
            var car=selection.Car;var train=_sim.Trains.Single(t=>t.Vehicles.Contains(car));
            uint manager=_sim.NativeManagerIdentityOf(car);
            float speed=6f/selection.Angle;
            var managerState=train.NativeManager?.State??throw new InvalidDataException("Missing source manager graph.");
            _sim.WorldSettings.DerailLevel=2;managerState.ForceEnabled=0;
            // Declared current physical state; no calculated angle/admission
            // result is supplied. The exact registered SecondPost callback
            // executes on real resource, shape, registry and actor owners.
            car.Dynamics!.NativeForce.Pipeline.Motion.Momentum=car.Dynamics.NativeMassKg*speed;
            car.SourceGeometry!.Motion.MomentumKgMps=car.Dynamics.NativeForce.Pipeline.Motion.Momentum;
            car.BodyDynamics.Speed=car.BodyDynamics.WheelSpeed=speed;
            int prior=_sim.NativeDerailAdmissions;
            ResumeShell("source derail-warning phase");
            _nativeSession!.BeforeFrame(0,_gslHost is {Available:true}?_gslHost.States:null);
            var callback=typeof(TrainSim).GetMethod("ApplySecondPost",BindingFlags.Instance|BindingFlags.NonPublic)
                ??throw new MissingMethodException("ApplySecondPost");
            try{callback.Invoke(_sim,[train,managerState,new Func<IReadOnlyList<TrainVehicle>>(()=>train.Vehicles),car,0f]);}
            catch(TargetInvocationException error)when(error.InnerException is not null){throw error.InnerException;}
            PauseShell("source derail-warning pending delivery save");
            RecordShellCheck("actual moving SecondPost retains exact original horizontal angle",
                car.SourceGeometry.DerailAngleRadians==selection.Angle,"angle="+selection.Angle+" speed="+speed);
            RecordShellCheck("actual source derail admission creates detached actor and clears rail coordinate",
                _sim.NativeDerailAdmissions==prior+1&&_sim.DerailState(car).Read()&&car.SourceGeometry.Coordinate.Edge==-1,
                "admissions="+_sim.NativeDerailAdmissions);
            var expected=new NativeWorldDriverMessages.Event("$train_fmt_msg_consist_derailed2",manager,1);
            RecordShellCheck("successful source admission queues exact formatting inputs once before desktop UI delivery",
                _sim.DriverMessageEvents.Capture().Count(e=>e==expected)==1,null);
            var pending=_sim.DriverMessageEvents.Capture().ToArray();
            var history=_sim.DriverMessageEvents.History.Capture();
            RecordShellCheck("ordinary source derail save succeeds with pending UI record",SaveShellSession(),_shellMessage);
            string key=car.SourceKey;float angle=selection.Angle;
            var old=_sim;LoadShellSession();
            RecordShellCheck("source derail ordinary load replaces world",!ReferenceEquals(old,_sim),_shellMessage);
            if(ReferenceEquals(old,_sim))throw new InvalidDataException("Source derail ordinary save restore refused.");
            var restored=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==key);
            RecordShellCheck("ordinary load retains source detached actor and4e8 angle",
                _sim.DerailState(restored).Read()&&restored.SourceGeometry!.Coordinate.Edge==-1&&restored.SourceGeometry.DerailAngleRadians==angle,null);
            RecordShellCheck("ordinary load retains ordered pending formatting record without premature UI delivery",
                pending.SequenceEqual(_sim.DriverMessageEvents.Capture())&&JsonSerializer.Serialize(history)==JsonSerializer.Serialize(_sim.DriverMessageEvents.History.Capture()),null);
            File.WriteAllText(Path.Combine(_options.StateDir??".","source-derail-warning-live.json"),JsonSerializer.Serialize(new{
                key,angle,speed,manager,pending,
                boundary="Actual originalUSA source world; declared consistent physical momentum and retained FirstPost speed, severity2/force0. Registered SecondPost executes real source point/angle/admission/actor services. Pending UI state is saved while paused inside one scenario action; delivery is tested separately. This does not claim natural-speed trajectory or original-format save compatibility."
            },new JsonSerializerOptions{WriteIndented=true}));
        });
    }

    private void BuildNativeDerailWarningColdRestoreScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load original USA world before fresh source derail restore",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for original source world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("fresh process retains source derail owner and pending driver formatting",()=>
        {
            PauseShell("source derail fresh-process restore");
            var saved=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            var evidence=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.StateDir??".","source-derail-warning-live.json")));
            string key=evidence.RootElement.GetProperty("key").GetString()!;float angle=evidence.RootElement.GetProperty("angle").GetSingle();
            var old=_sim;LoadShellSession();
            RecordShellCheck("fresh process source derail load replaces world",!ReferenceEquals(old,_sim),_shellMessage);
            if(ReferenceEquals(old,_sim))throw new InvalidDataException("Fresh source derail ordinary save restore refused.");
            var car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==key);
            RecordShellCheck("fresh process retains actual detached source actor and exact retained angle",
                _sim.DerailState(car).Read()&&car.SourceGeometry!.Coordinate.Edge==-1&&car.SourceGeometry.DerailAngleRadians==angle,null);
            RecordShellCheck("fresh process retains every pending original formatting input exactly",
                saved.Native!.World.DriverMessages!.SequenceEqual(_sim.DriverMessageEvents.Capture())&&_sim.DriverMessageEvents.ReadyCount>0,null);
            int pending=_sim.DriverMessageEvents.ReadyCount;
            ProcessWorldDriverMessages();
            string text=_sim.DriverMessageEvents.History.Text;
            RecordShellCheck("actual desktop UI delivery consumes source events once and updates original history owner",
                _sim.DriverMessageEvents.ReadyCount==0&&text.Contains("derailed due to excess speed",StringComparison.Ordinal),text);
            ProcessWorldDriverMessages();
            RecordShellCheck("second desktop delivery does not duplicate history",text==_sim.DriverMessageEvents.History.Text,null);
            File.WriteAllText(Path.Combine(_options.StateDir??".","source-derail-warning-cold.json"),JsonSerializer.Serialize(new{key,angle,pending,text}));
        });
    }
}
