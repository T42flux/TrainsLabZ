using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Normal-session diagnostic for the reported coupled geometry and audible
/// parameter regressions. Records actual owners/voices, not a parity claim.</summary>
public static class GameplayRegressionCheck
{
    public static int Run(string assetsDir, string output, string? mapId)
    {
        Directory.CreateDirectory(output);
        var results = new List<object>(); int failures = 0;
        void Check(string name, bool pass, object detail)
        { results.Add(new { name, pass, detail }); if (!pass) failures++; Console.WriteLine($"regression: {name}: {pass}"); }
        string map = mapId ?? "outback-australia";
        var assets = AssetLoader.Load(assetsDir, map);
        var network = TrackNetwork.CreateSimNetwork(assets, true);
        var world = TrainSim.Build(network, ConsistLayout.Resolve(assets.Consists, assets.Meshes));
        using var ids = JsonDocument.Parse(File.ReadAllText(Path.Combine(assetsDir,"maps",map,"native_session_ids.json")));
        world.BindIdentityPool(new NativeObjectIdentityAllocator(ids.RootElement.GetProperty("sessionCeiling").GetUInt32()+1));
        var tables = new TurntableNetwork(TurntableRecord.LoadFromMap(assets)); tables.Attach(network);
        using var engine = new AudioEngine(assetsDir);
        using var session = NativeNormalSession.Start(new()
        {
            World=world, Assets=assets, Host=new()
            {
                Paused=()=>false, Audio=new()
                {
                    Engine=engine, ResolveHorn=_=>null,
                    CarPosition=car=>network.PositionAt(car.Pose),
                    ClearHornPulse=train=>train.Physics.EngineControls.Graph.State.Pulse=0,
                },
            },
        });
        var active = world.Trains.Where(t=>t.Vehicles.Count>1 && t.Vehicles.Any(v=>v.Spec.Engine is {FuelMassKg:>0}))
            .OrderByDescending(t=>t.Vehicles.Count).First();
        var car = active.Vehicles[0];
        var audio = session.Audio!;
        audio.PlaySlack(car,0);
        var slack = engine.ReadVoice(audio.LastSlackVoiceTag(active)??"");
        Check("coupler native level setter changes gain, not sample speed",slack is {} s && MathF.Abs(s.Pitch-1)<1e-5f && MathF.Abs(s.Gain-.3f)<1e-5f,new { gain=slack?.Gain,pitch=slack?.Pitch });
        string firstSlack=audio.LastSlackVoiceTag(active)??"";
        audio.PlaySlack(car,1);
        string secondSlack=audio.LastSlackVoiceTag(active)??"";
        Check("a neighbouring slack event preserves the admitted impact tail",
            firstSlack!=secondSlack && engine.IsPlaying(firstSlack) && engine.IsPlaying(secondSlack),
            new{firstSlack,secondSlack});
        engine.StopAll();
        var manager=active.Physics.EngineControls.Graph.State;
        manager.TrackAudioBucket=0;manager.TrackAudioRotation=0;
        var jointClips=new List<string>();
        for(int i=1;i<=4;i++)
        {
            audio.ConsumeTrackRequest(active,new(car.NativeIdentity,i%4,i*5,8f));
            jointClips.Add(audio.JointClipId);
        }
        Check("ordinary joints use all four original variants without junction substitution",
            jointClips.SequenceEqual(new[]{"fx_wheel_clang1","fx_wheel_clang2","fx_wheel_clang3","fx_wheel_clang4"}),
            new{jointClips,audio.TrackJointPlays});
        int beforeFast=audio.TrackJointPlays;
        audio.ConsumeTrackRequest(active,new(car.NativeIdentity,1,5,20f));
        string trackTag="native:"+active.ConsistIndex+":track";
        Check("both clatter bands reach the backend while fast joint impacts are suppressed",
            engine.IsPlaying(trackTag+":slow") && engine.IsPlaying(trackTag+":medium") && audio.TrackJointPlays==beforeFast,
            new{slow=engine.ReadVoice(trackTag+":slow")?.Gain,medium=engine.ReadVoice(trackTag+":medium")?.Gain});

        var support = new VehicleTrackGeometry(network,new VehicleRailSupport(assets,network));
        var samples = new List<object>();
        float worstNative=0, worstRender=0; double worstConstraint=0,worstPredicted=0; int samplesCount=0;
        void Sample(int step)
        {
            for(int i=0;i<active.Vehicles.Count-1;i++)
            {
                var a=active.Vehicles[i]; var b=active.Vehicles[i+1];
                var ga=a.SourceGeometry!; var gb=b.SourceGeometry!;
                bool af=ReferenceEquals(ga.Motion.Front,gb.Motion);
                bool bf=ReferenceEquals(gb.Motion.Front,ga.Motion);
                if(!af&&!ReferenceEquals(ga.Motion.Rear,gb.Motion))continue;
                Vector3 Endpoint(TrainVehicle v, bool front, bool rendered)
                {
                    var g=v.SourceGeometry!;var c=session.Readback.CarOf(v)!;
                    if(!rendered)return NativeNormalReadback.RenderPosition(world.AuthoredGeometry!.Geometry.Point(g,front?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler).Coordinates);
                    var rail=support.Body(v.Pose,NativeVisualPlacement.NoseSign(c.Body.Orientation,network.DirectionAt(v.Pose)),v.SourceParts);
                    // Native look's local +Z points towards the rear; mesh longitudinal
                    // convention is shared with the body/bogie producer.
                    float offset=front?g.Offsets.FrontCoupler:-g.Offsets.RearCoupler;
                    return rail.Position+Vector3.TransformVector(new Vector3(0,0,offset),rail.Rotation);
                }
                float ng=(Endpoint(a,af,false)-Endpoint(b,bf,false)).Length;
                float rg=(Endpoint(a,af,true)-Endpoint(b,bf,true)).Length;
                double gap=world.AuthoredGeometry!.Geometry.MeasureContactGap(ga.Motion,gb.Motion);
                worstPredicted=Math.Max(worstPredicted,world.AuthoredGeometry.Geometry.LastPredictedContactError);
                worstConstraint=Math.Max(worstConstraint,Math.Max(-gap,gap-Math.Min(ga.Motion.SlackMeters,gb.Motion.SlackMeters)));
                worstNative=Math.Max(worstNative,ng);worstRender=Math.Max(worstRender,rg);samplesCount++;
                if(step%10==0)samples.Add(new{step,a=a.SourceKey,b=b.SourceKey,af,bf,nativeGap=ng,renderGap=rg,ga.Motion.FrontGapMeters,ga.Motion.RearGapMeters,poseA=a.Pose.ToString(),poseB=b.Pose.ToString(),bodyA=session.Readback.CarOf(a)!.NativePosition.ToString(),bodyB=session.Readback.CarOf(b)!.NativePosition.ToString(),nativeEndA=Endpoint(a,af,false).ToString(),nativeEndB=Endpoint(b,bf,false).ToString(),renderEndA=Endpoint(a,af,true).ToString(),renderEndB=Endpoint(b,bf,true).ToString(),offsetsA=ga.Offsets,offsetsB=gb.Offsets,partsA=a.SourceParts.Where(p=>p.IsBogey).Select(p=>p.Offset.ToString()).ToArray(),partsB=b.SourceParts.Where(p=>p.IsBogey).Select(p=>p.Offset.ToString()).ToArray()});
            }
        }
        session.AfterFrame(0);Sample(0);
        // Drive the actual manager controls. External-displacement forcing would
        // bypass traction and can push differently oriented cars against each other.
        active.Brake=false;active.Physics.Handbrake=false;active.Physics.StartupParkingBrake=false;
        active.Physics.TrainBrake=TrainBrakeLevel.Release;active.Physics.ThrottleNotch=8;
        Vector3 start=session.Readback.CarOf(car)!.PublishedPosition;
        for(int step=1;step<=2400;step++)
        {
            session.BeforeFrame(.05f,null);world.Advance(.05f);session.AfterFrame(.05f);
            Sample(step);
        }
        float travel=(session.Readback.CarOf(car)!.PublishedPosition-start).Length;
        Check("normal traction actually advances the coupled consist",travel>10,new{travel,active.Speed,active.Name});
        Check("visible coupled endpoints stay within contact tolerance through the route",worstRender<.5f,new{worstNative,worstRender,samplesCount,active.Name});
        Check("contact gap obeys loaded slack without longitudinal overlap",worstConstraint<.025,new{worstConstraint,worstPredicted});
        File.WriteAllText(Path.Combine(output,"geometry-trace.json"),JsonSerializer.Serialize(samples,new JsonSerializerOptions{WriteIndented=true}));
        File.WriteAllText(Path.Combine(output,"results.json"),JsonSerializer.Serialize(new{map,checks=results,failed=failures,worstNative,worstRender,worstConstraint},new JsonSerializerOptions{WriteIndented=true}));
        return failures==0?0:1;
    }
}
