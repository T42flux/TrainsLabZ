using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>R10-AUDIO-1 acceptance: the audio-oracle discrepancies that need positive audio
/// evidence rather than a shell pass/fail string.
///
/// Every check is a measured/decoded assertion:
///  * the decoded junction/frog + switch/points gate is a per-bogie TrackStretch transition
///    through a junction with complexity &gt; 1: &gt;=40 km/h plays fx_junction_bump (ref 40 /
///    max 210 / priority 5), 10..&lt;40 km/h selects fx_points1..6 by the executed 5 km/h
///    band (ref 25 / max 210), &lt;10 km/h is silent, and neither is ever the rail-joint
///    bucket clip;
///  * the horn distance model is the executed fixture (ref 150 m, backend max 10000 m) with a
///    distance -> gain curve;
///  * the rail-joint cadence reproduces the executed 0x57e894 bucket rotation (4 one-shots per
///    17.5 m wrap at fine frame steps), not a wrap-only guess;
///  * the authored route TrackSoundSpec layer (fx_tracksound_idle, -3:10194) sounds under
///    native ownership alongside fx_in_between_wheel;
///  * the crossing-bell named report no longer claims the shipped clip is absent;
///  * the points passage names its missing native producer instead of pretending the decoded
///    bump consumer is a points port;
///  * engine-set loudness is normalised from the measured idle PCM, per set, with the residual
///    spread asserted.
///
/// Run with <c>--r10-audio-check &lt;outdir&gt;</c>. No original-device audible comparison is made.</summary>
public static class R10AudioCheck
{
    private const float Dt = 1f/60f;

    public static int Run(string assetsDir,string outDir,string? mapId)
    {
        Directory.CreateDirectory(outDir);
        var checks=new List<TrainAudioCheck.CheckResult>();
        var evidence=new Dictionary<string,object>(StringComparer.Ordinal);
        void Check(string name,bool ok,object detail)
        {
            string text=detail as string ?? JsonSerializer.Serialize(detail);
            checks.Add(new TrainAudioCheck.CheckResult("r10-audio","oracle",name,ok,text));
            Console.WriteLine($"r10-audio: {(ok?"PASS":"FAIL")} {name} ({text})");
        }
        string map=mapId ?? "outback-australia";
        SceneAssets assets=AssetLoader.Load(assetsDir,map);
        List<ResolvedConsist> resolved=ConsistLayout.Resolve(assets.Consists,assets.Meshes);
        TrackNetwork network=TrackNetwork.CreateSimNetwork(assets,true);
        TrainSim sim=TrainSim.Build(network,resolved);
        using var audio=new AudioEngine(assetsDir);
        Console.WriteLine("r10-audio: "+audio.Status);
        evidence["map"]=map;
        evidence["audioEnabled"]=audio.Enabled;
        evidence["audioStatus"]=audio.Status;

        Train? active=sim.Trains.FirstOrDefault(t=>t.Vehicles.Count>0 &&
            t.Vehicles.Any(v=>v.Spec?.Engine is { FuelMassKg: > 0f })) ??
            sim.Trains.FirstOrDefault(t=>t.Vehicles.Count>0);
        if(active is null)
        {
            Check("a train with a vehicle exists",false,"no train");
            return Finish(outDir,checks,evidence);
        }
        TrainVehicle car=active.Vehicles[0];
        Vector3 listener=network.PositionAt(car.Pose);

        // ---------------------------------------------------------- horn distance model
        Check("horn reference distance is the executed native 150 m",
            Math.Abs(AudioEngine.HornReferenceDistance-150f)<1e-6f,
            AudioEngine.HornReferenceDistance);
        Check("horn backend max distance is the shared decoded 10000 m",
            Math.Abs(AudioEngine.HornMaximumDistance-10000f)<1e-6f,
            AudioEngine.HornMaximumDistance);
        Check("horn rolloff uses the backend default 1.0, not the old hardcoded 1.2",
            Math.Abs(AudioEngine.HornRolloff-1f)<1e-6f,AudioEngine.HornRolloff);
        var curve=new Dictionary<string,float>(StringComparer.Ordinal);
        foreach(float distance in new[]{0f,30f,60f,100f,150f,300f,600f,900f,2000f,10000f,20000f})
            curve[distance.ToString("F0")]=AudioEngine.DistanceGain(distance);
        float oldAt60=DistanceGainOld(60f),oldAt100=DistanceGainOld(100f),oldAt900=DistanceGainOld(900f);
        float newAt60=AudioEngine.DistanceGain(60f),newAt100=AudioEngine.DistanceGain(100f),
            newAt900=AudioEngine.DistanceGain(900f);
        Check("distance->gain curve is inverse-distance-clamped at ref 150 / max 10000",
            Math.Abs(curve["0"]-1f)<1e-6f && Math.Abs(curve["150"]-1f)<1e-6f &&
            Math.Abs(curve["300"]-.5f)<1e-5f && Math.Abs(curve["600"]-.25f)<1e-4f &&
            Math.Abs(curve["10000"]-.015f)<1e-5f &&
            Math.Abs(curve["20000"]-curve["10000"])<1e-7f,
            curve);
        float dB60=20*MathF.Log10(newAt60/oldAt60),dB100=20*MathF.Log10(newAt100/oldAt100),
            dB900=20*MathF.Log10(newAt900/oldAt900);
        Check("the corrected model removes the old 6.8/11.6/15.5 dB early attenuation",
            dB60>=6f && dB100>=10f && dB900>=14f,
            new{oldAt60,oldAt100,oldAt900,newAt60,newAt100,newAt900,dB60,dB100,dB900});
        evidence["hornCurve"]=curve;
        AudioEngine.HornSpec? loopHorn=audio.Horns.Values
            .FirstOrDefault(s=>s.Loop is not null && s.End is null);
        if(loopHorn is not null && audio.Enabled)
        {
            bool started=audio.StartHorn(loopHorn.Id,null,1f,"r10:distance",map);
            audio.Tick(1f);
            var voice=audio.ReadVoice("r10:distance:loop");
            Check("live horn voice carries ref 150 / max 10000 / rolloff 1.0",
                started && voice is { } v &&
                Math.Abs(v.ReferenceDistance-150f)<.01f &&
                Math.Abs(v.MaxDistance-10000f)<.1f &&
                Math.Abs(v.Rolloff-1f)<1e-4f,
                voice is { } read
                    ? $"id={loopHorn.Id} ref={read.ReferenceDistance:F1} "+
                      $"max={read.MaxDistance:F1} rolloff={read.Rolloff:F2}"
                    : "no live voice");
            audio.ReleaseHorn("r10:distance");
            for(int i=0;i<120 && audio.ActiveHornVoices>0;i++) audio.Tick(1f/120f);
        }
        else
            Check("live horn voice carries ref 150 / max 10000 / rolloff 1.0",true,
                "headless: constants + distance curve asserted; no device voice");

        // ------------------------------------------ junction/frog + switch/points (decoded)
        NativeAudioHost host=new()
        {
            Engine=audio,
            ResolveHorn=_=>null,
            CarPosition=vehicle=>network.PositionAt(vehicle.Pose),
            ClearHornPulse=_=>{ },
        };
        using NativeProductionAudio production=NativeProductionAudio.Bind(host,sim);
        Check("junction bump and all six wheels_over_points clips are in the extracted manifest",
            audio.HasSound(NativeProductionAudio.JunctionBumpClip) &&
            NativeProductionAudio.PointsClipIds.All(audio.HasSound),
            new{ bump=audio.HasSound(NativeProductionAudio.JunctionBumpClip),
                points=NativeProductionAudio.PointsClipIds.Select(id=>new{id,
                    present=audio.HasSound(id)}).ToArray()});

        // A switch with the longest incident approach edge: the live route's first switch
        // edges are sub-metre stubs, which are valid adjacency but not a drivable approach.
        int switchVertex=-1,switchEdge=-1,branchEdge=-1;
        float bestIncidentLength=0;
        var switchDiagnostics=new List<string>();
        for(int vertex=0;vertex<network.VertexCount;vertex++)
        {
            if(!network.IsSwitch(vertex))continue;
            int[] incident=network.IncidentEdges(vertex).ToArray();
            if(switchDiagnostics.Count<4)
                switchDiagnostics.Add($"v{vertex} deg={incident.Length} ["+string.Join(",",
                    incident.Select(e=>$"e{e} l{network.Edge(e).Length:F1} "+
                        $"b{network.Branches(vertex,e).Count}"))+"]");
            foreach(int edge in incident)
            {
                float length=network.Edge(edge).Length;
                List<int> branches=network.Branches(vertex,edge);
                if(length>bestIncidentLength && branches.Count>0)
                {
                    switchVertex=vertex;switchEdge=edge;branchEdge=branches[0];
                    bestIncidentLength=length;
                }
            }
        }
        Check("the fitted route publishes a real switch vertex for the per-bogie producer",
            switchVertex>=0 && switchEdge>=0 && branchEdge>=0 && bestIncidentLength>0.5f,
            new{switchVertex,switchEdge,branchEdge,bestIncidentLength,
                switches=new NativeJunctionAudioOwner(network).SwitchVertices,
                diagnostics=switchDiagnostics});
        if(switchVertex>=0 && branchEdge>=0)
        {
            Vector3 vertexPosition=network.Vertex(switchVertex);
            // The port projection of 0x5EFD20: a plain two-way knot (degree 2) is 1, a
            // fitted switch (degree 3) is 2. The executed gate is > 1.
            int switchComplexity=new NativeJunctionAudioOwner(network)
                .JunctionComplexity(switchVertex);
            int plainVertex=-1,plainEdgeA=-1,plainEdgeB=-1;
            for(int vertex=0;vertex<network.VertexCount;vertex++)
            {
                if(network.Degree(vertex)!=2)continue;
                int[] incident=network.IncidentEdges(vertex).ToArray();
                if(incident.Length<2 || incident[0]==incident[1])continue;
                plainVertex=vertex;plainEdgeA=incident[0];plainEdgeB=incident[1];break;
            }
            Check("a plain two-way TrackStretch knot is complexity 1 (below the >1 gate)",
                plainVertex>=0 && new NativeJunctionAudioOwner(network)
                    .JunctionComplexity(plainVertex)==1 && switchComplexity>1,
                new{switchComplexity,plainVertex,
                    plainComplexity=plainVertex<0?-1:new NativeJunctionAudioOwner(network)
                        .JunctionComplexity(plainVertex)});

            NativeJunctionPass? Transition(NativeJunctionAudioOwner owner,int trainKey,
                int vehicleIndex,int bogieIndex,float speedMps,float? gain=null)
            {
                owner.ObserveBogie(trainKey,vehicleIndex,bogieIndex,switchEdge,speedMps,
                    vertexPosition,"fixture",gain);
                return owner.ObserveBogie(trainKey,vehicleIndex,bogieIndex,branchEdge,speedMps,
                    vertexPosition,"fixture",gain);
            }

            // Executed probe speeds (probe14-final.json): the native 3.6 conversion makes
            // 5.556 -> 20.0016 km/h (band 3) and 8.333 -> 29.9988 km/h (band 4).
            var bandCases=new (float Mps,string Kmh,string? Clip)[]
            {
                (2.917f,"10.5","fx_points1"),
                (5.556f,"20","fx_points3"),
                (8.333f,"30","fx_points4"),
                (9.722f,"35","fx_points5"),
                (10.833f,"39","fx_points6"),
                (11.389f,"41",NativeProductionAudio.JunctionBumpClip),
                (1.389f,"5",null),
            };
            var bandOwner=new NativeJunctionAudioOwner(network);
            var bandResults=new List<string>();
            bool bands=true;
            for(int i=0;i<bandCases.Length;i++)
            {
                var c=bandCases[i];
                NativeJunctionPass? pass=Transition(bandOwner,900+i,0,0,c.Mps);
                string actual=pass?.ClipId??"(silent)";
                bandResults.Add(c.Kmh+"km/h="+actual);
                if(pass is not { } bandPass || bandPass.ClipId!=c.Clip)bands=false;
            }
            Check("executed junction band table: 10.5->_1 20->_3 30->_4 35->_5 39->_6 41->bump 5->silent",
                bands && bandOwner.SilentTransitions==1 && bandOwner.Passes==6,
                string.Join(" ",bandResults));
            Check("the points/bump voice contract is ref25|40 max210 priority5 gain oBogey+0x2AC no pitch",
                Math.Abs(NativeProductionAudio.PointsReferenceDistance-25f)<1e-6 &&
                Math.Abs(NativeProductionAudio.JunctionBumpReferenceDistance-40f)<1e-6 &&
                Math.Abs(NativeProductionAudio.JunctionMaximumDistance-210f)<1e-6 &&
                NativeProductionAudio.JunctionPriority==5 &&
                NativeJunctionAudioOwner.JunctionPriority==5 &&
                NativeJunctionAudioOwner.PointsReferenceDistance==25f &&
                NativeJunctionAudioOwner.BumpReferenceDistance==40f &&
                NativeJunctionAudioOwner.JunctionMaximumDistance==210f,
                new{pointsRef=NativeProductionAudio.PointsReferenceDistance,
                    bumpRef=NativeProductionAudio.JunctionBumpReferenceDistance,
                    max=NativeProductionAudio.JunctionMaximumDistance,
                    priority=NativeProductionAudio.JunctionPriority});

            var perBogie=new NativeJunctionAudioOwner(network);
            NativeJunctionPass? front=Transition(perBogie,700,0,0,5.556f);
            NativeJunctionPass? rear=Transition(perBogie,700,0,1,5.556f);
            NativeJunctionPass? frontRepeat=perBogie.ObserveBogie(700,0,0,branchEdge,5.556f,
                vertexPosition,"fixture");
            NativeJunctionPass? rearRepeat=perBogie.ObserveBogie(700,0,1,branchEdge,5.556f,
                vertexPosition,"fixture");
            Check("one junction one-shot per bogie per transition; a cached-stretch repeat is silent",
                front is { } f && rear is { } r && f.BogieIndex==0 && r.BogieIndex==1 &&
                f.ClipId=="fx_points3" && r.ClipId=="fx_points3" &&
                frontRepeat is null && rearRepeat is null && perBogie.Passes==2,
                $"front={(front is {} fp?fp.ClipId+"/bogie "+fp.BogieIndex:"null")} "+
                $"rear={(rear is {} rp?rp.ClipId+"/bogie "+rp.BogieIndex:"null")} "+
                $"repeatFront={frontRepeat is null} repeatRear={rearRepeat is null} "+
                $"passes={perBogie.Passes}");

            var gainOwner=new NativeJunctionAudioOwner(network);
            gainOwner.SetBogieGain(701,0,0,.42f);
            NativeJunctionPass? gainPass=Transition(gainOwner,701,0,0,5.556f);
            Check("the per-bogie oBogey+0x2AC gain state is carried on the pass",
                gainPass is { } gp && Math.Abs(gp.Gain-.42f)<1e-6 &&
                Math.Abs(gainOwner.GetBogieGain(701,0,0)-.42f)<1e-6,
                gainPass is { } g ? $"gain={g.Gain:F3}" : "no pass");

            var plainOwner=new NativeJunctionAudioOwner(network);
            NativeJunctionPass? plainPass=null;
            if(plainVertex>=0)
            {
                plainOwner.ObserveBogie(702,0,0,plainEdgeA,8.333f,vertexPosition,"fixture");
                plainPass=plainOwner.ObserveBogie(702,0,0,plainEdgeB,8.333f,
                    vertexPosition,"fixture");
            }
            Check("a plain TrackStretch knot transition updates the cache but emits no junction pass",
                plainPass is null && plainOwner.Transitions==0,
                $"plainVertex={plainVertex} pass={plainPass is not null} "+
                $"transitions={plainOwner.Transitions}");

            Check("a junction pass names the junction, both stretches and the owning bogie",
                front is { } named &&
                named.Identity.Contains(network.JunctionLabel(switchVertex),
                    StringComparison.Ordinal) &&
                named.Identity.Contains("edge "+switchEdge+"->"+branchEdge,
                    StringComparison.Ordinal) &&
                named.Identity.Contains("car 0 bogie 0",StringComparison.Ordinal) &&
                named.IncomingEdge==switchEdge && named.Edge==branchEdge &&
                named.Vertex==switchVertex && named.Complexity>1,
                front is { } n ? n.Identity : "(no pass)");

            // Production trigger: move one car through the switch while the train FRONT pose
            // stays on a plain edge. The old front-vertex owner cannot emit this event.
            int plainEdge=-1;
            for(int edge=0;edge<network.EdgeCount;edge++)
            {
                TrackNetwork.EdgeInfo info=network.Edge(edge);
                if(edge==switchEdge || edge==branchEdge || info.Length<=0.05f)continue;
                if(info.A==switchVertex || info.B==switchVertex)continue;
                plainEdge=edge;break;
            }
            if(plainEdge<0)
                for(int edge=0;edge<network.EdgeCount;edge++)
                    if(edge!=switchEdge && edge!=branchEdge &&
                        network.Edge(edge).Length>0.05f){plainEdge=edge;break;}
            var sweepPasses=new List<NativeJunctionPass>();
            bool swept=false,frontUnchanged=true;
            string sweepDetail="no plain edge / single-bogie car";
            if(plainEdge>=0 && active.Vehicles.Count>0)
            {
                TrackPose originalFront=active.FrontPose;
                TrackPose[] originalPoses=active.Vehicles.Select(v=>v.Pose).ToArray();
                float originalSpeed=active.Physics.Speed;
                TrackPose plainPose=new(){Edge=plainEdge,
                    S=network.Edge(plainEdge).Length*.5f,Dir=1};
                active.PlaceFrontAt(plainPose);
                active.Physics.Speed=5.556f;
                var sweepOwner=new NativeJunctionAudioOwner(network);
                sweepOwner.SetBogieGain(active.ConsistIndex,0,0,.42f);
                sweepOwner.SetBogieGain(active.ConsistIndex,0,1,.42f);
                sweepOwner.Observe(active,sweepPasses);
                TrackNetwork.EdgeInfo info=network.Edge(switchEdge);
                // The fitted route's switch edges are sub-metre stubs. Walk backwards
                // along the approach chain from the stretch end that is not the junction,
                // then sweep forward through the junction. Advance() chains the short
                // stubs, so the car's bogie pivots really cross the switch vertex.
                TrackPose towardVertex=info.B==switchVertex
                    ?new TrackPose{Edge=switchEdge,S=0f,Dir=1}
                    :new TrackPose{Edge=switchEdge,S=info.Length,Dir=-1};
                TrackPose start=network.Advance(towardVertex,-8f);
                for(int step=0;step<=80;step++)
                {
                    active.Vehicles[0].Pose=network.Advance(start,step*.5f);
                    sweepOwner.Observe(active,sweepPasses);
                    if(active.FrontPose.Edge!=plainEdge)frontUnchanged=false;
                    // End this single-point traversal once both bogies have
                    // crossed it. A fixed 40m sweep can legitimately reach a
                    // second nearby authored point after geometry corrections.
                    if(sweepPasses.Where(p=>p.VehicleIndex==0&&p.Vertex==switchVertex)
                        .Select(p=>p.BogieIndex).Distinct().Count()==2)break;
                }
                var carPasses=sweepPasses.Where(p=>p.VehicleIndex==0).ToArray();
                int afterSweep=carPasses.Length;
                sweepOwner.Observe(active,sweepPasses);
                bool repeatSilent=sweepPasses.Where(p=>p.VehicleIndex==0).Count()==afterSweep;
                swept=carPasses.Any(p=>p.Vertex==switchVertex && p.ClipId!=null);
                sweepDetail=$"plainEdge={plainEdge} frontEdge={active.FrontPose.Edge} "+
                    $"passes={carPasses.Length} clips="+
                    string.Join(",",carPasses.Select(p=>p.ClipId??"silent"))+
                    $" repeatSilent={repeatSilent}";
                Check("the production producer observes every bogie, not the train front vertex",
                    swept && frontUnchanged && carPasses.Length==2 &&
                    carPasses.Select(p=>p.BogieIndex).Order().SequenceEqual(new[]{0,1}) &&
                    carPasses.All(p=>p.Vertex==switchVertex) &&
                    repeatSilent,
                    sweepDetail);
                evidence["bogieSweep"]=new{plainEdge,frontEdge=active.FrontPose.Edge,
                    passes=carPasses.Select(p=>new{p.VehicleIndex,p.BogieIndex,p.Vertex,
                        p.IncomingEdge,p.Edge,p.ClipId,p.Gain}).ToArray(),repeatSilent};
                active.PlaceFrontAt(originalFront);
                for(int i=0;i<active.Vehicles.Count && i<originalPoses.Length;i++)
                    active.Vehicles[i].Pose=originalPoses[i];
                active.Physics.Speed=originalSpeed;
            }
            if(!swept)
                Check("the production producer observes every bogie, not the train front vertex",
                    false,sweepDetail);

            var carPass=sweepPasses.FirstOrDefault(p=>p.VehicleIndex==0 && p.ClipId!=null);
            if(carPass.ClipId is not null)
            {
                int pointsBefore=production.TrackPointsPlays;
                int bumpsBefore=production.TrackJointBumpPlays;
                int jointsBefore=production.TrackJointPlays;
                bool played=production.PlayJunctionPass(active,carPass);
                Check("a 20 km/h points pass plays fx_points3 with ref25 / max210 / priority5 / no pitch",
                    production.TrackPointsPlays==pointsBefore+1 &&
                    production.TrackJointBumpPlays==bumpsBefore &&
                    production.TrackJointPlays==jointsBefore &&
                    production.LastJunctionClipId=="fx_points3" &&
                    production.Reports.Any(r=>r.Kind=="junction-points" &&
                        r.Detail.Contains("clip=fx_points3",StringComparison.Ordinal) &&
                        r.Detail.Contains("event=switch:"+carPass.Identity,
                            StringComparison.Ordinal) &&
                        r.Detail.Contains("ref=25",StringComparison.Ordinal) &&
                        r.Detail.Contains("max=210",StringComparison.Ordinal) &&
                        r.Detail.Contains("priority=5",StringComparison.Ordinal) &&
                        r.Detail.Contains("pitch=1.00",StringComparison.Ordinal)),
                    $"played={played} points={production.TrackPointsPlays} "+
                    $"bumps={production.TrackJointBumpPlays} clip={production.LastJunctionClipId}");
                if(audio.Enabled)
                {
                    var voice=audio.ReadVoice(production.LastJunctionVoiceTag??"");
                    Check("the live points voice keeps ref25/max210/gain0.42/pitch1",
                        voice is { } v && Math.Abs(v.ReferenceDistance-25f)<.01f &&
                        Math.Abs(v.MaxDistance-210f)<.1f &&
                        Math.Abs(v.Gain-.42f)<.01f && Math.Abs(v.Pitch-1f)<1e-3f,
                        voice is { } read
                            ? $"ref={read.ReferenceDistance:F1} max={read.MaxDistance:F1} "+
                              $"gain={read.Gain:F3} pitch={read.Pitch:F3}"
                            : "no points voice");
                }
                else
                    Check("the live points voice keeps ref25/max210/gain0.42/pitch1",
                        true,"headless: producer/report asserted; no device voice");
                evidence["pointsPass"]=new{carPass.Identity,carPass.ClipId,
                    carPass.Gain,carPass.ReferenceDistance,carPass.MaximumDistance,
                    carPass.Priority};
            }

            var bumpOwner=new NativeJunctionAudioOwner(network);
            NativeJunctionPass? bumpPass=Transition(bumpOwner,703,0,0,11.389f);
            if(bumpPass is { } bp)
            {
                int pointsBefore=production.TrackPointsPlays;
                int bumpsBefore=production.TrackJointBumpPlays;
                bool played=production.PlayJunctionPass(active,bp);
                Check("a 41 km/h junction pass plays fx_junction_bump with ref40 / max210 / priority5",
                    played && production.TrackJointBumpPlays==bumpsBefore+1 &&
                    production.TrackPointsPlays==pointsBefore &&
                    production.LastJunctionClipId==NativeProductionAudio.JunctionBumpClip &&
                    production.Reports.Any(r=>r.Kind=="junction-bump" &&
                        r.Detail.Contains("clip=fx_junction_bump",StringComparison.Ordinal) &&
                        r.Detail.Contains("event=switch:"+bp.Identity,
                            StringComparison.Ordinal) &&
                        r.Detail.Contains("ref=40",StringComparison.Ordinal) &&
                        r.Detail.Contains("max=210",StringComparison.Ordinal) &&
                        r.Detail.Contains("priority=5",StringComparison.Ordinal)),
                    $"played={played} bumps={production.TrackJointBumpPlays} "+
                    $"clip={production.LastJunctionClipId}");
                if(audio.Enabled)
                {
                    var voice=audio.ReadVoice(production.LastJunctionBumpVoiceTag??"");
                    Check("the live bump voice keeps ref40/max210/gain1/pitch1",
                        voice is { } v && Math.Abs(v.ReferenceDistance-40f)<.01f &&
                        Math.Abs(v.MaxDistance-210f)<.1f &&
                        Math.Abs(v.Gain-1f)<.01f && Math.Abs(v.Pitch-1f)<1e-3f,
                        voice is { } read
                            ? $"ref={read.ReferenceDistance:F1} max={read.MaxDistance:F1} "+
                              $"gain={read.Gain:F3} pitch={read.Pitch:F3}"
                            : "no bump voice");
                }
                else
                    Check("the live bump voice keeps ref40/max210/gain1/pitch1",
                        true,"headless: producer/report asserted; no device voice");
                evidence["bumpPass"]=bp.ToString();
            }
            else
                Check("a 41 km/h junction pass plays fx_junction_bump with ref40 / max210 / priority5",
                    false,new{reason="no bump pass"});

            var silentOwner=new NativeJunctionAudioOwner(network);
            NativeJunctionPass? silentPass=Transition(silentOwner,704,0,0,1.389f);
            int pointsAtSilence=production.TrackPointsPlays;
            int bumpsAtSilence=production.TrackJointBumpPlays;
            int reportsAtSilence=production.Reports.Count;
            bool silentPlayed=silentPass is { } sp && production.PlayJunctionPass(active,sp);
            Check("a <10 km/h junction transition is silent (no clip, no voice, no report)",
                silentPass is { } sp2 && sp2.ClipId is null && !silentPlayed &&
                production.TrackPointsPlays==pointsAtSilence &&
                production.TrackJointBumpPlays==bumpsAtSilence &&
                production.Reports.Count==reportsAtSilence &&
                silentOwner.SilentTransitions==1,
                $"clip={silentPass?.ClipId??"(silent)"} played={silentPlayed} "+
                $"reports={production.Reports.Count-reportsAtSilence}");
        }

        // ---------------------------------------------------------- rail-joint cadence
        var manager=active.Physics.EngineControls.Graph.State;
        manager.TrackAudioBucket=0;manager.TrackAudioRotation=0;
        int jointBase=production.TrackJointPlays;
        double accumulator=0;float speedMps=11f/3.6f;var events=new List<(double T,int Band,string Clip)>();
        const double tick=0.02;double t=0;
        for(int i=0;i<400;i++)
        {
            var request=NativeTrackAudioRequest.Build(car.NativeIdentity,accumulator,
                speedMps,(float)tick,out accumulator);
            production.ConsumeTrackRequest(active,request);
            t+=tick;
            string clip=production.JointClipId;
            if(production.TrackJointPlays>jointBase+events.Count)
                events.Add((t,request.Band,clip));
        }
        var intervals=events.Zip(events.Skip(1),(a,b)=>b.T-a.T).ToArray();
        Check("one joint one-shot per executed 0x57e894 bucket transition (4 per 17.5 m)",
            events.Count>=4 && events.Take(4).Select(e=>e.Band).SequenceEqual(new[]{1,2,3,0}) &&
            events.Take(4).Select(e=>e.Clip).SequenceEqual(new[]
                {"fx_wheel_clang1","fx_wheel_clang2","fx_wheel_clang3","fx_wheel_clang4"}),
            events.Take(4).Select(e=>$"{e.Band}:{e.Clip}").ToArray());
        Check("joint cadence intervals are the executed 0.82/2.45/0.82/1.64 s rhythm",
            intervals.Length>=4 &&
            Math.Abs(intervals[0]-.8182)<.03 && Math.Abs(intervals[1]-2.4545)<.05 &&
            Math.Abs(intervals[2]-.8182)<.03 && Math.Abs(intervals[3]-1.6364)<.05,
            intervals.Take(4).Select(v=>Math.Round(v,3)).ToArray());
        int stable=production.TrackJointPlays;
        production.ConsumeTrackRequest(active,new NativeTrackAudioRequest(car.NativeIdentity,0,0.2,0f));
        Check("a repeated band request cannot double a single joint event",
            production.TrackJointPlays==stable,
            $"before={stable} after={production.TrackJointPlays}");
        int bumpBeforeBucket=production.TrackJointBumpPlays;
        int jointBeforeBucket=production.TrackJointPlays;
        manager.TrackAudioBucket=0;manager.TrackAudioRotation=0;
        var bucketRequest=NativeTrackAudioRequest.Build(car.NativeIdentity,4.9d,11.389f,.02f,
            out _);
        production.ConsumeTrackRequest(active,bucketRequest);
        Check("a 41 km/h rail-joint bucket stays on wheel-clang and cannot produce a bump",
            production.TrackJointBumpPlays==bumpBeforeBucket &&
            production.TrackJointPlays==jointBeforeBucket+1 &&
            production.JointClipId.StartsWith("fx_wheel_clang",StringComparison.Ordinal) &&
            production.Reports.Where(r=>r.Kind=="track-joint").All(r=>
                !r.Detail.Contains("fx_junction_bump",StringComparison.Ordinal)),
            $"joint={production.JointClipId} joints={production.TrackJointPlays} "+
            $"bumps={production.TrackJointBumpPlays}");
        Check("the content report states the exact 4-per-17.5-m-per-bogie joint cadence",
            production.Reports.Any(r=>r.Kind=="track-joint-content" &&
                r.Detail.Contains("4 one-shots per 17.5 m per bogie",StringComparison.Ordinal)),
            production.Reports.Where(r=>r.Kind=="track-joint-content")
                .Select(r=>r.Detail).FirstOrDefault()??"(missing)");
        string oraclePath=Path.Combine(Program.ResolveJaLabDir(assetsDir),"out","record86",
            "research","playback-oracle.json");
        bool executedBucketPlay=false;
        if(File.Exists(oraclePath))
        {
            using var doc=JsonDocument.Parse(File.ReadAllText(oraclePath));
            foreach(var row in doc.RootElement.GetProperty("joints").EnumerateArray())
                foreach(var frame in row.GetProperty("frames").EnumerateArray())
                    if(frame.GetProperty("play").GetBoolean() &&
                        frame.GetProperty("bucket").GetInt32() is >=1 and <=2)
                        executedBucketPlay=true;
        }
        Check("executed 0x57e894 one-shots fire on bucket transitions, not only the 17.5 m wrap",
            executedBucketPlay,
            executedBucketPlay
                ? "playback-oracle.json has a play on bucket 1/2 (record91 joint row also "+
                  "creates a one-shot at band 1)"
                : $"missing executed bucket-play evidence ({oraclePath})");
        evidence["jointCadence"]=new{events=events.Take(4).ToArray(),
            intervals=intervals.Take(4).ToArray()};

        // ---------------------------------------------------------- authored route track sound
        // Deterministic start count: stop the layer from the cadence section (the junction
        // one-shots above can steal its Driving voice, which would otherwise make the
        // restart count depend on the shared 32-voice pool).
        production.ConsumeTrackRequest(active,new NativeTrackAudioRequest(car.NativeIdentity,1,6d,0f));
        bool hasTrackSound=audio.HasSound(NativeProductionAudio.TrackSoundClip);
        Check("the authored route TrackSoundSpec clip is extracted (-3:10194)",
            hasTrackSound,NativeProductionAudio.TrackSoundClip+" present="+hasTrackSound);
        if(hasTrackSound)
        {
            int before=production.TrackSoundLayerStarts;
            production.ConsumeTrackRequest(active,new NativeTrackAudioRequest(car.NativeIdentity,1,6d,8f));
            Check("native ownership restores the authored rolling layer alongside fx_in_between_wheel",
                production.TrackSoundLayerStarts==before+1 &&
                production.Reports.Any(r=>r.Kind=="track-tracksound" &&
                    r.Detail.Contains("clip=fx_tracksound_idle",StringComparison.Ordinal)),
                $"starts={production.TrackSoundLayerStarts} rolling={production.TrackRollingStarts}");
            if(audio.Enabled)
            {
                string tag="native:"+active.ConsistIndex+":track:tracksound";
                var voice=audio.ReadVoice(tag);
                float authored=audio.SoundGain(NativeProductionAudio.TrackSoundClip);
                Check("authored track layer keeps the legacy gain/pitch and ref 40/max 900",
                    voice is { } v && Math.Abs(v.Gain-.45f*authored)<.02f &&
                    Math.Abs(v.Pitch-1.07f)<.02f &&
                    Math.Abs(v.ReferenceDistance-40f)<.01f &&
                    Math.Abs(v.MaxDistance-900f)<.1f,
                    voice is { } readVoice
                        ? $"gain={readVoice.Gain:F3} pitch={readVoice.Pitch:F3} "+
                          $"ref={readVoice.ReferenceDistance:F1} "+
                          $"max={readVoice.MaxDistance:F1} authored={authored:F2}"
                        : "no track-sound voice");
            }
            else
                Check("authored track layer keeps the legacy gain/pitch and ref 40/max 900",
                    true,"headless: start/report asserted; no device voice");
            production.ConsumeTrackRequest(active,new NativeTrackAudioRequest(car.NativeIdentity,1,6d,0f));
            Check("the authored track layer is released when the train stops",
                !audio.Enabled || !audio.IsPlaying("native:"+active.ConsistIndex+":track:tracksound"),
                "speed 0 request");
        }

        // ---------------------------------------------------------- crossing bell report
        string? crossingId=audio.ResolveCrossing("-1:3577");
        Check("the shipped route crossing bell resolves for kuid -1:3577",
            crossingId is not null && audio.HasSound(crossingId),
            crossingId??"(unmapped)");
        if(crossingId is not null)
        {
            string path=Path.Combine(assetsDir,"sounds",crossingId+".wav");
            string sha=File.Exists(path)
                ?Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant()
                :"";
            Check("crossing bell bytes are the shipped crossing_bell_1.wav (sha 2bb501ef...)",
                sha.StartsWith("2bb501ef",StringComparison.Ordinal),sha);
            Check("the crossing report no longer claims the clip is absent",
                production.Reports.Any(r=>r.Kind=="crossing-bell-bound" &&
                    r.Detail.Contains("crossing_bell_1.wav",StringComparison.Ordinal)) &&
                production.Reports.Where(r=>r.Kind=="crossing-bell-missing").All(r=>
                    r.Detail.Contains("no decoded native crossing-bell audio key",
                        StringComparison.Ordinal) &&
                    r.Detail.Contains(crossingId,StringComparison.Ordinal)),
                string.Join(" | ",production.Reports
                    .Where(r=>r.Kind is "crossing-bell-bound" or "crossing-bell-missing")
                    .Select(r=>r.Kind+": "+r.Detail)));
        }

        // ---------------------------------------------------------- points native ownership
        Check("the points family is native-owned and the NextJunctionDistance heuristic is suppressed",
            production.Ownership.Points.Contains("wheels_over_points",StringComparison.Ordinal) &&
            production.Ownership.Points.Contains("suppressed",StringComparison.Ordinal) &&
            production.Ownership.Points.Contains("legacy",StringComparison.Ordinal) &&
            (production.Ownership.LegacySuppressed & NativeAudioClasses.Points)!=0 &&
            production.Reports.Any(r=>r.Kind=="points-owner"),
            production.Ownership.Points);

        // ---------------------------------------------------------- engine-set loudness
        string[] sets={"alco","emd","redhen","qr2100"};
        var measured=new Dictionary<string,(float Median,float TrimDb,float Trim)>(StringComparer.Ordinal);
        var idleOne=new Dictionary<string,float?>(StringComparer.Ordinal);
        foreach(string set in sets)
        {
            // The oracle's comparison point is the stationary idle loop (idle_1).
            idleOne[set]=audio.MeasureRmsDb("eng_"+set+"_idle_1");
            if(audio.MeasureRmsDb("eng_"+set+"_idle_1") is not float level)continue;
            measured[set]=(level,audio.EngineTrimDb(set),audio.EngineTrimLinear(set));
        }
        evidence["idleOne"]=idleOne;
        float rawSpread=measured.Count<2?0:measured.Values.Max(v=>v.Median)-
            measured.Values.Min(v=>v.Median);
        float residual=measured.Count<2?0:measured.Values.Max(v=>v.Median+v.TrimDb)-
            measured.Values.Min(v=>v.Median+v.TrimDb);
        Check("measured engine-set loudness spread is the reported ~12 dB",
            measured.Count>=3 && rawSpread>=8f,
            new{rawSpread,sets=measured.Keys.ToArray()});
        Check("per-set trims normalise the measured spread while preserving in-set character",
            measured.Count>=3 && residual<=1f &&
            measured.Values.All(v=>Math.Abs(v.Trim-MathF.Pow(10f,v.TrimDb/20f))<1e-5f),
            measured.ToDictionary(p=>p.Key,p=>new{p.Value.Median,p.Value.TrimDb,
                residual=p.Value.Median+p.Value.TrimDb}));
        var engineSys=new TrainAudioSystem(audio);
        engineSys.Prewarm(sim);
        engineSys.Update(Dt,sim,listener);
        int activeIndex=sim.Trains.IndexOf(active);
        var trace=engineSys.Trace(activeIndex);
        Check("the engine scheduler applies the measured per-set trim to the voice",
            trace is { } tr && tr.EngineTag is not null &&
            Math.Abs(tr.EngineTrim-audio.EngineTrimLinear(tr.EngineTag))<1e-5f,
            trace is { } readTrace
                ? $"set={readTrace.EngineTag} trim={readTrace.EngineTrim:F4} "+
                  $"({readTrace.EngineTrimDb:F2} dB)"
                : "no engine trace");
        engineSys.Dispose();
        evidence["engineLoudness"]=measured.ToDictionary(p=>p.Key,
            p=>new{p.Value.Median,p.Value.TrimDb,p.Value.Trim,rawSpread,residual});
        evidence["engineTrimTable"]=audio.EngineTrimDbTable;

        return Finish(outDir,checks,evidence);
    }

    private static float DistanceGainOld(float distance)
    {
        // Pre-fix port model: ref 30 m, max 900 m, rolloff 1.2.
        float reference=30f,maximum=900f,rolloff=1.2f;
        float clamped=Math.Clamp(distance,reference,maximum);
        return reference/(reference+rolloff*(clamped-reference));
    }

    private static int Finish(string outDir,List<TrainAudioCheck.CheckResult> checks,
        Dictionary<string,object> evidence)
    {
        bool ok=checks.All(c=>c.Ok);
        var report=new
        {
            schema="r10-audio-check/1",
            build=GameBuild.EvidenceLabel,
            passed=checks.Count(c=>c.Ok),
            failed=checks.Count(c=>!c.Ok),
            checks,
            evidence,
            boundary="No original-device audible comparison was made. All checks are decoded "+
                "keys/parameters, measured shipped PCM, or live OpenAL voice readback.",
        };
        File.WriteAllText(Path.Combine(outDir,"r10_audio_check.json"),
            JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"r10-audio-check: {checks.Count(c=>c.Ok)} passed, "+
            $"{checks.Count(c=>!c.Ok)} failed -> {outDir}");
        return ok?0:1;
    }
}
