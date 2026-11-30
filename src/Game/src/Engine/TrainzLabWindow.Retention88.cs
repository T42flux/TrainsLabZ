namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private PerformanceRetention88? _retention88;
    private object? CapturePerformanceRetention88()
    {
        if(Environment.GetEnvironmentVariable("TRAINZLAB_RETENTION88")!="1")return null;
        return (_retention88??=new()).Capture(_scene,_sim,_nativeSession,_gslHost,_audio,
            _scene?.Assets.MapId,_shellSession?.SourceIdentity,_shellSession?.Id,_normalPlayPhase83);
    }

    // Root-only serialized real Window/GL reproduction. First genuine session of
    // each requested route, no borrowed population, no direct simulation fast loop.
    private void BuildRetention88Scenario()
    {
        if(Environment.GetEnvironmentVariable("TRAINZLAB_RETENTION88")!="1")
            throw new InvalidOperationException("retention88 requires its explicit diagnostic flag.");
        string[] maps=(Environment.GetEnvironmentVariable("TRAINZLAB_RETENTION_MAPS88")??
            "outback-australia,outback-australia,british-midlands,black-forest,outback-australia")
            .Split(',',StringSplitOptions.TrimEntries|StringSplitOptions.RemoveEmptyEntries);
        double duration=double.TryParse(Environment.GetEnvironmentVariable("TRAINZLAB_RETENTION_WINDOW88"),out var seconds)
            &&double.IsFinite(seconds)&&seconds>=5&&seconds<=120?seconds:20;
        void Step(string name,Action? run=null,Func<bool>? done=null)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=24000});
        double began=0;long routeFrames=0;
        foreach(string map in maps)
        {
            Step("retention88 load genuine first session "+map,()=>
            {
                _normalPlayPhase83="loading:"+map;
                BeginShellLoad(_shellMenu!.Sessions(map).First());
            });
            Step("retention88 wait for Driver "+map,done:()=>_shellState==ShellStateKind.Driver);
            for(int interval=0;interval<3;interval++)
            {
                int window=interval;
                Step("retention88 same-world window "+map+"/"+window,()=>
                {
                    // Do not clear queues, inject controls or hide live content.
                    _sim!.NativeWorld!.MeasureFrameTimings83=true;
                    if(window==0)routeFrames=_sim.NativeWorld.CompletedFrames;
                    _normalPlayPhase83="same-world:"+map+":"+window;
                    began=_performanceWall.Elapsed.TotalSeconds;
                    Console.WriteLine("retention88: "+System.Text.Json.JsonSerializer.Serialize(CapturePerformanceRetention88()));
                },()=>_performanceWall.Elapsed.TotalSeconds-began>=duration);
            }
            Step("retention88 end route "+map,()=>
            {
                RecordShellCheck("retention88 live unsuspended native owner "+map,
                    _nativeSession is {Suspended:false}&&_gslHost is {Available:true}&&
                    _sim!.NativeWorld!.CompletedFrames>routeFrames+10,null);
                Console.WriteLine("retention88: "+System.Text.Json.JsonSerializer.Serialize(CapturePerformanceRetention88()));
            });
        }
        Step("retention88 complete",()=>_normalPlayPhase83=null);
    }
}
