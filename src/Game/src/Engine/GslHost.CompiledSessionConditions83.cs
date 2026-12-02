using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Source coroutine locals, not captured oracle answers. A condition listens
    // throughout its active child cycle; notifications are not lost just because
    // a child currently owns the runnable program counter.
    private sealed record DirectCondition83(string SessionId,int RuleIndex,string ClassName,string LibrarySha256,
        long ActivationSerial,ulong Cursor,bool Pending,uint[] SniffedManagers,uint[] Trains,string? JunctionName,double ReadyAfter=0,
        float PollInterval=0,double PollDue=0,bool PollValue=false,GeneratedJunctionState83? GeneratedJunction=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] GeneratedStopStartState89? StopStart=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] TriggerSourceState90? TriggerSource=null);
    private Dictionary<string,DirectCondition83> directConditions83=new(StringComparer.Ordinal);
    private Dictionary<string,string> directConditionObjectNames83=new(StringComparer.Ordinal);
    private string? directConditionNameSession83;
    private static bool IsNativeAuthoredCondition83(string name)=>name is "SPADCheck" or "WaitDerailmentRule" or "WaitTrainStopStart"
        or "MultiJunctionAlignCheck" or "WaitHTMLPagesRule" or "ConsistCheckRule" or "TriggerCheckRule" or "ResourceCheckRule" or "SpeedingCheck" or WaitCameraRule98.Class or WaitHudClickRule98.Class or DisabledHudNotifyRule98.Class or WaitDriverRules98.DriverClass or WaitWaybillRule98.Class or MultiResourceRule98.Class;
    private static string ConditionKey83(string session,int rule)=>session+":"+rule.ToString(CultureInfo.InvariantCulture);
    private IReadOnlyList<NativeProductionWorld.Manager> ConditionManagers83()=>
        (NativeServiceWorld?.NativeWorld??throw new InvalidOperationException("Authored predicate has no actual native world.")).Managers;
    private static uint ConditionManagerIdentity83(NativeProductionWorld.Manager manager)=>manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
    private static float ConditionVelocity83(TrainVehicle car)
    {
        var force=car.SourceGeometry?.Motion??throw new InvalidOperationException("Authored velocity has no original force owner.");
        return force.MassKg>0?(float)(force.MomentumKgMps/force.MassKg):0;
    }
    private IReadOnlyList<SourceAuthoredVehicleFilterInput83> ConditionMembers83(NativeProductionWorld.Manager manager)
    {
        // VehicleTypesInfo/DriversInfo inherit SpecificVehiclesInfo and their
        // original virtual predicates participate in the train filter.
        EnsureDirectDriverAssetNames83();
        var driver=SourceActiveDriverSelection90.Select(NativeServiceWorld!,manager.Key);
        string? assetName=driver is null?null:directDriverAssetNames83.GetValueOrDefault(driver.Kuid);
        return manager.Members.Select(car=>new SourceAuthoredVehicleFilterInput83(car.SourceKey,car.Name,car.Name,DirectVehicleAssetName83(car),assetName,driver?.VehicleKey)).ToArray();
    }
    private void BeginNativeAuthoredCondition83(CompiledSessionConditionRequest83 request,bool sourceActivation=false)
    {
        if (request.ClassName == StationVisitRule98.Class)
        {
            BeginStationMonitor98(request);
            return;
        }
        if(!IsNativeAuthoredCondition83(request.ClassName))return;
        var catalog=compiledSessions83?.Catalog??throw new InvalidOperationException("No authored source catalogue.");
        if(!catalog.SessionMap.TryGetValue(request.SessionId,out var session)||session.Rule(request.RuleIndex)is not{}rule||rule.ScriptClass!=request.ClassName)
            throw new InvalidDataException("Native condition has no exact authored rule receiver.");
        // Junctions resolve their pinned route actors through the native graph;
        // they do not require another profile's vehicle/scenery placement table.
        if(directConditionNameSession83!=request.SessionId&&request.ClassName is not ("MultiJunctionAlignCheck" or WaitCameraRule98.Class or WaitHudClickRule98.Class or DisabledHudNotifyRule98.Class or WaitDriverRules98.DriverClass or WaitWaybillRule98.Class))
        {directConditionObjectNames83=ReadNativeConditionObjectNames83(request.SessionId);directConditionNameSession83=request.SessionId;}
        if(sourceActivation&&request.ClassName=="WaitTrainStopStart")
        {
            var owned=new DirectCondition83(request.SessionId,request.RuleIndex,request.ClassName,rule.LibrarySha256??throw new InvalidDataException("No original StopStart source hash."),request.ActivationSerial,request.ActivatedAfter,false,[],[],null);
            directConditions83[ConditionKey83(request.SessionId,request.RuleIndex)]=owned;
            BeginNativeStopStart89(owned,request.Properties);return;
        }
        if(sourceActivation&&request.ClassName=="TriggerCheckRule")
        {
            var owned=new DirectCondition83(request.SessionId,request.RuleIndex,request.ClassName,rule.LibrarySha256??throw new InvalidDataException("No original Trigger source hash."),request.ActivationSerial,request.ActivatedAfter,false,[],[],null);
            directConditions83[ConditionKey83(request.SessionId,request.RuleIndex)]=owned;
            BeginNativeTriggerSource90(owned,request.Properties);return;
        }
        var managers=request.ClassName=="WaitTrainStopStart"?ConditionManagers83().Select(ConditionManagerIdentity83).ToArray():[];
        float interval=request.ClassName is "ResourceCheckRule" or "ConsistCheckRule" or MultiResourceRule98.Class?1:
            request.ClassName=="SpeedingCheck"?(CompiledSessionRandomRange83??throw new InvalidOperationException("Original speeding monitor has no source RNG."))(
                BitConverter.UInt32BitsToSingle(1063675494),BitConverter.UInt32BitsToSingle(1066192077)):0;
        if(!float.IsFinite(interval)||interval<0||request.ClassName=="SpeedingCheck"&&(interval<.9f||interval>1.1f))throw new InvalidDataException("Original monitor RNG returned an invalid interval.");
        directConditions83[ConditionKey83(request.SessionId,request.RuleIndex)]=new(request.SessionId,request.RuleIndex,request.ClassName,
            rule.LibrarySha256??throw new InvalidDataException("Native predicate has no original source body hash."),request.ActivationSerial,request.ActivatedAfter,false,managers,[],null,
            PollInterval:interval,PollDue:LastAuthoritativeSubmittedClock);
        if (request.ClassName is WaitHudClickRule98.Class or DisabledHudNotifyRule98.Class)
            AdmitDirectRuleActor83(request.SessionId,request.RuleIndex,request.ClassName);
        if(request.ClassName=="MultiJunctionAlignCheck")
        {
            AdmitDirectRuleActor83(request.SessionId,request.RuleIndex,request.ClassName);
            string key=ConditionKey83(request.SessionId,request.RuleIndex);
            var generated=BindGeneratedJunction83(directConditions83[key],request.Properties,start:true);
            directConditions83[key]=directConditions83[key]with{GeneratedJunction=generated.Capture()};
        }
    }
    private void EndNativeAuthoredConditionCycle83(CompiledSessionConditionRequest83 request)
    {
        string key=ConditionKey83(request.SessionId,request.RuleIndex);
        if(directConditions83.TryGetValue(key,out var generated)&&generated.GeneratedJunction is{}continuation)
        {directConditions83[key]=generated with{Pending=false,ReadyAfter=0,GeneratedJunction=continuation with{CycleComplete=true,Ready=false}};return;}
        if(directConditions83.TryGetValue(key,out var state))directConditions83[key]=state with{
            Pending=state.ClassName=="SPADCheck"?false:state.Pending,
            ReadyAfter=state.ClassName switch
            {
                "SPADCheck" => 0,
                "SpeedingCheck" => state.PollDue,
                _ => LastAuthoritativeSubmittedClock+1,
            }};
    }
    private void ConsumeNativeAuthoredCondition83(CompiledSessionConditionRequest83 request)
    {
        string key=ConditionKey83(request.SessionId,request.RuleIndex);
        if(directConditions83.TryGetValue(key,out var state)&&state.ClassName!="SPADCheck")directConditions83[key]=state with{Pending=false,
            GeneratedJunction=state.GeneratedJunction is{}generated?generated with{Ready=false}:null};
    }
    private DirectCondition83 CurrentNativeCondition83(CompiledSessionConditionRequest83 request)
    {
        string key=ConditionKey83(request.SessionId,request.RuleIndex);
        if(!directConditions83.TryGetValue(key,out var state)||state.ActivationSerial!=request.ActivationSerial)
        {BeginNativeAuthoredCondition83(request);state=directConditions83[key];}
        // Direct source fixtures can supply genuine router packets without
        // routing them through the host pump. Production observes them once at
        // delivery; the cursor makes the two entrances idempotent.
        foreach(var message in request.Events.Where(e=>e.Sequence>state.Cursor).OrderBy(e=>e.Sequence))
        {ObserveNativeCondition83(key,message);state=directConditions83[key];}
        return state;
    }
    private void ObserveNativeAuthoredConditionEvent83(CompiledRuleEvent83 message)
    {foreach(string key in directConditions83.Keys.ToArray())ObserveNativeCondition83(key,message);}
    private void ObserveNativeCondition83(string key,CompiledRuleEvent83 message)
    {
        var state=directConditions83[key];
        if(message.Sequence==0||message.Sequence<=state.Cursor)return;
        if(state.TriggerSource is not null)return; // source Object handler consumes the actual durable prefix after drain
        if(state.StopStart is not null)return; // receiver update consumes existing durable typed prefix after drain
        state=state with{Cursor=message.Sequence};
        bool matches=state.ClassName switch
        {
            "WaitDerailmentRule"=>message.Major=="Vehicle"&&message.Minor=="Derailed",
            "SPADCheck"=>message.Major=="Train"&&message.Minor=="Entered red signal notify",
            "WaitTrainStopStart"=>message.Major=="Train"&&message.Minor is "StoppedMoving" or "StartedMoving",
            "TriggerCheckRule"=>message.Major=="Object"&&message.Minor is "Enter" or "Leave",
            "MultiJunctionAlignCheck"=>message.Major=="Junction"&&message.Minor=="Toggled"||
                state.GeneratedJunction is not null&&message.Major=="Timer"&&message.Minor=="Tick"&&
                message.Source==GeneratedJunctionActor83(state)&&message.Destination==message.Source,
            WaitWaybillRule98.Class=>message.Major=="WaybillManager",
            WaitDriverRules98.DriverClass=>message.Major=="Train",
            WaitCameraRule98.Class=>message.Major=="Camera",
            WaitHudClickRule98.Class or DisabledHudNotifyRule98.Class=>message.Major=="Browser-URL",
            "WaitHTMLPagesRule"=>message.Major is "DisplayHTMLPagesRule" or "DisplayHTMLPagesRuleDone",
            _=>false,
        };
        if(!matches){directConditions83[key]=state;return;}
        if(compiledSessions83?.Sessions.TryGetValue(state.SessionId,out var session)!=true||session.State!=CompiledSessionState83.Active||
            !session.Rules.Values.Any(r=>r.RuleIndex==state.RuleIndex&&r.State is CompiledSessionRuleState83.Ready or CompiledSessionRuleState83.Waiting))
        {directConditions83[key]=state;return;}
        var descriptor=compiledSessions83.Catalog.SessionMap[state.SessionId].Rule(state.RuleIndex)!;
        var p=JsonSerializer.SerializeToElement(descriptor.Properties??new());


        if (state.ClassName==WaitWaybillRule98.Class)
        {
            var receiver=session.Rules.Values.Single(rule=>rule.RuleIndex==state.RuleIndex);
            string minor=WaitWaybillRule98.WaitForOpen(p)?"WaybillsWindowShown":"WaybillsWindowHidden";
            state=state with{Pending=CompiledSessionRuntime83.CanReceiveCameraWait98(receiver) && message.Minor==minor,ReadyAfter=0};
            CompiledSessionRuntime83.RequestDriverPacketWake98(receiver);
            directConditions83[key]=state;
            return;
        }
        if (state.ClassName==WaitDriverRules98.DriverClass)
        {
            if (MatchDriverTrainPacket98(message))
            {
                var receiver=session.Rules.Values.Single(rule=>rule.RuleIndex==state.RuleIndex);
                string expected=WaitDriverRules98.WaitForBoarding(p)?"DriverBoarded":"DriverLeft";
                if (CompiledSessionRuntime83.CanReceiveCameraWait98(receiver) && message.Minor==expected)
                    state=state with{Pending=true,ReadyAfter=0};
                CompiledSessionRuntime83.RequestDriverPacketWake98(receiver);
            }
            directConditions83[key]=state;
            return;
        }
        if (state.ClassName is WaitHudClickRule98.Class or DisabledHudNotifyRule98.Class)
        {
            var receiver=session.Rules.Values.Single(rule=>rule.RuleIndex==state.RuleIndex);
            if (message.Destination==0 || message.Destination==AdmitDirectRuleActor83(state.SessionId,state.RuleIndex,state.ClassName))
            {
                bool receive=CompiledSessionRuntime83.CanReceiveCameraWait98(receiver);
                if (state.ClassName==DisabledHudNotifyRule98.Class)
                {
                    state=state with{Pending=receive && DisabledHudNotifyRule98.Match(p,message.Minor),ReadyAfter=0};
                    CompiledSessionRuntime83.RequestDriverPacketWake98(receiver);
                }
                else if (receive && WaitHudClickRule98.Match(p,message.Minor) is bool matched)
                {
                    state=state with{Pending=matched,ReadyAfter=0};
                    CompiledSessionRuntime83.RequestDriverPacketWake98(receiver);
                }
            }
            directConditions83[key]=state;
            return;
        }
        if (state.ClassName==WaitCameraRule98.Class)
        {
            var receiver=session.Rules.Values.Single(rule=>rule.RuleIndex==state.RuleIndex);
            if (CompiledSessionRuntime83.CanReceiveCameraWait98(receiver) &&
                WaitCameraRule98.Matches(p,message,ResolveWaitCameraVehicle98))
                state=state with{Pending=true,ReadyAfter=0};
            directConditions83[key]=state;
            return;
        }
        var managers=ConditionManagers83();var manager=managers.SingleOrDefault(m=>ConditionManagerIdentity83(m)==message.Source);
        switch(state.ClassName)
        {
            case "WaitDerailmentRule" when message.Major=="Vehicle"&&message.Minor=="Derailed":
                if(managers.SelectMany(m=>m.Members).Any(c=>c.NativeIdentity==message.Source))state=state with{Pending=true};
                break;
            case "SPADCheck" when message.Major=="Train"&&message.Minor=="Entered red signal notify"&&manager is not null:
                var control=manager.ManagerGraph.State;
                if(NativeTrainControl.AllowsUserControl((int)control.ControlType,NativeServiceWorld!.DriverOwnerFor(manager.Key).IsLive(),control.ForceEnabled==1))
                    state=state with{Pending=true};
                break;
            case "WaitTrainStopStart" when message.Major=="Train"&&message.Minor is "StoppedMoving" or "StartedMoving":
                if(manager is not null&&state.SniffedManagers.Contains(message.Source))
                {
                    bool stopping=CompiledSessionProperties83.Find(p,"startstop/")is{}stopSettings&&CompiledSessionProperties83.Flag(stopSettings,"genericboolhandler.boolvalue");
                    bool valid=SourceAuthoredTrainFilter83.Parse(CompiledSessionProperties83.Find(p,"trainfilter/")??p,"trainfilter/").MatchesTrain(ConditionMembers83(manager));
                    state=state with{Pending=valid&&(message.Minor=="StoppedMoving")==stopping};
                }
                break;
            case "TriggerCheckRule" when message.Major=="Object"&&message.Minor is "Enter" or "Leave"&&manager is not null:
                string? trigger=ConditionObjectName83(message.Destination);
                var triggersSettings=CompiledSessionProperties83.Find(p,"triggerslist/")??p;
                var names=CompiledSessionProperties83.Find(triggersSettings,"triggerslist/triggerslist");
                if(trigger is null||names is not{}list||!list.EnumerateObject().Any(n=>CompiledSessionProperties83.Scalar(n.Value)==trigger))break;
                if(!SourceAuthoredTrainFilter83.Parse(CompiledSessionProperties83.Find(p,"trainfilter/")??p,"trainfilter/").MatchesTrain(ConditionMembers83(manager)))break;
                var trains=state.Trains.ToList();
                if(message.Minor=="Leave")trains.Remove(message.Source);
                else if(!trains.Contains(message.Source))
                {
                    bool directional=CompiledSessionProperties83.Flag(triggersSettings,"directionalmode");
                    if(!directional||ConditionDirectionalCheck83(manager,CompiledSessionProperties83.Flag(triggersSettings,"trackdirection")))trains.Add(message.Source);
                }
                state=state with{Trains=trains.ToArray()};break;
            case "MultiJunctionAlignCheck" when state.GeneratedJunction is not null:
                var generated=BindGeneratedJunction83(state,p);
                string? sourceName=message.Major=="Junction"?ConditionObjectName83(message.Source):null;
                generated.Deliver(message.Major,message.Minor,sourceName);
                state=state with{Pending=generated.Ready,JunctionName=sourceName??state.JunctionName,GeneratedJunction=generated.Capture()};
                break;
            case "MultiJunctionAlignCheck" when message.Major=="Junction"&&message.Minor=="Toggled":
                string? name=ConditionObjectName83(message.Source);
                if(name is not null&&SourceAuthoredNativePredicates83.Junctions(p,ConditionJunctionDirection83,name))state=state with{Pending=true,JunctionName=name};
                break;
            case "WaitHTMLPagesRule":
                var group=CompiledSessionProperties83.Find(p,"waitpage/")??p;
                bool done=(int)CompiledSessionProperties83.Number(group,"radiobuttongrouphandler.currentselection")==1;
                string handlerPath=done?"waitpage/waitpageopen/item/":"waitpage/waitpagedone/item/";
                // CheckListGroupHandler.SetProperties applies the saved sub-handler copy after the inherited load.
                var handler=CompiledSessionProperties83.Find(group,"checklistgrouphandler.subhandlers") is { } savedHandlers
                    ? CompiledSessionProperties83.Find(savedHandlers,handlerPath)??CompiledSessionProperties83.Find(group,handlerPath)
                    : CompiledSessionProperties83.Find(group,handlerPath);
                var strings=handler is{}h?CompiledSessionProperties83.Find(h,"genericstringhandler.stringlist"):null;
                string target=strings is{}values&&values.ValueKind==JsonValueKind.Object&&values.TryGetProperty("0",out var text)?CompiledSessionProperties83.Scalar(text):"";
                if(message.Major==(done?"DisplayHTMLPagesRuleDone":"DisplayHTMLPagesRule")&&message.Minor==target)state=state with{Pending=true};
                break;
        }
        directConditions83[key]=state;
    }
    private bool ConditionDirectionalCheck83(NativeProductionWorld.Manager manager,bool direction)
    {
        if(manager.Members.Count==0)return false;
        float trainVelocity=ConditionVelocity83(manager.Members[0]);
        var car=trainVelocity>0?manager.Members[0]:manager.Members[^1];
        return (ConditionVelocity83(car)>0)==direction;
    }
    private string? ConditionObjectName83(uint identity)
    {
        // Junction/Toggled is sent by the attached GS Junction identity, not
        // its separate primary MapObject ledger identity (changed4e3900).
        if(NativeServiceWorld?.SourceTrackGraph is{}graph&&graph.TryJunction(identity,out var junction))
        {
            var route=RouteObjects.FirstOrDefault(o=>o.VmKey==junction.Source.CanonicalKey);
            if(route is not null)return DirectSessionObjectName83(route.VmKey,route.MapName);
        }
        if(NativeServiceWorld?.MapObjectIdentities is not{}ledger||!ledger.TryFromNativeId(identity,out string id))return null;
        if(compiledProfileObjects83.TryGetValue(id,out var actor) &&
            actor is { Kind:"trigger",ClassName:"Trigger",Kuid:"-1:6132",Name:{ } admittedName })
            return admittedName;
        if(directConditionObjectNames83.TryGetValue(id,out string? name))return name;
        var source=RouteObjects.FirstOrDefault(o=>o.VmKey=="route:"+id);
        if(source is not null)return DirectSessionObjectName83(source.VmKey,source.MapName);
        directSessionNativeNames83??=NativeMapNameSource.Load(compiledSignalMapDir83);
        return directSessionNativeNames83.TryActor("route:"+id,out var original)?original.Name:null;
    }
    private Dictionary<string,string> ReadNativeConditionObjectNames83(string sessionId)
    {
        ValidateUserSessionWorld93();
        string physicalSessionId=userSessionLaunch93?.PhysicalProfileId(sessionId)??sessionId;
        string root=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..",".."));
        string map = Path.GetFileName(Path.TrimEndingDirectorySeparator(compiledSignalMapDir83));
        string index = RouteCatalogues98.AuthoredProfiles98(root, map)?.Placements ??
            Path.Combine(root, "catalog", "authored_session_placements.json");
        using var catalog=JsonDocument.Parse(File.ReadAllBytes(index));
        var matches=catalog.RootElement.GetProperty("profiles").EnumerateArray().Where(r=>r.GetProperty("id").GetString()==physicalSessionId).ToArray();
        if(matches.Length!=1||compiledSessions83?.Catalog.SessionMap.TryGetValue(sessionId,out var source)!=true||source.SourceSha256!=matches[0].GetProperty("sourceSha256").GetString())
            throw new InvalidDataException("Native condition profile names have no exact original placement source.");
        var row=matches[0];string path=Path.GetFullPath(Path.Combine(root,row.GetProperty("placementPath").GetString()!));
        if(!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original condition placement path escaped assets.");
        byte[] raw=File.ReadAllBytes(path);
        if(!Convert.ToHexString(SHA256.HashData(raw)).Equals(row.GetProperty("placementSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Original condition name source hash differs.");
        using var placement=JsonDocument.Parse(raw);string kuid=row.GetProperty("kuid").GetString()!;
        var names=placement.RootElement.GetProperty("semantics").GetProperty("objects").EnumerateArray().ToDictionary(
            o=>"profile:"+kuid+":"+o.GetProperty("recordId").GetInt32(),o=>o.GetProperty("placement").GetProperty("name").GetString()??"",StringComparer.Ordinal);
        if(CurrentSession?.Id==sessionId)
            foreach(var actor in compiledProfileObjects83.Values)
                if(actor is {Kind:"trigger",Kuid:"-1:6132",Name:{ } name})
                    names.TryAdd(actor.RouteObjectId,name);
        return names;
    }
    private int? ConditionJunctionDirection83(string name)
    {
        var graph=NativeServiceWorld?.SourceTrackGraph;
        var candidates=RouteObjects.Where(o=>o.Kind.Contains("junction",StringComparison.OrdinalIgnoreCase)&&DirectSessionObjectName83(o.VmKey,o.MapName)==name)
            .Select(o=>graph is not null&&graph.TryJunction(o.VmKey,out var j)?j:null).Where(j=>j is not null).DistinctBy(j=>j!.Identity).ToArray();
        return candidates.Length==1?candidates[0]!.Control.Direction:null;
    }
    private Dictionary<string,string>? _conditionProductNames98;
    private string? ConditionProductName98(string kuid)
    {
        if(_conditionProductNames98 is null)
        {
            string local=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..",".."));
            using var catalogue=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(local,"backend","vehicle-details-products78.json")));
            var root=catalogue.RootElement;
            if(root.GetProperty("schema").GetString()!="original-vehicle-details-products/1")
                throw new InvalidDataException("Original product names catalogue differs.");
            var names=root.GetProperty("assets").EnumerateObject()
                .ToDictionary(entry=>entry.Value.GetProperty("kuid").GetString()!,
                    entry=>entry.Value.GetProperty("config").GetProperty("username").GetString()!,StringComparer.Ordinal);
            foreach(var alias in root.GetProperty("aliases").EnumerateObject())
                names[alias.Name]=names[alias.Value.GetString()!];
            _conditionProductNames98=names;
        }
        return _conditionProductNames98.GetValueOrDefault(kuid);
    }

    private SourceAuthoredProductQueueInput83? ConditionProductQueue83(string name,string queueName)
    {
        var cars=ConditionManagers83().SelectMany(m=>m.Members).Where(c=>c.Name==name).ToArray();
        if(cars.Length==1)
        {
            var queue=cars[0].Dynamics.Products?.Queues.SingleOrDefault(q=>q.Name==queueName);
            if(queue is null)return null;
            return ReadConditionProductQueue98(queue.Quantity,queue.ProductKuid);
        }
        var industries=NativeServiceWorld?.IndustrySource83?.Industries.Where(i=>i.Name==name).ToArray();
        if(industries?.Length!=1)return null;
        var source=industries[0];EnsureDirectIndustryActors83();EnsureDirectIndustryLoading83();
        var row=directIndustryLoading83!.Capture().Queues.SingleOrDefault(q=>q.Industry==source.RecordOffset&&q.Name==queueName);
        return row is null?null:ReadConditionProductQueue98(row.Quantity,row.Product);
    }

    private static SourceAuthoredProductQueueInput83 ReadConditionProductQueue98(uint quantity,string? product)
    {
        var products=new Dictionary<string,int>();
        int count=checked((int)quantity);
        // GetProductList lists stock currently present, independently of the
        // queue's configured product filter and capacity.
        if(count>0&&product is not null)products.Add(product,count);
        return new(count,products);
    }
    private bool? EvaluateNativeAuthoredCondition83(CompiledSessionConditionRequest83 request)
    {
        if (request.ClassName == NavigationRules98.DisplayClass) return EvaluateNavigationDisplay98(request);
        if(!IsNativeAuthoredCondition83(request.ClassName))return null;
        var state=CurrentNativeCondition83(request);
        if(state.TriggerSource is not null)throw new InvalidOperationException("Original Trigger is Object-delivery owned, not a polled train-list predicate.");
        if(state.StopStart is not null)throw new InvalidOperationException("Original StopStart is packet-owned, not a polled ReadyAfter predicate.");
        if(LastAuthoritativeSubmittedClock<state.ReadyAfter)return false;
        if(state.PollInterval>0&&LastAuthoritativeSubmittedClock<state.PollDue)return state.PollValue;
        bool value=request.ClassName switch
        {
            "SPADCheck" or "WaitDerailmentRule" or "WaitTrainStopStart" or "WaitHTMLPagesRule" or "MultiJunctionAlignCheck" or WaitCameraRule98.Class or WaitHudClickRule98.Class or DisabledHudNotifyRule98.Class or WaitDriverRules98.DriverClass or WaitWaybillRule98.Class=>state.Pending,
            "TriggerCheckRule"=>state.Trains.Length>0,
            "ConsistCheckRule"=>SourceAuthoredNativePredicates83.Consist(request.Properties,ConditionManagers83().Select(ConditionMembers83).ToArray()),
            MultiResourceRule98.Class=>MultiResourceRule98.Condition(request.Properties,ConditionProductQueue83,ConditionProductName98),
            "ResourceCheckRule"=>SourceAuthoredNativePredicates83.Resource(request.Properties,ConditionProductQueue83,ConditionProductName98),
            "SpeedingCheck"=>ConditionManagers83().Any(m=>
            {
                var control=m.ManagerGraph.State;if(control.ControlType!=1||m.Members.Count==0)return false;
                float speed=ConditionVelocity83(m.Members[0]);
                float tolerance=(float)CompiledSessionProperties83.Number(request.Properties,SourceSpeedingCheck98.ToleranceTag,SourceSpeedingCheck98.DefaultTolerance);
                return SourceSpeedingCheck98.IsSpeeding(speed,control.Advisory,control.Limit,tolerance);
            }),
            _=>throw new InvalidDataException("No native authored predicate: "+request.ClassName)
        };
        if(state.PollInterval>0)directConditions83[ConditionKey83(request.SessionId,request.RuleIndex)]=state with{
            PollDue=LastAuthoritativeSubmittedClock+state.PollInterval,PollValue=value};
        return value;
    }
}
