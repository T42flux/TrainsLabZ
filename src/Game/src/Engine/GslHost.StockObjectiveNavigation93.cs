namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private IReadOnlyList<StockStopAssociation93> stockStopAssociations93=Array.Empty<StockStopAssociation93>();
    private IReadOnlyList<StockConsistAssociation93> stockConsistAssociations93=Array.Empty<StockConsistAssociation93>();
    private CompiledSessionRuntime83? stockNavigationRuntime93;
    private TrainSim? stockNavigationWorld93;
    private string? stockNavigationSession93;
    private Dictionary<int,SourceAuthoredTrainFilter83> stockNavigationFilters93=new();
    private NativeSessionTriggers? stockNavigationTriggers93;
    private int stockNavigationWindowCount93=-1;
    private HashSet<string> stockNavigationReceivers93=new(StringComparer.Ordinal);
    public string? StockNavigationQualification93 {get;private set;}
    public void PrepareStockObjectiveNavigation93()
    {
        if(CurrentSession is not{Bound:true} profile||NativeServiceWorld is not{}world||
            compiledSessions83 is not{}runtime||!runtime.Catalog.SessionMap.TryGetValue(profile.Id,out var entry)||entry is null)return;
        BindRegisteredStockNavigation93(Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..")),entry,world);
    }

    // Called by this lane's owned registration supplier AFTER CurrentSession
    // binding, before original roots start. No stock data is installed for users.
    private void BindRegisteredStockNavigation93(string actualRoot,CompiledSessionEntry83 entry,TrainSim world)
    {
        stockStopAssociations93=Array.Empty<StockStopAssociation93>();stockConsistAssociations93=Array.Empty<StockConsistAssociation93>();StockNavigationQualification93=null;
        stockNavigationFilters93.Clear();stockNavigationTriggers93=null;stockNavigationWindowCount93=-1;stockNavigationReceivers93.Clear();
        stockNavigationRuntime93=compiledSessions83;stockNavigationWorld93=world;stockNavigationSession93=entry.SessionId;
        var catalogue=compiledSessions83!.Catalog;
        var original=entry;
        if(userSessionLaunch93 is { } user)
        {
            var basis=user.Prepared.Base;
            if(entry.SessionId!=user.Prepared.RuntimeSessionId||
                !catalogue.SessionMap.TryGetValue(basis.RuntimeSessionId,out var installed)||
                installed.Route!=basis.RuntimeRouteId||installed.SourceSha256!=basis.SourceSha256||
                installed.DataSha256!=basis.DataSha256)return;
            original=installed;
            actualRoot=user.OriginalRoot;
        }
        if(!StockObjectiveNavigation93.Supports(original.SessionId))return;
        try
        {
            string path=userSessionLaunch93?.ResolveOriginal(original.DataPath)??
                Path.GetFullPath(Path.Combine(actualRoot,original.DataPath.Replace('/',Path.DirectorySeparatorChar)));
            if(!path.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(actualRoot))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)||
                path.Contains(".tzarc",StringComparison.OrdinalIgnoreCase)||new FileInfo(path).Length>8*1024*1024)
                throw new InvalidDataException("Stock guidance source escaped current original content.");
            byte[] source=File.ReadAllBytes(path);
            var stops=StockObjectiveNavigation93.Bind(catalogue,original.SessionId,source,
                key=>world.ResolveSessionNavigationTarget93(key) is not null);
            var consists=StockConsistNavigation93.Bind(catalogue,original.SessionId,source);
            if(!ReferenceEquals(original,entry))
            {
                var byRecord=entry.Rules.Where(rule=>rule.RecordId.HasValue).ToLookup(rule=>rule.RecordId!.Value);
                CompiledSessionRuleDescriptor83? CurrentRule(int index)
                {
                    var prior=original.Rule(index);
                    if(prior?.RecordId is not { } record)return null;
                    var matches=byRecord[record];
                    if(matches.Count()!=1)return null;
                    var current=matches.Single();
                    return SameGuidanceRule98(prior,current)?current:null;
                }
                var currentStops=new List<StockStopAssociation93>();
                foreach(var guide in stops)
                {
                    var approach=CurrentRule(guide.ApproachRule);
                    var stop=CurrentRule(guide.StopRule);
                    if(approach is null||stop is null)continue;
                    var gate=guide.VariableGate98;
                    var parent=approach;
                    if(gate is not null)
                    {
                        var liveGate=CurrentRule(gate.RuleIndex);
                        if(liveGate is null||liveGate.Parent!=approach.RuleIndex||
                            !approach.Children.SequenceEqual(new[]{liveGate.RuleIndex})||
                            !liveGate.Children.SequenceEqual(new[]{stop.RuleIndex}))continue;
                        gate=gate with { RuleIndex=liveGate.RuleIndex };
                        parent=liveGate;
                    }
                    if(stop.Parent!=parent.RuleIndex||!parent.Children.Contains(stop.RuleIndex))continue;
                    currentStops.Add(guide with { SessionId=entry.SessionId, ApproachRule=approach.RuleIndex,
                        StopRule=stop.RuleIndex, VariableGate98=gate });
                }
                var currentConsists=new List<StockConsistAssociation93>();
                foreach(var guide in consists)
                    if(CurrentRule(guide.RuleIndex) is { } rule)
                        currentConsists.Add(guide with { SessionId=entry.SessionId, RuleIndex=rule.RuleIndex });
                stops=currentStops;
                consists=currentConsists;
            }
            var filters=new Dictionary<int,SourceAuthoredTrainFilter83>();
            foreach(int index in stops.SelectMany(g=>new[]{g.ApproachRule,g.StopRule}).Distinct())
            {
                var properties=System.Text.Json.JsonSerializer.SerializeToElement(entry.Rule(index)!.Properties);
                filters.Add(index,SourceAuthoredTrainFilter83.Parse(CompiledSessionProperties83.Find(properties,"trainfilter/")??properties,"trainfilter/"));
            }
            stockNavigationFilters93=filters;
            stockStopAssociations93=stops;stockConsistAssociations93=consists;
            StockNavigationQualification93=StockObjectiveNavigation93.Provenance;
        }
        catch(Exception error)when(error is IOException or InvalidDataException or ArgumentException or InvalidOperationException or System.Text.Json.JsonException or KeyNotFoundException)
        {StockNavigationQualification93="Stock guidance unavailable: "+error.Message;}
    }
    private static bool SameGuidanceRule98(CompiledSessionRuleDescriptor83 source,CompiledSessionRuleDescriptor83 current)
        => source.ScriptClass==current.ScriptClass&&source.LibrarySha256==current.LibrarySha256&&
            source.ProgramKey==current.ProgramKey&&source.ProgramSha256==current.ProgramSha256&&
            System.Text.Json.Nodes.JsonNode.DeepEquals(
                System.Text.Json.JsonSerializer.SerializeToNode(source.Properties),
                System.Text.Json.JsonSerializer.SerializeToNode(current.Properties));

    private StockGoalObservation93 ObserveStockApproach93(CompiledSessionInstance83 session,StockStopAssociation93 goal)
    {
        if(!session.Rules.TryGetValue(goal.ApproachObjective,out var rule))return StockGoalObservation93.Unknown;
        if(rule.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)return StockGoalObservation93.Failed;
        if(rule.State is CompiledSessionRuleState83.Dormant or CompiledSessionRuleState83.Ready)return StockGoalObservation93.Inactive;
        if(rule.State==CompiledSessionRuleState83.Ended)return StockGoalObservation93.Satisfied;
        if(!directConditions83.TryGetValue(ConditionKey83(goal.SessionId,goal.ApproachRule),out var owner)||owner.TriggerSource is not{}frame)
            return StockGoalObservation93.Unknown;
        if(compiledSessions83!.TriggerPaused90(goal.SessionId,goal.ApproachRule))return StockGoalObservation93.Inactive;
        if(frame.ChildrenRunning||frame.Activated)return StockGoalObservation93.Satisfied;
        if(!frame.Running)return StockGoalObservation93.Unknown;
        if(goal.VariableGate98 is { } gate&&
            !CompiledSessionRuntime83.CompareAuthoredVariable98(session,gate.Name,gate.Comparison,gate.Amount))
            return StockGoalObservation93.Inactive;
        return StockGoalObservation93.Pending;
    }
    private StockGoalObservation93 ObserveStockStop93(CompiledSessionInstance83 session,StockStopAssociation93 goal)
    {
        if(!session.Rules.TryGetValue(goal.StopObjective,out var rule))return StockGoalObservation93.Unknown;
        if(rule.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)return StockGoalObservation93.Failed;
        if(rule.State is CompiledSessionRuleState83.Dormant or CompiledSessionRuleState83.Ready)return StockGoalObservation93.Inactive;
        if(rule.State==CompiledSessionRuleState83.Ended)return StockGoalObservation93.Satisfied;
        if(!directConditions83.TryGetValue(ConditionKey83(goal.SessionId,goal.StopRule),out var owner)||owner.StopStart is not{}frame)
            return StockGoalObservation93.Unknown;
        if(compiledSessions83!.StopStartComplete89(goal.SessionId,goal.StopRule))return StockGoalObservation93.Satisfied;
        if(compiledSessions83.StopStartPaused89(goal.SessionId,goal.StopRule))return StockGoalObservation93.Inactive;
        // The admitted original StopStart starts its children when it accepts
        // the train's stop, then keeps its polling thread live. Its own reset
        // clears ChildrenRunning if the authored condition rearms.
        if(frame.ChildrenRunning!=0)return StockGoalObservation93.Satisfied;
        return !frame.Done&&frame.Running!=0?StockGoalObservation93.Pending:StockGoalObservation93.Unknown;
    }
    public IReadOnlyList<SessionNavigationView93> ReadStockObjectiveNavigation93(string sessionId,string selectedVehicleKey)
    {
        if(!StockObjectiveNavigation93.Supports(userSessionLaunch93?.Prepared.Base.RuntimeSessionId??sessionId)||
            CurrentSession is not{Bound:true} profile||profile.Id!=sessionId||
            NativeServiceWorld is not{}world||compiledSessions83 is not{}runtime||
            !runtime.Sessions.TryGetValue(sessionId,out var session)||session.State!=CompiledSessionState83.Active||
            world.ResolveSessionNavigationTarget93(selectedVehicleKey) is not{}origin)return Array.Empty<SessionNavigationView93>();
        // Stock cold restore does not replay RegisterSelectedAuthoredProfile.
        // Re-admit this derived guidance once for its actual restored runtime/world;
        // do not serialize a second objective-completion or binding latch.
        if(!ReferenceEquals(stockNavigationRuntime93,runtime)||!ReferenceEquals(stockNavigationWorld93,world)||stockNavigationSession93!=sessionId)
            BindRegisteredStockNavigation93(Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..")),session.Entry,world);
        if(stockStopAssociations93.Count==0&&stockConsistAssociations93.Count==0||!selectedVehicleKey.StartsWith("vehicle:",StringComparison.Ordinal)||world.NativeWorld is not{}currentWorld)
            return Array.Empty<SessionNavigationView93>();
        TrainVehicle? selected=null;string selectedKey=selectedVehicleKey[8..];
        foreach(var car in currentWorld.MovementWorldOrder)
        {if(car.SourceKey!=selectedKey)continue;if(selected is not null)return Array.Empty<SessionNavigationView93>();selected=car;}
        if(selected is null)return Array.Empty<SessionNavigationView93>();
        uint managerId=world.NativeManagerIdentityOf(selected);
        var manager=ConditionManagers83().SingleOrDefault(m=>ConditionManagerIdentity83(m)==managerId);
        if(manager is null)return Array.Empty<SessionNavigationView93>();
        IReadOnlyList<SourceAuthoredVehicleFilterInput83>? filterMembers=null;
        // Window membership is immutable after registration for one native owner
        // (junction additions increase Count). Do not capture every trigger's
        // mutable occupancy/event queues once PER GOAL on every render frame.
        if(!ReferenceEquals(stockNavigationTriggers93,NativeTriggerEvents)||stockNavigationWindowCount93!=(NativeTriggerEvents?.Count??0))
        {
            stockNavigationReceivers93.Clear();stockNavigationTriggers93=NativeTriggerEvents;stockNavigationWindowCount93=NativeTriggerEvents?.Count??0;
            if(NativeTriggerEvents is not null)
            {
                var windows=NativeTriggerEvents.Capture().Windows.GroupBy(w=>w.RouteId.StartsWith("route:",StringComparison.Ordinal)?w.RouteId:"route:"+w.RouteId,StringComparer.Ordinal).ToDictionary(g=>g.Key,g=>g.Count(),StringComparer.Ordinal);
                foreach(var goal in stockStopAssociations93)
                {
                    try
                    {
                        string[] keys=TriggerRuleSourceKeys90(sessionId,goal.TriggerName);
                        if(keys.Length==1&&(keys[0].StartsWith("route:",StringComparison.Ordinal)?keys[0]:"route:"+keys[0])==goal.TargetKey&&windows.GetValueOrDefault(goal.TargetKey)==1)stockNavigationReceivers93.Add(goal.Id);
                    }
                    catch(Exception error)when(error is InvalidDataException or InvalidOperationException or KeyNotFoundException)
                    {StockNavigationQualification93="Stock objective receiver unavailable: "+error.Message;}
                }
            }
        }
        var result=new List<SessionNavigationPoint93>();var targets=new HashSet<string>(StringComparer.Ordinal);
        foreach(var goal in stockStopAssociations93.Where(g=>g.SessionId==sessionId))
        {
            try
            {
                var point=StockObjectiveNavigation93.Current(goal,ObserveStockApproach93(session,goal),ObserveStockStop93(session,goal));
                if(point is null||!stockNavigationReceivers93.Contains(goal.Id))continue;
                // The trigger can constrain a different train from its child.
                // Respect BOTH original filters before offering player guidance.
                bool matches=true;
                foreach(int index in new[]{goal.ApproachRule,goal.StopRule})
                {
                    filterMembers??=ConditionMembers83(manager);
                    if(!stockNavigationFilters93[index].MatchesTrain(filterMembers)){matches=false;break;}
                }
                if(!matches)continue;
                if(point is not null&&targets.Add(point.TargetKey))result.Add(point);
            }
            catch(Exception error)when(error is InvalidDataException or InvalidOperationException or KeyNotFoundException)
            {StockNavigationQualification93="Stock objective observation unavailable: "+error.Message;}
        }
        if(stockConsistAssociations93.Count>0)
        {
            StockConsistMember93[]? all=null;HashSet<string>? members=null;
            foreach(var goal in stockConsistAssociations93)
            {
                if(!session.Rules.TryGetValue(goal.Objective,out var rule)||rule.State!=CompiledSessionRuleState83.Waiting||
                    !directConditions83.TryGetValue(ConditionKey83(sessionId,goal.RuleIndex),out var condition)||condition.ClassName!="ConsistCheckRule"||condition.PollValue||condition.Pending)continue;
                all??=currentWorld.MovementWorldOrder.Where(c=>!world.IsDeferredVehicle(c))
                    .Select(c=>new StockConsistMember93(c.SourceKey,c.Name)).ToArray();
                members??=manager.Members.Select(c=>c.SourceKey).ToHashSet(StringComparer.Ordinal);
                var point=StockConsistNavigation93.Current(goal,all,members);
                if(point is not null&&targets.Add(point.TargetKey))result.Add(point);
            }
        }
        // Current() already read exact native condition completion/pause state;
        // Project only measures/shapes these active snapshots and never completes.
        return SessionNavigation93.Project(result,origin,_=>SessionObjectiveState93.Active,world.ResolveSessionNavigationTarget93);
    }
}
