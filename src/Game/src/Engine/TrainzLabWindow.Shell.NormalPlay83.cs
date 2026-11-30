using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private string? _normalPlayPhase83;
    private void BuildNormalPlay83Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=20000)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        double began=0,distance=0;long frames=0;
        Step("load actual route for normal-play83",()=>BeginShellLoad(
            _shellMenu!.Sessions(_options.MapId??"usa-city-and-country").First()));
        Step("wait for real Driver world",done:()=>_shellState==ShellStateKind.Driver,max:24000);
        Step("stationary timing baseline",()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;
            _shellSettings.VSync=Environment.GetEnvironmentVariable("TRAINZLAB_PACING_VSYNC83")=="1";
            ApplyShellSettings();
            _sim!.NativeWorld!.MeasureFrameTimings83=true;
            var powered=_sim!.Trains.First(t=>!t.Consumed&&t.Vehicles.Any(v=>v.Spec.Powered));
            SelectActiveTrain(_sim.Trains.IndexOf(powered),powered.Vehicles.First(v=>v.Spec.Powered).SourceKey);
            ShellFocusChanged(true);began=_performanceWall.Elapsed.TotalSeconds;_normalPlayPhase83="stationary";
        },()=>_performanceWall.Elapsed.TotalSeconds-began>=8);
        Step("begin actual DCC travel",()=>
        {
            RecordShellCheck("normal play uses actual live native world and VM",
                _nativeSession is {Suspended:false}&&_gslHost is {Available:true},null);
            distance=ActiveShellTrain()!.Distance;frames=_sim!.NativeWorld!.CompletedFrames;
            ProbeCars(ActiveShellTrain(),"normal-play83 before ordinary DCC",3);
            SetDriverDcc(.7f);began=_performanceWall.Elapsed.TotalSeconds;_normalPlayPhase83="moving";
            ProbeCars(ActiveShellTrain(),"normal-play83 after ordinary DCC",3);
        },()=>_performanceWall.Elapsed.TotalSeconds-began>=40);
        Step("inspect actual moving route and rendered signal consumers",()=>
        {
            ProbeCars(ActiveShellTrain(),"normal-play83 after40s",3);
            RecordShellCheck("actual DCC moves its physical train",ActiveShellTrain() is {Speed:>0} t&&Math.Abs(t.Distance-distance)>.1,null);
            RecordShellCheck("native fixed world continues without suspension",_nativeSession is {Suspended:false}&&_sim!.NativeWorld!.CompletedFrames>frames+60,null);
            RecordShellCheck("moving VM remains live without pipe stalls",_gslHost is {Available:true,Stalls:0}&&_gslHost.PendingWrites<3,null);
            RecordShellCheck("all source signals publish decided states",_gslHost!.Signals.Count>0&&
                _gslHost.States.Count==_gslHost.Signals.Count&&_gslHost.States.All(s=>s.Decided),null);
            RecordShellCheck("actual renderer receives source signal lamps",_lampDraws.Count>0,"lamp draws="+_lampDraws.Count);
            var directory=_options.StateDir??throw new InvalidOperationException("Isolated state directory required");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory,"normal-play83.json"),JsonSerializer.Serialize(new
            {
                route=_scene!.Assets.MapId,seconds=_performanceWall.Elapsed.TotalSeconds-began,
                fixedFrames=_sim!.NativeWorld!.CompletedFrames-frames,speed=ActiveShellTrain()!.SpeedKmh,
                signals=_gslHost.Signals.Select(s=>
                {
                    var state=_gslHost.States.FirstOrDefault(x=>x.Index==s.Index);
                    return new{s.Index,s.Kuid,state=state is null?null:new
                    {state.State,state.Reason,state.Decided,state.Lit,color=new[]{state.Color.X,state.Color.Y,state.Color.Z}}};
                }),
                lamps=_lampDraws.Count,surface=SurfaceRasterState(),timing=_performanceRecent,
                qualification="Actual normal Game world, VM, fixed simulation, Scene and GPU consumers. Not original-device raster/audible equivalence; raw timing evidence is evaluated independently."
            },new JsonSerializerOptions{WriteIndented=true}));
            _shellPendingCapture="normal-play83-moving";
        },()=>_shellPendingCapture is null);
        Step("paused timing baseline",()=>
        {
            PauseShell("normal-play83");_normalPlayPhase83="paused";began=_performanceWall.Elapsed.TotalSeconds;
        },()=>_performanceWall.Elapsed.TotalSeconds-began>=4);
        Step("finish normal-play83",()=>_normalPlayPhase83=null);
    }
}
