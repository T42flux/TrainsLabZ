using System.Text.Json;
namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private List<DriverAssignment> _driverCatalog=new();
    private Dictionary<string,DriverAssignment> _driverPool=new();
    private readonly Dictionary<string,(string Name,string Icon)> _commandCatalog=new();
    internal IReadOnlyDictionary<string,(string Name,string Icon)> DriverCommandCatalog=>_commandCatalog;
    private void InitDriverAssignments()
    {
        if(_scene is null||_sim is null)return;
        string path=Path.Combine(_options.AssetsDir,"ui","driver_catalog.json");
        _driverCatalog=File.Exists(path)?JsonSerializer.Deserialize<List<DriverAssignment>>(File.ReadAllText(path))??new():new();
        if(_scene.Assets.RouteQuickDrive115 is null)DriverAssignment.LoadSource(_sim,_scene.Assets.SourceSessionPath);
        string commandPath=Path.Combine(_options.AssetsDir,"ui","command_catalog.json");
        using var catalog=JsonDocument.Parse(File.ReadAllText(commandPath));
        _commandCatalog.Clear();
        foreach(var entry in catalog.RootElement.EnumerateObject())
            _commandCatalog[entry.Name]=(entry.Value.TryGetProperty("Name",out var catalogName)?catalogName.GetString()??entry.Name:entry.Name,entry.Value.TryGetProperty("Icon",out var catalogIcon)?catalogIcon.GetString()??"":"");
        foreach(var t in _sim.Trains)
            if(t.Driver is { } d)
            {
                d.Portrait=_driverCatalog.FirstOrDefault(c=>c.Kuid==d.Kuid)?.Portrait??"hud_driver_andrew.png";
                foreach(var c in d.Commands)
                    if(catalog.RootElement.TryGetProperty(c.Kuid,out var definition))
                    {
                        string originalName=definition.GetProperty("Name").GetString()??c.Label;
                        c.Icon=definition.GetProperty("Icon").GetString();
                        if(c.Label.StartsWith("Command "))c.Label=originalName;
                    }
            }
        _driverPool=_sim.Trains.Where(t=>t.Driver is not null).Select(t=>t.Driver!).ToDictionary(d=>d.IdentityKey);
        _sim.NativeDrivers.BindPool(_driverPool);
    }
    /// <summary>AVD-7: the HUD panel shows the active train's assigned driver only; a
    /// driverless train uses original null_driver.tga; no selected train has no portrait.</summary>
    private string? ActiveDriverPortrait()=>HasActiveUiManager
        ?ActiveUiDriver()?.Portrait??"hud_ai_null_driver.png":null;
    private void AssignDriver(DriverAssignment definition)
    {
        if(HasSelectedNativeRouteManager)AssignQuickDriveRouteDriver(_quickDriveNativeSelection!,definition);
        else AssignDriver(ActiveShellTrain(),definition);
        // M4 stage-2: one ownership observation after a driver/route assignment mutation
        // (default OFF => no-op; the seam ignores it unless the compiled AI is attached).
        if(_gslHost is not null)
        {
            if(_quickDriveNativeSelection?.Manager is Train nativeTrain)
                _gslHost.ObserveAiOwnership(nativeTrain);
            else if(ActiveShellTrain() is {} shellTrain)
                _gslHost.ObserveAiOwnership(shellTrain);
        }
    }
    /// <summary>Assign a roster driver to one consist (the QuickDrive Consists
    /// page's "Driver" target). The roster is a pool: the driver leaves his
    /// prior consist when both trains are stopped, and assigning a driver to
    /// the consist he already drives is a no-op so a click cannot steal or
    /// double-assign him.</summary>
    private void AssignDriver(Train? target,DriverAssignment definition)
    {
        if(target is null||_sim is null||definition.Kuid.Length==0)return;
        // Catalogue rows identify assets; source actors identify instances.
        // Resolve the actor before choosing the mutation path. Looking only at
        // the catalogue's flag bypassed SetLocation and corrupted VM saves.
        if(!definition.SourceVmOwned)
        {
            var actors=_sim.NativeDrivers.Drivers.Where(d=>d.SourceVmOwned&&d.Kuid==definition.Kuid).ToArray();
            DriverAssignment? actor=actors.FirstOrDefault(d=>d.IdentityKey==definition.IdentityKey)
                ??actors.FirstOrDefault(d=>ReferenceEquals(target.Driver,d))
                ??actors.FirstOrDefault(d=>d.VehicleKey is null)
                ??(actors.Length==1?actors[0]:null);
            if(actor is not null)definition=actor;
            else if(actors.Length>1)
            {PlayerMessage("Select the individual driver from Available Drivers.");return;}
            else if(_options.Vm)
            {
                if(!target.Vehicles.Any(v=>v.Spec.OriginalDccDisabledByte==0))
                {PlayerMessage("This consist has no locomotive for the driver.");return;}
                string? createError=null;
                if(_gslHost is not{Available:true} creator||!creator.CreateDriver(definition.Kuid,out actor,out createError))
                {PlayerMessage(createError??"The source driver runtime is unavailable.");return;}
                definition=actor!;
            }
        }
        var prior=_sim.Trains.FirstOrDefault(t=>t.Driver is not null&&t.Driver.IdentityKey==definition.IdentityKey);
        if(definition.SourceVmOwned)
        {
            string? vehicle=target.Vehicles.FirstOrDefault(v=>v.Spec.OriginalDccDisabledByte==0)?.SourceKey;
            if(vehicle is null){PlayerMessage("This consist has no locomotive for the driver.");return;}
            string? error=null;
            if(_gslHost is not{Available:true} host||!host.SetDriverLocation(definition,vehicle,out error))
            {PlayerMessage(error??"The source driver runtime is unavailable.");return;}
            _driverOrdersScroll=0;_sessionDirty=true;PlayerMessage($"{definition.Name} assigned to {target.Name}.");return;
        }
        if(prior==target){PlayerMessage($"{definition.Name} is already assigned to {target.Name}.");return;}
        if(target.Speed>.01f||prior?.Speed>.01f)
        {PlayerMessage("Stop both trains before moving a driver.");return;}
        var d=prior?.Driver??_driverPool.GetValueOrDefault(definition.IdentityKey)??new DriverAssignment {Name=definition.Name,Kuid=definition.Kuid,Portrait=definition.Portrait,InstanceKey=definition.InstanceKey};
        if(target.Driver is { } old && old!=d){old.Running=false;old.VehicleKey=null;_driverPool[old.IdentityKey]=old;}
        if(prior is not null)prior.Driver=null;
        d.VehicleKey=target.Vehicles.Count>0?target.Vehicles[0].SourceKey:null;
        target.Driver=d;_driverPool[d.IdentityKey]=d;_driverOrdersScroll=0;
        _sessionDirty=true;
        PlayerMessage($"{d.Name} assigned to {target.Name}.");
    }
    /// <summary>Route consist number shown by the original QuickDrive pages
    /// ("Route consist 50", "Train 50 - ..."). The British Midlands free-drive
    /// numbering 50..56 is measured from two reference frames
    /// (Driver/QuickDrive/Screenshot_2026-10-20-19-38-10-646 consists page and
    /// 19-38-17-310 drivers page: the seven consists in session order are
    /// 50..56). Other maps' numbering base is not yet recovered (config.chump
    /// unparsed), so they fall back to 1-based runtime order and must not be
    /// claimed reference-exact.</summary>
    internal int RouteConsistNumber(Train train)
    {
        string map=_scene?.Assets.MapId?? "";
        return string.Equals(map,"british-midlands",StringComparison.OrdinalIgnoreCase)
            ?train.ConsistIndex+50:train.ConsistIndex+1;
    }
    private void UnassignDriver()
    {
        if(HasSelectedNativeRouteManager)
        {
            if(ActiveUiDriver() is{} actor)
            {
                string? error=null;
                if(_gslHost is not{Available:true} host||!host.SetDriverLocation(actor,null,out error))
                {PlayerMessage(error??"The source driver runtime is unavailable.");return;}
                _driverOrdersScroll=0;_sessionDirty=true;
            }
            return;
        }
        var train=ActiveShellTrain();if(train is null)return;
        if(train.Driver is{SourceVmOwned:true} source)
        {
            string? error=null;
            if(_gslHost is not{Available:true} host||!host.SetDriverLocation(source,null,out error))
            {PlayerMessage(error??"The source driver runtime is unavailable.");return;}
            _driverOrdersScroll=0;_sessionDirty=true;return;
        }
        if(train.Speed>.01f){PlayerMessage("Stop before unassigning a driver.");return;}
        if(train.Driver is { } d){d.Running=false;d.VehicleKey=null;_driverPool[d.IdentityKey]=d;}
        train.Driver=null;SetDriverDcc(0);_driverOrdersScroll=0;
        _sessionDirty=true;
    }
    private void CoupleNearby()
    {
        var train=ActiveShellTrain();if(train is null||_sim is null)return;
        string reason="No matching train nearby.";
        foreach(var other in _sim.Trains.Where(t=>t!=train&&!t.Consumed).ToArray())
            if(_sim.TryCouple(train,other,out reason)){ApplyTrainPoses(train);RefreshTrainHorns();break;}
        PlayerMessage(reason);
    }
    private int _uncouplePage;
    private void LayoutMembershipControls(float x,float y,float cw,float ch)
    {
        if(HasSelectedNativeRouteManager&&_driverAuxWindow=="Driver commands"&&ActiveUiDriver() is{} actor)
        {
            DriverButton("queue-run",actor.Running?"Pause queue":"Start queue",x+30,y+130,170,40,()=>MutateDriverQueue(actor,"running"));
            DriverButton("queue-wait","Add wait (5 seconds)",x+218,y+130,210,40,()=>MutateDriverQueue(actor,"wait"));
            DriverButton("queue-clear","Clear queue",x+30,y+186,170,40,()=>MutateDriverQueue(actor,"clear"));
            DriverButton("queue-repeat",actor.Repeat?"Repeat: on":"Repeat: off",x+218,y+186,210,40,()=>MutateDriverQueue(actor,"repeat"));
            return;
        }
        var train=ActiveShellTrain();if(train is null)return;
        if(_driverAuxWindow=="Uncouple")
        {
            for(int i=0;i<5;i++)
            {
                int cut=_uncouplePage*5+i+1;if(cut>=train.Vehicles.Count)break;
                DriverButton("uncouple-"+cut,"Behind "+Fit(train.Vehicles[cut-1].Name,44),x+30,y+110+i*43,cw-60,40,()=>
                {
                    _sim!.TrySplit(train,cut,out _,out string reason);PlayerMessage(reason);
                    ApplyTrainPoses(train);_driverAuxWindow=null;RefreshTrainHorns();
                });
            }
            DriverButton("uncouple-prev","Previous",x+30,y+ch-84,120,34,()=>_uncouplePage=Math.Max(0,_uncouplePage-1));
            DriverButton("uncouple-next","Next",x+164,y+ch-84,120,34,()=>_uncouplePage=Math.Min(Math.Max(0,(train.Vehicles.Count-2)/5),_uncouplePage+1));
        }
        if(_driverAuxWindow=="Driver commands"&&train.Driver is { } d)
        {
            DriverButton("queue-run",d.Running?"Pause queue":"Start queue",x+30,y+130,170,40,()=>MutateDriverQueue(d,"running"));
            DriverButton("queue-wait","Add wait (5 seconds)",x+218,y+130,210,40,()=>MutateDriverQueue(d,"wait"));
            DriverButton("queue-clear","Clear queue",x+30,y+186,170,40,()=>MutateDriverQueue(d,"clear"));
            DriverButton("queue-repeat",d.Repeat?"Repeat: on":"Repeat: off",x+218,y+186,210,40,()=>MutateDriverQueue(d,"repeat"));
        }
    }
    private void MutateDriverQueue(DriverAssignment driver,string action)
    {
        if(driver.SourceVmOwned)
        {
            if(_gslHost is not{Available:true} host){PlayerMessage("The source driver runtime is unavailable.");return;}
            string? error=null;bool ok=action switch
            {
                "running"=>host.SetDriverRunning(driver,!driver.Running,out error),
                "clear"=>host.ClearDriverQueue(driver,out error),
                "repeat"=>host.SetDriverRepeat(driver,!driver.Repeat,out error),
                "wait"=>host.AppendDriverCommand(driver,new(){Kuid="-3:10090",Label="Wait",Properties=JsonSerializer.SerializeToElement(new{timeToWait=5.0})},out error),
                _=>false
            };
            if(!ok)PlayerMessage(error??"The original driver operation was refused.");
            else _sessionDirty=true;
            return;
        }
        switch(action)
        {
            case "running":driver.Running=!driver.Running;driver.Refusal=null;break;
            case "wait":driver.Commands.Add(new(){Kuid="-3:10090",Label="Wait 5 seconds",Properties=JsonSerializer.SerializeToElement(new{timetowait=new[]{5.0}})});break;
            case "clear":driver.Commands.Clear();driver.Index=0;driver.WaitUntil=null;driver.Running=false;SetDriverDcc(0);break;
            case "repeat":driver.Repeat=!driver.Repeat;break;
        }
        _sessionDirty=true;
    }
    /// <summary>P2.4: execute one decoded driver command from the queue. Returns an
    /// empty string when the consumer ran (the queue advances) or the named refusal;
    /// never silently advances a command whose native body is missing.</summary>
    internal string ExecuteDriverCommand(Train train, DriverAssignment driver, string kuid)
    {
        if(_sim is null)return "No native world for the driver command consumer.";
        switch(kuid)
        {
            case "-3:10081": // Couple
            {
                if (CompiledCommandRuntime83.Requested &&
                    _gslHost is { } compiledHostCouple &&
                    compiledHostCouple.TryCompiledDriverCommand(train, kuid,
                        out string compiledCoupleResult))
                {
                    LastDriverCommandResult = compiledCoupleResult;
                    return compiledCoupleResult;
                }
                string refusal="";
                bool ok=false;
                try{ok=_sim.TryAutoCouple(train,out Train? other,out refusal);}
                catch(Exception ex) when(ex is InvalidDataException or NotSupportedException or InvalidOperationException)
                {refusal="Couple command: "+ex.Message;}
                if(!ok)return "Couple command refused: "+refusal;
                ApplyTrainPoses(train);RefreshTrainHorns();
                LastDriverCommandResult="Couple: "+refusal;
                return "";
            }
            case "-3:10082": // Decouple is pending until its target's marker split succeeds.
                if (CompiledCommandRuntime83.Requested &&
                    _gslHost is { } compiledHostDecouple &&
                    compiledHostDecouple.TryCompiledDriverCommand(train, kuid,
                        out string compiledDecoupleResult))
                {
                    LastDriverCommandResult = compiledDecoupleResult;
                    return compiledDecoupleResult;
                }
                return BeginQueuedDecouple(train,driver,
                    driver.Index<driver.Commands.Count?driver.Commands[driver.Index]:null);
            case "-3:10083": // Run Around Train
            {
                string reason="Run Around Train's original compiled command is available, but its native navigation and schedule owners are not connected to this queue yet.";
                LastDriverCommandResult=reason;
                return reason;
            }
        }
        return "Command "+kuid+" needs its native consumer.";
    }
    internal string LastDriverCommandResult = "";
    private void TickDriverQueues()
    {
        if(_sim is null)return;
        foreach(var train in _sim.Trains.ToArray())
        {
            if(train.Consumed||train.Driver is not {Running:true} d||d.SourceVmOwned)continue;
            if(d.Index>=d.Commands.Count)
            {
                if(d.Repeat&&d.Commands.Count>0)d.Index=0;else{d.Running=false;continue;}
            }
            var c=d.Commands[d.Index];
            if(c.Kuid.Contains("-3:10090"))
            {
                double seconds=c.Properties.TryGetProperty("timetowait",out var w)?DriverAssignment.Number(w):0;
                if(!double.IsFinite(seconds)||seconds<0||seconds>86400){d.Refusal="Invalid wait duration.";d.Running=false;continue;}
                d.WaitUntil??=_clock+seconds;
                if(_clock>=d.WaitUntil){d.Index++;d.WaitUntil=null;}
            }
            else if(c.Kuid is "-3:10081" or "-3:10082" or "-3:10083")
            {
                // Existing application membership adapters. Original command .gs
                // and compiled .gsl bodies are present; their complete native
                // schedule/navigation ownership remains separate from these paths.
                string consumer=ExecuteDriverCommand(train,d,c.Kuid);
                if(consumer==DriverCommandPending)continue;
                if(consumer.Length==0){d.Index++;d.WaitUntil=null;d.Refusal=null;continue;}
                d.Refusal=consumer;d.Running=false;
                DebugLog.Add(DebugSeverity.Warning,"driver-queue",consumer);
            }
            else
            {
                // Preserve unknown native commands without silently advancing
                // their queue or claiming their compiled rule body has run.
                d.Refusal=$"Command {c.Kuid} needs its native consumer; queue stopped at {c.Label}.";
                d.Running=false;DebugLog.Add(DebugSeverity.Warning,"driver-queue",d.Refusal);
            }
        }
    }
}
