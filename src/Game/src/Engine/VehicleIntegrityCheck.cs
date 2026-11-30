using System.Diagnostics;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static class VehicleIntegrityCheck
{
    private static float[] BodyValues(TrainVehicle v)=>new[]{v.BodyDynamics.Speed,v.BodyDynamics.WheelSpeed,v.BodyDynamics.Lateral,v.BodyDynamics.RenderSpeed,v.BodyDynamics.RenderLateral};
    public static int Run(string assetsDir,string jaLab,string outDir,bool restore)
    {
        Directory.CreateDirectory(outDir);
        var results=new List<object>();
        void Check(string name,bool pass) {results.Add(new {name,pass});if(!pass)throw new Exception(name);}
        try
        {
            var assets=AssetLoader.Load(assetsDir,"outback-australia");
            var network=TrackNetwork.CreateSimNetwork(assets);
            var sim=TrainSim.Build(network,ConsistLayout.Resolve(assets.Consists,assets.Meshes));
            var train=sim.Trains.First(t=>t.Vehicles.Count>1);
            TrainPhysics.Recompute(train);
            var vehicle=train.Vehicles[1];var air=vehicle.Dynamics!.Air??=new PneumaticBrake(vehicle.Spec.Engine);
            string save=Path.Combine(outDir,"vehicle-save.json");
            if(restore)
            {
                var document=SnapshotStore.Load(save,out var loadError)??throw new Exception(loadError);
                var saved=document.Trains.Single();
                Check("schema 4 validation",SnapshotPhysics.Validate(saved) is null);
                SnapshotPhysics.RestoreDynamics(train,saved.VehicleDynamics);
                for(int i=0;i<train.Vehicles.Count;i++)
                {train.Vehicles[i].BodyInputs.Restore(saved.Vehicles[i].BodyInputs);train.Vehicles[i].BodyDynamics.Restore(saved.Vehicles[i].BodyDynamics);}
                Check("fresh process body inputs",vehicle.BodyInputs.PitchBasedOnTrack==0&&vehicle.BodyInputs.PitchBasedOnSpeed==.0125f&&vehicle.BodyInputs.RollBasedOnTrack==-.025f&&vehicle.BodyInputs.CabinSwayAmount==2.5f);
                Check("fresh process body dynamic and publication fields",vehicle.BodyDynamics.Speed==.75f&&vehicle.BodyDynamics.WheelSpeed==.6f&&vehicle.BodyDynamics.Lateral==.025f&&vehicle.BodyDynamics.RenderSpeed==.4f&&vehicle.BodyDynamics.RenderLateral==.012f);
                air=vehicle.Dynamics.Air!;
                Check("fresh process nondefault integrity",air.PipeIntegrity==.375f);
                Check("fresh process rear capability",vehicle.Dynamics.CouplerCapabilities==1);
                Check("fresh process physical hose bytes",vehicle.Dynamics.FrontPipeConnected==0&&vehicle.Dynamics.RearPipeConnected==255);
                var oldPhysics=JsonSerializer.Deserialize<SnapshotVehiclePhysics>("{\"couplerCapabilities\":3}",new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!;
                Check("older snapshot enabled hose defaults",oldPhysics.FrontPipeConnected==1&&oldPhysics.RearPipeConnected==1);
                train.Physics.TrainBrake=saved.TrainBrake;
                train.Physics.StartupParkingBrake=saved.StartupParkingBrake;
                var expected=JsonSerializer.Deserialize<double[][][]>(File.ReadAllText(Path.Combine(outDir,"air-continuation.json")))!;
                var expectedBody=JsonSerializer.Deserialize<float[][][]>(File.ReadAllText(Path.Combine(outDir,"body-continuation.json")))!;
                bool exact=true,bodyExact=true;
                for(int tick=0;tick<expected.Length;tick++)
                {
                    TrainPhysics.Step(train,null,.05f);train.UpdateBodyDynamics(sim.BodyGeometry,.05f);
                    for(int i=0;i<train.Physics.Vehicles.Count;i++)
                        exact&=train.Physics.Vehicles[i].Air!.Capture().SequenceEqual(expected[tick][i]);
                    for(int i=0;i<train.Vehicles.Count;i++)bodyExact&=BodyValues(train.Vehicles[i]).SequenceEqual(expectedBody[tick][i]);
                }
                Check("sixty owned-body continuation ticks exact",bodyExact);
                Check("sixty owned-reservoir continuation ticks exact",exact);
                var legacy=air.Capture()[..11];air.Restore(legacy);
                Check("historical eleven-value default",air.PipeIntegrity==1);
                saved.PhysicsVersion=5;Check("future schema refused",SnapshotPhysics.Validate(saved) is not null);
            }
            else
            {
                var state=new SimGslState{Sim=sim};
                string sidecar=RuntimePaths.Sidecar(assetsDir);
                using var host=GslHost.TryStart(sidecar,
                    Path.Combine(assetsDir,"maps",assets.MapId),RuntimePaths.Bridge(sidecar),null,30,
                    Path.Combine(outDir,"vm.log"))??throw new Exception("sidecar unavailable");
                var clock=Stopwatch.StartNew();
                void Frames(double seconds)
                {
                    double end=clock.Elapsed.TotalSeconds+seconds;
                    while(clock.Elapsed.TotalSeconds<end)
                    {host.Frame(clock.Elapsed.TotalSeconds,state);host.Poll();foreach(var c in host.DrainVehicleCommands())sim.ApplyVehicleCommand(c);Thread.Sleep(10);}
                    host.Poll();foreach(var c in host.DrainVehicleCommands())sim.ApplyVehicleCommand(c);
                }
                Frames(.7);
                void Call(string method,float value=0,bool front=false)
                {host.SendVehicleControl(vehicle.SourceKey,method,value,front);Frames(.7);}
                Call("SetBrakePipeEfficiency",.25f);
                Check("real VM receiver dispatch",air.PipeIntegrity==.25f);
                Call("SetPitchBasedOnTrack",0);Call("SetPitchBasedOnSpeed",.0125f);Call("SetRollBasedOnTrack",-.025f);Call("SetCabinSwayAmount",2.5f);
                Check("real VM body input dispatch",vehicle.BodyInputs.PitchBasedOnTrack==0&&vehicle.BodyInputs.PitchBasedOnSpeed==.0125f&&vehicle.BodyInputs.RollBasedOnTrack==-.025f&&vehicle.BodyInputs.CabinSwayAmount==2.5f);
                Call("SetCabinSwayAmount",-1f);
                Check("sway setter and negative rejection",vehicle.BodyInputs.CabinSwayAmount==2.5f);
                Check("body inputs do not alter neighbour",train.Vehicles[0].BodyInputs.PitchBasedOnTrack==1&&train.Vehicles[0].BodyInputs.PitchBasedOnSpeed==0);
                Check("neighbour unchanged",(train.Vehicles[0].Dynamics!.Air?.PipeIntegrity??1)==1);
                sim.VehiclePermission=_=>(true,false);Frames(.4);Call("SetBrakePipeEfficiency",.5f);
                Check("VM permission rejects without write",air.PipeIntegrity==.25f);
                Check("main-thread stale permission rejects",!sim.ApplyVehicleCommand(new(vehicle.SourceKey,"SetBrakePipeEfficiency",.5f,false)));
                sim.VehiclePermission=_=>(true,true);Frames(.4);Call("SetBrakePipeEfficiency",1.25f);
                Check("authorised raw value unclamped",air.PipeIntegrity==1.25f);
                sim.VehiclePermission=_=>(false,false);
                vehicle.Dynamics.CouplerCapabilities=0;air.OnCouplerBreakage();Frames(.4);
                Call("RepairCoupler",front:true);
                Check("physical front repaired only",air.PipeIntegrity==1&&vehicle.Dynamics.CouplerCapabilities==1);
                Call("RepairCoupler",front:false);
                Check("physical rear repair restores other bit",vehicle.Dynamics.CouplerCapabilities==3);
                vehicle.Dynamics.CouplerCapabilities=1;
                vehicle.Dynamics.FrontPipeConnected=0;vehicle.Dynamics.RearPipeConnected=255;
                Call("SetBrakePipeEfficiency",.375f);
                vehicle.BodyDynamics.Speed=.75f;vehicle.BodyDynamics.Lateral=.025f;
                Check("split",sim.TrySplit(train,1,out var detached,out _));
                Check("split retains owned state",ReferenceEquals(detached!.Vehicles[0],vehicle)&&vehicle.Dynamics.Air!.PipeIntegrity==.375f);
                Check("split retains physical hose gates",vehicle.Dynamics.FrontPipeConnected==0&&vehicle.Dynamics.RearPipeConnected==255);
                Check("split retains body owner",detached.Vehicles[0].BodyInputs.PitchBasedOnSpeed==.0125f&&detached.Vehicles[0].BodyDynamics.Speed==.75f&&detached.Vehicles[0].BodyDynamics.Lateral==.025f);
                Frames(.4);Call("SetBrakePipeEfficiency",.625f);
                Check("receiver follows new membership",air.PipeIntegrity==.625f);
                Check("rejoin",sim.TryCouple(train,detached,out _));
                Frames(.4);Call("SetBrakePipeEfficiency",.375f);
                Check("rejoined identity and one-shot effect",train.Vehicles.Contains(vehicle)&&air.PipeIntegrity==.375f&&!host.DrainVehicleCommands().Any());
                Check("rejoin retains physical hose gates",vehicle.Dynamics.FrontPipeConnected==0&&vehicle.Dynamics.RearPipeConnected==255);
                vehicle.BodyDynamics.Speed=.75f;vehicle.BodyDynamics.WheelSpeed=.6f;vehicle.BodyDynamics.Lateral=.025f;
                vehicle.BodyDynamics.RenderSpeed=.4f;vehicle.BodyDynamics.RenderLateral=.012f;
                var doc=new SnapshotTrain{PhysicsVersion=4,VehicleDynamics=SnapshotPhysics.CaptureDynamics(train),
                    TrainBrake=train.Physics.TrainBrake,StartupParkingBrake=train.Physics.StartupParkingBrake,
                    Vehicles=train.Vehicles.Select(v=>new SnapshotVehicle{Name=v.Name,SourceConsistIndex=v.SourceConsistIndex,SourceVehicleIndex=v.SourceVehicleIndex,BodyInputs=v.BodyInputs.Copy(),BodyDynamics=v.BodyDynamics.Copy()}).ToList()};
                Check("nondefault capture validation",SnapshotPhysics.Validate(doc) is null);
                var document=new SessionSnapshotDoc{Identity=SnapshotIdentityBuilder.Capture(assets),Trains=new(){doc}};
                Check("atomic application snapshot write",SnapshotStore.SaveAtomic(save,document,out _));
                var continuation=new List<double[][]>();var bodyContinuation=new List<float[][]>();
                for(int tick=0;tick<60;tick++)
                {TrainPhysics.Step(train,null,.05f);train.UpdateBodyDynamics(sim.BodyGeometry,.05f);continuation.Add(train.Physics.Vehicles.Select(v=>v.Air!.Capture()).ToArray());bodyContinuation.Add(train.Vehicles.Select(BodyValues).ToArray());}
                File.WriteAllText(Path.Combine(outDir,"air-continuation.json"),JsonSerializer.Serialize(continuation));
                File.WriteAllText(Path.Combine(outDir,"body-continuation.json"),JsonSerializer.Serialize(bodyContinuation));
                Check("foreign receiver refused",!sim.ApplyVehicleCommand(new("missing","RepairCoupler",0,true)));
            }
            File.WriteAllText(Path.Combine(outDir,restore?"restore-results.json":"results.json"),JsonSerializer.Serialize(new {pass=true,results},new JsonSerializerOptions{WriteIndented=true}));
            Console.WriteLine($"vehicle-integrity: {results.Count} checks passed ({(restore?"fresh restore":"real VM and membership")})");return 0;
        }
        catch(Exception e)
        {File.WriteAllText(Path.Combine(outDir,restore?"restore-failure.json":"failure.json"),JsonSerializer.Serialize(new {pass=false,results,error=e.ToString()}));Console.Error.WriteLine(e);return 1;}
    }
}
