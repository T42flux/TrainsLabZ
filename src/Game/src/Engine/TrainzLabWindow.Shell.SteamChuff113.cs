using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Audio.OpenAL;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Acceptance only. Natural8s is separate from subsequent declared native
    // SetVelocity inputs. Normal60Hz cadence, Scene and OpenAL remain owners;
    // this scenario never writes animation phase or advances a clock itself.
    private void BuildSteamChuff113Scenario()
    {
        string folder=_options.StateDir??throw new InvalidDataException("Steam113 requires isolated --state-dir.");
        TrainVehicle? car=null;Train? train=null;NativeVehicleAnimationModel? model=null;
        var rows=new List<object>();var samples=new List<object>();var natural=new List<object>();
        long firstFrame=0,lastFrame=-1;int firstPistons=0,firstLoops=0;double began=0,naturalTravel=0;
        bool pulse=false,loop=false,idle=false;float maxCrank=0,maxComposition=0,maxSpeedError=0;
        var gains=new List<float>();var existingTags=new HashSet<string>(StringComparer.Ordinal);
        string rowName="";float requested=0;bool hot=false;int direction=1;
        string Sha(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        long Frame()=>_nativeSession?.NativeWorld.CompletedFrames??0;
        void Guard()
        {
            if(_shellState==ShellStateKind.Error||_shellMessage.StartsWith("Load refused:",StringComparison.Ordinal))
                throw new InvalidDataException("Steam113 load failed: "+_shellMessage);
            if(_nativeSession is {Suspended:true} failed)throw new InvalidDataException("Steam113 native refusal: "+failed.SuspensionReason);
            if(car is not null&&(!ReferenceEquals(_nativeSession?.World,_sim)||NativeAudioOwner is null))
                throw new InvalidDataException("Steam113 lost its actual native world/audio owner.");
        }
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=4800)=>
            _shellSteps.Enqueue(new(){Name=name,Run=()=>{Guard();run?.Invoke();},Done=()=>{Guard();return done?.Invoke()??true;},MaxFrames=max});
        void Check(string name,bool ok,object? detail=null)=>RecordShellCheck("steam113 "+name,ok,detail is null?null:JsonSerializer.Serialize(detail));
        void Write(string state)=>File.WriteAllText(Path.Combine(folder,"steam-chuff113.json"),JsonSerializer.Serialize(new
        {
            schema="steam-chuff113-production-window/1",state,assemblySha256=Sha(typeof(TrainzLabWindow).Assembly.Location),
            nativeFrame=Frame(),natural,rows,samples,
            qualification="Ordinary original BigBoy Window/Scene/OpenAL. First8s uses natural DCC only; later speed bands are explicit real Train.SetVelocity56abe4/member51f2c0/physics89a4a0 stimuli and real regulator/reverser setters. Normal60Hz committed frames and actual OpenAL wall time; no supplied phase, clock advance, mocked seam or altered waveform. Scene pin uses real ConsistDraw.Model including BoneMatrix and physical bogie mount. Not original-device audible/raster or natural high-speed route-completion parity."
        },new JsonSerializerOptions{WriteIndented=true}));
        float MatrixError(Matrix4 a,Matrix4 b)=>MathF.Max(MathF.Max((a.Row0-b.Row0).Length,(a.Row1-b.Row1).Length),MathF.Max((a.Row2-b.Row2).Length,(a.Row3-b.Row3).Length));
        List<object> SceneCranks()
        {
            _scene!.PollVehicleAnimationResources(); // real draw consumer; no clock write
            var result=new List<object>();var group=_scene.Consists[car!.SourceConsistIndex];int start=group.VehiclePartStarts[car.SourceVehicleIndex];
            foreach(var bogie in model!.Bogies.Values)
            foreach(string side in new[]{"01","02"})
            {
                var resource=bogie.Resource??throw new InvalidDataException("Steam113 actual bogie KIN absent.");
                string rodName="b.r.oneKpf04_"+side;
                int wi=resource.Bones.Select((b,i)=>(b,i)).Single(x=>x.b.Name=="b.r.wheel05").i;
                int ri=resource.Bones.Select((b,i)=>(b,i)).Single(x=>x.b.Name==rodName).i;
                var w0=resource.Frame(0,wi);var r0=resource.Frame(0,ri);
                Vector3 nativePin=NativeKinMath.Rotate(new(-w0.Rotation.X,-w0.Rotation.Y,-w0.Rotation.Z,w0.Rotation.W),r0.Translation-w0.Translation);
                Vector3 localPin=new(nativePin.X,nativePin.Z,-nativePin.Y); // source XYZ -> actual exported GL vertex basis
                var wp=model.Definition.Parts.First(p=>p.BogieOrdinal==bogie.Definition.Ordinal&&p.Parent=="b.r.wheel05");
                var rp=model.Definition.Parts.First(p=>p.BogieOrdinal==bogie.Definition.Ordinal&&p.Parent==rodName);
                var wheel=group.Parts[start+wp.Ordinal];var rod=group.Parts[start+rp.Ordinal];
                Matrix4 wheelMount=_scene.SteamChuff113PhysicalBogieMount(car.SourceConsistIndex,car.SourceVehicleIndex,wp.Ordinal);
                Matrix4 rodMount=_scene.SteamChuff113PhysicalBogieMount(car.SourceConsistIndex,car.SourceVehicleIndex,rp.Ordinal);
                float composition=MathF.Max(MatrixError(wheel.Model,wheel.BoneMatrix*wheelMount),MatrixError(rod.Model,rod.BoneMatrix*rodMount));
                composition=MathF.Max(composition,MatrixError(wheelMount,rodMount));
                if(wheel.SourceInstanceModels is not null||rod.SourceInstanceModels is not null||wheel.Hidden||rod.Hidden||!wheel.Mesh.IsGpuResident||!rod.Mesh.IsGpuResident)
                    throw new InvalidDataException("Steam113 crank does not own its ordinary uploaded rigid draw occurrence.");
                foreach(var p in new[]{wp,rp})
                {
                    var binding=car.SourceParts[p.Ordinal].BoneBinding??throw new InvalidDataException("Steam113 original GEOM.parent binding absent.");
                    if(binding.Parent!=p.Parent||car.SourceParts[p.Ordinal].BoneMatrix!=binding.RenderRestMatrix)
                        throw new InvalidDataException("Steam113 frame0/rest binding changed. Rigid CHNK vertices require no inverse-bind substitution.");
                }
                float error=(Vector3.TransformPosition(localPin,wheel.Model)-rod.Model.ExtractTranslation()).Length;
                maxCrank=MathF.Max(maxCrank,error);maxComposition=MathF.Max(maxComposition,composition);
                result.Add(new{bogie=bogie.Definition.Ordinal,side,phase=bogie.Animation!.Phase,error,composition,
                    sourceKin=resource.Sha256,wheelPart=wp.Ordinal,rodPart=rp.Ordinal,wheel=wheel.Model.ToString(),rod=rod.Model.ToString(),
                    wheelBone=wheel.BoneMatrix.ToString(),rodBone=rod.BoneMatrix.ToString(),physicalMount=wheelMount.ToString(),
                    sourceRestWheel=car.SourceParts[wp.Ordinal].BoneBinding!.RenderRestMatrix.ToString(),sourceRestRod=car.SourceParts[rp.Ordinal].BoneBinding!.RenderRestMatrix.ToString()});
            }
            return result;
        }
        void Observe(bool record)
        {
            long frame=Frame();if(frame==lastFrame)return;lastFrame=frame;
            var cranks=SceneCranks();string prefix="native:"+car!.SourceKey+":";
            var voices=_audio!.LiveVoices().Where(v=>v.Tag?.StartsWith(prefix,StringComparison.Ordinal)==true).ToArray();
            foreach(var v in voices.Where(v=>v.IsPlaying&&v.Gain>0))
            {
                if(v.Tag!.Contains(":piston:",StringComparison.Ordinal)&&!existingTags.Contains(v.Tag)){pulse=true;gains.Add(v.Gain);}
                if(v.Tag.Contains(":steam:",StringComparison.Ordinal)&&v.Looping)loop=true;
                if(v.Tag.Contains(":smoke:",StringComparison.Ordinal)&&v.Looping)idle=true;
            }
            maxSpeedError=MathF.Max(maxSpeedError,MathF.Abs(MathF.Abs(car.SourceGeometry!.Speed)-MathF.Abs(requested)));
            if(record)samples.Add(new{rowName,frame,requestedMetresPerSecond=requested,actualLocalMetresPerSecond=car.SourceGeometry.Speed,
                managerMode=train!.Physics.EngineControls.Graph.State.Mode,regulator=_sim!.SteamControl(car)!.Thermal.Regulator[4],
                soundState=_sim.SteamSound(car).State,steamKey=_sim.SteamSound(car).SteamKey,voices,cranks});
        }
        void SetControlled(float kmh,int sign,bool load)
        {
            requested=sign*kmh/3.6f;hot=load;direction=sign;
            _sim!.SetOriginalPortalVelocity83(train!.NativeIdentity,requested);
            if(_sim.SetNativeEngineSetting(car!,"regulator",load ? .7f : 0)!=NativeEngineQueryStatus.Success||
                _sim.SetNativeEngineSetting(car!,"reverser",sign*.87f)!=NativeEngineQueryStatus.Success)
                throw new InvalidDataException("Steam113 actual Cab setter refused its regulator/reverser.");
        }
        void BeginControlled(float kmh,int sign,bool load,string label)
        {
            rowName=label;firstFrame=Frame();lastFrame=-1;began=_shellWall.Elapsed.TotalSeconds;
            firstPistons=_sim!.SteamSound(car!).Created.Count(c=>c.Kind=="piston");firstLoops=_sim.SteamSound(car!).Created.Count(c=>c.Kind=="steam");
            pulse=loop=idle=false;maxCrank=maxComposition=maxSpeedError=0;gains.Clear();existingTags.Clear();
            foreach(var v in _audio!.LiveVoices())if(v.Tag is {} tag)existingTags.Add(tag);
            SetControlled(kmh,sign,load);
        }
        Step("load original BigBoy profile113",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait actual BigBoy Window and uploaded model113",done:()=>
        {
            if(_shellState!=ShellStateKind.Driver||_sim is null)return false;
            var found=_sim.Trains.SelectMany(t=>t.Vehicles).SingleOrDefault(c=>c.Spec.Traincar=="523:10070");
            return found is not null&&_sim.VehicleAnimation(found) is{Ready:true}&&NativeAudioOwner is not null;
        },max:9600);
        Step("natural DCC baseline8s113",()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;ShellFocusChanged(true);
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(c=>c.Spec.Traincar=="523:10070");train=_sim.Trains.Single(t=>t.Vehicles.Contains(car));model=_sim.VehicleAnimation(car)!;
            SelectActiveTrain(_sim.Trains.IndexOf(train),car.SourceKey);SelectDriverCamera("Chase view");ResetDriverChase();
            firstFrame=Frame();firstPistons=_sim.SteamSound(car).Created.Count(c=>c.Kind=="piston");naturalTravel=car.SourceGeometry!.State.TotalRequestedDistance;
            began=_shellWall.Elapsed.TotalSeconds;requested=0;rowName="natural8s";lastFrame=-1;SetDriverDcc(.7f);Write("natural-running");
        },()=>
        {
            Observe((Frame()-firstFrame)%15==0);
            if(natural.Count==0||_shellWall.Elapsed.TotalSeconds-began>natural.Count*.5)natural.Add(new{seconds=_shellWall.Elapsed.TotalSeconds-began,frame=Frame(),car!.SourceGeometry!.Speed,updates=model!.Updates});
            return _shellWall.Elapsed.TotalSeconds-began>=8;
        });
        Step("verify natural baseline and configure real controlled setter113",()=>
        {
            Check("natural normal-clock movement without supplied velocity",Frame()-firstFrame>=60&&Math.Abs(car!.SourceGeometry!.State.TotalRequestedDistance-naturalTravel)>.1);
            Check("natural source piston beats and actual nonzero OpenAL pulse",_sim!.SteamSound(car!).Created.Count(c=>c.Kind=="piston")-firstPistons>=3&&pulse);
            Check("production missing-medium repair is actually installed",NativeAudioOwner!.Seam.RepairMissingSteamMediumFallback);
            train!.Physics.Handbrake=false;train.Physics.StartupParkingBrake=false;train.Physics.TrainBrake=TrainBrakeLevel.Release;train.Physics.IndependentBrake=0;train.Brake=false;
            train.RestoreNativeControl(NativeTrainControl.Manual,null);_sim.NativeDriverMode=1;train.Physics.EngineControls.Graph.State.Mode=2;_sim.SteamControl(car!)!.Automatic=true;
            SetDriverDcc(0);Write("natural-complete-controlled-pending");
        });
        foreach(int sign in new[]{1,-1})
        foreach(bool load in new[]{true,false})
        {
            // Actual5km/h travel exercises the original <10km/h loop-to-piston
            // hysteresis before each ascending matrix; no owner/phase reset.
            Step("real low-speed hysteresis precondition113 "+sign+"/"+load,()=>BeginControlled(5,sign,load,"hysteresis-precondition"),()=>
            {SetControlled(5,sign,load);Observe(false);return Frame()-firstFrame>=60;});
            foreach(float kmh in new[]{0f,10f,16f,25f,31f,60f,108f})
            {
                string label=kmh+"kmh/"+sign+"/"+(load?"hot":"coast");
                Step("real native velocity and production source owners113 "+label,()=>BeginControlled(kmh,sign,load,label),()=>
                {
                    Observe((Frame()-firstFrame)%6==0);
                    if(Frame()-firstFrame>=96)return true;
                    SetControlled(kmh,sign,load);return false;
                });
                Step("verify Scene pins and actual OpenAL113 "+label,()=>
                {
                    var owner=_sim!.SteamSound(car!);int pistons=owner.Created.Count(c=>c.Kind=="piston")-firstPistons;
                    Check("normal fixed frames committed "+label,Frame()-firstFrame>=96&&model!.Ready&&model.Updates>0);
                    Check("actual source Cab physical model2 owns demand "+label,train!.Physics.EngineControls.Graph.State.Mode==2);
                    Check("controlled setter reaches measured physical band "+label,maxSpeedError<.4f,new{maxSpeedError,requested});
                    //37-frame source linear-position/slerp interpolation has a
                    // <1mm chord/arc residual; world float placement adds ULPs.
                    Check("real rendered crank pins and rigid rest/mount composition "+label,maxCrank<.004f&&maxComposition<.004f,new{maxCrank,maxComposition});
                    if(kmh==0)Check("actual stationary source hiss remains playing "+label,idle);
                    else if(kmh<=25)
                    {
                        Check("repeated real source strokes survive medium band "+label,pistons>=2&&pulse,new{pistons,pulse,owner.MissingMediumAliasRepairs});
                        float expected=load?1f:.35f;
                        Check("actual OpenAL hot/coast source gain "+label,gains.Count>0&&gains.All(g=>MathF.Abs(g-expected)<.001f),new{expected,gains});
                    }
                    else Check("actual continuous high-speed authored loop plays "+label,owner.SteamKey=="eng_pb15_steam_loop"&&loop,new{owner.SteamKey,loop});
                    rows.Add(new{label,requestedMetresPerSecond=requested,actualCommittedFrames=Frame()-firstFrame,seconds=_shellWall.Elapsed.TotalSeconds-began,
                        pistons,loops=owner.Created.Count(c=>c.Kind=="steam")-firstLoops,pulse,loop,idle,gains=gains.ToArray(),maxCrank,maxComposition,maxSpeedError,owner.MissingMediumAliasRepairs});
                    Write("controlled-row-complete");
                });
            }
        }
        Step("leave stopped ordinary controls and capture completed113 receipt",()=>
        {
            _sim!.SetOriginalPortalVelocity83(train!.NativeIdentity,0);_sim.SetNativeEngineSetting(car!,"regulator",0);
            _sim.SteamSound(car!).ReleaseLoop(NativeAudioOwner!.Seam,car!);_sim.NativeDriverMode=0;train.Physics.EngineControls.Graph.State.Mode=1;SetDriverDcc(0);
            PauseShell("steam113 controlled acceptance complete");Check("all controlled source cases recorded",rows.Count==28,rows.Count);Write("complete");
        });
    }
}

public sealed partial class Scene
{
    // Read-only diagnostic access to the exact physical mount already produced
    // by PublishNativeActor. It adds no geometry, inverse bind or publication.
    internal Matrix4 SteamChuff113PhysicalBogieMount(int consist,int vehicle,int part)
        =>_nativeActorGeometry83.TryGetValue((consist,vehicle),out var actual)&&
          (uint)part<(uint)actual.Bogies.Length?actual.Bogies[part]:
          throw new InvalidDataException("Steam113 actual native Scene bogie mount is absent.");
}
