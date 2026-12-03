using System.Diagnostics;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private InProcessCrossingRuntime83? inProcessCrossings83;
    internal InProcessCrossingRuntime83? RoadCrossingRuntime98 => inProcessCrossings83;
    private IReadOnlyList<GslTrainFeed> inProcessTrainFeeds83 = Array.Empty<GslTrainFeed>();
    private readonly Dictionary<uint,GslTrainFeed> inProcessTrainIdentities83 = new();
    public long InProcessFrames83 { get; private set; }
    public long InProcessQueryPublications83 { get; private set; }
    internal IReadOnlyList<GslTrainFeed> InProcessTrainObservations83 => inProcessTrainFeeds83;

    /// <summary>Direct frame publication. The TrainSim remains authoritative: feeds
    /// are validated against live canonical manager/vehicle membership, never applied
    /// back as an independent physics/control snapshot. Existing direct command effects
    /// and typed event services retain their own mutation and delivery boundaries.</summary>
    internal bool DirectVehicleRailObservation83(GslVehicleFeed vehicle,uint? identity)
    {
        if(vehicle.RailAvailable)return vehicle.Dir is 1 or -1;
        // Off-track actors retain canonical vehicle membership, but have NO
        // directed rail occupancy. This is the existing typed feed contract,
        // not permission to erase the actor or invent a rail direction.
        if(vehicle.Edge!=-1||BitConverter.SingleToUInt32Bits(vehicle.T)!=0||vehicle.Dir!=0||
            identity is null||NativeServiceWorld?.NativeWorld is not{}world)return false;
        var manager=world.Managers.SingleOrDefault(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==identity);
        var car=manager?.Members.SingleOrDefault(c=>c.SourceKey==vehicle.Key);
        return car is not null&&NativeServiceWorld.TryGetNativeOffTrack(car,out _)&&
            NativeServiceWorld.NativeDetachedRestoreAdmitted(car);
    }

    internal void FrameInProcess83(double now, IGslStateSource source)
    {
        if (!IsInProcess83) throw new InvalidOperationException("The host is not in-process.");
        if (!_available) return;
        if (!double.IsFinite(now) || now < _lastAuthoritativeFrameSeconds)
            throw new ArgumentOutOfRangeException(nameof(now), "Authoritative gameplay time must be finite and monotone.");
        // Typed service clocks follow the actual supplied game clock even between
        // the original lower-frequency observation publications.
        _lastAuthoritativeFrameSeconds = now;
        LastAcknowledgedVmClock = now;
        if (source is SimGslState { Sim: { } world })
        {
            if (!ReferenceEquals(NativeServiceWorld,world)) BindNativeWorld(world);
            nativeTrackGraph = world.SourceTrackGraph;
            NativePostedRouter = world.SourcePostedRouter;
        }
        if (source is IGslDriverCommandAssetSource { GslDriverCommandAssets: { } commandOwner })
            BindDriverCommandAssetOwner(commandOwner);
        NativeServiceWorld?.BindDirectDriverStopReaders83();
        // Script waits and interior pose modifiers follow the authoritative
        // context clock, not the legacy ten-Hz feed publication rate. The
        // paused shell returns before Frame and services this same owner at
        // its unchanged clock through ServiceInProcessPausedContext83.
        TickInProcessContext83(now);
        if (now-_lastFrameSeconds < 1.0/Math.Max(1f,FrameRate)) return;
        long stamp = Stopwatch.GetTimestamp();
        var feeds = source.GslTrains.ToArray();
        var identities = new Dictionary<uint,GslTrainFeed>();
        var observedIdentities = new HashSet<uint>();
        var vehicles = new HashSet<string>(StringComparer.Ordinal);
        HashSet<uint>? live = NativeServiceWorld is { } current
            ? current.Trains.Where(t=>!t.Consumed && t.NativeIdentity!=0).Select(t=>t.NativeIdentity)
                .Concat(current.ActiveCloneManagers.Where(current.IsSplitCloneActive).Select(c=>c.ManagerIdentity)).ToHashSet()
            : null;
        foreach (var train in feeds)
        {
            if (train.NativeIdentity is { } identity)
            {
                if (identity is 0 or uint.MaxValue || !observedIdentities.Add(identity))
                    throw new InvalidDataException("Direct observation has no unique current manager identity.");
                if(live is not null&&!live.Contains(identity))
                {
                    // SimGslState retains consumed application list slots with
                    // their actual former identity. They are retirement observations,
                    // not another current native manager or a new allocator input.
                    if(train.NativeLive!=false||train.Vehicles.Count!=0||NativeServiceWorld is not{} retiredWorld||
                       !retiredWorld.Trains.Any(t=>t.Consumed&&t.NativeIdentity==identity))
                        throw new InvalidDataException("Direct observation names a manager which is neither current nor an actual retired application slot.");
                }
                else identities.Add(identity,train);
            }
            foreach (var vehicle in train.Vehicles)
            {
                if (string.IsNullOrEmpty(vehicle.Key) || !vehicles.Add(vehicle.Key) || !float.IsFinite(vehicle.T) ||
                    !float.IsFinite(vehicle.Length) || vehicle.Length<=0 || !DirectVehicleRailObservation83(vehicle,train.NativeIdentity))
                    throw new InvalidDataException("Direct observation has an invalid or duplicate canonical vehicle.");
            }
        }
        if(live is not null&&!live.SetEquals(identities.Keys))
            throw new InvalidDataException("Direct observation omitted a current native manager.");
        // Publish the entire validated observation set together; a split/merge
        // cannot leave a previous train's roster behind in the direct host.
        inProcessTrainFeeds83 = Array.AsReadOnly(feeds);
        inProcessTrainIdentities83.Clear();
        foreach (var row in identities) inProcessTrainIdentities83.Add(row.Key,row.Value);
        if (NativeServiceWorld is not null)
        {
            inProcessCrossings83 ??= new(InProcessRegistry83!,compiledSignalMapDir83);
            var crossings = inProcessCrossings83.Step(feeds);
            bool changed = crossings.Length != _crossingStates.Length || crossings.Where((c,i)=>
                i>=_crossingStates.Length || c.Index!=_crossingStates[i].Index || c.Closed!=_crossingStates[i].Closed || c.Near!=_crossingStates[i].Near).Any();
            _crossingStates = crossings;
            if (changed) Interlocked.Increment(ref _crossingsGeneration);
            bool leverChanged = false;
            if (nativeTrackGraph is { HasJunctionContext: true } graph)
                foreach (var registration in _routeObjects)
                {
                    if (registration.Kind != "junction_lever") continue;
                    if (!graph.TryJunction(registration.VmKey,out var junction))
                        throw new InvalidDataException("Direct lever has no admitted native junction owner: "+registration.VmKey);
                    leverChanged |= UpdateLever(registration.Index,junction.Source.Vertex,junction.Control.Direction);
                }
            if (leverChanged) Interlocked.Increment(ref _leversGeneration);
        }
        if(NativePostedRouter is{} posted)ObserveInProcessRequestPosted83(posted.Pending);
        ObserveDirectAchievements83((float)now);
        AcknowledgeInProcessPostedPrefix83();
        _lastFrameSeconds = now;
        InProcessFrames83++;
        LastFeedBuildMs = Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        LastFeedSendMs = 0; // No IPC send was performed. Transport counters stay untouched.
    }

    private void TickInProcessContext83(double now)
    {
        RetireInProcessVehicleOwners83();
        // Retire/merge packets belong to the same physical commit as current
        // membership. Observe genuine delivery before a queued command resolves
        // a manager which coupling may just have retired.
        if(NativePostedRouter is{} committedPosts)ObserveInProcessRequestPosted83(committedPosts.Pending);
        // Portal consumption follows genuine posted Timer/Tick deliveries. This
        // clock service resumes only the source ProductionSchedule wait owner.
        TickInProcessPortals83(0);
        TickInProcessDriverQueues83(now);
        TickInProcessCabScripts83(now);
        if(NativePostedRouter is{} posted)ObserveInProcessRequestPosted83(posted.Pending);
        ObserveDirectAchievements83((float)now);
        AcknowledgeInProcessPostedPrefix83();
    }

    private void AcknowledgeInProcessPostedPrefix83()
    {
        if (NativePostedRouter is not { } router || router.Pending.Count==0) return;
        ulong through=router.Sequence; bool observed=false;
        void Include(ulong watermark,long faults)
        {
            if(faults!=0) throw new InvalidOperationException("A compiled posted-event consumer faulted before acknowledgement.");
            through=Math.Min(through,watermark); observed=true;
        }
        if(compiledRules83 is not null) Include(compiledRulesObserved83,compiledRulesFaults83);
        if(compiledAi83 is not null)
        {
            // A valid native planner false return ends this command with
            // NoPlan; it does not mean the posted-event consumer crashed.
            // Keep the diagnostic failure and never acknowledge genuine
            // consumer/transport faults (including caught host exceptions).
            long noPath=compiledAi83.PlanNoPath;
            if(noPath<0||noPath>compiledAiFaults83)
                throw new InvalidDataException("AI no-path and fault counters are inconsistent.");
            Include(compiledAiObserved83,compiledAiFaults83-noPath);
        }
        Include(inProcessRequestPostedObserved83,0);
        Include(directAchievementPostedObserved83,0);
        if(compiledSessions83 is not null) Include(compiledSessionsObserved83,compiledSessionsFaults83);
        if(compiledTriggers83 is not null) Include(compiledTriggersObserved83,compiledTriggerFaults83);
        // No consumer means no acknowledgement. Newly produced/unobserved
        // deliveries stay queued; each actual consumer sees the same sequence.
        if(observed && through>router.Acknowledged) router.Acknowledge(through);
    }

    private void EnsureInProcessSignals83()
    {
        if (!IsInProcess83) throw new InvalidOperationException("The host is not in-process.");
        if (compiledSignalRuntime83 is null)
        {
            CompiledSignalConfigs83 = CompiledSignalConfigLoader83.Load(compiledSignalBridgeDir83,
                compiledSignalMapDir83, InProcessRegistry83?.EffectiveTrackInput53?.Assets93);
            string? summary = Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SIGNAL_SUMMARY");
            compiledSignalRuntime83 = new(CompiledSignalMode83.Own,summary);
            compiledSignalInit83 = true;
        }
        if (compiledSignalRuntime83.Mode != CompiledSignalMode83.Own)
            throw new InvalidOperationException("Direct gameplay requires the sole compiled signal owner.");
        if (compiledSignalBoundCount83 != Signals.Count)
        {
            compiledSignalRuntime83.BindScope(this,_defaultSignalBindings83,CompiledSignalConfigs83);
            compiledSignalBoundCount83 = Signals.Count;
        }
    }

    internal void BindInProcessSignalSchedules83(IEnumerable<(int Index,SnapshotNativeSignal State)> owners)
    {
        if (!IsInProcess83) throw new InvalidOperationException("The host is not in-process.");
        var next = owners.GroupBy(o=>o.Index).ToDictionary(g=>g.Key,g=>
        {
            var s=g.First().State;
            return new GslNativeSignalSchedule { Flags=s.Flags,Pending=s.Pending,PendingKind=s.PendingKind,
                Elapsed=s.Elapsed,OwnerState=s.OwnerState,OwnerKind=s.OwnerKind,Cache=s.Cache,CachedKind=s.CachedKind };
        });
        if (next.Count!=Signals.Count || Signals.Any(s=>!next.ContainsKey(s.Index)))
            throw new InvalidDataException("Direct signal schedule registration differs from the source population.");
        NativeSignalSchedules = next;
        compiledSignalBoundCount83 = -1;
        EnsureInProcessSignals83();
    }

    internal void ReadInProcessSignalSchedules83()
    {
        if (!IsInProcess83 || NativeSignalSchedules.Count!=Signals.Count || Signals.Any(s=>!NativeSignalSchedules.ContainsKey(s.Index)))
            throw new InvalidOperationException("Direct signal scheduler readback has no complete current owner.");
        // The typed readback dictionary is the actual last committed scheduler
        // publication, not a second scheduler or a reference-process response.
    }

    internal void StepInProcessSignalSchedules83(float dt, NativeSessionRandom random)
    {
        if (!float.IsFinite(dt) || dt<0) throw new ArgumentOutOfRangeException(nameof(dt));
        EnsureInProcessSignals83();
        long stamp = Stopwatch.GetTimestamp();
        SetCompiledSignalRandom83(random);
        NativeSignalQueryPublications83? observedJournal = null;
        ulong observedThrough = 0; int observedCount = 0;
        if (NativeServiceWorld?.SignalQueryPublications83 is { PendingCount: >0 } publications)
        {
            var group = publications.CaptureEnvelope();
            // Preflight every real target before changing dirty state or the
            // journal watermark. A failed observation cannot acknowledge a prefix.
            foreach (var item in group.Events)
                NativeServiceWorld.ResolveSignalQueryPublication83(item.Kind,item.Identity);
            compiledSignalRuntime83!.ObserveInProcessPublications83(group.Events);
            foreach (var row in NativeSignalSchedules.Values) row.Flags |= 1u;
            observedJournal = publications; observedThrough = group.Sequence; observedCount = group.Events.Length;
        }
        if (!compiledSignalRuntime83!.BeforeReference(this,dt,LogLine83))
            throw new InvalidOperationException("Direct compiled signal batch refused: "+compiledSignalRuntime83.Describe());
        // A refused or throwing body retains the unacknowledged real journal.
        // Notifications produced during this body remain beyond this prefix.
        if(observedJournal is not null)
        {
            // Only a successful real signal body owns this applied prefix.
            // Persist it before retiring the matching native journal records.
            inProcessSignalQueryApplied83=observedThrough;
            observedJournal.Acknowledge(observedThrough);
        }
        InProcessQueryPublications83 += observedCount;
        NativeSignalBatches++;
        LastNativeSignalBatchMs = Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        if (NativeSignalBatches%30==0) compiledSignalRuntime83.WriteSummary();
    }
}
