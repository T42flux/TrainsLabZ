using System.Reflection;
using System.Text.Json;

namespace TrainzLab.Engine;

// TEST ONLY. Parent may copy this partial into the next frozen acceptance
// build and add the documented mission-industry84 switch case. It never
// modifies placement, trigger occupancy, cargo, score or completion state.
public sealed partial class TrainzLabWindow
{
    private void BuildIndustryNatural84Scenario()
    {
        string map=_options.MapId??"outback-australia";
        string sid=map=="outback-australia"?"447264-100021":map=="british-midlands"?"447264-100011":"447264-100007";
        bool productive=Environment.GetEnvironmentVariable("TRAINZLAB_INDUSTRY_PRODUCTIVE84")=="1";
        string? driverKey=null,vehicleKey=null;NativeIndustrySource83.Industry? industry=null;
        NativeTrackCoordinate initial=default;double started=0;long commandsBefore=0;float authoredDistance=0;int expectedCommands=0;uint originalCoal=0;DirectIndustryNavigation83? plannedIndustry=null;
        DriverAssignment Driver()=>_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==driverKey);
        TrainVehicle Car()=>_sim!.NativeWorld!.MovementWorldOrder.Single(c=>c.SourceKey==vehicleKey);
        uint Coal()=>_sim!.NativeWorld!.MovementWorldOrder.SelectMany(c=>c.Dynamics!.Products!.Queues)
            .Where(q=>q.ProductKuid=="44179:60013").Aggregate(0u,(total,q)=>checked(total+q.Quantity));
        NativeIndustryLoading83.Saved? Loading()=>_gslHost is null?null:
            (typeof(GslHost).GetField("directIndustryLoading83",BindingFlags.Instance|BindingFlags.NonPublic)?.GetValue(_gslHost)as NativeIndustryLoading83)?.Capture();
        uint IndustryCoal()=>Loading()?.Queues.Where(q=>q.Industry==industry!.RecordOffset&&q.Name=="coal_in").Select(q=>q.Quantity).SingleOrDefault()??0;
        void Evidence(string phase)
        {
            File.WriteAllText(Path.Combine(_options.StateDir!,"industry-natural84-"+phase+".json"),JsonSerializer.Serialize(new{
                _clock,map,sid,productive,driverKey,vehicleKey,authoredDistance,initial,plannedIndustry,expectedCommands,originalCoal,coal=Coal(),industryCoal=IndustryCoal(),loading=Loading(),industry=industry is null?null:new{industry.Name,industry.RecordOffset,industry.ClassName,industry.TrackSpec},
                driver=driverKey is null?null:new{Driver().Running,Driver().Refusal,commands=Driver().Commands.Select(c=>new{c.Kuid,c.Properties})},
                coordinate=vehicleKey is null?(NativeTrackCoordinate?)null:Car().SourceGeometry!.Coordinate,
                session=_gslHost?.DirectSessionRuntime83?.Sessions.GetValueOrDefault(sid)?.State,
                native=_nativeSession is{Suspended:false},completed=_gslHost?.InProcessDriverCommandsCompleted83,
                domains=typeof(GslHost).GetMethod("CaptureDirectDriverDomains83",BindingFlags.Instance|BindingFlags.NonPublic)?.Invoke(_gslHost,null),
                cargo=_sim?.NativeWorld?.MovementWorldOrder.Select(c=>new{c.SourceKey,queues=c.Dynamics?.Products?.Queues.Select(q=>new{q.Name,q.ProductKuid,q.Quantity})})
            },new JsonSerializerOptions{WriteIndented=true}));
        }
        void Step(string label,Action? run=null,Func<bool>? done=null,int max=18000)
            =>_shellSteps.Enqueue(new(){Name=label,Run=run,Done=done is null?null:()=>{PumpMissionAcceptance83(done);return done();},MaxFrames=max});
        Step("load exact source FreeDrive profile for Industry",()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;_shellSettings.VSync=false;ApplyShellSettings();
            BeginShellLoad(_shellMenu!.Sessions(map).Single(s=>s.AuthoredProfileId==sid));
        });
        Step("wait for actual source Industry world",done:()=>
        {
            if(_shellState==ShellStateKind.Error||_shellMessage.StartsWith("Load refused:"))throw new InvalidDataException(_shellMessage);
            return _shellState==ShellStateKind.Driver;
        });
        Step("start actual source FreeDrive roots",()=>{ResumeShell("natural Industry acceptance");started=_clock;});
        Step("wait for actual DriverSetup completion",done:()=>_clock-started>=1.2&&_sim!.NativeDrivers.Drivers.Count>0&&
            _gslHost!.DirectSessionRuntime83!.Sessions[sid].Rules.Values.Any(r=>r.ClassName=="DriverSetupRule"&&r.State==CompiledSessionRuleState83.Ended));
        Step("choose reachable original Industry without relocating anything",()=>
        {
            foreach(var driver in _sim!.NativeDrivers.Drivers.Where(d=>d.Running).ToArray())
                if(!_gslHost!.SetDriverRunning(driver,false,out string? why))throw new InvalidDataException(why);
            foreach(var train in _sim.Trains.Where(t=>!t.Consumed))
                if(!train.TryManualCommand(0,false,out string why))throw new InvalidDataException(why);
            var industries=_sim.IndustrySource83!.Industries.Where(i=>i.ClassName==(productive?"PowerStation":"MultipleIndustryNew")).ToArray();
            var choices=new List<(Train Train,DriverAssignment Driver,NativeIndustrySource83.Industry Industry,DirectIndustryNavigation83 Plan,float Distance)>();
            foreach(var train in _sim.Trains.Where(t=>!t.Consumed&&t.Vehicles.Any(c=>c.Spec.Powered)))
            {
                var driver=_sim.NativeDrivers.Drivers.SingleOrDefault(d=>d.VehicleKey is{}key&&train.Vehicles.Any(c=>c.SourceKey==key));
                if(driver is null||productive&&!train.Vehicles.Any(c=>c.Dynamics?.Products?.Queues.Any(q=>q.ProductKuid=="44179:60013"&&q.Quantity>0)==true))continue;
                foreach(var candidate in industries)
                {
                    var plan=_gslHost!.ResolveDirectIndustryNavigation83(candidate.Name,"");
                    var delta=NativeManagerTargetDistance.Delta(candidate.Position,_sim.TargetPoseOf(train.Vehicles[0]));
                    float distance=MathF.Sqrt(delta.X*delta.X+delta.Y*delta.Y+delta.Z*delta.Z);
                    choices.Add((train,driver,candidate,plan,distance));
                }
            }
            File.WriteAllText(Path.Combine(_options.StateDir!,"industry-natural84-candidates.json"),JsonSerializer.Serialize(choices.Select(c=>new{c.Train.Name,spatialDistance=c.Distance,industry=c.Industry.Name,c.Plan,members=c.Train.Vehicles.Count,productive})));
            if(choices.Count==0)throw new InvalidDataException("No original source driver/product inventory can request this placed Industry. Use USA FreeDrive447264-100007 for productive acceptance.");
            var selected=choices.OrderBy(c=>c.Train.Vehicles.Count).ThenBy(c=>c.Distance).First();
            driverKey=selected.Driver.IdentityKey;vehicleKey=selected.Driver.VehicleKey;industry=selected.Industry;plannedIndustry=selected.Plan;authoredDistance=selected.Distance;
            initial=Car().SourceGeometry!.Coordinate;selected.Train.TrySetHandbrake(false,out _);selected.Train.TrySetTrainBrake(TrainBrakeLevel.Release,out _);
            var queue=new List<DriverCommandState>{
                new(){Kuid="-3:10058",Label="Navigate to "+industry.Name,Properties=JsonSerializer.SerializeToElement(new{industryName=industry.Name,trackName=plannedIndustry.TrackName})}};
            if(!productive)queue.Add(new(){Kuid="-3:10076",Label="Load",Properties=JsonSerializer.SerializeToElement(new{industryName=industry.Name})});
            queue.Add(new(){Kuid="-3:10077",Label="Unload",Properties=JsonSerializer.SerializeToElement(new{industryName=industry.Name})});
            expectedCommands=queue.Count;originalCoal=Coal();
            commandsBefore=_gslHost!.InProcessDriverCommandsCompleted83;
            if(!_gslHost.SetDriverQueue(Driver(),queue,false,out string? reason)||!_gslHost.SetDriverRunning(Driver(),true,out reason))throw new InvalidDataException(reason);
            Evidence("issued");started=_clock;
        });
        Step("actual physics navigates then loads and unloads",done:()=>
        {
            if(_nativeSession is not{Suspended:false}){Evidence("native-failed");throw new InvalidDataException("Native Industry world suspended.");}
            if(_clock-started>1200){Evidence("timed-out");throw new InvalidDataException("Industry source command queue remains incomplete after1200 native seconds.");}
            return !Driver().Running||Driver().Refusal is not null;
        },max:500000);
        Step("record actual Industry command results",()=>
        {
            Evidence("completed");var finish=Car().SourceGeometry!.Coordinate;
            RecordShellCheck(productive?"Industry actual source queue consumes Navigate and Unload":"Industry actual source queue consumes Navigate Load and Unload",!Driver().Running&&Driver().Commands.Count==0&&Driver().Refusal is null,Driver().Refusal);
            RecordShellCheck("Industry original vehicle physically moved",finish.Edge!=initial.Edge||MathF.Abs(finish.Distance-initial.Distance)>1,null);
            RecordShellCheck("Industry original command lifecycles actually complete",_gslHost!.InProcessDriverCommandsCompleted83>=commandsBefore+expectedCommands,null);
            RecordShellCheck("Industry full source session remains active",_gslHost.DirectSessionRuntime83!.Sessions[sid].State==CompiledSessionState83.Active,null);
            if(productive)RecordShellCheck("Industry original coal transfers to actual placed queue",Coal()<originalCoal&&IndustryCoal()>0,null);
            RecordShellCheck("Industry genuine native simulation remains installed",_nativeSession is{Suspended:false}&&_sim!.NativeWorld is not null,null);
        });
    }
}
