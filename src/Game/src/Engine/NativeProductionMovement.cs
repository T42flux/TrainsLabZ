namespace TrainzLab.Engine;

/// <summary>Production objects share their actual impulse/effort owners with
/// the independent movement receiver. This is the world Move phase only;
/// manager/control/post phases and rendering must follow in their native order.</summary>
public sealed partial class NativeProductionMovement
{
    public sealed class Services
    {
        public required Func<IReadOnlyList<TrainVehicle>> WorldOrder { get; init; }
        public required Action<TrainVehicle,NativeSourceVehicleGeometry.Vehicle> PrepareGeometry { get; init; }
        public required Func<TrainVehicle,NativeMovementLimits> Limits { get; init; }
        public required Action<TrainVehicle,bool> Stop { get; init; }
        public required Action<TrainVehicle,bool> Violation { get; init; }
        public required Action<TrainVehicle> TraversalFailure { get; init; }
        /// <summary>Optional named diagnostic emitted immediately before
        /// <see cref="TraversalFailure"/>. The derail admission itself is unchanged; this
        /// receiver exists so a traversal refused for a port-only reason (no selected junction
        /// branch / no neighbour) is counted and named instead of vanishing into an unnamed
        /// derail admission.</summary>
        public Action<TrainVehicle,NativeTraversalRefusal>? TraversalRefused { get; init; }
        public required Action<TrainVehicle> AfterCommit { get; init; }
        public Action<TrainVehicle,double,float>? PhysicsCommit {get;init;}
    }

    private readonly NativeAuthoredWorldBinding binding;
    private readonly TrainSim world;
    private readonly NativeParallelCouplerSolver24 parallelSolver24=new();
    private readonly Dictionary<TrainVehicle,NativeDccCoupledVehicle> owners;
    /// <summary>The COMPOSE-TIME all-car world order. A split moves a car's manager
    /// membership but never its world movement ownership: the car stays in this order and
    /// keeps being integrated/committed by the world solver (executed native evidence:
    /// 81/81 commits before and after the split). Do not re-derive this from Train.Vehicles;
    /// a moved car would then drop out of the solver and silently stop moving.</summary>
    private readonly TrainVehicle[] worldOrder;
    public NativeProductionMovement(TrainSim world)
    {
        this.world=world;
        binding=world.AuthoredGeometry??throw new InvalidOperationException("Production source geometry must be bound first.");
        var vehicles=world.Trains.SelectMany(t=>t.Vehicles).ToArray();
        if(vehicles.Any(v=>v.Dynamics is null||v.SourceGeometry is null))throw new InvalidDataException("Missing production physics/geometry owner.");
        worldOrder=vehicles;
        owners=vehicles.ToDictionary(v=>v,v=>new NativeDccCoupledVehicle
        {
            Coupler=v.SourceGeometry!.Motion,Force=v.Dynamics!.NativeForce.Pipeline,Effort=v.Dynamics.NativeForce.Effort
        });
    }

    public NativeDccCoupledVehicle Owner(TrainVehicle vehicle)=>owners[vehicle];

    internal NativeQuickDriveAdmissionStep PrepareQuickDriveAppend(IReadOnlyList<TrainVehicle> cars)
    {
        var rows=new Dictionary<TrainVehicle,(NativeDccForcePipeline Force,NativeControlEffort Effort)>();
        foreach(var car in cars)
        {
            if(owners.ContainsKey(car)||car.Dynamics is not {} dynamics)
                throw new InvalidDataException("New movement member lacks its unique live impulse/effort owners.");
            // SourceGeometry is published by the preceding geometry step; use
            // the plan's already allocated owner in the deferred commit below.
            rows.Add(car,(dynamics.NativeForce.Pipeline,dynamics.NativeForce.Effort));
        }
        return new(()=>
        {
            foreach(var row in rows)
                owners.Add(row.Key,new NativeDccCoupledVehicle{Coupler=row.Key.SourceGeometry?.Motion??
                    throw new InvalidDataException("New source geometry was not published before movement admission."),
                    Force=row.Value.Force,Effort=row.Value.Effort});
        },()=>{foreach(var row in rows)owners.Remove(row.Key);});
    }

    /// <summary>Refused source-domain traversals since process start. Diagnostic only: the
    /// derail admission below still runs exactly as received.</summary>
    public static long TraversalRefusals83 { get; private set; }
    /// <summary>The last refused traversal, or null. Nothing is built until one is refused.</summary>
    public static string? LastTraversalRefusal83 { get; private set; }
    /// <summary>One refused source-domain traversal: the car, the coordinate the walk clamped
    /// to, and whether the walk reported completion. This names the observation the port can
    /// prove; it does not classify the cause, because the missing input is not established.</summary>
    public readonly record struct NativeTraversalRefusal(string VehicleKey,
        NativeTrackCoordinate RefusedAt,bool Completed)
    {
        public override string ToString()
            =>"car '"+VehicleKey+"' at edge "+RefusedAt.Edge+" distance "+
                RefusedAt.Distance.ToString("F3")+(RefusedAt.Flipped?" (flipped)":"")+
                (Completed?"":" (walk did not complete)");
    }
    /// <summary>Reset the process-wide diagnostic for a fresh session's compose.</summary>
    public static void ResetTraversalDiagnostics()
    {
        TraversalRefusals83=0;LastTraversalRefusal83=null;
    }

    /// <summary>The compose-time all-car movement order (includes split-clone members).</summary>
    public IReadOnlyList<TrainVehicle> WorldOrder => world.LiveVehicleContacts?.MovementOrder??worldOrder;

    public void Move(float dt,Services services)
    {
        if(!float.IsFinite(dt)||dt<=0)throw new ArgumentOutOfRangeException(nameof(dt));
        // No CaptureMembership() here: that helper validates the current application roster
        // covers every bind-time geometry owner, and a native split intentionally partitions
        // the application roster (moved cars leave Train.Vehicles) while the world car list
        // and each car's geometry owner stay unchanged. The ownership invariant that still
        // holds is checked below: this solver's compose-time order is exactly the retained
        // per-car owner set, each car present once.
        // Snapshot once: manager/script callbacks later cannot replace this
        // world's order partway through prediction/constraint/commit passes.
        var preparation=AcquireMovementPreparation();
        try
        {
        var live = world.LiveVehicleContacts;
        PrepareMovement(preparation, live?.MovementOrder ?? services.WorldOrder(), live, owners, services.Limits);
        var order=preparation.Order;var byMotion=preparation.ByMotion;var limits=preparation.Limits;
        foreach(var vehicle in order)services.PrepareGeometry(vehicle,vehicle.SourceGeometry!);
        world.LiveVehicleContacts?.Refresh(dt);
        NativeDccCoupledState.MoveParallel24(PreparedCoupled(preparation,owners),parallelSolver24,preparation.Motion,dt,
            (motion,delta)=>
            {
                var vehicle=order[byMotion[motion]];
                // Original540898 returns before on-rail traversal for a
                // derailed car; the remaining world commit/post phases run.
                if(!world.DerailState(vehicle).Read()&&!binding.Geometry.Move(motion,delta))
                {
                    // D3: name the refusal before the received derail admission. A missing
                    // selected branch / missing neighbour reaches here through the clamped
                    // coordinate, so it must be visible as a traversal refusal, not only as a
                    // derailment. The admission call below is unchanged.
                    var refusal=new NativeTraversalRefusal(
                        vehicle.SourceGeometry?.Motion.Id??vehicle.SourceKey,
                        vehicle.SourceGeometry?.Coordinate??default,
                        vehicle.SourceGeometry?.TraversalCompleted??false);
                    TraversalRefusals83++;
                    LastTraversalRefusal83=refusal.ToString();
                    services.TraversalRefused?.Invoke(vehicle,refusal);
                    services.TraversalFailure(vehicle);
                }
                // Original540da0 refreshes gaps before89a418 publishes the
                // committed physical momentum and invokes controlsvirtual38.
                binding.Geometry.RefreshGaps(motion);
            },
            (motion,delta)=>
            {
                int index = byMotion[motion];
                var vehicle = order[index];
                var limit = limits[index];
                limit.CurrentSpeed = vehicle.SourceGeometry!.Speed;
                return limit.Filter(delta, (Vehicle: vehicle, Services: services),
                    static (context, rear) => context.Services.Stop(context.Vehicle, rear),
                    static (context, rear) => context.Services.Violation(context.Vehicle, rear));
            },
            coupled=>
            {
                var vehicle=order[byMotion[coupled.Coupler]];
                services.AfterCommit(vehicle);
            }, () =>
            {
                var constrain = binding.Geometry.ConstrainPredictedContacts;
                if (constrain is null) return;
                constrain(preparation.LiveOwner is not null
                    ? preparation.Motion : order.Select(v => owners[v].Coupler).ToArray());
            },
            (coupled,momentum,time)=>services.PhysicsCommit?.Invoke(order[byMotion[coupled.Coupler]],momentum,time));
        }
        finally{ReleaseMovementPreparation(preparation);}
    }
}
