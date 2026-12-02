using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private Scene? _engineSmokeScene;
    private EngineSmokeSystem? _engineSmokeSystem;
    private EngineSmokeCatalog? _engineSmokeCatalog98;
    private TrainSim? _engineSmokeWorld83;
    private double _engineSmokeLastClock;
    private readonly List<EngineSmokeActor> _engineSmokeActors927=new();
    private readonly Dictionary<TrainVehicle,Train> _engineSmokeTrainOf927=new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<TrainVehicle,NativeProductionWorld.Manager> _engineSmokeManagerOf93=new(ReferenceEqualityComparer.Instance);
    private void ResetEngineSmokeOwners93()
    {
        _engineSmokeActors927.Clear();_engineSmokeTrainOf927.Clear();_engineSmokeManagerOf93.Clear();
        _engineSmokeSystem?.Clear();_engineSmokeSystem=null;_engineSmokeCatalog98=null;
#if TRAINZLAB_SURVEYOR_90S1
        ResetImportedDriverSmoke98();
#endif
        _engineSmokeScene=null;_engineSmokeWorld83=null;_engineSmokeLastClock=0;
    }
    /// <summary>Call once after this update's actual actor publication. The
    /// renderer receives immutable value rows, not simulation-owned particles.</summary>
    private void UpdateEngineSmoke()
    {
        if(_scene is null||_renderer is null||_sim is null)return;
        if(ReferenceEquals(_scene,_engineSmokeScene)&&ReferenceEquals(_sim,_engineSmokeWorld83)&&_clock<=_engineSmokeLastClock)return;
#if TRAINZLAB_SURVEYOR_90S1
        bool sceneryChanged = !ReferenceEquals(_scene,_engineSmokeScene) || !ReferenceEquals(_sim,_engineSmokeWorld83);
#endif
        if(!ReferenceEquals(_scene,_engineSmokeScene))
        {
            _engineSmokeScene=_scene;_engineSmokeLastClock=_clock;
            _engineSmokeCatalog98 = new EngineSmokeCatalog(_options.AssetsDir);
            _engineSmokeSystem = new EngineSmokeSystem(_engineSmokeCatalog98);
        }
        if(!ReferenceEquals(_sim,_engineSmokeWorld83))
        {
            _engineSmokeWorld83=_sim;_engineSmokeSystem!.Clear();_engineSmokeLastClock=_clock;
        }
        float dt=(float)Math.Max(0,_clock-_engineSmokeLastClock);_engineSmokeLastClock=_clock;
#if TRAINZLAB_SURVEYOR_90S1
        if (sceneryChanged)
        {
            ResetImportedDriverSmoke98();
            BindImportedDriverSmoke98(_scene, _renderer, _engineSmokeCatalog98!);
        }
#endif
        // fix7: no per-frame list, LINQ chains or train search per car (it scanned every train's vehicle list
        // for every car, every frame). Preserve roster order and reusable
        // dictionaries, but native demand follows CURRENT Train/clone membership.
        var actors=_engineSmokeActors927;actors.Clear();
        var trainOf=_engineSmokeTrainOf927;trainOf.Clear();
        var managerOf=_engineSmokeManagerOf93;managerOf.Clear();
        if(_sim.NativeWorld is{} nativeWorld93)
            foreach(var manager in nativeWorld93.Managers)foreach(var member in manager.Members)managerOf.TryAdd(member,manager);
        else foreach(var t in _sim.Trains)if(!t.Consumed)foreach(var v in t.Vehicles)trainOf.TryAdd(v,t);
        var roster=_sim.NativeWorld?.MovementWorldOrder??_sim.Trains.SelectMany(t=>t.Vehicles).ToArray();
        foreach(var car in roster)
        {
            if (!_engineSmokeCatalog98!.Vehicles.TryGetValue(car.Spec.Traincar, out var emitters) || emitters.Count == 0)
                continue;
            if((uint)car.SourceConsistIndex>=(uint)_scene.Consists.Count)continue;
            var group=_scene.Consists[car.SourceConsistIndex];
            if(group.Hidden||(uint)car.SourceVehicleIndex>=(uint)group.VehicleCount)continue;
            int start=group.VehiclePartStarts[car.SourceVehicleIndex],count=group.VehiclePartCounts[car.SourceVehicleIndex];
            ConsistDraw? draw=null;
            for(int k=start,end=Math.Min(start+count,group.Parts.Count);k<end;k++)
            {var candidate=group.Parts[k];if(!candidate.IsBogey&&!candidate.Hidden){draw=candidate;break;}}
            if(draw is null)continue;
            if(_renderer.BeyondSmokeRange97f13(draw.Model.ExtractTranslation()))continue; // build97-fix13: unseen far exhaust
            Matrix4 body=(draw.BoneMatrix*draw.LocalModel).Inverted()*draw.Model;
            var train=trainOf.GetValueOrDefault(car);
            float demand;
            if(managerOf.TryGetValue(car,out var currentManager93))
            {
                var graph93=currentManager93.ManagerGraph;
                demand=EngineDemand93.Input(graph93.State.Mode,graph93.EngineControls.Input,
                     car.Dynamics?.Air?.DccHandle,graph93.State.Demand);
            }
            else
            {
                demand=train is null?0:Math.Clamp(MathF.Abs(train.VmDccThrottle??train.Physics.ThrottleNotch/8f),0,1);
                if(train?.Throttle==true)demand=1;
            }
            float speed=car.SourceGeometry is {} geometry&&geometry.Motion.MassKg>0
                ?(float)(geometry.Motion.MomentumKgMps/geometry.Motion.MassKg):train?.Speed??0;
            double distance=car.SourceGeometry?.State.TotalRequestedDistance??train?.Distance??0;
            actors.Add(new(car.SourceKey,car.Spec.Traincar,body,speed,demand,distance,
                EffectOverrides:_gslHost is{IsInProcess83:true}direct?direct.InProcessVehiclePfx83(car.SourceKey):null,
                NativeInputs:_sim.NativeWorld is not null ? _sim.ReadNativeSmokeInputs98(car) : null));
        }
        _engineSmokeSystem!.Advance(actors, dt, wind: _sim.WorldSettings.WindVector98);
        _renderer.SmokeTexturePath=_engineSmokeSystem.TexturePath;
        _renderer.SteamTexturePath=_engineSmokeSystem.SteamTexturePath;
        _renderer.SmokeParticles=_engineSmokeSystem.Particles;
#if TRAINZLAB_SURVEYOR_90S1
        if (dt > 0 && _importedDriverSmoke98 is { } scenery)
            scenery.Advance(dt, ScenerySoundEnvironment27.NativeDayPhase(_environment.TimeOfDayHours), _sim.WorldSettings.WindVector98);
#endif
    }
}
