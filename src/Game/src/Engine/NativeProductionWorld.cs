namespace TrainzLab.Engine;

/// <summary>Installed normal-world entry point: source Move, each manager's main
/// followed immediately by its post receiver, then actual publication. Every owning
/// service must be supplied; this class has no empty success callbacks.
///
/// A manager record is either a live application <see cref="Train"/> or a split clone
/// (<see cref="NativeManagerClone"/>). The clone is a first-class manager: its own
/// member accessor, its own <see cref="NativeManagerControlGraph"/> over the clone's
/// copied state, its own main services, post schedule, follow-up and empty/retire step.
/// Manager order is the live Train managers followed by the active clone managers; the
/// composition supplies it dynamically so a flush/retire changes the very next frame.
/// Validation reports missing, duplicate, foreign and consumed managers by name, and
/// reordered or foreign member accessors by name.</summary>
public sealed class NativeProductionWorld
{
    public sealed class Manager
    {
        /// <summary>The manager's Train. For a split-clone record this is the SOURCE
        /// manager's Train (a clone has no Train container of its own); <see cref="Clone"/>
        /// is the authoritative owner for a clone manager and every identity/member/graph
        /// decision prefers it.</summary>
        public required Train Train { get; init; }
        /// <summary>The split-clone owner when this record is a clone manager.</summary>
        public NativeManagerClone? Clone { get; init; }
        /// <summary>Clone member accessor (the clone's own ordered member list).</summary>
        public Func<IReadOnlyList<TrainVehicle>>? MembersOverride { get; init; }
        /// <summary>Clone manager graph (a NativeManagerControlGraph over clone.State).</summary>
        public NativeManagerControlGraph? GraphOverride { get; init; }
        /// <summary>Clone empty/retire step (inline empty-manager path).</summary>
        public Action<float>? EmptyStep { get; init; }
        public required NativeManagerMain<TrainVehicle>.Services MainServices { get; init; }
        public required Action<float> Followup { get; init; }
        public required Action<TrainVehicle,float> FirstPost { get; init; }
        public required Action<TrainVehicle,float> SecondPost { get; init; }
        public required Func<bool> DeferredReady { get; init; }
        public required Action Deferred { get; init; }

        /// <summary>The record identity: the clone for a clone manager, else the Train.</summary>
        public object Key => (object?)Clone ?? Train;
        public string Name => Clone?.Name ?? Train.Name;
        /// <summary>The manager's authoritative member list.</summary>
        public IReadOnlyList<TrainVehicle> Members => MembersOverride?.Invoke() ?? Train.Vehicles;
        /// <summary>The manager's shared state graph.</summary>
        public NativeManagerControlGraph ManagerGraph => GraphOverride ??
            Train.Physics.EngineControls.Graph;
    }

    /// <summary>One manager's observed main/post member sets for the last traced frame.
    /// Trace is opt-in so normal play does not allocate a per-frame record.</summary>
    public sealed class ManagerStep
    {
        public required Manager Manager { get; init; }
        public required IReadOnlyList<TrainVehicle> MainMembers { get; init; }
        public required IReadOnlyList<TrainVehicle> PostMembers { get; init; }
    }

    public sealed class Services
    {
        public required NativeTrainManagerSchedule<TrainVehicle>.WorldState WorldState { get; init; }
        public required NativeProductionMovement.Services Movement { get; init; }
        public required Func<IReadOnlyList<Manager>> ManagerOrder { get; init; }
        public required Action<float> PrepareFrame { get; init; }
        public required Action<float> PublishFrame { get; init; }
        /// <summary>Optional producer run after the world Move phase and before the manager
        /// rows: publishes the committed per-car momentum/mass pair into the native stores the
        /// manager main phase and channel publication read (vehicle +0x410 and the per-car
        /// source speed). A host that omits it leaves those stores at their last value.</summary>
        public Action? AfterMovement { get; init; }
        public required Action<Train,float> EmptyManager { get; init; }
        /// <summary>Manager release receiver (native 0x571b08). When supplied, a manager that
        /// was live on the previous frame and is consumed now is released exactly once before
        /// the frame's manager order is rebuilt: the composition defers every member (0x5467f0)
        /// and commits the manager's Train/Cleanup message. This is the real manager-release
        /// trigger; nothing else queues deferred owners.</summary>
        public Action<Train>? ManagerRelease { get; init; }
        public required Action<float> RetireDeferredOwners { get; init; }
        /// <summary>Admission for clone manager records (the composition's active set).
        /// Null admits only records whose clone is activated.</summary>
        public Func<Manager,bool>? AdmitManager { get; init; }
    }

    private readonly TrainSim world;
    private readonly Services services;
    private readonly NativeProductionMovement movement;
    private readonly Dictionary<object,NativeManagerMain<TrainVehicle>> main=[];
    private readonly Dictionary<object,NativeTrainManagerSchedule<TrainVehicle>> post=[];
    private readonly List<ManagerStep> steps=[];
    // Managers that were live on the previous frame. A live -> consumed transition is the
    // decoded manager-release event (0x571b08 callers are the session/map/world release and
    // save paths), so the release receiver runs once per manager, never per frame.
    private readonly HashSet<Train> liveManagerTrains=new(ReferenceEqualityComparer.Instance);
    public long CompletedFrames { get; private set; }
    public bool MeasureFrameTimings83 {get;set;}
    public NativeFrameTimings83 LastFrameTimings83 {get;private set;}

    /// <summary>Record observed main/post member sets for the next Advance calls.</summary>
    public bool TraceManagerSteps { get; set; }
    /// <summary>The last traced frame's per-manager member sets (in manager order).</summary>
    public IReadOnlyList<ManagerStep> LastSteps => steps;

    internal NativeProductionWorld(TrainSim world,Services services)
    {
        this.world=world;this.services=services;
        movement=new(world);
        _=ValidatedManagers();
        foreach(var train in world.Trains.Where(train=>!train.Consumed))
            liveManagerTrains.Add(train);
    }

    /// <summary>Validate the supplied manager order against the world's live managers and
    /// the clone admission rule. Reports the offending manager by name.</summary>
    public static void ValidateOrder(TrainSim world,IReadOnlyList<Manager> order)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(order);
        ValidateOrder(world,order,null);
    }

    public static void ValidateOrder(TrainSim world,IReadOnlyList<Manager> order,
        Func<Manager,bool>? admitted)
        =>ValidateOrderCore(world,order,admitted,false);

    private static void ValidateOrderCore(TrainSim world,IReadOnlyList<Manager> order,
        Func<Manager,bool>? admitted,bool ownsOrderSnapshot)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(order);
        var seen=new HashSet<object>(ReferenceEqualityComparer.Instance);
        foreach(var manager in order)
        {
            object key=manager.Key;
            if(!seen.Add(key))
                throw new InvalidDataException(
                    "Native manager order contains manager '"+manager.Name+"' more than once.");
            if(manager.Clone is null)
            {
                if(manager.Train is null)
                    throw new InvalidDataException(
                        "Native manager '"+manager.Name+"' has no Train or clone owner.");
                if(manager.Train.Consumed)
                    throw new InvalidDataException(
                        "Native manager order contains consumed manager '"+manager.Name+"'.");
                if(!world.Trains.Contains(manager.Train))
                    throw new InvalidDataException(
                        "Native manager order contains foreign manager '"+manager.Name+
                        "' that is not a composed live train.");
            }
            else
            {
                // A clone record carries its source Train for provenance, but the clone is
                // the authoritative manager: admission comes from the composition's active
                // clone set, not from the source Train's manager slot.
                if(!world.Trains.Contains(manager.Train))
                    throw new InvalidDataException(
                        "Split-clone manager '"+manager.Name+"' has a foreign source Train '"+
                        manager.Train.Name+"'.");
                bool admit=admitted?.Invoke(manager)??manager.Clone.Activated;
                if(!admit)
                    throw new InvalidDataException(
                        "Native manager order contains foreign clone manager '"+manager.Name+
                        "' that the composition has not activated.");
            }
            var expected=manager.Clone is not null
                ?manager.Clone.Members
                :manager.Train!.Vehicles;
            var mainMembers = manager.MainServices.Members();
            if (!(ownsOrderSnapshot && ReferenceEquals(mainMembers, expected)) && !mainMembers.SequenceEqual(expected))
                throw new InvalidDataException(
                    "Native manager '"+manager.Name+"' main services have foreign or reordered members.");
            var members = manager.Members;
            if (!(ownsOrderSnapshot && ReferenceEquals(members, expected)) && !members.SequenceEqual(expected))
                throw new InvalidDataException(
                    "Native manager '"+manager.Name+"' member accessor disagrees with its manager owner.");
        }
        foreach(var train in world.Trains.Where(t=>!t.Consumed))
            // The private fresh snapshot and sealed init-only manager keys
            // cannot change through the member/admission callbacks. Reuse the
            // duplicate-validation set instead of an M-wide search per Train.
            // Public/custom order callers retain their original live search.
            if(!(ownsOrderSnapshot?seen.Contains(train):
                order.Any(manager=>manager.Clone is null&&ReferenceEquals(manager.Train,train))))
                throw new InvalidDataException(
                    "Native manager order is missing live manager '"+train.Name+"'.");
    }

    // The last order ValidateOrder accepted, with a cheap roster fingerprint. Advance validates
    // unconditionally once per step; the readback asks for the same order before and after that
    // step, so validating there again repeated the identical check twice per frame (P5).
    private Manager[] _validatedOrder=[];
    private int[] _validatedMemberCount=[];
    private TrainVehicle[] _validatedMemberFirst=[];
    private TrainVehicle[] _validatedMemberLast=[];

    /// <summary>The current validated manager order (live Trains + active clones).
    ///
    /// The cached order is returned while every manager record and its member-roster
    /// fingerprint (count, first, last) are unchanged; anything else revalidates through the
    /// same <see cref="ValidateOrder"/> path by name. Advance validates unconditionally at the
    /// top of every step, so a roster change is still reported before it can be stepped; this
    /// cache only removes the two redundant readback revalidations of an already-validated
    /// frame.</summary>
    public IReadOnlyList<Manager> Managers
    {
        get
        {
            IReadOnlyList<Manager> live=services.ManagerOrder();
            return MatchesValidated(live)?_validatedOrder:ValidatedManagers();
        }
    }

    private bool MatchesValidated(IReadOnlyList<Manager> live)
    {
        if(live.Count!=_validatedOrder.Length)return false;
        for(int i=0;i<live.Count;i++)
        {
            Manager cached=_validatedOrder[i];
            if(!ReferenceEquals(cached,live[i]))return false;
            IReadOnlyList<TrainVehicle> members=live[i].Members;
            if(members.Count!=_validatedMemberCount[i])return false;
            if(members.Count!=0&&(!ReferenceEquals(members[0],_validatedMemberFirst[i])||
                !ReferenceEquals(members[^1],_validatedMemberLast[i])))return false;
        }
        return true;
    }

    /// <summary>The manager order used by the last Advance.</summary>
    public IReadOnlyList<Manager> LastManagerOrder { get; private set; } = [];

    /// <summary>The compose-time all-car movement order owned by the world solver. Split
    /// membership changes never remove a car from this order.</summary>
    public IReadOnlyList<TrainVehicle> MovementWorldOrder => movement.WorldOrder;

    internal NativeQuickDriveAdmissionStep PrepareQuickDriveAppend(NativeQuickDrivePlacementPlan plan)
        =>movement.PrepareQuickDriveAppend(plan.Train.Vehicles);

    /// <summary>Drop retained main/post receivers only at actual clone
    /// destruction. LastManagerOrder/trace remain historical frame snapshots.</summary>
    internal void RetireCloneManager(NativeManagerClone clone)
    {
        if(clone.Members.Count!=0)
            throw new InvalidDataException("Cannot retire world receivers for a populated clone manager.");
        main.Remove(clone);post.Remove(clone);
    }

    internal void ReleaseQuickDriveManager(Train train)
    {
        if(train.Consumed)return;
        if(services.ManagerRelease is null||!world.Trains.Contains(train))
            throw new InvalidDataException("QuickDrive DeleteTrain lost its installed native manager-release receiver.");
        services.ManagerRelease(train);
        train.Consumed=true;
        // The synchronous World.DeleteTrain receiver already ran. Do not
        // repeat it as a live-to-consumed transition at the next frame.
        liveManagerTrains.Remove(train);
    }

    private Manager[] ValidatedManagers()
    {
        var managers=services.ManagerOrder().ToArray();
        ValidateOrderCore(world,managers,services.AdmitManager,true);
        _validatedOrder=managers;
        if(_validatedMemberCount.Length!=managers.Length)
        {
            _validatedMemberCount=new int[managers.Length];
            _validatedMemberFirst=new TrainVehicle[managers.Length];
            _validatedMemberLast=new TrainVehicle[managers.Length];
        }
        for(int i=0;i<managers.Length;i++)
        {
            IReadOnlyList<TrainVehicle> members=managers[i].Members;
            _validatedMemberCount[i]=members.Count;
            _validatedMemberFirst[i]=members.Count==0?null!:members[0];
            _validatedMemberLast[i]=members.Count==0?null!:members[^1];
        }
        return managers;
    }

    /// <summary>Run the manager release receiver for every manager that was live on the
    /// previous frame and is consumed now. A released manager's members become deferred
    /// owners through the composition's decoded 0x5467f0 path; the transition fires once.
    /// A manager that was already emptied by the inline empty path (or merged away with its
    /// roster cleared) has no members to release and is not re-notified.</summary>
    private void ReleaseConsumedManagers()
    {
        if(services.ManagerRelease is null)return;
        foreach(var train in world.Trains)
        {
            if(!train.Consumed)
            {
                liveManagerTrains.Add(train);
                continue;
            }
            if(liveManagerTrains.Remove(train)&&train.Vehicles.Count>0)
                services.ManagerRelease(train);
        }
    }

    public void Advance(float dt)
    {
        bool measure=MeasureFrameTimings83;var timing=default(NativeFrameTimings83);
        long stamp=measure?System.Diagnostics.Stopwatch.GetTimestamp():0;
        double TakeTime()
        {
            if(!measure)return 0;
            long now=System.Diagnostics.Stopwatch.GetTimestamp();
            double elapsed=(now-stamp)*1000d/System.Diagnostics.Stopwatch.Frequency;stamp=now;return elapsed;
        }
        if(!float.IsFinite(dt)||dt<=0)throw new ArgumentOutOfRangeException(nameof(dt));
        // A membership operation that could not install its native manager (the application
        // roster changed but the composed graph could not follow) refuses the next frame BY
        // NAME instead of stepping a manager graph that no longer matches the roster. The
        // window's refusal policy then suspends the native world and keeps the ordinary
        // session on the application mover.
        if(world.NativeWorldRefusal is { } refusal)
            throw new NotSupportedException(refusal);
        ReleaseConsumedManagers();
        var managers=ValidatedManagers();
        LastManagerOrder=managers;
        steps.Clear();
        timing.Validation=TakeTime();
        services.PrepareFrame(dt);
        timing.Prepare=TakeTime();
        if(services.WorldState.PausedPhase==0)movement.Move(dt,services.Movement);
        timing.Movement=TakeTime();
        // The Move phase committed every car's momentum; republish the per-car speed stores
        // before the manager rows so manager+0x1e8 and the channel publication read the
        // frame's committed result instead of the previous value.
        services.AfterMovement?.Invoke();
        timing.AfterMovement=TakeTime();
        foreach(var manager in managers)
        {
            var members=manager.Members;
            if(members.Count==0)
            {
                // Empty managers never run main/post; the inline empty-manager path ages
                // and retires them. A Train manager supplies the world-level step; a split
                // clone supplies its own step over clone.State.
                if(manager.EmptyStep is {} empty)empty(dt);
                else services.EmptyManager(manager.Train,dt);
                if(TraceManagerSteps)
                    steps.Add(new()
                    {
                        Manager=manager,
                        MainMembers=Array.Empty<TrainVehicle>(),
                        PostMembers=Array.Empty<TrainVehicle>(),
                    });
                continue;
            }
            var graph=manager.ManagerGraph;
            object key=manager.Key;
            // Native 0x413af0: a non-empty manager resets +0x158 before main.
            graph.State.EmptyAge=0;
            if(!main.TryGetValue(key,out var receiver))main[key]=receiver=new(graph);
            else if(!ReferenceEquals(receiver.Graph,graph))throw new InvalidOperationException("Manager storage changed without lifecycle rebinding.");
            // The main-member snapshot is only read by the trace record. With tracing off
            // (normal play) it was still allocated for every manager on every frame.
            TrainVehicle[]? mainMembers=TraceManagerSteps?members.ToArray():null;
            receiver.MeasureFrameTimings83=measure;
            receiver.Update(dt,manager.MainServices);
            timing.Add(receiver.LastTimings83);
            timing.ManagerMain+=TakeTime();
            if(!post.TryGetValue(key,out var after))post[key]=after=new(graph.State){World=services.WorldState};
            after.Members.Clear();after.Members.AddRange(members);
            after.PostUpdate(dt,manager.Followup,manager.FirstPost,manager.SecondPost,manager.DeferredReady,manager.Deferred);
            // The clone is a normal manager in the tick order: count the frame here, not
            // in the aggregate-only StepActiveCloneManagers helper.
            manager.Clone?.Step();
            timing.ManagerPost+=TakeTime();
            if(TraceManagerSteps)
                steps.Add(new()
                {
                    Manager=manager,
                    MainMembers=mainMembers!,
                    PostMembers=after.Members.ToArray(),
                });
        }
        services.RetireDeferredOwners(dt);
        timing.Retire=TakeTime();
        services.PublishFrame(dt);CompletedFrames++;
        timing.Publish=TakeTime();timing.Add(world.LastPublicationTimings83);LastFrameTimings83=timing;
    }
}

public sealed partial class TrainSim
{
    public NativeProductionWorld? NativeWorld { get; private set; }
    /// <summary>A membership operation (application uncouple/couple) that changed the app
    /// roster but could not install/re-point its native owner. The next native frame refuses
    /// by name, so the session suspends cleanly instead of stepping a stale manager graph.</summary>
    public string? NativeWorldRefusal { get; internal set; }
    public NativeProductionWorld InstallNativeWorld(NativeProductionWorld.Services services)
    {
        if(NativeWorld is not null)throw new InvalidOperationException("Native world is already installed.");
        var candidate=new NativeProductionWorld(this,services);NativeWorld=candidate;return candidate;
    }

    /// <summary>Remove the installed native world so the application mover resumes. This is
    /// the session teardown path, not a recompose: the session's authored geometry, identity
    /// pool and per-car owners stay allocated on this TrainSim, and both the geometry binding
    /// and <see cref="InstallNativeWorld"/> refuse a second composition. A fresh native world
    /// therefore needs a fresh TrainSim (a fresh session).</summary>
    public void UninstallNativeWorld()
    {
        ClearLegacySignalLighting83();
        NativeWorld=null;
    }
}
