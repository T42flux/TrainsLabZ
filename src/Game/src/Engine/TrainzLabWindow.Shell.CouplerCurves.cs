using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    /// <summary>Set by the coupler curve scenario: it drives the world at a fixed dt and
    /// the window's real-time update must not advance it a second time. This is harness
    /// timing isolation, not a second motion owner: the scenario uses the same
    /// BeforeFrame/Advance/AfterFrame path as a normal frame.</summary>
    private bool _couplerFixedStepOwnsSim;

    private void BuildCouplerCurveScenario(string name)
    {
        _couplerFixedStepOwnsSim=true;
        string map=name.EndsWith("-usa",StringComparison.Ordinal)?"usa-city-and-country":
            name.EndsWith("-british",StringComparison.Ordinal)?"british-midlands":"outback-australia";
        void Step(string label,Action? run=null,Func<bool>? done=null,int max=4800)
            =>_shellSteps.Enqueue(new(){Name=label,Run=run,Done=done,MaxFrames=max});
        void Capture(string label)=>Step("capture "+label,()=>_shellPendingCapture=label,()=>_shellPendingCapture is null);
        Train? active=null;Vector3 start=default;float gapWorst=0,frameError=0;
        double constraintWorst=0;int pairs=0;Vector3 headingStart=default;float headingChange=0;
        // Opt-in per-fixed-frame trace. It records the sampled contact metric with the
        // World.Advance call count, so a run can prove whether any world step happened
        // outside this scenario's fixed-dt loop (the wall-clock contamination that makes
        // the contact assertion alias a transient). Evidence only; never a second timer.
        bool traceOn=Environment.GetEnvironmentVariable("TRAINZLAB_COUPLER_TRACE") is {Length:>0};
        List<object>? trace=traceOn?new(2402):null;
        // Write after every batch as well as at the end: a machine loaded by other
        // sessions can slow the wall-clock watchdog, and a stalled run must still leave
        // the frames it did sample rather than no evidence at all.
        void FlushTrace()
        {
            if(trace is null)return;
            string dir=_options.StateDir??Path.Combine(Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),"TrainzLab");
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"coupler-trace.json");
            File.WriteAllText(path,JsonSerializer.Serialize(new{scenario=name,map,
                fixedStep=_couplerFixedStepOwnsSim,frames=trace.Count,records=trace},
                new JsonSerializerOptions{WriteIndented=false}));
            Console.WriteLine($"coupler-trace: {trace.Count} fixed frames -> {path}");
        }
        Step("load curve regression route",()=>BeginShellLoad(_shellMenu!.Sessions(map).First()));
        Step("normal driver ready",done:()=>_shellState==ShellStateKind.Driver);
        Step("select and drive coupled train through the real control",()=>
        {
            ShellFocusChanged(true);
            // Publish the freshly installed native world so the start pose is readable
            // before the fixed-step loop takes ownership of the clock.
            _nativeSession!.AfterFrame(0f);
            active=_sim!.Trains.Where(t=>t.Vehicles.Count>1&&t.Vehicles.Any(v=>v.Spec.Engine is {FuelMassKg:>0}))
                .OrderByDescending(t=>t.Vehicles.Count).First();
            _consistIndex=active.ConsistIndex;
            start=_nativeSession!.Readback.CarOf(active.Vehicles[0])!.PublishedPosition;
            headingStart=_scene!.NativePublishedPose(active.Vehicles[0].SourceConsistIndex,active.Vehicles[0].SourceVehicleIndex) is {} p
                ?NativeVisualPlacement.Nose(p.Orientation):Vector3.UnitZ;
            SetDriverDcc(1);
            SelectDriverCamera("Chase view");ResetDriverChase();
        });
        for(int batch=0;batch<4;batch++)
        {
            int n=batch;
            Step("advance and inspect curve batch "+n,()=>
            {
                for(int frame=0;frame<600;frame++)
                {
                    _clock+=.05;
                    _nativeSession!.BeforeFrame(.05f,_gslHost is {Available:true}?_gslHost.States:null);
                    _sim!.Advance(.05f);_nativeSession.AfterFrame(.05f);
                    var lead=active!.Vehicles[0];
                    if(_scene!.NativePublishedPose(lead.SourceConsistIndex,lead.SourceVehicleIndex) is {} lp)
                        headingChange=Math.Max(headingChange,1-Vector3.Dot(headingStart,NativeVisualPlacement.Nose(lp.Orientation)));
                    double frameWorst=0;string framePair="";double frameGap=0,frameSlack=0;
                    List<object>? detail=null;
                    for(int i=0;i<active.Vehicles.Count-1;i++)
                    {
                        var a=active.Vehicles[i];var b=active.Vehicles[i+1];var ga=a.SourceGeometry!;var gb=b.SourceGeometry!;
                        bool af=ga.Motion.Front==gb.Motion,bf=gb.Motion.Front==ga.Motion;
                        Vector3 End(TrainVehicle car,bool front)
                        {
                            var actual=_scene.NativePublishedPose(car.SourceConsistIndex,car.SourceVehicleIndex)!.Value;
                            var g=car.SourceGeometry!;
                            return actual.Position+Vector3.TransformVector(new(0,0,front?g.Offsets.FrontCoupler:-g.Offsets.RearCoupler),NativeVehicleRenderPlacement.Rotation(actual.Orientation));
                        }
                        Vector3 ea=End(a,af),eb=End(b,bf);
                        gapWorst=Math.Max(gapWorst,(ea-eb).Length);
                        var physical=_sim.AuthoredGeometry!.Geometry.PhysicalContactPoint!(ga,af?NativeVehiclePoint.FrontCoupler:NativeVehiclePoint.RearCoupler);
                        frameError=Math.Max(frameError,(ea-NativeNormalReadback.RenderPosition(physical)).Length);
                        double gap=_sim.AuthoredGeometry.Geometry.MeasureContactGap(ga.Motion,gb.Motion);
                        double slack=Math.Min(ga.Motion.SlackMeters,gb.Motion.SlackMeters);
                        double violation=Math.Max(-gap,gap-slack);
                        constraintWorst=Math.Max(constraintWorst,violation);
                        if(traceOn&&violation>frameWorst)
                        {
                            frameWorst=violation;framePair=a.SourceKey+"|"+b.SourceKey;
                            frameGap=gap;frameSlack=slack;
                        }
                        if(traceOn&&violation>.02d)
                            (detail??=new()).Add(new{a=a.SourceKey,b=b.SourceKey,gap,
                                slack,penetration=Math.Max(0,-gap),overrun=Math.Max(0,gap-slack)});
                        pairs++;
                    }
                    if(trace is not null)
                    {
                        var pose=lead.Pose;
                        trace.Add(new{step=n*600+frame+1,batch=n,advance=_sim.NativeAdvanceCalls,
                            worst=frameWorst,pair=framePair,gap=frameGap,slack=frameSlack,
                            speed=lead.SourceGeometry!.Speed,momentum=lead.SourceGeometry.Motion.MomentumKgMps,
                            edge=pose.Edge,s=pose.S,dir=pose.Dir,detail});
                    }
                }
                FlushTrace();
            });
            Capture(name+"-"+n);
        }
        Step("assert actual rendered and physical contacts",()=>
        {
            float travel=(_nativeSession!.Readback.CarOf(active!.Vehicles[0])!.PublishedPosition-start).Length;
            RecordShellCheck("normal scene remains natively installed",_nativeSession is {Suspended:false}&&_sim!.NativeWorld is not null,null);
            RecordShellCheck("powered coupled train crossed real route geometry",travel>10&&headingChange>.002f,$"travel={travel:F1} headingChange={headingChange:F4}");
            RecordShellCheck("actual scene models use the physical contact frame",frameError<.003f,$"error={frameError:F5} pairs={pairs}");
            RecordShellCheck("no excessive visible coupler separation",gapWorst<.5f,$"worst={gapWorst:F4}");
            RecordShellCheck("no longitudinal penetration or slack overrun",constraintWorst<.025,$"violation={constraintWorst:F5}");
            FlushTrace();
            SetDriverDcc(0);
        });
    }
}
