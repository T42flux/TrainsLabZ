namespace TrainzLab.Engine;

/// <summary>
/// M3.1 host seam for the compiled command runtime.
///
/// The compiled owner is created lazily and only when the explicit opt-in
/// <c>TRAINZLAB_COMPILED_COMMANDS</c> is set (default OFF); while OFF these members
/// are inert and no existing host path changes. When ON, migrated command requests
/// are executed by <see cref="CompiledCommandRuntime83"/> and their coupling messages
/// are posted through the M1.1 typed event queue via <see cref="GslHost.NativePostedRouter"/>
/// (the source router producer path) - this file never calls <c>Send</c>, so a migrated
/// command performs zero Python dispatch. Live dispatch re-wiring of the Python/GSL
/// command entries is M3.2; until then the existing Python path remains the production
/// owner and the compiled path is used by the fixture/producers that opt in explicitly.
/// </summary>
public sealed partial class GslHost
{
    private CompiledCommandRuntime83? compiledCommands83;
    private bool compiledCommandsInit83;
    private long compiledCommandsMigrated83;
    private long compiledCommandsRefused83;
    private long compiledCommandsTicked83;
    private long compiledCommandsPosts83;

    /// <summary>True when the explicit compiled-command opt-in is active for this process.</summary>
    public static bool CompiledCommandsRequested => CompiledCommandRuntime83.Requested;

    /// <summary>True once the compiled owner has been materialised for this host.</summary>
    public bool CompiledCommandsAttached => compiledCommands83 is not null;

    /// <summary>Counters: migrated requests accepted, refused, host ticks, posts emitted,
    /// and Python dispatches made by the migrated path (structurally 0 - the compiled owner
    /// has no Python dispatch path).</summary>
    public long CompiledCommandsMigrated => compiledCommandsMigrated83;
    public long CompiledCommandsRefused => compiledCommandsRefused83;
    public long CompiledCommandsTicked => compiledCommandsTicked83;
    public long CompiledCommandsPosts => compiledCommands83?.PostsPosted ?? 0;
    public long CompiledCommandsPythonDispatches => 0;

    /// <summary>Materialise the compiled command owner when the opt-in is active. Returns
    /// null on the default OFF path, so callers keep their existing behaviour.</summary>
    public CompiledCommandRuntime83? EnsureCompiledCommands()
    {
        if (!CompiledCommandRuntime83.Requested) return null;
        if (compiledCommandsInit83) return compiledCommands83;
        compiledCommandsInit83 = true;
        compiledCommands83 = new CompiledCommandRuntime83();
        // Coupling messages go through the M1.1 ordered/acked typed queue on the source
        // router producer path. Without an installed router the compiled owner refuses the
        // post by name instead of inventing a delivery.
        compiledCommands83.AttachPostSink(NativeCompiledCommandPost83);
        return compiledCommands83;
    }

    private bool NativeCompiledCommandPost83(uint source, uint destination, string major,
        string minor, uint rawDelay)
    {
        if (NativePostedRouter is not { } router) return false;
        bool posted = router.Post(source, destination, major, minor, rawDelay);
        if (posted) compiledCommandsPosts83++;
        return posted;
    }

    /// <summary>Live dispatch outcome: NotRequested keeps the existing Python path (default
    /// OFF, or an explicit verify-mode fallback); Handled/Refused mean the compiled owner
    /// answered instead of the Python transport.</summary>
    public enum CompiledCommandOutcome { NotRequested, Handled, Refused }

    public static bool CompiledCommandOwnMode =>
        CompiledCommandRuntime83.RequestedMode == "own";

    /// <summary>Per-car horn mapping supplied by the window audio owner (SND-04). Without it
    /// the compiled horn path can only refuse, so verify mode falls back to the current
    /// Python path and own mode names the missing mapping.</summary>
    public Func<TrainVehicle, string?>? CompiledHornResolver { get; set; }

    /// <summary>M3.2a effect sink bound by the window (horn/bell audio, native control
    /// application, decoded couple/decouple). Null = effects not migrated yet: verify mode
    /// counts a fallback and keeps the existing path, own mode refuses by name.</summary>
    public CompiledCommandEffects83? CompiledCommandEffects { get; set; }

    public bool CompiledCommandEffectsBound => CompiledCommandEffects is not null;

    public long CompiledCommandFallbacks { get; private set; }
    public long CompiledCommandRefusals { get; private set; }

    public CompiledCommandOutcome DispatchCompiledHorn(int train, string? sound)
    {
        if (!CompiledCommandRuntime83.Requested) return CompiledCommandOutcome.NotRequested;
        if (CompiledCommandEffects is not { } effects)
            return RefuseCompiled("horn",
                "The compiled horn effect owner is not bound (M3.2a wiring stage).");
        if (EnsureCompiledCommands() is null || NativeServiceWorld is not { } world ||
            train < 0 || train >= world.Trains.Count)
            return RefuseCompiled("horn", "The native world has no train " + train + ".");
        Train consist = world.Trains[train];
        bool front = consist.FrontVehicleIndex == 0;
        var ordered = new List<CompiledCommandRuntime83.HornCar>();
        IEnumerable<TrainVehicle> cars = front
            ? consist.Vehicles
            : Enumerable.Reverse(consist.Vehicles);
        foreach (TrainVehicle car in cars)
            ordered.Add(new(car.SourceKey, car.Spec.Powered,
                CompiledHornResolver?.Invoke(car)));
        var request = new CompiledCommandRuntime83.CommandRequest(
            unchecked((ulong)(uint)train + 1), CompiledCommandRuntime83.CommandKind.Horn,
            consist.Name, HornCars: ordered, ConsistHorn: sound);
        if (!TryExecuteCompiledCommand(request, out var result) ||
            result is not { State: CompiledCommandRuntime83.CommandState.Completed })
            return RefuseCompiled("horn",
                result?.Detail ?? "The compiled horn command was refused.");
        var (hornId, carIndex, _) = CompiledCommandRuntime83.ResolveDrivenHorn(
            ordered, sound);
        TrainVehicle? mappedCar = carIndex < 0 ? null
            : front ? consist.Vehicles[carIndex] : consist.Vehicles[^(carIndex + 1)];
        if (hornId is { Length: > 0 }) effects.StartHorn(consist, mappedCar, hornId);
        return CompiledCommandOutcome.Handled;
    }

    public CompiledCommandOutcome DispatchCompiledBell(int train, bool on)
    {
        if (!CompiledCommandRuntime83.Requested) return CompiledCommandOutcome.NotRequested;
        if (CompiledCommandEffects is not { } effects)
            return RefuseCompiled("bell",
                "The compiled bell effect owner is not bound (M3.2a wiring stage).");
        if (EnsureCompiledCommands() is null || NativeServiceWorld is not { } world ||
            train < 0 || train >= world.Trains.Count)
            return RefuseCompiled("bell", "The native world has no train " + train + ".");
        Train consist = world.Trains[train];
        var request = new CompiledCommandRuntime83.CommandRequest(
            unchecked((ulong)(uint)train + 100000),
            CompiledCommandRuntime83.CommandKind.Bell, consist.Name, BellOn: on);
        if (TryExecuteCompiledCommand(request, out _))
        {
            effects.SetBell(consist, on);
            return CompiledCommandOutcome.Handled;
        }
        return RefuseCompiled("bell", "The compiled bell command was refused.");
    }

    public CompiledCommandOutcome DispatchCompiledControl(int train, float? dcc, bool? head,
        bool? highbeam, bool? ditchFlashing, int? autopilotMode = null,
        (int Edge, float T)? target = null, bool clearTarget = false)
    {
        if (!CompiledCommandRuntime83.Requested) return CompiledCommandOutcome.NotRequested;
        if (CompiledCommandEffects is not { } effects)
            return RefuseCompiled("control",
                "The compiled control effect owner is not bound (M3.2a wiring stage).");
        if (clearTarget && target is null && dcc is null && head is null &&
            highbeam is null && ditchFlashing is null && autopilotMode is null)
            // A pure target clear still needs the VM target owner; never swallow it silently.
            return RefuseCompiled("control",
                "A pure target clear still needs the VM target owner (M3.2b-2).");
        if (EnsureCompiledCommands() is null || NativeServiceWorld is not { } world ||
            train < 0 || train >= world.Trains.Count)
            return RefuseCompiled("control", "The native world has no train " + train + ".");
        var args = new Dictionary<string, int>(StringComparer.Ordinal);
        if (head is bool headlight) args["head"] = headlight ? 1 : 0;
        if (highbeam is bool beam) args["highbeam"] = beam ? 1 : 0;
        if (ditchFlashing is bool ditch) args["ditchFlashing"] = ditch ? 1 : 0;
        if (autopilotMode is int mode) args["autopilot"] = mode;
        if (target is { } point)
        {
            args["targetEdge"] = point.Edge;
            args["targetT"] = BitConverter.SingleToInt32Bits(point.T);
        }
        var request = new CompiledCommandRuntime83.CommandRequest(
            unchecked((ulong)(uint)train + 200000),
            CompiledCommandRuntime83.CommandKind.Control, world.Trains[train].Name,
            Dcc: dcc ?? 0f, Args: args, AutopilotMode: autopilotMode,
            TargetEdge: target?.Edge, TargetT: target?.T, ClearTarget: clearTarget);
        if (TryExecuteCompiledCommand(request, out _))
        {
            effects.ApplyControl(world.Trains[train],
                new CompiledCommandEffects83.CompiledControlDemand(dcc, head, highbeam,
                    ditchFlashing, autopilotMode, target?.Edge, target?.T, clearTarget));
            return CompiledCommandOutcome.Handled;
        }
        return RefuseCompiled("control", "The compiled control command was refused.");
    }

    private CompiledCommandOutcome RefuseCompiled(string kind, string detail)
    {
        CompiledCommandRefusals++;
        if (CompiledCommandOwnMode)
        {
            Console.WriteLine("compiled-commands: " + kind + " refused (own mode): " + detail);
            return CompiledCommandOutcome.Refused;
        }
        CompiledCommandFallbacks++;
        return CompiledCommandOutcome.NotRequested;
    }

    /// <summary>Typed driver-command dispatch for the migrated queue assets (-3:10081
    /// Couple / -3:10082 Decouple). Returns true when the compiled owner answered; verify
    /// mode returns false on refusal so the existing consumer runs, own mode returns a named
    /// refusal string through <paramref name="result"/>.</summary>
    public bool TryCompiledDriverCommand(Train train, string kuid, out string result)
    {
        result = "";
        if (!CompiledCommandRuntime83.Requested) return false;
        if (CompiledCommandEffects is not { } effects)
        {
            CompiledCommandFallbacks++;
            return false;
        }
        if (EnsureCompiledCommands() is null || NativeServiceWorld is not { } world)
            return false;
        CompiledCommandRuntime83.CommandRequest request;
        if (kuid == "-3:10081")
        {
            Train? peer = world.Trains.FirstOrDefault(other =>
                !ReferenceEquals(other, train) && !other.Consumed);
            float gap = world.NearestCouplerGap(train);
            TrainVehicle first = train.Vehicles[0];
            TrainVehicle last = train.Vehicles[^1];
            bool front = (first.Dynamics?.CouplerCapabilities ?? 0) != 0;
            bool rear = (last.Dynamics?.CouplerCapabilities ?? 0) != 0;
            float relative = peer is null ? float.PositiveInfinity
                : MathF.Abs(train.Speed - peer.Speed);
            request = new CompiledCommandRuntime83.CommandRequest(
                unchecked((ulong)(uint)train.ConsistIndex + 300000),
                CompiledCommandRuntime83.CommandKind.Couple, train.Name,
                Couple: new(gap <= .5f && peer is not null, front, rear,
                    relative <= 8f, false), SuppressPosts: true);
        }
        else if (kuid == "-3:10082")
        {
            request = new CompiledCommandRuntime83.CommandRequest(
                unchecked((ulong)(uint)train.ConsistIndex + 400000),
                CompiledCommandRuntime83.CommandKind.Decouple, train.Name,
                VehicleCount: train.Vehicles.Count,
                Stopped: MathF.Abs(train.Speed) <= .01f, SuppressPosts: true);
        }
        else return false;
        bool admitted = TryExecuteCompiledCommand(request, out var compiledResult);
        if (!admitted)
        {
            string refusal = compiledResult?.Detail ?? "refused";
            if (CompiledCommandOwnMode)
            {
                CompiledCommandRefusals++;
                result = "Compiled command refused (own mode): " + refusal;
                return true;
            }
            CompiledCommandFallbacks++;
            return false;
        }
        // M3.2a: run the decoded effect owner; a failed effect in own mode is a named refusal,
        // in verify mode it falls back to the existing consumer.
        CompiledCommandEffects83.EffectResult effect = kuid == "-3:10081"
            ? effects.TryCouple(train)
            : effects.TryDecouple(train);
        if (!effect.Ok)
        {
            if (CompiledCommandOwnMode)
            {
                CompiledCommandRefusals++;
                result = "Compiled command effect refused (own mode): " + effect.Detail;
                return true;
            }
            CompiledCommandFallbacks++;
            return false;
        }
        return true;
    }

    /// <summary>Execute one typed command through the compiled owner. Returns false when the
    /// opt-in is OFF (host keeps its existing path) or when admission refused.</summary>
    public bool TryExecuteCompiledCommand(CompiledCommandRuntime83.CommandRequest request,
        out CompiledCommandRuntime83.CommandResult? result)
    {
        result = null;
        CompiledCommandRuntime83? runtime = EnsureCompiledCommands();
        if (runtime is null)
        {
            compiledCommandsRefused83++;
            return false;
        }
        bool admitted = runtime.Submit(request);
        if (admitted) compiledCommandsMigrated83++;
        else compiledCommandsRefused83++;
        if (runtime.Results.Count > 0) result = runtime.Results[^1];
        compiledCommandsPosts83 = runtime.PostsPosted;
        return admitted;
    }

    /// <summary>Resolve a legacy command id and execute it through the compiled owner; unmigrated
    /// ids return false so the caller's existing path is untouched.</summary>
    public bool TryExecuteCompiledCommandId(string commandId, uint actorIdentity,
        string actorKey, out CompiledCommandRuntime83.CommandResult? result)
    {
        result = null;
        if (!CompiledCommandRuntime83.TryMapCommandId(commandId, out var kind)) return false;
        return TryExecuteCompiledCommand(new CompiledCommandRuntime83.CommandRequest(
            actorIdentity, kind, actorKey), out result);
    }

    /// <summary>Advance the compiled command clock (only meaningful when the owner exists).</summary>
    public IReadOnlyList<CompiledCommandRuntime83.CommandResult> TickCompiledCommands(float dt)
    {
        if (compiledCommands83 is null) return [];
        compiledCommandsTicked83++;
        var produced = compiledCommands83.Tick(dt);
        compiledCommandsPosts83 = compiledCommands83.PostsPosted;
        return produced;
    }

    /// <summary>Release the compiled owner at host teardown; harmless when never created.</summary>
    public void DisposeCompiledCommands()
    {
        compiledCommands83?.Dispose();
        compiledCommands83 = null;
        compiledCommandsInit83 = false;
    }
}
