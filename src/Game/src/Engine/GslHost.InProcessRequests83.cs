using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Concrete window-owned UI effects only. Frame/world observation never
    /// passes through this boundary. The return value is the actual UI model/result.</summary>
    public Func<string,JsonElement,object>? InProcessWindowRequest83 {get;set;}
    private Dictionary<int,uint> inProcessConsistActors83=[];
    private HashSet<uint> inProcessCreatedConsists83=[];
    private HashSet<uint> inProcessDeletedConsists83=[];
    private List<long> inProcessOperationsPending83=[];
    private HashSet<long> inProcessOperationsDelivered83=[];
    private uint? inProcessConsistDataActor83;
    private long inProcessOperationsToken83;
    private ulong inProcessRequestPostedObserved83;

    /// <summary>Compatibility at the existing UI request boundary. Dispatch executes
    /// the real native/C# owner synchronously; it never starts a process or interprets
    /// script instructions. Error replies retain the caller's ordinary error path.</summary>
    internal string RequestInProcess83(string line,string what)
    {
        using var document=JsonDocument.Parse(line);var request=document.RootElement;
        int id=request.TryGetProperty("id",out var encodedId)?encodedId.GetInt32():0;
        try
        {
            if(!IsInProcess83)throw new InvalidOperationException("The direct request host is not initialized.");
            string command=request.GetProperty("cmd").GetString()??"";
            object result=command switch
            {
                "driver-lifecycle"=>ApplyInProcessDriverLifecycle83(request),
                "driver-player78"=>ApplyInProcessDriverPlayer83(request),
                "quickdrive-driver"=>FindInProcessQuickDriveDriver83(request),
                "quickdrive-created"=>PostInProcessQuickDriveCreated83(request),
                "quickdrive-deleted"=>PostInProcessQuickDriveDeleted83(request),
                "quickdrive-close"=>PostInProcessQuickDriveClose83(),
                "quickdrive-completion"=>ObserveInProcessQuickDriveCompletion83(request),
                "session-runtime" or "session-start" or "session-profile"=>HandleInProcessSessionRequest83(command,request),
                "session-browser83"=>HandleInProcessSessionBrowser83(request),
                "cab-controls"=>HandleInProcessCab83(request),
                "product-restrictions"=>HandleInProcessProducts83(request),
                "driver-command-menu78"=>HandleInProcessDriverMenu83(request),
                "achievement-adopt83" or "achievement-event83"=>HandleInProcessAchievementRequest83(command,request),
                "misc-tools83"=>HandleInProcessMiscTools83(request),
                "portal-enter"=>ApplyInProcessPortalEnter83(request),
                "paused-context78"=>ServiceInProcessPausedContext83(request),
                "vehicle-control"=>ApplyInProcessVehicleControl83(request),
                "coupler-service119"=>ApplyNativeCouplerService119(request),
                "sync-train-observations"=>ObserveInProcessRoster83(),
                "horn"=>ApplyInProcessHorn83(request),
                "bell"=>ApplyInProcessBell83(request),
                "control"=>ApplyInProcessControl83(request),
                "ping"=>new{host="in-process",clock=LastAuthoritativeSubmittedClock},
                _=>throw new InvalidDataException("No direct request owner for "+command+" ("+what+")."),
            };
            var reply=JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(JsonSerializer.Serialize(result))
                ??throw new InvalidDataException("A direct request owner returned no object result.");
            reply["id"]=JsonSerializer.SerializeToElement(id);reply["ok"]=JsonSerializer.SerializeToElement(true);
            return JsonSerializer.Serialize(reply);
        }
        catch(Exception failure) when(failure is InvalidOperationException or InvalidDataException or IOException or JsonException or ArgumentException or KeyNotFoundException or NotSupportedException)
        {
            Log(_logPath,"direct request refused: "+what+": "+failure.Message);
            return JsonSerializer.Serialize(new{id,ok=false,error=failure.Message});
        }
    }

    internal bool SendInProcess83(string line)
    {
        string result=RequestInProcess83(line,"asynchronous direct request");
        using var document=JsonDocument.Parse(result);
        return document.RootElement.GetProperty("ok").GetBoolean();
    }

    private object WindowInProcess83(string command,JsonElement request)
        =>(InProcessWindowRequest83??throw new InvalidOperationException(
            "The concrete window owner is not bound for "+command+"."))(command,request);
    private NativeDriverAssignmentOwner DriversInProcess83
        =>_nativeDriverOwner??NativeServiceWorld?.NativeDrivers??throw new InvalidOperationException("No native driver world is bound.");
    private DriverAssignment DriverInProcess83(JsonElement request)
        =>DriversInProcess83.Drivers.SingleOrDefault(d=>d.IdentityKey==request.GetProperty("driver").GetString())
            ??throw new InvalidDataException("The direct driver receiver no longer exists.");
    private static JsonElement ArgumentsInProcess83(object value)=>JsonSerializer.SerializeToElement(value);

    private object ApplyInProcessDriverLifecycle83(JsonElement request)
    {
        string action=request.GetProperty("action").GetString()??"";var owner=DriversInProcess83;
        if(action=="create")
        {
            var made=JsonSerializer.SerializeToElement(owner.Apply("create",request));
            return new{driver=made.GetProperty("key").GetString(),running=false,commands=0};
        }
        var driver=DriverInProcess83(request);string key=driver.IdentityKey;
        if(action is "remove" or "location" or "running" or "name" or "alert")
        {
            if(action=="remove"||action=="running"&&!request.GetProperty("running").GetBoolean())EndInProcessDriverQueue83(driver);
            owner.Apply(action,request);
        }
        else if(action is "clear" or "queue" or "append")
        {
            var commands=action=="clear"?new List<DriverCommandState>():DecodeInProcessQueue83(request.GetProperty("properties"));
            bool append=action=="append";
            if(append&&commands.Count!=1)throw new InvalidDataException("Append requires one authored command.");
            int oldIndex=driver.Index;double? oldWait=driver.WaitUntil;bool wasRunning=driver.Running;
            var preceding=driver.Commands.ToArray();
            if(append)commands=driver.Commands.Concat(commands).ToList();
            bool repeat=action=="clear"?false:driver.Repeat;
            if(action=="queue"&&request.GetProperty("properties").TryGetProperty("drivercommands.repeat",out var encoded))
                repeat=DriverAssignment.Number(encoded)!=0;
            if (!append)
            {
                // As in ApplyAuthoredSchedule98, reject invalid replacement
                // rows before surrendering the running head or its wait.
                owner.ValidateQueue98(driver,commands,repeat);
                EndInProcessDriverQueue83(driver);
            }
            owner.Apply(action=="queue"?"commands":"queue-update",ArgumentsInProcess83(new{driver=key,commands,repeat}));
            // Source AddCommand retains the currently executing command and wait.
            if(append)
            {
                // The native payload validator creates DTOs. Retain the actual
                // executing source command identity rather than replacing it with
                // a value-equal DTO when an unrelated command is appended.
                driver.Commands=[..preceding,driver.Commands[^1]];
                driver.Index=oldIndex;driver.WaitUntil=oldWait;
            }
            if(action=="queue")driver.Running=wasRunning&&driver.Commands.Count>0;
            if(action=="clear")driver.Running=false;
        }
        else if(action=="repeat")driver.Repeat=request.GetProperty("repeat").GetBoolean();
        else throw new InvalidDataException("Unknown direct driver lifecycle action: "+action);
        return new{driver=key,running=driver.Running,commands=driver.Commands.Count};
    }

    private static List<DriverCommandState> DecodeInProcessQueue83(JsonElement properties)
    {
        if(properties.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Driver queue is not a property object.");
        var rows=properties.EnumerateObject().Where(p=>int.TryParse(p.Name,out _))
            .OrderBy(p=>int.Parse(p.Name,System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        var result=new List<DriverCommandState>();
        for(int index=0;index<rows.Length;index++)
        {
            if(int.Parse(rows[index].Name,System.Globalization.CultureInfo.InvariantCulture)!=index)
                throw new InvalidDataException("Driver command property indexes are not contiguous.");
            var row=rows[index].Value;string kuid=DriverAssignment.Scalar(row.GetProperty("command"));
            var values=row.TryGetProperty("properties",out var value)?value.Clone():ArgumentsInProcess83(new{});
            result.Add(new(){Kuid=kuid,Label=DriverAssignment.Label(kuid,values),Properties=values});
        }
        return result;
    }

    private object ApplyInProcessDriverPlayer83(JsonElement request)
    {
        var driver=DriverInProcess83(request);string action=request.GetProperty("action").GetString()??"";
        var args=JsonSerializer.Deserialize<Dictionary<string,JsonElement>>(request.GetRawText())!;
        args["action"]=ArgumentsInProcess83(action=="menu"?"observe":action);
        args["sourceVmOwned"]=ArgumentsInProcess83(driver.SourceVmOwned);
        args["scriptIdentity"]=ArgumentsInProcess83(driver.NativeScriptIdentity);
        return new NativeDriverPlayerOwner78(DriversInProcess83).Apply(ArgumentsInProcess83(args));
    }

    private object FindInProcessQuickDriveDriver83(JsonElement request)
    {
        if(request.GetProperty("module").GetInt32()!=2)throw new InvalidDataException("QuickDrive driver selection is not the Driver module.");
        var assigned=request.GetProperty("assigned").EnumerateArray().Select(e=>e.GetString()).ToHashSet(StringComparer.Ordinal);
        string path=_driverLifecycleCatalog??throw new InvalidOperationException("The original driver catalog is not bound.");
        DriversInProcess83.LoadCatalog(path); // Performs the pinned source hash check.
        using var document=JsonDocument.Parse(File.ReadAllBytes(path));
        string? selected=document.RootElement.GetProperty("drivers").EnumerateArray()
            .Select(e=>e.GetProperty("kuid").GetString()).FirstOrDefault(k=>!assigned.Contains(k));
        return new{kuid=selected};
    }

    private Train TrainInProcess83(int index)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No direct train world is bound.");
        if(index<0||index>=world.Trains.Count||world.Trains[index].Consumed)
            throw new InvalidDataException("Direct request train is not a current manager.");
        return world.Trains[index];
    }
    private object ObserveInProcessRoster83()
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No direct train world is bound.");
        foreach(var pair in world.Trains.Select((t,i)=>(t,i)).Where(p=>!p.t.Consumed))
            inProcessConsistActors83[pair.i]=pair.t.NativeIdentity;
        return new{observed=inProcessConsistActors83.Count};
    }
    private object PostInProcessQuickDriveCreated83(JsonElement request)
    {
        int index=request.GetProperty("train").GetInt32();var train=TrainInProcess83(index);
        var router=NativePostedRouter??throw new InvalidOperationException("No direct posted-message router is bound.");
        inProcessConsistActors83[index]=train.NativeIdentity;
        bool posted=false;
        if(!inProcessCreatedConsists83.Contains(train.NativeIdentity))
        {
            posted=router.Post(train.NativeIdentity,0,"ConsistDataHandler","NewConsistCreated",500);
            if(!posted)throw new InvalidOperationException("The native new-consist packet was refused.");
            inProcessCreatedConsists83.Add(train.NativeIdentity);
        }
        return new{posted};
    }
    private object PostInProcessQuickDriveDeleted83(JsonElement request)
    {
        RetireInProcessVehicleOwners83();
        if(request.TryGetProperty("createdDriverIdentityKey",out var key)&&key.ValueKind==JsonValueKind.String&&
           DriversInProcess83.Drivers.Any(d=>d.IdentityKey==key.GetString()))
            throw new InvalidOperationException("The created driver's actual instance must be removed before its consist notification.");
        if(request.TryGetProperty("postNotification",out var value)&&!value.GetBoolean())
            return new{posted=false};

        int index=request.GetProperty("train").GetInt32();
        if(!inProcessConsistActors83.TryGetValue(index,out uint sender))
        {
            var world=NativeServiceWorld??throw new InvalidOperationException("No native consist world is bound.");
            if(index<0||index>=world.Trains.Count||!world.Trains[index].Consumed||world.Trains[index].NativeIdentity is 0 or uint.MaxValue)
                throw new InvalidDataException("The deleted consist's actual retired native identity is unavailable.");
            sender=world.Trains[index].NativeIdentity;inProcessConsistActors83[index]=sender;
        }
        bool posted=false;
        if(!inProcessDeletedConsists83.Contains(sender))
        {
            posted=(NativePostedRouter??throw new InvalidOperationException("No direct posted-message router is bound."))
                .Post(sender,0,"ConsistDataHandler","ConsistDeleted",500);
            if(!posted)throw new InvalidOperationException("The native deleted-consist packet was refused.");
            inProcessDeletedConsists83.Add(sender);
        }
        return new{posted};
    }
    private object PostInProcessQuickDriveClose83()
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No direct world is bound.");
        var router=NativePostedRouter??throw new InvalidOperationException("No direct posted-message router is bound.");
        uint actor=inProcessConsistDataActor83??=AdmitInProcessServiceActor83("script-library:401543:1180:0","ConsistDataHandler",
            "8f62ec54d30b0fe3c2863f8b8a6d121ce327ea3187c4e814d220629d976d0d1e");
        long token=checked(inProcessOperationsToken83+1);
        if(!router.Post(actor,0,"ConsistDataHandler","OperationsComplete",500))
            throw new InvalidOperationException("The native operations-complete packet was refused.");
        inProcessOperationsToken83=token;inProcessOperationsPending83.Add(token);return new{token};
    }
    internal Action? QuickDriveDerailHelp98 { get; set; }

    internal void ObserveInProcessRequestPosted83(IReadOnlyList<NativeScriptRouter.Delivery> deliveries)
    {
        if(deliveries.Count==0)return;
        ObserveDirectIndustryMessages83(deliveries);
        ObserveInProcessPortalMessages83(deliveries);
        ObserveInProcessVehiclePfx83(deliveries);
        foreach(var delivery in deliveries.Where(d=>d.Sequence>inProcessRequestPostedObserved83))
        {
            ObserveDirectDriverDomainPosted83(delivery);
            if(delivery.Message.Major=="Vehicle"&&delivery.Message.Minor=="Coupler breakage")
                CouplerStrainBreak98?.Invoke(delivery.Message.Source);
            var message=delivery.Message;
            if (message.Major == "Vehicle" && message.Minor == "Derailed")
                QuickDriveDerailHelp98?.Invoke();
            if(inProcessConsistDataActor83 is uint handler&&IsQuickDriveCompletion98(message,handler))
            {
                if(inProcessOperationsPending83.Count==0)throw new InvalidDataException("Native QuickDrive completion has no pending operation.");
                long token=inProcessOperationsPending83[0];inProcessOperationsPending83.RemoveAt(0);
                inProcessOperationsDelivered83.Add(token);
            }
            inProcessRequestPostedObserved83=delivery.Sequence;
        }
    }
    private static bool IsQuickDriveCompletion98(NativePostedMessages.Message message,uint handler)
        =>message.Source==handler&&message.Destination==0&&message.Major=="ConsistDataHandler"&&message.Minor=="OperationsComplete";

    private object ObserveInProcessQuickDriveCompletion83(JsonElement request)
    {
        long token=request.GetProperty("token").GetInt64();
        if(token<=0||token>inProcessOperationsToken83)throw new InvalidDataException("QuickDrive completion token was never posted.");
        return new{delivered=inProcessOperationsDelivered83.Contains(token)};
    }

    private object ApplyInProcessVehicleControl83(JsonElement request)
    {
        if(TryRunningNumberControl129(request,out object runningNumber))return runningNumber;
        var command=ReadOriginalVehicleCommand119(request);
        if(!(NativeServiceWorld??throw new InvalidOperationException("No native vehicle world is bound.")).ApplyVehicleCommand(command))
            throw new InvalidDataException("Native vehicle control was refused: "+command.Method);
        NotifyDirectAchievementActivity83(cab:false);
        return new{applied=true};
    }
    private object ApplyInProcessHorn83(JsonElement request)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No native horn world is bound.");
        uint manager;
        if(request.TryGetProperty("nativeIdentity",out var identity))manager=identity.GetUInt32();
        else
        {
            int index=request.GetProperty("train").GetInt32();
            if(index<0||index>=world.Trains.Count||world.Trains[index].Consumed)throw new InvalidDataException("SoundHorn has no current source Train receiver.");
            manager=world.Trains[index].NativeIdentity;
        }
        SoundHornInProcess83(manager);
        NotifyDirectAchievementActivity83(cab:false);
        return new{applied=true};
    }
    private object ApplyInProcessBell83(JsonElement request)
    {
        if(DispatchCompiledBell(request.GetProperty("train").GetInt32(),request.GetProperty("on").GetBoolean())!=CompiledCommandOutcome.Handled)
            throw new InvalidOperationException("The actual compiled bell owner refused the request.");
        NotifyDirectAchievementActivity83(cab:false);
        return new{applied=true};
    }
    private object ApplyInProcessControl83(JsonElement request)
    {
        float? Float(string name)=>request.TryGetProperty(name,out var value)&&value.ValueKind!=JsonValueKind.Null?value.GetSingle():null;
        bool? Bool(string name)=>request.TryGetProperty(name,out var value)&&value.ValueKind!=JsonValueKind.Null?value.GetBoolean():null;
        int? mode=(request.TryGetProperty("autopilotMode",out var encoded)||request.TryGetProperty("ap",out encoded))&&encoded.ValueKind!=JsonValueKind.Null?encoded.GetInt32():null;
        (int Edge,float T)? target=null;
        if(request.TryGetProperty("target",out var point)&&point.ValueKind==JsonValueKind.Object)
            target=((point.TryGetProperty("edge",out var edge)?edge:point.GetProperty("e")).GetInt32(),point.GetProperty("t").GetSingle());
        ApplyDirectControlRequest89(request,new CompiledCommandEffects83.CompiledControlDemand(
            Float("dcc"),Bool("head"),Bool("highbeam")??Bool("high"),Bool("ditchFlashing")??Bool("ditch"),mode,target?.Edge,target?.T,
            (request.TryGetProperty("clearTarget",out var clear)||request.TryGetProperty("clear_target",out clear))&&clear.GetBoolean()));
        NotifyDirectAchievementActivity83(cab:false);
        return new{applied=true};
    }
}
