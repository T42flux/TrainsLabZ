using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Host seam for the canonical C# driver planner. Installed in-process native
/// worlds use the real plan/commit/block/condition services without an experiment flag;
/// legacy reference-host experiments remain opt-in. The existing source clock, posted
/// router, native path search and direct driver domain retain execution ownership.
/// No second clock/event queue, Python dispatch or alternate physics is introduced.</summary>
public sealed partial class GslHost
{
    public const string CompiledAiDirectoryVariable = "TRAINZLAB_COMPILED_AI_DIR";

    private CompiledAiRuntime83? compiledAi83;
    private bool compiledAiInit83;
    private ulong compiledAiObserved83;
    private long compiledAiTicked83, compiledAiDecisions83, compiledAiPlans83;
    private long compiledAiNoPath83, compiledAiBlocks83, compiledAiWaits83, compiledAiWakes83;
    private long compiledAiFaults83, compiledAiManual83, compiledAiUndecidedD283;
    private long compiledAiClockRewinds83, compiledAiClockRewindRefusals83;
    private readonly Dictionary<ulong, CompiledAiRequest83> compiledAiRequests83 = new();
    private readonly Dictionary<string, string> compiledAiBlockKinds83 = new(StringComparer.Ordinal);

    public static bool CompiledAiRequested => CompiledAiRuntime83.Requested;
    public bool CompiledAiAttached => compiledAi83 is not null;
    public long CompiledAiTicked => compiledAiTicked83;
    public long CompiledAiDecisions => compiledAiDecisions83;
    public long CompiledAiPlans => compiledAiPlans83;
    public long CompiledAiPlanNoPath => compiledAiNoPath83;
    public long CompiledAiBlocksObserved => compiledAiBlocks83;
    public long CompiledAiWaits => compiledAiWaits83;
    public long CompiledAiWakes => compiledAiWakes83;
    public long CompiledAiFaults => compiledAiFaults83;
    public long CompiledAiManualTakeovers => compiledAiManual83;
    public long CompiledAiRefusals => compiledAi83?.Refusals ?? 0;
    public long CompiledAiActiveInstances => compiledAi83?.ActiveCount ?? 0;
    /// <summary>D2 boundary: native blockers classified as signals with no decided policy.
    /// Counted here and in the runtime; the policy is never invented.</summary>
    public long CompiledAiUndecidedSignalBlocks => compiledAiUndecidedD283;
    /// <summary>Structurally zero: the compiled runtime never dispatches to Python.</summary>
    public long CompiledAiPythonDispatches => 0;
    public long CompiledAiClockRewinds => compiledAiClockRewinds83;
    public long CompiledAiClockRewindRefusals => compiledAiClockRewindRefusals83;

    /// <summary>The in-process production driver domain requires this native planner.
    /// Legacy reference-host experiments retain their explicit opt-in. Direct hosts
    /// wait for the installed canonical world/router before allocating the owner.</summary>
    public CompiledAiRuntime83? EnsureCompiledAi()
    {
        if (!CompiledAiRuntime83.Requested && !IsInProcess83) return null;
        // FrameInProcess83 installs these aliases from the authoritative world.
        // Do not attach a planner to a partially installed or stale world/router.
        if (IsInProcess83 && (NativeServiceWorld is not
            { NativeWorld: not null, SourceTrackGraph: not null, SourceTrackNavigation: not null,
              PhysicalMembership: not null, ManagerMembership: not null, SourcePostedRouter: { } router }
            || !ReferenceEquals(NativePostedRouter, router))) return null;
        if (compiledAiInit83) return compiledAi83;
        compiledAiInit83 = true;
        var services = new CompiledAiHostServices83
        {
            ClockProvider = () => LastAuthoritativeSubmittedClock,
            FrameProvider = () => NativePostedRouter?.Sequence ?? 0ul,
            Planner = PlanCompiledAi83,
            // Stage-3 owns the compiled effects/callback playback. Stage-2 keeps the host
            // mapping only; the C3 PlanDriverNavigation83 owner still performs its existing
            // immediate turnaround commit (open decision, no physical-owner change here).
            Commit = IsInProcess83 ? CommitInProcessAi83 : null,
            BlockReader = ReadCompiledAiBlock83,
            ConditionEvaluator = EvaluateCompiledAiCondition83,
            LogSink = message => Console.Error.WriteLine("compiled-ai: " + message),
        };
        compiledAi83 = new CompiledAiRuntime83(services);
        if(IsInProcess83)compiledAi83.RequestOwnerAlive91=CompiledAiRequestOwnerAlive91;
        // Single live-world bridge: Train ownership changes notify the attached runtime.
        NativeAiOwnershipObserver83.Observer = ObserveAiOwnership;
        return compiledAi83;
    }

    /// <summary>Observe this tick's deliveries and advance the runtime on the supplied
    /// authoritative clock (called from the M2.2 posted-router/frame block in the window).
    /// Never throws into the scenario: runtime/clock failures are counted and logged, so the
    /// default and reference paths stay alive while stage-3 is incomplete.</summary>
    public void TickCompiledAi(double clockSeconds)
    {
        CompiledAiRuntime83? runtime = EnsureCompiledAi();
        if (runtime is null) return;
        // A typed save adopts a new runtime over the same host. Rebind this
        // non-serialized service just as for a newly created native planner.
        if(IsInProcess83)runtime.RequestOwnerAlive91??=CompiledAiRequestOwnerAlive91;
        if (!_available) return;
        try
        {
            if (NativePostedRouter is { } router)
            {
                if(IsInProcess83)ObserveInProcessRequestPosted83(router.Pending);
                ulong to = router.Sequence;
                if (to > compiledAiObserved83)
                {
                    var delivered = router.Pending
                        .Where(delivery => delivery.Sequence > compiledAiObserved83)
                        .Select(delivery => new CompiledRuleEvent83(delivery.Sequence,
                            delivery.Message.Source, delivery.Message.Destination,
                            delivery.Message.Major, delivery.Message.Minor)).ToArray();
                    runtime.ObserveEvents(delivered);
                    compiledAiObserved83 = to;
                }
                else if (to < compiledAiObserved83)
                {
                    // M6 owns typed restore; a restored router may restart its sequence.
                    // Never re-deliver and never invent: resync and count (stage-3 limit).
                    compiledAiObserved83 = to;
                    compiledAiClockRewinds83++;
                }
            }
            try
            {
                runtime.SyncClock(clockSeconds, (ulong)compiledAiTicked83);
            }
            catch (InvalidDataException rewind)
            {
                compiledAiClockRewindRefusals83++;
                if (compiledAiClockRewindRefusals83 == 1)
                    Console.Error.WriteLine("compiled-ai: " + rewind.Message +
                        " (runtime not restored; stage-3/M6 save wiring deferred)");
                return;
            }
            runtime.Tick();
            compiledAiTicked83++;
            compiledAiDecisions83 = runtime.Decisions;
            compiledAiPlans83 = runtime.Plans;
            compiledAiNoPath83 = runtime.PlanNoPath;
            compiledAiBlocks83 = runtime.BlocksObserved;
            compiledAiWaits83 = runtime.WaitsRegistered;
            compiledAiWakes83 = runtime.Wakes;
            compiledAiFaults83 = runtime.Faults;
            compiledAiManual83 = runtime.ManualTakeovers;
            if (compiledAiTicked83 > 0 && compiledAiTicked83 % 120 == 0) FlushCompiledAiEvidence();
        }
        catch (Exception error)
        {
            compiledAiFaults83++;
            Console.Error.WriteLine("compiled-ai: tick failed: " + error.Message);
        }
    }

    /// <summary>Control-ownership observation from the native/window owners. One call per
    /// owner transition; a no-op when the runtime is not attached (default OFF).</summary>
    public void ObserveAiOwnership(Train train)
    {
        CompiledAiTrace83.Ownership(train);
        if(IsInProcess83&&inProcessDriverInternalControl83)return;
        CompiledAiRuntime83? runtime = compiledAi83;
        if (runtime is null || (!CompiledAiRuntime83.Requested && !IsInProcess83)) return;
        CompiledAiMode83 mode = train.NativeAutopilotMode switch
        {
            NativeTrainControl.Autopilot => CompiledAiMode83.Autopilot,
            NativeTrainControl.AutoManual => CompiledAiMode83.AutoManual,
            NativeTrainControl.Script => CompiledAiMode83.Script,
            _ => CompiledAiMode83.Manual,
        };
        runtime.SetOwnership(new CompiledAiOwnership83(mode,
            train.Driver?.IdentityKey ?? "", train.ControlOwnerReason,
            LastAuthoritativeSubmittedClock),train.NativeIdentity);
    }

    /// <summary>Optional in-world evidence hook (TRAINZLAB_COMPILED_AI_DIR); temp+replace,
    /// no I/O at all when the variable is unset (default OFF).</summary>
    public void FlushCompiledAiEvidence()
    {
        string? directory = Environment.GetEnvironmentVariable(CompiledAiDirectoryVariable);
        if (string.IsNullOrWhiteSpace(directory)) return;
        try
        {
            Directory.CreateDirectory(directory);
            var report = new Dictionary<string, object?>
            {
                ["schema"] = "avd-m4-compiled-ai-host/1",
                ["utc"] = DateTime.UtcNow.ToString("O"),
                ["attached"] = CompiledAiAttached,
                ["requestedMode"] = CompiledAiRuntime83.Requested,
                ["clock"] = LastAuthoritativeSubmittedClock,
                ["ticked"] = compiledAiTicked83,
                ["requests"] = compiledAi83?.Requests ?? 0L,
                ["decisions"] = compiledAiDecisions83,
                ["plans"] = compiledAiPlans83,
                ["planNoPath"] = compiledAiNoPath83,
                ["blocksObserved"] = compiledAiBlocks83,
                ["undecidedSignalBlocks"] = compiledAiUndecidedD283,
                ["waitsRegistered"] = compiledAiWaits83,
                ["wakes"] = compiledAiWakes83,
                ["reached"] = compiledAi83?.Reached ?? 0L,
                ["manualTakeovers"] = compiledAiManual83,
                ["refusals"] = compiledAi83?.Refusals ?? 0L,
                ["faults"] = compiledAiFaults83,
                ["pythonDispatches"] = 0L,
                ["activeInstances"] = compiledAi83?.ActiveCount ?? 0,
                ["clockRewinds"] = compiledAiClockRewinds83,
                ["clockRewindRefusals"] = compiledAiClockRewindRefusals83,
            };
            string json = JsonSerializer.Serialize(report,
                new JsonSerializerOptions { WriteIndented = true });
            string temp = Path.Combine(directory, "compiled-ai-host.json.tmp");
            File.WriteAllText(temp, json);
            File.Move(temp, Path.Combine(directory, "compiled-ai-host.json"), overwrite: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-ai: evidence flush failed: " + error.Message);
        }
    }

    public void DisposeCompiledAi()
    {
        FlushCompiledAiEvidence();
        NativeAiOwnershipObserver83.Observer = null;
        compiledAi83?.Dispose();
        compiledAi83 = null;
        compiledAiInit83 = false;
        compiledAiObserved83 = 0;
        compiledAiRequests83.Clear();
        compiledAiBlockKinds83.Clear();
    }

    /// <summary>Host planner: map the existing world owner's plan to the typed decision
    /// fields. The C3 owner's immediate turnaround commit is unchanged here; stage-3 owns
    /// the compiled callback playback (open decision).</summary>
    private CompiledAiPlanResult83? PlanCompiledAi83(CompiledAiRequest83 request)
    {
        compiledAiRequests83[request.Id] = request;
        if (NativeServiceWorld is not { } world)
            throw new InvalidOperationException("No current native AI world.");
        string targetKey = request.TargetObjectId ?? request.TargetKey;
        bool directVehicle=IsInProcess83&&targetKey.StartsWith("vehicle:",StringComparison.Ordinal);
        if (!directVehicle&&!targetKey.StartsWith("route:", StringComparison.Ordinal) &&
            !targetKey.StartsWith("signal:", StringComparison.Ordinal))
            targetKey = "route:" + targetKey;
        NativeDriverNavigationPlan83.Result plan;
        if(IsInProcess83&&request.TargetKind=="Industry")
        {
            if(!inProcessDriverDomains83.TryGetValue(request.DriverKey,out var industry)||industry.Request!=request.Id||industry.IndustryRoute!=targetKey)
                throw new InvalidDataException("Source Industry request lost its exact admitted area owner.");
            plan=world.PlanDirectIndustryArea83(request.ManagerIdentity,industry.IndustryLine,request.Drive);
        }
        else
        {
            NativeAuthoredPlacement target=directVehicle?world.DirectDriverVehiclePlacement83(targetKey[8..]):world.SourceTrackside(targetKey);
            plan=world.PlanDriverNavigation83(request.ManagerIdentity,target,request.Drive,
                request.DriverKey,request.DriverScriptIdentity,request.TargetKind,request.TargetObjectId??request.TargetKey,
                directVehicle?world.DirectDriverVehicleDescriptor83(targetKey[8..],
                    inProcessDriverDomains83.TryGetValue(request.DriverKey,out var targetDomain)?targetDomain.RequestedVehicleEnd:null):null);
        }
        if (IsInProcess83 && !plan.Found)
            ReportInProcessPlanFailure98(world, request.ManagerIdentity, plan);
        CompiledAiStep83[] steps = plan.Steps
            .Select(step => new CompiledAiStep83(step.Method, step.Receiver, step.Direction))
            .ToArray();
        return new CompiledAiPlanResult83(plan.Found, plan.Reverse, steps,
            CompiledAiPlanSha83(plan), plan.FrontCost, plan.RearCost, plan.Stage);
    }

    private void ReportInProcessPlanFailure98(TrainSim world, uint managerId, NativeDriverNavigationPlan83.Result plan)
    {
        if (plan.Stage == "no source path")
        {
            world.DriverMessageEvents.Post("$msg_driverspec_worldstate_dest_check_2", managerId);
            return;
        }
        if (plan.Stage != "unowned source junction" || world.SourceTrackGraph is not { } graph) return;
        var previous = plan.Steps.LastOrDefault(step => step.Method == "DriverTakeJunction" &&
            graph.TryJunction(step.Receiver, out var junction) && !junction.Source.TopologyOnly922);
        if (previous is null)
        {
            world.DriverMessageEvents.PostMissingNavigationLever98(managerId, null);
            return;
        }
        if (ConditionObjectName83(previous.Receiver) is { } name)
            world.DriverMessageEvents.PostMissingNavigationLever98(managerId, name);
    }

    private CompiledAiBlock83? ReadCompiledAiBlock83(CompiledAiRequest83 request)
    {
        compiledAiRequests83[request.Id] = request;
        if (NativeServiceWorld is not { } world) return null;
        // A real coupling can retire the request's old manager before the
        // command scheduler handles its genuine Coupled message. Its canonical
        // joined membership is not another route blocker or a new request.
        if(IsInProcess83&&inProcessDriverDomains83.TryGetValue(request.DriverKey,out var joined)&&
           joined.Request==request.Id&&DirectDriverCouplingJoined83(joined))
            return new CompiledAiBlock83("joined:"+request.Id,"none",null,0,0,null,null,0f,null);
        NativeAutopilotStop83.Object source =
            world.ReadAutopilotStopObject83(request.ManagerIdentity);
        string blockId = request.ManagerIdentity.ToString(CultureInfo.InvariantCulture) + ":" +
            source.Limiting.ToString(CultureInfo.InvariantCulture) + ":" + source.Kind;
        compiledAiBlockKinds83[blockId] = source.Kind;
        if (string.Equals(source.Kind, "signal", StringComparison.Ordinal) &&
            source.Policy is null)
            compiledAiUndecidedD283++; // D2 boundary: hold, never invent stop/clear
        return new CompiledAiBlock83(blockId, source.Kind, source.Key, source.Limiting,
            source.Flags, source.Policy, source.Junction, 0f, null);
    }

    /// <summary>Condition owner for typed AI waits: block cleared (native blocker record) and
    /// target reached (existing Train.VmAutopilotReached owner). Unknown conditions return
    /// null so the runtime faults by name instead of assuming success.</summary>
    private bool? EvaluateCompiledAiCondition83(string conditionKey)
    {
        if (conditionKey.StartsWith("block:", StringComparison.Ordinal))
        {
            string blockId = conditionKey[6..];
            if(IsInProcess83&&NativeServiceWorld is{} liveWorld)
            {
                string managerText=blockId.Split(':',2)[0];
                if(!uint.TryParse(managerText,NumberStyles.None,CultureInfo.InvariantCulture,out uint manager))return null;
                // The stored record names the old blocker. Re-read the actual
                // scanner owner; a cached old kind cannot prove that it cleared.
                var current=liveWorld.ReadAutopilotStopObject83(manager);
                // A retained limiting-object identity is not a red signal.
                // Re-read its live driving policy: yellow/clear permit progress.
                return current.Kind=="none"||current.Kind=="signal"&&current.Policy is 1 or 2;
            }
            return compiledAiBlockKinds83.TryGetValue(blockId, out string? kind)
                ? !string.Equals(kind, "none", StringComparison.Ordinal)
                : null;
        }
        if (conditionKey.StartsWith("reached:", StringComparison.Ordinal) &&
            ulong.TryParse(conditionKey[8..], NumberStyles.None,
                CultureInfo.InvariantCulture, out ulong requestId) &&
            compiledAiRequests83.TryGetValue(requestId, out CompiledAiRequest83? request))
        {
            if(IsInProcess83)return DirectDriverScheduleReached83(requestId);
            if (NativeServiceWorld is not { } world) return null;
            try
            {
                return world.ResolveNativePriorityManager(request.ManagerIdentity)
                    .Train.VmAutopilotReached;
            }
            catch (InvalidOperationException)
            {
                return null; // manager replaced/retired: fault by name, never rebind silently
            }
        }
        return null;
    }

    private static string CompiledAiPlanSha83(NativeDriverNavigationPlan83.Result plan)
    {
        var builder = new StringBuilder("ai-plan/1;");
        builder.Append(plan.Found ? '1' : '0').Append(';')
            .Append(plan.Reverse ? '1' : '0').Append(';')
            .Append(plan.Stage).Append(';')
            .Append(plan.FrontCost.ToString("R", CultureInfo.InvariantCulture)).Append(';')
            .Append(plan.RearCost.ToString("R", CultureInfo.InvariantCulture)).Append(';');
        foreach (NativeDriverNavigationPlan83.Step step in plan.Steps)
            builder.Append(step.Method).Append(':').Append(step.Receiver).Append(':')
                .Append(step.Direction?.ToString(CultureInfo.InvariantCulture) ?? "-")
                .Append(';');
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(builder.ToString())))
            .ToLowerInvariant();
    }
}

/// <summary>Single live-world bridge: Train control-owner methods notify the attached
/// compiled AI runtime. Null on the default path (and after Dispose), so the observer is a
/// no-op and allocates nothing when the feature is OFF. Only one host/world is live at a
/// time in this engine; the seam clears the observer on dispose.</summary>
internal static class NativeAiOwnershipObserver83
{
    internal static Action<Train>? Observer;
    internal static void Observe(Train train)
    {
        // The trace writer is env-gated and independent of the runtime attachment, so
        // reference and own captures record the same ownership transitions.
        CompiledAiTrace83.Ownership(train);
        Observer?.Invoke(train);
    }
}


public sealed partial class GslHost
{
    /// <summary>Reference-trace shim (stage-3 capture only): execute the same C3 plan and
    /// blocker reads a Python `driver-navigation83` request performs, so the reference trace
    /// can be captured without a scenario that drives the VM navigation path. It never owns
    /// a compiled runtime and never changes physical ownership; C3's existing turnaround
    /// commit stays in the existing owner.</summary>
    internal NativeDriverNavigationPlan83.Result RunReferenceAiRequest83(CompiledAiRequest83 request)
    {
        if (NativeServiceWorld is not { } world)
            throw new InvalidOperationException("Reference AI trace has no native world.");
        string targetKey = request.TargetObjectId ?? request.TargetKey;
        if (!targetKey.StartsWith("route:", StringComparison.Ordinal) &&
            !targetKey.StartsWith("signal:", StringComparison.Ordinal))
            targetKey = "route:" + targetKey;
        NativeAuthoredPlacement target = world.SourceTrackside(targetKey);
        NativeDriverNavigationPlan83.Result plan = world.PlanDriverNavigation83(
            request.ManagerIdentity, target, request.Drive, request.DriverKey,
            request.DriverScriptIdentity, request.TargetKind,
            request.TargetObjectId ?? request.TargetKey);
        // The Python stop-object getter performs the same native blocker read; doing it here
        // records the block evidence for the reference trace (no mutation).
        _ = world.ReadAutopilotStopObject83(request.ManagerIdentity);
        return plan;
    }
}

/// <summary>Stage-3 diagnostic trace writer (`TRAINZLAB_COMPILED_AI_TRACE=<dir>`).
///
/// Default OFF: with the variable unset, every method returns without touching the world,
/// allocating a writer or affecting behaviour. When set, records are appended to
/// `<dir>/trace-<route>.jsonl` in the harness `avd-m4-ai-trace/1` schema (request, decision,
/// callback, block, ownership) using a monotonic per-route sequence. IO failures are reported
/// once on stderr and disable the writer; they never throw into the scenario. The writer is a
/// development/acceptance diagnostic only; it is not a gameplay, save or network owner.
/// The active route is set by the staged shell scenarios via <see cref="RouteName"/> (and may
/// fall back to `TRAINZLAB_COMPILED_AI_ROUTE` for a harness-provided value).</summary>
public static class CompiledAiTrace83
{
    public const string EnvDirectory = "TRAINZLAB_COMPILED_AI_TRACE";
    public const string EnvRoute = "TRAINZLAB_COMPILED_AI_ROUTE";
    public const string Schema = "avd-m4-ai-trace/1";

    private static readonly object Gate = new();
    private static readonly System.Collections.Generic.Dictionary<string, System.IO.StreamWriter> Writers = new(StringComparer.Ordinal);
    private static readonly System.Collections.Generic.Dictionary<string, long> Sequences = new(StringComparer.Ordinal);
    private static readonly System.Collections.Generic.Dictionary<string, string> LastBlock = new(StringComparer.Ordinal);
    private static readonly System.Collections.Generic.Dictionary<string, string> LastOwnership = new(StringComparer.Ordinal);
    private static readonly System.Diagnostics.Stopwatch Clock = System.Diagnostics.Stopwatch.StartNew();
    private static string? directory;
    private static bool initialised;
    private static bool failed;
    private static string routeName = "";

    public static bool Enabled
    {
        get
        {
            lock (Gate)
            {
                if (!initialised)
                {
                    initialised = true;
                    directory = Environment.GetEnvironmentVariable(EnvDirectory);
                    if (string.IsNullOrWhiteSpace(directory)) directory = null;
                    if (directory is null)
                    {
                        string? fromEnv = Environment.GetEnvironmentVariable(EnvRoute);
                        if (!string.IsNullOrWhiteSpace(fromEnv)) routeName = fromEnv;
                    }
                }
                return directory is not null && !failed;
            }
        }
    }

    public static string RouteName
    {
        get => routeName;
        set => routeName = string.IsNullOrWhiteSpace(value) ? "" : value.Trim();
    }

    public static void Request(uint manager, NativeAuthoredPlacement target, bool drive,
        string driverKey, uint driverScriptIdentity, string? targetKind, string? targetObjectId)
    {
        if (!Enabled) return;
        var request = new Dictionary<string, object?>
        {
            ["id"] = NextId(),
            ["sourceSequence"] = NextId(),
            ["driver"] = driverKey,
            ["driverScriptIdentity"] = driverScriptIdentity,
            ["manager"] = manager,
            ["target"] = target.Id.StartsWith("route:", StringComparison.Ordinal) ||
                target.Id.StartsWith("signal:", StringComparison.Ordinal) ? target.Id : "route:" + target.Id,
            ["targetKind"] = targetKind ?? "Trackside",
            ["targetObjectId"] = targetObjectId,
            ["drive"] = drive,
            ["mode"] = "Autopilot",
        };
        Write("request", new Dictionary<string, object?> { ["request"] = request });
    }

    public static void Decision(NativeDriverNavigationPlan83.Result plan, NativeAuthoredPlacement target)
    {
        if (!Enabled) return;
        bool found = plan.Found;
        string kind = !found ? "PlanNoPath" : plan.Reverse ? "PlanReverse" :
            plan.Steps.Count == 0 ? "PlanShortcut" : "PlanFound";
        string targetMethod = (target.Classification & 0x14000) == 0x14000
            ? "DriverVisitTrackMark" : "DriverNullCommand";
        var steps = plan.Steps.Select(step => new Dictionary<string, object?>
        {
            ["method"] = step.Method,
            ["receiver"] = step.Receiver,
            ["direction"] = step.Direction,
        }).ToArray();
        var decision = new Dictionary<string, object?>
        {
            ["kind"] = kind,
            ["found"] = found,
            ["reverse"] = plan.Reverse,
            ["steps"] = steps,
            ["targetMethod"] = targetMethod,
            ["stage"] = plan.Stage,
            ["frontCost"] = plan.FrontCost,
            ["rearCost"] = plan.RearCost,
            ["planSha256"] = PlanSha(plan),
            ["physicalCommit"] = false, // written before the C3 if(result.Reverse) commit
        };
        Write("decision", new Dictionary<string, object?> { ["decision"] = decision });
        foreach (var step in plan.Steps)
            Write("callback", new Dictionary<string, object?>
            {
                ["callback"] = new Dictionary<string, object?>
                {
                    ["method"] = step.Method,
                    ["receiver"] = step.Receiver,
                    ["direction"] = step.Direction,
                },
            });
    }

    public static void Block(uint managerIdentity, NativeAutopilotStop83.Object source)
    {
        if (!Enabled) return;
        string blockId = managerIdentity.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" +
            source.Limiting.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + source.Kind;
        string blockRoute = string.IsNullOrEmpty(routeName) ? "unknown" : routeName;
        lock (Gate)
        {
            if (LastBlock.TryGetValue(blockRoute, out string? lastBlock) && lastBlock == blockId)
                return; // one record per distinct blocker, not one per frame
            LastBlock[blockRoute] = blockId;
        }
        var block = new Dictionary<string, object?>
        {
            ["id"] = blockId,
            ["kind"] = source.Kind,
            ["policy"] = source.Policy,
            ["key"] = source.Key,
            ["nativeIdentity"] = source.Limiting,
            ["junction"] = source.Junction,
        };
        Write("block", new Dictionary<string, object?> { ["block"] = block });
    }

    public static void Ownership(Train train)
    {
        if (!Enabled) return;
        string mode = train.NativeAutopilotMode switch
        {
            NativeTrainControl.Autopilot => "Autopilot",
            NativeTrainControl.AutoManual => "AutoManual",
            NativeTrainControl.Script => "Script",
            _ => "Manual",
        };
        string owner = CompiledAiRuntime83.Requested ? "compiled-ai" : "reference-vm";
        string driverKey = train.Driver?.IdentityKey ?? "";
        string ownershipKey = mode + "|" + owner + "|" + driverKey;
        string ownershipRoute = string.IsNullOrEmpty(routeName) ? "unknown" : routeName;
        lock (Gate)
        {
            if (LastOwnership.TryGetValue(ownershipRoute, out string? lastOwnership) &&
                lastOwnership == ownershipKey)
                return;
            LastOwnership[ownershipRoute] = ownershipKey;
        }
        Write("ownership", new Dictionary<string, object?>
        {
            ["ownership"] = new Dictionary<string, object?>
            {
                ["mode"] = mode,
                ["owner"] = owner,
                ["driver"] = driverKey,
            },
        });
    }

    public static string PlanSha(NativeDriverNavigationPlan83.Result plan)
    {
        var builder = new System.Text.StringBuilder("ai-plan/1;");
        builder.Append(plan.Found ? '1' : '0').Append(';')
            .Append(plan.Reverse ? '1' : '0').Append(';')
            .Append(plan.Stage).Append(';')
            .Append(plan.FrontCost.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
            .Append(';')
            .Append(plan.RearCost.ToString("R", System.Globalization.CultureInfo.InvariantCulture))
            .Append(';');
        foreach (var step in plan.Steps)
            builder.Append(step.Method).Append(':').Append(step.Receiver).Append(':')
                .Append(step.Direction?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-")
                .Append(';');
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(builder.ToString()))).ToLowerInvariant();
    }

    public static void DisposeForTests()
    {
        lock (Gate)
        {
            foreach (var writer in Writers.Values)
            {
                try { writer.Flush(); writer.Dispose(); } catch { }
            }
            Writers.Clear();
            Sequences.Clear();
            LastBlock.Clear();
            LastOwnership.Clear();
            directory = null;
            initialised = false;
            failed = false;
        }
    }

    private static long NextId()
    {
        string route = string.IsNullOrEmpty(routeName) ? "unknown" : routeName;
        lock (Gate)
        {
            Sequences.TryGetValue(route, out long sequence);
            sequence++;
            Sequences[route] = sequence;
            return sequence;
        }
    }

    private static void Write(string kind, Dictionary<string, object?> payload)
    {
        string route = string.IsNullOrEmpty(routeName) ? "unknown" : routeName;
        if (route == "unknown") return; // a route name is required for a per-route trace file
        try
        {
            lock (Gate)
            {
                if (failed || directory is null) return;
                if (!Writers.TryGetValue(route, out var writer))
                {
                    System.IO.Directory.CreateDirectory(directory);
                    string path = System.IO.Path.Combine(directory, "trace-" + route + ".jsonl");
                    // Append mode is used so a route trace can span several captured runs;
                    // seed the per-route sequence from the existing file so the combined
                    // stream keeps a strictly increasing seq (the harness rejects duplicates).
                    if (System.IO.File.Exists(path))
                    {
                        long existing = 0;
                        foreach (string line in System.IO.File.ReadLines(path))
                        {
                            if (string.IsNullOrWhiteSpace(line)) continue;
                            try
                            {
                                using var parsed = System.Text.Json.JsonDocument.Parse(line);
                                if (parsed.RootElement.TryGetProperty("seq", out var seqElement) &&
                                    seqElement.TryGetInt64(out long seq) && seq > existing)
                                    existing = seq;
                            }
                            catch (System.Text.Json.JsonException) { }
                        }
                        if (existing > 0) Sequences[route] = existing;
                    }
                    var stream = new System.IO.StreamWriter(
                        path,
                        append: true, new System.Text.UTF8Encoding(false)) { AutoFlush = true };
                    Writers[route] = writer = stream;
                }
                Sequences.TryGetValue(route, out long sequence);
                var record = new Dictionary<string, object?>
                {
                    ["schema"] = Schema,
                    ["route"] = route,
                    ["seq"] = NextIdLocked(route),
                    ["clock"] = Math.Round(Clock.Elapsed.TotalSeconds, 6),
                    ["record"] = kind,
                };
                foreach (var pair in payload) record[pair.Key] = pair.Value;
                writer.WriteLine(System.Text.Json.JsonSerializer.Serialize(record));
            }
        }
        catch (Exception error)
        {
            failed = true;
            Console.Error.WriteLine("compiled-ai trace disabled: " + error.Message);
        }
    }

    private static long NextIdLocked(string route)
    {
        Sequences.TryGetValue(route, out long sequence);
        sequence++;
        Sequences[route] = sequence;
        return sequence;
    }
}
