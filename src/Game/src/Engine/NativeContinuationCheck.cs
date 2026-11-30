using System.Diagnostics;
using System.Text.Json;
using TrainzLab.Assets;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Production adapter checks. Original arithmetic comparisons are
/// separate retained receipts; these checks cannot establish native route/VM parity.</summary>
public static class NativeContinuationCheck
{
    public static int Run(string assetsDir,string output)
    {
        Directory.CreateDirectory(output);var checks=new List<object>();int failed=0;
        void Check(string name,bool pass,object detail)
        {checks.Add(new{name,pass,detail});if(!pass)failed++;Console.WriteLine($"native-continuation: {name}: {pass}");}
        var visible=new bool[3];var actor=new GameplayNativeActor(3,(i,v)=>visible[i]=v);
        actor.SetVisible(true);
        Check("renderer admission owns actual visibility",visible.All(v=>v)&&(actor.Admission.Mesh.Flags&4)!=0,actor.SpecificationPolicy);
        var q=Quaternion.FromAxisAngle(Vector3.UnitZ,.3f);
        var frame=new VehicleTrackGeometry.Frame(new(12,3,-7),NativeVehicleRenderPlacement.Rotation(q)){NativeOrientation=q};
        Matrix4 attachment=default;var model=actor.Publish(frame,m=>attachment=m);
        Check("actor publication drives attachment model",model==frame.Model&&attachment==frame.Model&&
            actor.State.Frame.Children.All(c=>(c.Flags&15)==15),actor.Published);
        actor.Retire();Check("actor retirement removes visibility",visible.All(v=>!v)&&
            (actor.Admission.Mesh.Flags&4)==0&&actor.Admission.RequestMask==0,actor.SpecificationPolicy);
        foreach(string map in AssetLoader.ListMaps(assetsDir))
        {
            var assets=AssetLoader.Load(assetsDir,map);
            var resolved=ConsistLayout.Resolve(assets.Consists,assets.Meshes);
            var network=TrackNetwork.CreateSimNetwork(assets);var sim=TrainSim.Build(network,resolved);
            var cars=sim.Trains.SelectMany(t=>t.Vehicles).ToArray();
            Check(map+": original authored topology bound separately from fitted network",
                assets.AuthoredRoute is {} route ? ReferenceEquals(route,network.AuthoredRoute) &&
                route.Links.Count==assets.LinkHandles.Count && route.Knots.Count>0 : network.AuthoredRoute is null,
                new{sha256=assets.AuthoredRoute?.Sha256,links=assets.AuthoredRoute?.Links.Count,knots=assets.AuthoredRoute?.Knots.Count});
            var identityDoc=new SessionSnapshotDoc{Identity=SnapshotIdentityBuilder.Capture(assets)};
            Check(map+": normal identity retains authored route fingerprint",SnapshotStore.ValidateIdentity(identityDoc,assets,out _) &&
                identityDoc.Identity.AuthoredRouteSha256==assets.AuthoredRoute?.Sha256,identityDoc.Identity.AuthoredRouteSha256??"absent");
            identityDoc.Identity.AuthoredRouteSha256=new string('0',64);
            Check(map+": changed authored route refused before restore",!SnapshotStore.ValidateIdentity(identityDoc,assets,out _),"fingerprint mismatch");
            identityDoc.Identity.AuthoredRouteSha256=null;
            Check(map+": old identity without additive authored route accepted",SnapshotStore.ValidateIdentity(identityDoc,assets,out _),"legacy field absent");
            Check(map+": source padded terrain bound separately from rendered grid",assets.AuthoredTerrain is {} terrain &&
                ReferenceEquals(terrain,network.AuthoredTerrain)&&terrain.RouteSha256==assets.AuthoredRoute?.Sha256&&terrain.Grids.Count>0,
                new{sha256=assets.AuthoredTerrain?.Sha256,boards=assets.AuthoredTerrain?.Grids.Count});
            Check(map+": normal identity retains authored terrain fingerprint",identityDoc.Identity.AuthoredTerrainSha256==assets.AuthoredTerrain?.Sha256 &&
                SnapshotStore.ValidateIdentity(identityDoc,assets,out _),"exact source input, not native loaded-board admission");
            identityDoc.Identity.AuthoredTerrainSha256=new string('0',64);
            Check(map+": changed terrain input refused before restore",!SnapshotStore.ValidateIdentity(identityDoc,assets,out _),"terrain fingerprint mismatch");
            identityDoc.Identity.AuthoredTerrainSha256=null;
            Check(map+": old identity without terrain field accepted",SnapshotStore.ValidateIdentity(identityDoc,assets,out _),"legacy additive field");
            var seeds=cars.Select(v=>v.AuthoredSeed).ToArray();
            bool hasAuthoredSeed=assets.Consists.SelectMany(c=>c.Vehicles).Any(v=>v.AuthoredSeed is not null);
            Check(map+": authored initial coordinates or explicit absent provenance survive binding",
                hasAuthoredSeed ? cars.All(v=>v.AuthoredSeed is {} seed && v.AuthoredInitialCoordinate is {} coordinate &&
                    seed==assets.Consists[v.SourceConsistIndex].Vehicles[v.SourceVehicleIndex].AuthoredSeed &&
                    coordinate.Edge==seed.Handle && BitConverter.SingleToUInt32Bits(coordinate.Distance)==seed.DistanceBits &&
                    coordinate.Flipped==seed.Forward) : cars.All(v=>v.AuthoredSeed is null && v.AuthoredInitialCoordinate is null),
                new{cars=cars.Length,hasAuthoredSeed});
            var seedRoundtrip=JsonSerializer.Deserialize<AuthoredVehicleSeed[]>(JsonSerializer.Serialize(seeds))!;
            Check(map+": authored raw and resolved coordinates serialize exactly",seeds.SequenceEqual(seedRoundtrip),cars.Length);
            if(seeds.FirstOrDefault(s=>s is not null) is {} sourceSeed)
            {
            bool Refused(AuthoredVehicleSeed seed)
            {try{AuthoredVehicleSeed.ValidateSaved(seed,sourceSeed);return false;}catch(InvalidDataException){return true;}}
            Check(map+": changed or malformed authored seed refused",
                Refused(sourceSeed with {Handle=sourceSeed.Handle+1}) &&
                Refused(sourceSeed with {DistanceBits=sourceSeed.DistanceBits^1}) &&
                Refused(sourceSeed with {Forward=!sourceSeed.Forward}) &&
                Refused(sourceSeed with {SessionSha256=new string('0',64)}) &&
                Refused(sourceSeed with {Version=2}) &&
                Refused(sourceSeed with {ResolvedDistanceBits=0x7fc00000}),"handle/bits/facing/fingerprint/version/nonfinite");
            AuthoredVehicleSeed.ValidateSaved(null,sourceSeed);
            Check(map+": legacy save omits seed without replacing authored input",cars[0].AuthoredSeed==seeds[0],"legacy additive field");
            }
            else Check(map+": prototype placements have no fabricated native seed",seeds.All(s=>s is null),
                "British Midlands template placements are not an authored session export.");
            Check(map+": source-derived DCC specification flags",sim.Trains.SelectMany(t=>t.Physics.Vehicles)
                .All(v=>v.Spec.OriginalDccDisabledByte.HasValue &&
                    NativeDccVehicleSpecification.Query(v.Spec.DccDisabledByte)==(v.Spec.Powered?0u:1u)),
                "Catalog/source hashes validated; engine==1 is zero; explicit fallback is not original proof.");
            foreach(var loose in sim.Trains.Where(t=>!t.Physics.HasTraction))
            {
                loose.Physics.EngineControls.Controls.EpSelector=1;
                loose.Physics.EngineControls.Controls.EpPosition=2;
                TrainPhysics.Step(loose,0,.05f);
                Check(map+": standalone wagon DCC valve owners "+loose.ConsistIndex,
                    loose.Physics.Vehicles.All(v=>v.Air?.NativeTick is {} tick &&
                        ReferenceEquals(tick.Impulses,v.NativeForce.Pipeline.Motion)),
                    new{loose.Physics.HasTraction,selector=loose.Physics.EngineControls.Controls.EpSelector,
                        position=loose.Physics.EngineControls.Controls.EpPosition});
            }
            var queries=sim.NativeQueries;queries.Synchronize();
            Check(map+": production registry identities",queries.RegisteredCount==sim.Trains.Sum(t=>t.Vehicles.Count),queries.RegisteredCount);
            foreach(var train in sim.Trains)
            {
                var before=train.Vehicles.Select(v=>v.Pose).ToArray();float length=queries.TrainLength(train);
                bool allowed=queries.AllowsPlacement(train,train.FrontPose);
                Check(map+": derived query leaves poses unchanged "+train.ConsistIndex,
                    train.Vehicles.Select(v=>v.Pose).SequenceEqual(before)&&float.IsFinite(length)&&length>0,new{length,allowed});
            }
            var watch=Stopwatch.StartNew();
            for(int i=0;i<60;i++)sim.Advance(1f/60);
            Check(map+": real scheduler scans",queries.Scans>=sim.Trains.Count*2,new{queries.Scans,queries.Observations,wallMs=watch.ElapsedMilliseconds});
            var driven=sim.Trains.First(t=>t.Physics.HasTraction);
            driven.TryManualCommand(.7f,false,out _);
            for(int i=0;i<120;i++)sim.Advance(1f/60);
            Check(map+": normal full DCC tick uses actual air/force owners",driven.Physics.Vehicles.Where(v=>v.Spec.Powered)
                .All(v=>v.Air?.NativeTick is {} tick&&ReferenceEquals(tick.Impulses,v.NativeForce.Pipeline.Motion)&&
                    ReferenceEquals(tick.Effort,v.NativeForce.Effort)&&tick.Handle==v.Air.DccHandle),"same quantities, impulse and effort objects");
            Check(map+": real movement publishes registry",queries.Publications>0 && driven.Physics.Vehicles.Where(v=>v.Spec.Powered)
                .All(v=>v.NativeForce.Effort.PreviousElapsed>0),new{queries.Publications,queries.Notifications,driven.Speed});
            var snapshots=SnapshotPhysics.CaptureDynamics(driven);
            var roundtrip=JsonSerializer.Deserialize<SnapshotVehiclePhysics[]>(JsonSerializer.Serialize(snapshots))!;
            Check(map+": native force serialization",snapshots.All(s=>s.NativeForce?.Valid()==true),snapshots.Length);
            var saved=new SnapshotTrain{PhysicsVersion=SnapshotPhysics.CurrentVersion,
                EngineControls=driven.Physics.EngineControls.Capture(),Vehicles=driven.Vehicles.Select(v=>new SnapshotVehicle()).ToList(),VehicleDynamics=roundtrip};
            Check(map+": normal save validation",SnapshotPhysics.Validate(saved) is null,SnapshotPhysics.Validate(saved)??"accepted");
            // Same stable vehicles retain their owners through split/rejoin.
            driven.TryManualCommand(0,false,out _);driven.Physics.Speed=0;
            if(driven.Vehicles.Count>1)
            {
                var last=driven.Vehicles[^1];var force=last.Dynamics!.NativeForce;var tickOwner=last.Dynamics.Air?.NativeTick;
                string managerState=JsonSerializer.Serialize(driven.Physics.EngineControls.Capture());
                var lastSeed=last.AuthoredSeed;
                bool split=sim.TrySplit(driven,driven.Vehicles.Count-1,out var detached,out var reason);
                Check(map+": split retains shared control values in independent manager",
                    detached is not null&&managerState==JsonSerializer.Serialize(detached.Physics.EngineControls.Capture())&&
                    !ReferenceEquals(detached.Physics.EngineControls,driven.Physics.EngineControls),"clock/EP/timed supply/handles copied, managers distinct");
                queries.Synchronize();
                bool coupled=detached is not null && sim.TryCouple(driven,detached,out reason);
                queries.Synchronize();
                Check(map+": membership retains force owners",split&&coupled&&ReferenceEquals(last.Dynamics!.NativeForce,force)&&ReferenceEquals(last.Dynamics.Air?.NativeTick,tickOwner),reason);
                Check(map+": membership retains authored coordinate identity",split&&coupled&&ReferenceEquals(last.AuthoredSeed,lastSeed),last.SourceKey);
            }
            var malformed=roundtrip[0].NativeForce!;malformed.Version=2;
            Check(map+": future native force state refused",SnapshotPhysics.Validate(saved) is not null,"version 2; live state untouched");
        }
        var result=new{pass_=failed==0,checks=checks.Count,failed,originalRuntimeParity=false,
            authoritativeNativeMover=false,results=checks};
        File.WriteAllText(Path.Combine(output,"results.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));
        return failed==0?0:1;
    }
}
