using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private bool OwnsNativeTrigger90(string id,int index)=>directConditions83.TryGetValue(ConditionKey83(id,index),out var s)&&s.ClassName=="TriggerCheckRule"&&s.TriggerSource is not null;
    private uint TriggerRuleActor90(DirectCondition83 s)
    {
        string key="session:"+s.SessionId+":rule:"+s.RuleIndex.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if(!directRuleActors83.TryGetValue(key,out var a)||a.ClassName!=s.ClassName||a.LibrarySha256!=s.LibrarySha256)
            throw new InvalidDataException("Original Trigger lost its canonical source rule actor.");
        return a.Identity;
    }
    private string[] TriggerRuleSourceKeys90(string sessionId,string name,TrainSim? candidateWorld=null)
    {
        if(string.IsNullOrEmpty(name))return [];
        var keys=RouteObjects.Where(o=>o.Kind=="trigger"&&DirectSessionObjectName83(o.VmKey,o.MapName??o.Name)==name).Select(o=>o.VmKey).ToList();
        if(ActiveInProcessRestoreContext83 is{} candidate)
            return DetachedTriggerSourceKeys25.Resolve(candidate.Assets,name,keys);
        else if(CurrentSession is{Bound:true} profile)
        {
            if(profile.Id!=sessionId)throw new InvalidDataException("Original Trigger profile differs from the loaded source world.");
            keys.AddRange(CurrentNamedProfileObjects15(sessionId,"trigger","Trigger","-1:6132")
                .Where(trigger=>trigger.Name==name).Select(trigger=>trigger.Key));
        }
        if((candidateWorld??NativeServiceWorld)is{SourceMapTargetRegistryVersion83:>=5,AuthoredGeometry:{} geometry})
            keys.AddRange(candidateWorld is null && NativeTriggerEvents is { } registered
                ? registered.SupplementalTriggerIds98(name)
                : NativeMissingMapTriggers118.Load(compiledSignalMapDir83,geometry.Route.Source)
                    .Where(row=>row.Name==name).Select(row=>row.Object.Id));
        return keys.Distinct(StringComparer.Ordinal).ToArray();
    }
    private uint[] ResolveTriggerRuleSniffs90(string id,JsonElement properties)
    {
        var windows=NativeTriggerEvents??throw new InvalidOperationException("Original Trigger has no admitted native trigger windows.");
        var result=new List<uint>();
        foreach(string name in TriggerSourceCycle90.Names(properties))
        {
            var keys=TriggerRuleSourceKeys90(id,name);
            FixTrace20261103.Once($"tkeys:{id}:{name}",$"trigger '{name}' session {id}: {keys.Length} source key(s) [{string.Join(',',keys)}], {windows.Count} native windows");
            if(keys.Length==0)continue; // Original Router.GetGameObject/cast<Trigger> returned null; never alias a TrackMark.
            if(keys.Length!=1)throw new InvalidDataException("Original Trigger name has multiple current source receivers: "+name);
            int matches = windows.FindWindowIdentities07(keys[0], out uint identity);
            FixTrace20261103.Once($"twin:{id}:{name}",$"trigger '{name}': {matches} matching native window(s)");
            if(matches!=1)throw new InvalidDataException("Original Trigger has no unique native source window: "+name);
            if(!result.Contains(identity))result.Add(identity);
        }
        return result.ToArray();
    }
    private TriggerSourceCycle90 BindNativeTrigger90(DirectCondition83 s,JsonElement properties,bool start=false)
    {
        if(s.ClassName!="TriggerCheckRule"||s.LibrarySha256!=TriggerSourceCycle90.Library)
            throw new InvalidDataException("Original Trigger source library is not the retained compiled contract.");
        var runtime=compiledSessions83??throw new InvalidOperationException("Original Trigger has no source runtime.");
        _=TriggerRuleActor90(s);
        var filter=SourceAuthoredTrainFilter83.Parse(CompiledSessionProperties83.Find(properties,"trainfilter/")??properties,"trainfilter/");
        var settings=CompiledSessionProperties83.Find(properties,"triggerslist/")??properties;
        bool direction=CompiledSessionProperties83.Flag(settings,"trackdirection",true);
        var owner=new TriggerSourceCycle90(properties,new(
            ()=>runtime.TriggerPaused90(s.SessionId,s.RuleIndex),()=>runtime.TriggerWasComplete90(s.SessionId,s.RuleIndex),v=>runtime.SetTriggerComplete90(s.SessionId,s.RuleIndex,v),
            ()=>ResolveTriggerRuleSniffs90(s.SessionId,properties),id=>ConditionManagers83().Any(m=>ConditionManagerIdentity83(m)==id),
            id=>{bool ok=ConditionManagers83().SingleOrDefault(m=>ConditionManagerIdentity83(m)==id)is{}manager&&filter.MatchesTrain(ConditionMembers83(manager));FixTrace20261103.Once($"tf:{s.RuleIndex}:{id}:{ok}",$"trigger rule {s.RuleIndex}: train {id} filter match={ok}");return ok;},
            id=>{bool ok=ConditionManagers83().SingleOrDefault(m=>ConditionManagerIdentity83(m)==id)is{}manager&&ConditionDirectionalCheck83(manager,direction);FixTrace20261103.Once($"td:{s.RuleIndex}:{id}:{ok}",$"trigger rule {s.RuleIndex}: train {id} direction ok={ok} (trackdirection={direction})");return ok;},
            ConditionObjectName83,()=>runtime.ResetTriggerChildren90(s.SessionId,s.RuleIndex),()=>runtime.UnpauseTriggerChildren90(s.SessionId,s.RuleIndex),
            ()=>runtime.PauseTriggerChildren90(s.SessionId,s.RuleIndex),()=>runtime.UpdateTriggerChildren90(s.SessionId,s.RuleIndex),
            (train,trigger)=>_initialTriggerOccupants20261105.Contains((train,trigger))),start);
        if(s.TriggerSource is{}saved)owner.Restore(saved);
        return owner;
    }
    private void BeginNativeTriggerSource90(DirectCondition83 s,JsonElement properties)
    {
        if(s.LibrarySha256!=TriggerSourceCycle90.Library)throw new InvalidDataException("No supported compiled Trigger source body.");
        AdmitDirectRuleActor83(s.SessionId,s.RuleIndex,s.ClassName);compiledSessions83!.BindTriggerSource90(s.SessionId,s.RuleIndex);
        var owner=BindNativeTrigger90(s,properties,start:true);var frame=owner.Capture();
        directConditions83[ConditionKey83(s.SessionId,s.RuleIndex)]=s with{TriggerSource=frame,Trains=frame.Trains.ToArray(),Pending=false,ReadyAfter=0};
    }
    private void ExecuteNativeTrigger90(string id,int index)
    {
        string key=ConditionKey83(id,index);var s=directConditions83[key];
        if(s.TriggerSource is null)throw new InvalidOperationException("Original Trigger has no admitted source frame.");
        var properties=JsonSerializer.SerializeToElement(compiledSessions83!.Catalog.SessionMap[id].Rule(index)!.Properties??new());
        var owner=BindNativeTrigger90(s,properties);owner.ExecuteRule();var frame=owner.Capture();
        compiledSessions83.SynchronizeTriggerThread90(id,index,frame.Running);
        directConditions83[key]=s with{TriggerSource=frame,Trains=frame.Trains.ToArray(),Pending=false,ReadyAfter=0};
    }
    // fix10: (train, trigger) pairs whose Enter came in the session's first trigger tick, i.e. trains already standing
    // in a trigger when a fresh session began. Process memory only (a reloaded save falls back to the source rule).
    private readonly HashSet<(uint Train,uint Trigger)> _initialTriggerOccupants20261105=new();
    private object? _initialTriggerRuntime20261105;
    private bool _initialTriggerBatchSeen20261105;
    private void NoteInitialTriggerOccupants20261105(CompiledSessionRuntime83 runtime,IReadOnlyList<CompiledRuleEvent83> prefix)
    {
        if(!ReferenceEquals(_initialTriggerRuntime20261105,runtime))
        {_initialTriggerRuntime20261105=runtime;_initialTriggerBatchSeen20261105=false;_initialTriggerOccupants20261105.Clear();}
        if(_initialTriggerBatchSeen20261105||!prefix.Any(m=>m.Major=="Object"&&m.Minor=="Enter"))return;
        _initialTriggerBatchSeen20261105=true;
        // Fresh start only: the first trigger tick of a new session arrives within its first few hundred routed
        // events (Express: sequences 66-77); a restored save continues its event sequence far beyond that.
        if(prefix.Where(m=>m.Major=="Object"&&m.Minor=="Enter").Min(m=>m.Sequence)>=400)return;
        foreach(var m in prefix)
            if(m.Major=="Object"&&m.Minor=="Enter"){_initialTriggerOccupants20261105.Add((m.Source,m.Destination));_initialTriggerOccupants20261105.Add((m.Destination,m.Source));}
        FixTrace20261103.Once("initial-occupants:"+_initialTriggerOccupants20261105.Count,$"fix10: {_initialTriggerOccupants20261105.Count/2} train/trigger pairs occupied at session start");
    }
    private void TickNativeTriggerSources90()
    {
        if(compiledSessions83 is not{}runtime)return;
        var prefix=runtime.StopStartDeliveredPrefix89.ToArray(); // existing exact ordered typed carrier, not another queue
        NoteInitialTriggerOccupants20261105(runtime,prefix);
        foreach(string key in directConditions83.Where(p=>p.Value.TriggerSource is not null).Select(p=>p.Key).ToArray())
        {
            var s=directConditions83[key];if(!runtime.TriggerAcceptsDelivery90(s.SessionId,s.RuleIndex)){FixTrace20261103.Once($"tna:{key}",$"trigger rule {s.RuleIndex} not accepting deliveries");continue;}
            try
            {
                var properties=JsonSerializer.SerializeToElement(runtime.Sessions[s.SessionId].Entry.Rule(s.RuleIndex)!.Properties??new());
                var owner=BindNativeTrigger90(s,properties);uint actor=TriggerRuleActor90(s);
                foreach(var message in prefix)
                {
                    if(message.Sequence==0||message.Sequence<=s.Cursor)continue;
                    bool consumed=owner.Deliver(message,actor);s=s with{Cursor=message.Sequence};
                    if(consumed){FixTrace20261103.Limited($"tc:{key}",$"trigger rule {s.RuleIndex} consumed {message}".Substring(0,Math.Min(240,$"trigger rule {s.RuleIndex} consumed {message}".Length)));runtime.SynchronizeTriggerThread90(s.SessionId,s.RuleIndex,owner.Running);}
                }
                var frame=owner.Capture();directConditions83[key]=s with{TriggerSource=frame,Trains=frame.Trains.ToArray(),Pending=false,ReadyAfter=0};
            }
            catch(Exception error)when(error is not OutOfMemoryException and not StackOverflowException)
            {Console.WriteLine($"fix-session: TRIGGER FAULT rule {s.RuleIndex}: {error}");runtime.FaultTriggerSource90(s.SessionId,s.RuleIndex,error);}
        }
    }
    private void ValidateTriggerFrameCandidate90(DirectCondition83 state,TriggerSourceState90 frame,TrainSim world)
    {
        TriggerSourceCycle90.Validate(frame);
        if(state.ClassName!="TriggerCheckRule"||state.LibrarySha256!=TriggerSourceCycle90.Library||state.Pending||state.ReadyAfter!=0||!state.Trains.SequenceEqual(frame.Trains))
            throw new InvalidDataException("Original Trigger condition and saved method frame differ.");
        uint ceiling=world.IdentityPool?.Ceiling??throw new InvalidDataException("Original Trigger candidate has no native identity pool.");
        var candidateOwners=RequestRestoreNativeOwners24(world);
        var ledger=candidateOwners is null?world.MapObjectIdentities??throw new InvalidDataException("Original Trigger candidate has no map identity ledger."):null;
        bool CandidateKey(uint actor,out string sourceKey)=>candidateOwners is{}saved
            ?saved.TryFromNativeId(actor,out sourceKey):ledger!.TryFromNativeId(actor,out sourceKey);
        var descriptor=compiledSessions83!.Catalog.SessionMap[state.SessionId].Rule(state.RuleIndex)!;
        var properties=JsonSerializer.SerializeToElement(descriptor.Properties??new());
        var allowed=new HashSet<string>(StringComparer.Ordinal);
        foreach(string name in TriggerSourceCycle90.Names(properties))
        {
            var keys=TriggerRuleSourceKeys90(state.SessionId,name,world);
            if(keys.Length>1)throw new InvalidDataException("Original Trigger candidate name has multiple source receivers.");
            allowed.UnionWith(keys);
        }
        foreach(uint actor in frame.SniffedActors)
            if(actor>=ceiling||!CandidateKey(actor,out string sourceKey)||!allowed.Any(k=>k==sourceKey||k=="route:"+sourceKey))
                throw new InvalidDataException("Original Trigger saved sniff has no exact configured candidate Trigger actor; TrackMark aliases are not allowed.");
    }
    private void ValidateTriggerCheckpoint90(string checkpoint)=>TriggerCheckpointLinks90.Validate(
        compiledSessions83?.Catalog??throw new InvalidOperationException("No original Trigger catalogue."),InProcessCheckpoint83.ReadVerifiedDocument(checkpoint));
}
