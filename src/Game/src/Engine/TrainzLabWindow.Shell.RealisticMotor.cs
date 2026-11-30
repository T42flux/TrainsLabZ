using System.Text.Json;
namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildRealisticMotorScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        string? engineKey=null;Dictionary<string,string>? saved=null;Dictionary<string,double>? savedCurves=null;
        Dictionary<string,NativeVehicleTractionState.Snapshot>? savedTraction=null;
        const uint curveSector=0xfffeffff;
        Step("load actual USA mixed diesel profile",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual mixed diesel world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("drive actual diesel and unpowered source cars in realistic mode",()=>
        {
            PauseShell("source realistic mixed diesel test");
            var train=_sim!.Trains.First(t=>t.Vehicles.Any(v=>v.Spec.Powered&&v.Spec.Engine is {Kind:not "steam-engine",MotorResistance:>0})&&
                t.Vehicles.Any(v=>!v.Spec.Powered&&v.Spec.Engine is {MotorResistance:<=0}));
            var engine=train.Vehicles.First(v=>v.Spec.Powered);engineKey=engine.SourceKey;
            var traction=_sim.TractionControl(engine)??throw new InvalidDataException("Missing actual source vehicle traction owner.");
            float modifiedMaximum=traction.DefaultMaximum*.8f;
            bool commandSuccess=true;
            foreach(var setting in new[]{("SetWheelslipMomentumMultiplier",.2f),("SetTractionMultiplier",.75f),("SetSandingTractionMultiplier",1.25f),("SetWheelslipTractionMultiplier",.4f),("SetMaximumTractiveEffort",modifiedMaximum)})
                commandSuccess&=_sim.ApplyVehicleCommand(new(engine.SourceKey,setting.Item1,setting.Item2,false));
            RecordShellCheck("actual Vehicle API updates one shared source traction owner",
                commandSuccess&&modifiedMaximum>0&&traction.Maximum==modifiedMaximum&&traction.Normal==modifiedMaximum/traction.DefaultMaximum&&traction.Momentum==.2f&&traction.Sanded==1.25f&&traction.Slip==.4f&&ReferenceEquals(_sim.MotorControl(engine)!.Traction,traction),null);
            var permission=_sim.VehiclePermission;var beforeDenied=traction.Capture();
            try{_sim.VehiclePermission=_=>(true,false);RecordShellCheck("actual Vehicle permission refusal preserves every source traction field",
                !_sim.ApplyVehicleCommand(new(engine.SourceKey,"SetMaximumTractiveEffort",1,false))&&traction.Capture()==beforeDenied,null);}
            finally{_sim.VehiclePermission=permission;}
            train.RestoreNativeControl(NativeTrainControl.Manual,null);
            train.Physics.Handbrake=false;train.Physics.StartupParkingBrake=false;train.Physics.IndependentBrake=0;
            train.TrySetTrainBrake(TrainBrakeLevel.Release,out _);train.TrySetReverser(1,out _);
            if(!train.TrySetCabNotch(8,out string reason))throw new InvalidDataException(reason);
            _sim.NativeDriverMode=1;
            RecordShellCheck("actual source mixed train binds one persistent realistic owner per car",
                train.Vehicles.All(v=>_sim.MotorControl(v) is not null),train.Name+" cars="+train.Vehicles.Count);
            double initial=engine.SourceGeometry!.State.TotalRequestedDistance,peakForce=0,peakMomentum=0,peakPublished=0;
            ResumeShell("actual source mixed realistic motion");
            for(int i=0;i<180;i++)
            {
                _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
                _sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
                peakForce=Math.Max(peakForce,Math.Abs(_sim.MotorControl(engine)!.Physics.RequestedForce));
                peakMomentum=Math.Max(peakMomentum,Math.Abs(engine.Dynamics!.NativeForce.Pipeline.Motion.Momentum));
                peakPublished=Math.Max(peakPublished,Math.Abs(_sim.MotorControl(engine)!.Physics.PublishedForce));
            }
            PauseShell("source realistic mixed save");
            double distance=engine.SourceGeometry.State.TotalRequestedDistance-initial;
            RecordShellCheck("actual diesel source callback produces realistic force and committed motion",
                train.Physics.EngineControls.Graph.State.Mode==2&&peakForce>1&&peakMomentum>1&&Math.Abs(distance)>0,
                train.Name+" force="+peakForce+" momentum="+peakMomentum+" distance="+distance);
            RecordShellCheck("actual source impulse consumer uses the live Vehicle maximum traction store",
                peakPublished>0&&peakPublished<=traction.Maximum,"published="+peakPublished+" maximum="+traction.Maximum);
            var unpowered=train.Vehicles.Where(v=>!v.Spec.Powered).ToArray();
            RecordShellCheck("actual unpowered source callback has resistance and no fabricated motor traction",
                unpowered.Length>0&&unpowered.All(v=>_sim.MotorControl(v) is {} owner&&owner.Physics.Resistance>0&&owner.Physics.RequestedForce==0),
                "unpowered="+unpowered.Length);
            // A declared nonzero World origin exercises the actual4feab0
            // owner; it must survive the ordinary save and a fresh process.
            _sim.NativeCoordinateSector=curveSector;
            var allCars=_sim.Trains.SelectMany(t=>t.Vehicles).ToArray();
            foreach(var car in allCars)car.SourceGeometry!.State.RefreshFlags&=~0x1000u;
            savedCurves=allCars.ToDictionary(v=>v.SourceKey,v=>v.Dynamics!.CurveQuery!());
            RecordShellCheck("every actual native physical owner queries source curvature in nonzero World frame",
                savedCurves.Values.Any(v=>v>0)&&allCars.All(v=>savedCurves[v.SourceKey]==_sim.AuthoredGeometry!.Route.Route.CurveDegrees(v.SourceGeometry!.Coordinate,curveSector)),
                "sector="+curveSector+" cars="+allCars.Length);
            saved=train.Vehicles.ToDictionary(v=>v.SourceKey,v=>JsonSerializer.Serialize(_sim.MotorControl(v)!.Capture()));
            savedTraction=allCars.ToDictionary(v=>v.SourceKey,v=>_sim.TractionControl(v)!.Capture());
            RecordShellCheck("ordinary moving mixed realistic save succeeds",SaveShellSession(),_shellMessage);
            File.WriteAllText(Path.Combine(_options.StateDir??".","realistic-motor-live.json"),JsonSerializer.Serialize(new{
                schema="original-realistic-mixed-live/1",train.Name,engineKey,peakForce,peakMomentum,peakPublished,distance,sourceKeys=saved.Keys,curveSector,curves=savedCurves,traction=savedTraction,
                boundary="Actual originalUSA profile, authored diesel/unpowered specs, original four realistic phases and original899f38/89c740 arithmetic. Cab notch8 is a declared input; no output force or velocity is supplied."
            },new JsonSerializerOptions{WriteIndented=true}));
        });
        Step("ordinary mixed realistic load retains all physical owners",()=>
        {
            var old=_sim;LoadShellSession();
            RecordShellCheck("ordinary mixed realistic restore replaces world",!ReferenceEquals(old,_sim),_shellMessage);
            if(ReferenceEquals(old,_sim))throw new InvalidDataException("Actual mixed realistic save restore refused.");
            RecordShellCheck("ordinary load preserves all saved diesel and unpowered realistic scalars",
                saved!.All(pair=>JsonSerializer.Serialize(_sim!.MotorControl(_sim.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==pair.Key))!.Capture())==pair.Value),null);
            RecordShellCheck("ordinary mixed realistic load retains source world byte",_sim!.NativeDriverMode==1,null);
            RecordShellCheck("ordinary mixed realistic load preserves nonzero World frame and all source curve caches",
                _sim.NativeCoordinateSector==curveSector&&savedCurves!.All(pair=>_sim.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==pair.Key).Dynamics!.CurveQuery!()==pair.Value),null);
            RecordShellCheck("ordinary mixed realistic load preserves all source traction stores and immutable defaults",
                savedTraction!.All(pair=>_sim.TractionControl(_sim.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==pair.Key))!.Capture()==pair.Value),null);
        });
    }
    private void BuildRealisticMotorColdRestoreScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        TrainVehicle? engine=null;double distanceBefore=0;
        Step("load actual USA mixed source profile before cold restore",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual mixed source profile",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("fresh process loads complete mixed realistic motor owners",()=>
        {
            PauseShell("source realistic cold restore");
            var doc=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            var old=_sim;LoadShellSession();
            RecordShellCheck("fresh mixed realistic ordinary load replaces world",!ReferenceEquals(old,_sim),_shellMessage);
            if(ReferenceEquals(old,_sim))throw new InvalidDataException("Fresh mixed realistic ordinary load refused.");
            RecordShellCheck("fresh process retains saved nonzero World coordinate owner",
                doc.Native!.World.CoordinateSector is uint sector&&sector!=0&&_sim!.NativeCoordinateSector==sector,null);
            RecordShellCheck("fresh process retains every actual saved source curve cache",
                doc.Native.Vehicles.All(row=>_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==row.Id).Dynamics!.CurveQuery!()==row.CachedCurveDegrees),null);
            int count=0;
            foreach(var savedTrain in doc.Trains)
            for(int i=0;i<savedTrain.Vehicles.Count;i++)
            {
                var row=savedTrain.VehicleDynamics![i];if(row.EngineTick?.Motor is not {} motor)continue;
                var identity=savedTrain.Vehicles[i];
                var car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceConsistIndex==identity.SourceConsistIndex&&v.SourceVehicleIndex==identity.SourceVehicleIndex);
                RecordShellCheck("fresh process exact realistic owner "+car.SourceKey,
                    JsonSerializer.Serialize(_sim.MotorControl(car)!.Capture())==JsonSerializer.Serialize(motor),null);count++;
                RecordShellCheck("fresh process exact source traction owner "+car.SourceKey,
                    row.EngineTick!.Traction is {} traction&&_sim.TractionControl(car)!.Capture()==traction,null);
            }
            RecordShellCheck("fresh process includes original powered and unpowered realistic owners",count>1,"owners="+count);
            var evidence=JsonDocument.Parse(File.ReadAllText(Path.Combine(_options.StateDir??".","realistic-motor-live.json")));
            string key=evidence.RootElement.GetProperty("engineKey").GetString()!;evidence.Dispose();
            engine=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==key);
            distanceBefore=engine.SourceGeometry!.State.TotalRequestedDistance;
        });
        Step("fresh process continues actual realistic diesel motion",()=>
        {
            ResumeShell("source realistic cold continuation");
            for(int i=0;i<30;i++)
            {
                _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
                _sim!.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
            }
            PauseShell("source realistic cold continuation proof");
            double delta=engine!.SourceGeometry!.State.TotalRequestedDistance-distanceBefore;
            RecordShellCheck("fresh realistic diesel advances without losing source physical mode",_sim!.NativeDriverMode==1&&Math.Abs(delta)>0,"distance="+delta);
            File.WriteAllText(Path.Combine(_options.StateDir??".","realistic-motor-cold.json"),JsonSerializer.Serialize(new{
                schema="source-realistic-motor-cold-continuation/1",engine=engine.SourceKey,delta,_sim.NativeDriverMode,
                boundary="Fresh EXE ordinary save load, exact physical owner restoration and actual source diesel continuation. Not an original save-format or matched audible/visual assertion."
            },new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
