namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private InProcessCheckpoint83? inProcessCheckpoint83;
    private readonly HashSet<string> inProcessCheckpointSections83=new(StringComparer.Ordinal);
    private sealed record InProcessHostTimeline83(double Clock);
    private sealed record DirectAiCheckpointLive93(CompiledAiRuntime83 Runtime,long NextTick);
    private DirectAiCheckpointLive93 PrepareDirectAiCheckpoint93(CompiledAiRuntime83.CaptureState saved)
    {
        // Tick stores the current zero-based ordinal, then increments the host.
        // Preserve the next ordinal across a fresh host without changing schema.
        if(saved.ClockInitialized&&saved.Frame>=(ulong)long.MaxValue)
            throw new InvalidDataException("Saved AI frame has no representable next host tick.");
        long next=saved.ClockInitialized?(long)saved.Frame+1:0;
        return new(compiledAi83!.PrepareCheckpoint83(saved),next);
    }
    private void PublishDirectAiCheckpoint93(DirectAiCheckpointLive93 live)
    {compiledAi83=live.Runtime;compiledAiTicked83=live.NextTick;}

    /// <summary>Configure once after the registry is loaded. The caller supplies
    /// the real runtime owner inventory; missing bindings prevent a partial save.</summary>
    public void ConfigureInProcessCheckpoint83(IEnumerable<string> requiredSections)
    {
        if(InProcessRegistry83 is not{}registry)
            throw new InvalidOperationException("An in-process route registry is required for checkpoints.");
        if(inProcessCheckpoint83 is not null)
            throw new InvalidOperationException("In-process checkpoint owners are already configured.");
        var required=requiredSections.Append("host-timeline").Distinct(StringComparer.Ordinal).ToArray();
        inProcessCheckpoint83=new(registry.MapId,registry.SourceHashes,required);
        inProcessCheckpoint83.Bind<InProcessHostTimeline83,InProcessHostTimeline83>(
            "host-timeline","trainzlab-host-timeline/1",()=>new(LastAuthoritativeSubmittedClock),
            saved=>double.IsFinite(saved.Clock)&&saved.Clock>=0?saved:
                throw new InvalidDataException("Invalid in-process host clock."),
            ()=>new(LastAuthoritativeSubmittedClock),saved=>
            {
                _lastAuthoritativeFrameSeconds=saved.Clock;_lastFrameSeconds=saved.Clock;
                LastAcknowledgedVmClock=saved.Clock;_frameInFlight=false;_stalls=0;
            });
        inProcessCheckpointSections83.Add("host-timeline");
    }

    public void BindInProcessCheckpointSection83<TState,TLive>(string name,string schema,
        Func<TState> capture,Func<TState,TLive> prepare,Func<TLive> readLive,
        Action<TLive> publish,Action<TLive>? retire=null)
        =>(inProcessCheckpoint83??throw new InvalidOperationException("Checkpoint inventory is not configured."))
            .Bind(name,schema,capture,prepare,readLive,publish,retire);

    internal bool TryCaptureInProcessCheckpoint83(out string? checkpoint,out string error)
    {
        checkpoint=null;error="";
        try
        {
            if(!IsInProcess83)throw new InvalidOperationException("Host is not in-process.");
            if(PendingJunctionCommands!=0||PendingDriverCommandAssetRequests!=0||_controls.Length!=0||_soundQueue.Count!=0)
                throw new InvalidOperationException("Apply pending world/control/audio commands before capturing the host.");
            EnsureInProcessCheckpointOwners83();
            checkpoint=(inProcessCheckpoint83??throw new InvalidOperationException(
                "In-process checkpoint owners are not configured.")).Capture(LastAuthoritativeSubmittedClock);
            return true;
        }
        catch(Exception failure){error=failure.Message;return false;}
    }

    internal bool TryRestoreInProcessCheckpoint83(string checkpoint,double clock,out string error,
        NativeDriverAssignmentOwner? candidateDrivers=null)
    {
        var previous=_restoringPlayerDriverOwner78;
        try
        {
            if(!IsInProcess83){error="Host is not in-process.";return false;}
            _restoringPlayerDriverOwner78=candidateDrivers??previous;
            bool restoredLegacy=TryDispatchOriginalLegacyVm83(checkpoint,clock,out bool handledLegacy,out error);
            if(handledLegacy)return restoredLegacy;
            using var legacyUpgradeScope=PrepareLegacyAchievementUpgradeScope83(checkpoint,clock);
            EnsureInProcessCheckpointOwners83();
            BindLegacyAchievementUpgradeCheckpoint83();
            ValidateStopStartCheckpoint89(checkpoint);
            ValidateWaitSleepCheckpoint89(checkpoint);
            ValidateTriggerCheckpoint90(checkpoint);
            return inProcessCheckpoint83!.TryRestoreWithSceneryProof98(checkpoint,clock,out error,
                ActiveInProcessRestoreContext83);
        }
        catch(Exception failure){error=failure.Message;return false;}
        finally{_restoringPlayerDriverOwner78=previous;}
    }

    private sealed record RuntimeCursors83(ulong Rules,ulong Sessions,ulong Ai,ulong Triggers,
        double TriggerClock,double ProfileClock,GslProfileResult? Profile,Dictionary<string,GslProfileObjectFeed> Objects);
    private sealed record SignalOutput83(GslSignalState[] States,Dictionary<int,GslNativeSignalSchedule> Schedules,
        GslCrossingState[] Crossings,GslLeverState[] Levers);
    private sealed record CrossingCheckpoint83(string SourceSha256,IReadOnlyList<InProcessCrossingRuntime83.Saved> State);
    private sealed record JunctionCheckpoint83(Dictionary<string,string[]> Trains,long Pending);
    private sealed record JunctionPrepared83(Dictionary<string,Queue<string>> Trains,long Pending);

    private void BindCheckpointOwner83<TState,TLive>(string name,string schema,Func<TState> capture,
        Func<TState,TLive> prepare,Func<TLive> live,Action<TLive> publish,Action<TLive>? retire=null)
    {
        if(inProcessCheckpointSections83.Contains(name))return;
        BindInProcessCheckpointSection83(name,schema,capture,prepare,live,publish,retire);
        inProcessCheckpointSections83.Add(name);
    }

    /// <summary>Install concrete captures and direct-reference publishers for the
    /// actual attached runtime owners. Native-world queues/RNG remain in the outer
    /// native snapshot; their live aliases are not replaced by host-owned copies.</summary>
    internal void EnsureInProcessCheckpointOwners83()
    {
        if(!IsInProcess83||NativeServiceWorld is null)
            throw new InvalidOperationException("Actual in-process world owners must be bound before save/restore.");
        EnsureCompiledRules();EnsureCompiledSessions();EnsureCompiledAi();EnsureCompiledCommands();
        if(compiledTriggerHost83 is{}triggerHost)EnsureCompiledTriggers(triggerHost);
        inProcessCrossings83??=new(InProcessRegistry83!,compiledSignalMapDir83);
        if(inProcessCheckpoint83 is null)ConfigureInProcessCheckpoint83(new[]{"host-runtime","host-output","driver-players","request-lifecycle","achievements","session-domain","presentation","industries","vehicle-pfx","native-track-graph","signal-query","portals","legacy-lifecycle"});
        BindInProcessLegacyLifecycleCheckpoint83();
        BindInProcessIndustryCheckpoint83();
        BindInProcessPortalCheckpoint83();
        BindInProcessVehiclePfxCheckpoint83();
        BindInProcessTrackGraphCheckpoint83();
        BindInProcessSignalQueryCheckpoint83();
        BindInProcessRequestCheckpoint83();
        BindInProcessAchievementsCheckpoint83();
        BindInProcessSessionDomainCheckpoint83();
        EnsureInProcessPresentationCheckpoint83();
        if(compiledSignalRuntime83 is not null)
            BindCheckpointOwner83("signals","trainzlab-signals/1",()=>compiledSignalRuntime83!.CaptureCheckpoint83(),
                s=>compiledSignalRuntime83!.PrepareCheckpoint83(s),()=>compiledSignalRuntime83!,s=>compiledSignalRuntime83=s);
        if(compiledRules83 is not null)
            BindCheckpointOwner83("rules","trainzlab-rules/1",()=>compiledRules83!.CaptureCheckpoint83(),
                s=>compiledRules83!.PrepareCheckpoint83(s),()=>compiledRules83!,s=>compiledRules83=s,s=>s.Dispose());
        if(compiledSessions83 is not null)
            BindCheckpointOwner83("sessions","trainzlab-sessions/1",()=>compiledSessions83!.CaptureCheckpoint83(),
                s=>compiledSessions83!.PrepareCheckpoint83(s),()=>compiledSessions83!,s=>compiledSessions83=s,s=>s.Dispose());
        if(compiledAi83 is not null)
            BindCheckpointOwner83<CompiledAiRuntime83.CaptureState,DirectAiCheckpointLive93>("ai",CompiledAiRuntime83.CheckpointSchema,()=>compiledAi83!.Capture(),
                PrepareDirectAiCheckpoint93,()=>new(compiledAi83!,compiledAiTicked83),PublishDirectAiCheckpoint93,s=>s.Runtime.Dispose());
        if(compiledCommands83 is not null)
            BindCheckpointOwner83("commands","trainzlab-commands/1",()=>compiledCommands83!.CaptureCheckpoint83(),
                s=>compiledCommands83!.PrepareCheckpoint83(s),()=>compiledCommands83!,s=>compiledCommands83=s,s=>s.Dispose());
        if(compiledTriggers83 is not null)
            BindCheckpointOwner83("triggers","trainzlab-triggers/1",()=>compiledTriggers83!.CaptureCheckpoint83(),
                s=>compiledTriggers83!.PrepareCheckpoint83(s),()=>compiledTriggers83!,s=>compiledTriggers83=s,s=>s.Dispose());
        RuntimeCursors83 Cursors()=>new(compiledRulesObserved83,compiledSessionsObserved83,compiledAiObserved83,compiledTriggersObserved83,
            compiledTriggersLastClock83,compiledProfileClock83,CompiledCheckpointValues83.Clone(CurrentSession),
            CompiledCheckpointValues83.Clone(compiledProfileObjects83));
        BindCheckpointOwner83("host-runtime","trainzlab-host-runtime/1",Cursors,s=>
        {
            if(!double.IsFinite(s.TriggerClock)||s.TriggerClock<0||!double.IsFinite(s.ProfileClock)||s.ProfileClock<0)
                throw new InvalidDataException("Invalid compiled host runtime clocks.");
            if(s.Profile is{}profile&&(!profile.Bound||compiledSessions83 is null||
                !compiledSessions83.Catalog.SessionMap.TryGetValue(profile.Id,out var entry)||
                !entry.SourceSha256.Equals(profile.SourceSha256,StringComparison.OrdinalIgnoreCase)||
                !entry.DataSha256.Equals(profile.DataSha256,StringComparison.OrdinalIgnoreCase)))
                throw new InvalidDataException("Compiled host checkpoint selected profile identity differs.");
            foreach(var p in s.Objects)
                if(p.Key!=p.Value.RouteObjectId||!float.IsFinite(p.Value.T)||!float.IsFinite(p.Value.SourceDistance)||
                    !float.IsFinite(p.Value.Position.X)||!float.IsFinite(p.Value.Position.Y)||!float.IsFinite(p.Value.Position.Z))
                    throw new InvalidDataException("Compiled profile object checkpoint is invalid.");
            return s;
        },Cursors,s=>
        {
            compiledRulesObserved83=s.Rules;compiledSessionsObserved83=s.Sessions;compiledAiObserved83=s.Ai;compiledTriggersObserved83=s.Triggers;
            compiledTriggersLastClock83=s.TriggerClock;compiledProfileClock83=s.ProfileClock;CurrentSession=s.Profile;compiledProfileObjects83=s.Objects;
        });
        SignalOutput83 Outputs()=>new(CompiledCheckpointValues83.Clone(_states),CompiledCheckpointValues83.Clone(NativeSignalSchedules.ToDictionary(p=>p.Key,p=>p.Value)),
            CompiledCheckpointValues83.Clone(_crossingStates),CompiledCheckpointValues83.Clone(_leverStates));
        BindCheckpointOwner83("host-output","trainzlab-host-output/1",Outputs,s=>
        {
            var expected=Signals.Select(x=>x.Index).Order().ToArray();
            if(!s.States.Select(x=>x.Index).Order().SequenceEqual(expected)||s.Schedules.Keys.Any(i=>!expected.Contains(i))||
                s.Schedules.Values.Any(x=>!float.IsFinite(x.Elapsed)))throw new InvalidDataException("Signal output checkpoint population/timers differ.");
            return s;
        },Outputs,s=>{_states=s.States;NativeSignalSchedules=s.Schedules;_crossingStates=s.Crossings;_leverStates=s.Levers;});
        BindCheckpointOwner83("host-junctions","trainzlab-host-junctions/1",
            ()=>new JunctionCheckpoint83(compiledTriggerJunctionTrains83.ToDictionary(p=>p.Key,p=>p.Value.ToArray(),StringComparer.Ordinal),compiledTriggerJunctionPending83),s=>
            {
                if(s.Pending<0||s.Trains is null||s.Trains.Count>65536||s.Trains.Any(p=>string.IsNullOrWhiteSpace(p.Key)||
                    p.Value is null||p.Value.Length>65536||p.Value.Any(k=>!CompiledTriggerRuntime83.IsStableTrainKey(k)))||
                    s.Trains.Sum(p=>(long)p.Value.Length)!=s.Pending)
                    throw new InvalidDataException("Invalid pending junction train checkpoint.");
                return new JunctionPrepared83(s.Trains.ToDictionary(p=>p.Key,p=>new Queue<string>(p.Value),StringComparer.Ordinal),s.Pending);
            },()=>new JunctionPrepared83(compiledTriggerJunctionTrains83,compiledTriggerJunctionPending83),
            s=>{compiledTriggerJunctionTrains83=s.Trains;compiledTriggerJunctionPending83=s.Pending;});
        InProcessDriverPlayerState83[] Players()=>NativeDriverPlayerOwner78.CaptureCompiledCheckpoint(
            (_nativeDriverOwner??NativeServiceWorld.NativeDrivers).Drivers);
        BindCheckpointOwner83("driver-players","trainzlab-driver-players/1",Players,s=>
        {
            var owner=_restoringPlayerDriverOwner78??_nativeDriverOwner??NativeServiceWorld.NativeDrivers;
            NativeDriverPlayerOwner78.ValidateCompiledCheckpoint(owner.Drivers.ToDictionary(d=>d.IdentityKey,StringComparer.Ordinal),s);
            return s;
        },Players,_=>{});
        if(inProcessCrossings83 is{}crossings)
            BindCheckpointOwner83("crossings","trainzlab-crossings/1",()=>new CrossingCheckpoint83(inProcessCrossings83!.SourceSha256,inProcessCrossings83.Capture()),s=>
            {
                var candidate=new InProcessCrossingRuntime83(InProcessRegistry83!,compiledSignalMapDir83);
                if(candidate.SourceSha256!=s.SourceSha256)throw new InvalidDataException("Crossing checkpoint source differs.");
                candidate.Restore(s.State);return candidate;
            },()=>inProcessCrossings83!,s=>inProcessCrossings83=s);
    }

    public void ReplayInProcessCheckpointAudio83()=>compiledTriggers83?.ReplayCheckpointLoops83();
}
