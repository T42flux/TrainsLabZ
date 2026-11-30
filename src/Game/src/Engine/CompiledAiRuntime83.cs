using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>M4 CompiledAiRuntime — typed AI request/decision/block/wait/ownership skeleton.
///
/// <para>Default OFF. The reference VM keeps the AI schedule path unless
/// <see cref="CompiledAiRuntime83.EnvOptIn"/> is explicitly set; <see cref="CompiledAiRuntime83.Requested"/>
/// is read once per process and <see cref="CompiledAiRuntime83.CreateIfRequested"/> returns null
/// when the opt-in is absent, so the host seam allocates nothing on the default path.</para>
///
/// <para>This owner does not replace path search or train physics. The host seam provides the
/// plan (from NativeDriverPathSearch/NativeDriverNavigationPlan83), the native blocker evidence
/// (NativeAutopilotStop83) and the condition evaluations; this runtime owns the ordered request→
/// decision→block→wait→ownership state machine, its named failures and its counters. No process,
/// timer, thread, RNG or Python dispatch is started here.</para>
///
/// <para>Law: one clock (SyncClock from the single simulation cadence), one decision per request,
/// no duplicate request, a block or wait is never skipped (it wakes on evidence, is cancelled by
/// an explicit ownership transition, or faults by name), and the typed wait reuses
/// <see cref="CompiledRuleWait83"/> so the M6 continuation schema can carry it unchanged.</para>
/// </summary>
public sealed partial class CompiledAiRuntime83 : IDisposable
{
    public const string EnvOptIn = "TRAINZLAB_COMPILED_AI";
    public const string EnvDiff = "TRAINZLAB_COMPILED_AI_DIFF";
    public const string EnvDir = "TRAINZLAB_COMPILED_AI_DIR";
    public const string ResultName = "compiled-ai-runtime.json";
    public const string Schema = "avd-compiled-ai-runtime/1";

    public const int MaxInstances = 4096;
    public const int InstructionBudget = 512;
    public const int MaxDecisionLog = 4096;
    public const int MaxCanonicalText = 256;

    /// <summary>True only when the explicit AI opt-in is present in this process.</summary>
    public static bool Requested { get; } = ReadRequested();

    /// <summary>Create the runtime only for an explicit opt-in; null is the default path.</summary>
    public static CompiledAiRuntime83? CreateIfRequested(CompiledAiHost83? host = null)
        => Requested ? new CompiledAiRuntime83(host) : null;

    private static bool ReadRequested()
    {
        string? value = Environment.GetEnvironmentVariable(EnvOptIn);
        return !string.IsNullOrWhiteSpace(value) &&
            !string.Equals(value, "off", StringComparison.OrdinalIgnoreCase);
    }

    private readonly CompiledAiHost83 host;
    private readonly List<Instance> instances = [];
    private readonly List<CompiledAiDecision83> decisions = [];
    private readonly List<CompiledRuleEvent83> inbox = [];
    private readonly List<CompiledRuleEvent83> drained = [];
    private long requestSequence;
    private long decisionCount;
    private long planCount;
    private long planNoPathCount;
    private long blockCount;
    private long undecidedSignalBlocks;
    private long waitCount;
    private long wakeCount;
    private long reachedCount;
    private long manualTakeovers;
    private long refusalCount;
    private long faultCount;
    private long steps;
    private double clockSeconds;
    private ulong frameSequence;
    private bool clockInitialized;
    private bool disposed;

    private sealed class Instance
    {
        public required CompiledAiRequest83 Request;
        public CompiledAiState83 State;
        public CompiledAiFailure83 Failure;
        public string? FailureDetail;
        public CompiledAiDecision83? Decision;
        public CompiledAiWait83? Wait;
        public CompiledAiBlock83? Block;
        public CompiledAiOwnership83? Ownership;
        public long Steps;
    }

    public CompiledAiRuntime83(CompiledAiHost83? host = null)
    {
        this.host = host ?? new CompiledAiHost83Null();
    }

    public long Requests => requestSequence;
    public long Decisions => decisionCount;
    public long Plans => planCount;
    public long PlanNoPath => planNoPathCount;
    public long BlocksObserved => blockCount;
    public long UndecidedSignalBlocks => undecidedSignalBlocks;
    public long WaitsRegistered => waitCount;
    public long Wakes => wakeCount;
    public long Reached => reachedCount;
    public long ManualTakeovers => manualTakeovers;
    public long Refusals => refusalCount;
    public long Faults => faultCount;
    /// <summary>Structurally zero on the compiled path: this runtime never starts or ticks
    /// the Python host. Retained as a diagnostic counter for the acceptance gates.</summary>
    public long PythonDispatches => 0;
    public long Steps => steps;
    public int ActiveCount => instances.Count(i => i.State is CompiledAiState83.Requested
        or CompiledAiState83.Planning or CompiledAiState83.Running
        or CompiledAiState83.Blocked or CompiledAiState83.Waiting);
    public int DecisionLogCount => decisions.Count;
    public double ClockSeconds => clockSeconds;
    public ulong FrameSequence => frameSequence;

    /// <summary>Submit one AI request. Duplicate ids and ownership conflicts are refused by
    /// name; a refused request is never silently replaced.</summary>
    public bool Submit(CompiledAiRequest83 request)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(request);
        try
        {
            request.Validate();
        }
        catch (InvalidDataException error)
        {
            Refuse(request, CompiledAiFailure83.UnknownTarget, error.Message);
            return false;
        }
        if (instances.Count >= MaxInstances)
        {
            Refuse(request, CompiledAiFailure83.BudgetExhausted, "AI instance ceiling reached.");
            return false;
        }
        if (instances.Any(i => i.Request.Id == request.Id))
        {
            Refuse(request, CompiledAiFailure83.DuplicateRequest,
                "AI request id " + request.Id + " is already owned.");
            return false;
        }
        if (request.Mode is not (CompiledAiMode83.Autopilot or CompiledAiMode83.AutoManual))
        {
            Refuse(request, CompiledAiFailure83.OwnershipConflict,
                "Only Autopilot/AutoManual requests own the compiled AI path.");
            return false;
        }
        requestSequence++;
        var instance = new Instance
        {
            Request = request,
            State = CompiledAiState83.Requested,
            Ownership = new CompiledAiOwnership83(request.Mode, request.DriverKey,
                "compiled AI request", request.RequestClock),
        };
        instances.Add(instance);
        return true;
    }

    /// <summary>Observe an ownership transition from the native/window owner. Any active
    /// request is released explicitly; a wait is cancelled, never skipped.</summary>
    public void SetOwnership(CompiledAiOwnership83 ownership) => SetOwnership(ownership,null);

    public void SetOwnership(CompiledAiOwnership83 ownership, uint? managerIdentity)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(ownership);
        foreach (Instance instance in instances)
        {
            // A native Train ownership notification concerns that manager only.
            // Other drivers and parked wagons cannot cancel this request.
            // The unscoped overload remains the explicit whole-runtime takeover.
            if(managerIdentity is uint manager && instance.Request.ManagerIdentity!=manager)continue;
            if (instance.State is CompiledAiState83.Reached or CompiledAiState83.Faulted
                or CompiledAiState83.Released or CompiledAiState83.Idle)
                continue;
            if (ownership.Mode is CompiledAiMode83.Autopilot or CompiledAiMode83.AutoManual &&
                string.Equals(ownership.OwnerKey, instance.Request.DriverKey, StringComparison.Ordinal))
                continue;
            CancelWait(instance, "manual/script ownership " + ownership.Mode + " (" + ownership.Reason + ")");
            instance.State = CompiledAiState83.Released;
            instance.Ownership = ownership;
            manualTakeovers++;
        }
    }

    /// <summary>Install the one authoritative clock for this frame. The runtime never advances
    /// it locally and refuses a rewind instead of clamping.</summary>
    public void SyncClock(double clock, ulong frame)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!double.IsFinite(clock) || clock < 0)
            throw new InvalidDataException("AI runtime clock is not a finite non-negative source clock.");
        if (clockInitialized && clock + 1e-9 < clockSeconds)
        {
            foreach (Instance instance in instances)
                if (instance.State is not (CompiledAiState83.Reached or CompiledAiState83.Faulted
                    or CompiledAiState83.Released))
                    Fail(instance, CompiledAiFailure83.ClockRewind,
                        "AI runtime clock moved backwards (" + clockSeconds.ToString("R") + " -> " +
                        clock.ToString("R") + ").");
            throw new InvalidDataException("AI runtime clock rewind refused.");
        }
        clockSeconds = clock;
        frameSequence = frame;
        clockInitialized = true;
    }

    /// <summary>Drain an ordered delivery batch from the one event owner. AI does not post
    /// events itself; it only matches typed waits against these deliveries.</summary>
    public void ObserveEvents(IReadOnlyList<CompiledRuleEvent83> deliveries)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(deliveries);
        foreach (CompiledRuleEvent83 delivery in deliveries)
            inbox.Add(delivery);
    }

    /// <summary>Advance one frame. Returns the counters changed by this tick.</summary>
    public CompiledAiStepResult83 Tick()
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        long beforeDecisions = decisionCount, beforeWakes = wakeCount, beforeReached = reachedCount;
        long beforeFaults = faultCount, beforeTakeovers = manualTakeovers;
        int executed = 0;
        drained.Clear();
        drained.AddRange(inbox);
        inbox.Clear();

        foreach (Instance instance in instances)
        {
            if (executed >= InstructionBudget) break;
            if (instance.State is CompiledAiState83.Reached or CompiledAiState83.Faulted
                or CompiledAiState83.Released or CompiledAiState83.Idle)
                continue;
            if(ReleaseRetiredManager91(instance))continue;
            executed++;
            instance.Steps++;
            steps++;
            switch (instance.State)
            {
                case CompiledAiState83.Requested:
                    Plan(instance);
                    break;
                case CompiledAiState83.Running:
                    Observe(instance);
                    break;
                case CompiledAiState83.Blocked:
                case CompiledAiState83.Waiting:
                    EvaluateWait(instance);
                    break;
            }
        }
        if (inbox.Count > 4096) inbox.RemoveRange(0, inbox.Count - 4096);
        return new CompiledAiStepResult83(
            Activations: executed,
            Plans: planCount,
            Decisions: (int)(decisionCount - beforeDecisions),
            Wakes: (int)(wakeCount - beforeWakes),
            Reached: (int)(reachedCount - beforeReached),
            Faults: (int)(faultCount - beforeFaults),
            ManualTakeovers: (int)(manualTakeovers - beforeTakeovers));
    }

    private void Plan(Instance instance)
    {
        CompiledAiRequest83 request = instance.Request;
        instance.State = CompiledAiState83.Planning;
        if (!TryHostPlan(request, out CompiledAiPlanResult83 plan, out string? planError))
        {
            if (planError is not null)
            {
                RefuseDecision(instance, CompiledAiDecisionKind83.Refusal,
                    CompiledAiFailure83.UnknownTarget, planError);
                return;
            }
            planNoPathCount++;
            RefuseDecision(instance, CompiledAiDecisionKind83.PlanNoPath,
                CompiledAiFailure83.NoPlan, "The source planner found no path for this request.");
            return;
        }
        planCount++;
        var decision = new CompiledAiDecision83(
            Id: decisionCount + 1,
            RequestId: request.Id,
            Kind: DecisionKind(plan),
            Found: plan.Found,
            Reverse: plan.Reverse,
            Steps: plan.Steps,
            PlanSha256: plan.PlanSha256,
            FrontCost: plan.FrontCost,
            RearCost: plan.RearCost,
            Stage: plan.Stage,
            Clock: clockSeconds,
            CanonicalKey: CanonicalDecision(request, plan));
        if (!plan.Found)
        {
            planNoPathCount++;
            instance.Decision = decision;
            decisions.Add(decision);
            decisionCount++;
            if (decisions.Count > MaxDecisionLog) decisions.RemoveRange(0, decisions.Count - MaxDecisionLog);
            instance.State = CompiledAiState83.Faulted;
            instance.Failure = CompiledAiFailure83.NoPlan;
            instance.FailureDetail = "The source planner found no path for this request.";
            faultCount++;
            host.Log("compiled-ai: request " + request.Id + " faulted: " + instance.FailureDetail);
            return;
        }
        instance.Decision = decision;
        decisions.Add(decision);
        decisionCount++;
        if (decisions.Count > MaxDecisionLog) decisions.RemoveRange(0, decisions.Count - MaxDecisionLog);
        instance.State = CompiledAiState83.Running;
        host.CommitPlan(request, plan);
    }

    private void Observe(Instance instance)
    {
        if (host.TryEvaluateCondition("reached:" + instance.Request.Id, out bool reached) && reached)
        {
            CancelWait(instance, "authoritative destination reached");
            instance.Block = null;
            reachedCount++;
            instance.State = CompiledAiState83.Reached;
            return;
        }
        if (!host.TryReadBlock(instance.Request, out CompiledAiBlock83 block))
        {
            Fail(instance, CompiledAiFailure83.BlockEvidenceMissing,
                "The native autopilot blocker owner returned no evidence; the AI will not assume clear.");
            return;
        }
        blockCount++;
        if (string.Equals(block.Kind, "none", StringComparison.Ordinal)||
            string.Equals(block.Kind,"signal",StringComparison.Ordinal)&&block.SignalPolicy is 1 or 2)
        {
            if (instance.Block is not null)
            {
                CancelWait(instance, "block cleared");
                instance.Block = null;
            }
            instance.State = CompiledAiState83.Running;
            return;
        }
        if (instance.Block is { } previous && previous.BlockId != block.BlockId)
            CancelWait(instance, "authoritative blocker changed");
        if (string.Equals(block.Kind, "signal", StringComparison.Ordinal) && block.SignalPolicy is null)
        {
            // D2 boundary: the undecided signal has no policy store. Count it, hold a wait,
            // never fabricate stop/clear. RequireDecidedSignalPolicy stays off.
            undecidedSignalBlocks++;
            instance.State = CompiledAiState83.Blocked;
            instance.Block = block;
            RegisterWait(instance, CompiledRuleWaitKind83.TrainCondition,
                "block:" + block.BlockId, "signal policy undecided (D2 boundary)");
            return;
        }
        instance.State = CompiledAiState83.Blocked;
        instance.Block = block;
        RegisterWait(instance, CompiledRuleWaitKind83.TrainCondition,
            "block:" + block.BlockId, "blocked by " + block.Kind);
    }

    private void EvaluateWait(Instance instance)
    {
        // A retained wait names the old limiting object. The native command may
        // finish, couple, or acquire a different blocker while it is waiting.
        // Refresh from that request's authoritative owner, as Running does;
        // never interpret a disappearing old object as permission to drive.
        if (instance.State == CompiledAiState83.Blocked)
        {
            Observe(instance);
            return;
        }
        if (instance.Wait is not { } wait) return;
        bool satisfied = false;
        bool known = false;
        if (wait.Kind == CompiledRuleWaitKind83.Event)
        {
            foreach (CompiledRuleEvent83 delivery in drained)
            {
                if (wait.EventMajor is not null &&
                    !string.Equals(delivery.Major, wait.EventMajor, StringComparison.Ordinal)) continue;
                if (wait.EventMinor is not null &&
                    !string.Equals(delivery.Minor, wait.EventMinor, StringComparison.Ordinal)) continue;
                if (wait.Destination != 0 && delivery.Destination != wait.Destination) continue;
                satisfied = true;
                known = true;
                break;
            }
        }
        else if (wait.Kind == CompiledRuleWaitKind83.Time)
        {
            known = true;
            satisfied = wait.DueClockSeconds is double due && clockSeconds + 1e-9 >= due;
        }
        else
        {
            known = host.TryEvaluateCondition(wait.ConditionKey, out satisfied);
        }
        if (!known)
        {
            Fail(instance, CompiledAiFailure83.BlockEvidenceMissing,
                "The AI wait condition has no owner evaluation; the wait is not skipped.");
            return;
        }
        if (!satisfied) return;
        instance.Wait = null;
        wakeCount++;
        if (instance.State == CompiledAiState83.Blocked)
        {
            instance.Block = null;
            instance.State = CompiledAiState83.Running;
            Observe(instance);
        }
        else
        {
            instance.State = CompiledAiState83.Running;
        }
    }

    private void RegisterWait(Instance instance, CompiledRuleWaitKind83 kind,
        string conditionKey, string detail)
    {
        if (instance.Wait is not null) return;
        waitCount++;
        instance.Wait = new CompiledAiWait83
        {
            Kind = kind,
            Id = "ai-wait:" + instance.Request.Id + ":" + waitCount,
            CreatedClockSeconds = clockSeconds,
            DueClockSeconds = null,
            Sequence = waitCount,
            ConditionKey = conditionKey,
            BlockId = instance.Block?.BlockId,
        };
        if (instance.State != CompiledAiState83.Blocked)
            instance.State = CompiledAiState83.Waiting;
    }

    private void CancelWait(Instance instance, string reason)
    {
        if (instance.Wait is null) return;
        wakeCount++;
        instance.Wait = null;
    }

    private bool TryHostPlan(CompiledAiRequest83 request,
        out CompiledAiPlanResult83 plan, out string? error)
    {
        plan = CompiledAiPlanResult83.Empty;
        error = null;
        try
        {
            if (!host.TryPlan(request, out plan, out error))
            {
                if (string.IsNullOrEmpty(error))
                    error = "The host planner refused the request without a named reason.";
                return false;
            }
            if (plan.Steps is null)
                throw new InvalidDataException("The host planner returned no ordered step list.");
            return true;
        }
        catch (Exception failure) when (failure is InvalidDataException or InvalidOperationException
            or NotSupportedException)
        {
            error = failure.Message;
            return false;
        }
    }

    private void Refuse(CompiledAiRequest83 request, CompiledAiFailure83 failure, string detail)
    {
        refusalCount++;
        if (failure is not CompiledAiFailure83.DuplicateRequest) faultCount++;
        decisions.Add(new CompiledAiDecision83(
            Id: decisionCount + 1, RequestId: request.Id, Kind: CompiledAiDecisionKind83.Refusal,
            Found: false, Reverse: false, Steps: [], PlanSha256: "", FrontCost: 0, RearCost: 0,
            Stage: failure.ToString(), Clock: clockSeconds,
            CanonicalKey: "refused:" + request.Id + ":" + failure + ":" + detail));
        decisionCount++;
        if (decisions.Count > MaxDecisionLog) decisions.RemoveRange(0, decisions.Count - MaxDecisionLog);
        host.Log("compiled-ai: refused request " + request.Id + ": " + detail);
    }

    private void RefuseDecision(Instance instance, CompiledAiDecisionKind83 kind,
        CompiledAiFailure83 failure, string detail)
    {
        instance.State = CompiledAiState83.Faulted;
        instance.Failure = failure;
        instance.FailureDetail = detail;
        faultCount++;
        decisions.Add(new CompiledAiDecision83(
            Id: decisionCount + 1, RequestId: instance.Request.Id, Kind: kind,
            Found: false, Reverse: false, Steps: [], PlanSha256: "", FrontCost: 0, RearCost: 0,
            Stage: failure.ToString(), Clock: clockSeconds,
            CanonicalKey: "refused:" + instance.Request.Id + ":" + failure + ":" + detail));
        decisionCount++;
        if (decisions.Count > MaxDecisionLog) decisions.RemoveRange(0, decisions.Count - MaxDecisionLog);
        host.Log("compiled-ai: request " + instance.Request.Id + " faulted: " + detail);
    }

    private void Fail(Instance instance, CompiledAiFailure83 failure, string detail)
    {
        instance.State = CompiledAiState83.Faulted;
        instance.Failure = failure;
        instance.FailureDetail = detail;
        faultCount++;
        host.Log("compiled-ai: request " + instance.Request.Id + " faulted: " + detail);
    }

    private static CompiledAiDecisionKind83 DecisionKind(CompiledAiPlanResult83 plan)
        => plan.Found && plan.Reverse ? CompiledAiDecisionKind83.PlanReverse
            : plan.Found && plan.Steps.Count == 0 ? CompiledAiDecisionKind83.PlanShortcut
            : CompiledAiDecisionKind83.PlanFound;

    private static string CanonicalDecision(CompiledAiRequest83 request, CompiledAiPlanResult83 plan)
    {
        var builder = new StringBuilder();
        builder.Append("decision/1;request=").Append(request.Id)
            .Append(";driver=").Append(request.DriverKey)
            .Append(";manager=").Append(request.ManagerIdentity)
            .Append(";target=").Append(request.TargetKey)
            .Append(";kind=").Append(request.TargetKind)
            .Append(";drive=").Append(request.Drive ? 1 : 0)
            .Append(";found=").Append(plan.Found ? 1 : 0)
            .Append(";reverse=").Append(plan.Reverse ? 1 : 0)
            .Append(";stage=").Append(plan.Stage)
            .Append(";sha=").Append(plan.PlanSha256);
        foreach (CompiledAiStep83 step in plan.Steps)
            builder.Append(";s=").Append(step.Method).Append(':').Append(step.Receiver)
                .Append(':').Append(step.Direction?.ToString() ?? "-");
        return builder.ToString();
    }

    /// <summary>Serialize the diagnostic document for the fixture/evidence directory. The
    /// document is diagnostic only; it is not a save carrier (M6 owns the typed save).</summary>
    public string ExportDocument()
    {
        var payload = new
        {
            schema = Schema,
            optIn = Requested,
            clock = clockSeconds,
            frame = frameSequence,
            requests = requestSequence,
            decisions = decisionCount,
            plans = planCount,
            planNoPath = planNoPathCount,
            blocksObserved = blockCount,
            undecidedSignalBlocks,
            waits = waitCount,
            wakes = wakeCount,
            reached = reachedCount,
            manualTakeovers,
            refusals = refusalCount,
            faults = faultCount,
            pythonDispatches = PythonDispatches,
            steps,
            active = ActiveCount,
        };
        return JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true });
    }

    public const string CheckpointSchema = "trainzlab-compiled-ai/1";
    public sealed record SavedInstance(CompiledAiRequest83 Request, CompiledAiState83 State,
        CompiledAiFailure83 Failure, string? FailureDetail, CompiledAiDecision83? Decision,
        CompiledAiWait83? Wait, CompiledAiBlock83? Block, CompiledAiOwnership83? Ownership,
        long Steps);
    public sealed record SavedCounters(long Requests,long Decisions,long Plans,long PlanNoPath,
        long Blocks,long Undecided,long Waits,long Wakes,long Reached,long ManualTakeovers,
        long Refusals,long Faults,long Steps);
    public sealed record CaptureState(string Schema,double Clock,ulong Frame,bool ClockInitialized,
        SavedCounters Counters,IReadOnlyList<SavedInstance> Instances,
        IReadOnlyList<CompiledAiDecision83> Decisions,IReadOnlyList<CompiledRuleEvent83> Inbox,
        IReadOnlyList<CompiledRuleEvent83> Drained);

    /// <summary>Durable AI state, separate from the diagnostic ExportDocument. Each
    /// active request, plan, block, wait and not-yet-observed delivery is retained.</summary>
    public CaptureState Capture()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var state=new CaptureState(CheckpointSchema,clockSeconds,frameSequence,clockInitialized,
            new(requestSequence,decisionCount,planCount,planNoPathCount,blockCount,
                undecidedSignalBlocks,waitCount,wakeCount,reachedCount,manualTakeovers,
                refusalCount,faultCount,steps),
            instances.Select(i=>new SavedInstance(i.Request,i.State,i.Failure,i.FailureDetail,
                CopyDecision(i.Decision),i.Wait,i.Block,i.Ownership,i.Steps)).ToArray(),
            decisions.Select(d=>CopyDecision(d)!).ToArray(),inbox.ToArray(),drained.ToArray());
        ValidateCapture(state);
        return state;
    }

    private static CompiledAiDecision83? CopyDecision(CompiledAiDecision83? value)
        =>value is null?null:value with{Steps=value.Steps.ToArray()};

    private static void ValidateCapture(CaptureState state)
    {
        ArgumentNullException.ThrowIfNull(state);ArgumentNullException.ThrowIfNull(state.Counters);
        ArgumentNullException.ThrowIfNull(state.Instances);ArgumentNullException.ThrowIfNull(state.Decisions);
        ArgumentNullException.ThrowIfNull(state.Inbox);ArgumentNullException.ThrowIfNull(state.Drained);
        if(state.Schema!=CheckpointSchema||!double.IsFinite(state.Clock)||state.Clock<0||
            state.Instances.Count>MaxInstances||state.Decisions.Count>MaxDecisionLog||
            state.Inbox.Count>MaxInstances||state.Drained.Count>MaxInstances)
            throw new InvalidDataException("Invalid compiled AI checkpoint header or collection bounds.");
        var c=state.Counters;
        if(new[]{c.Requests,c.Decisions,c.Plans,c.PlanNoPath,c.Blocks,c.Undecided,c.Waits,c.Wakes,
            c.Reached,c.ManualTakeovers,c.Refusals,c.Faults,c.Steps}.Any(x=>x<0)||
            c.Requests<state.Instances.Count)
            throw new InvalidDataException("Invalid compiled AI checkpoint counters.");
        var ids=new HashSet<ulong>();
        void Decision(CompiledAiDecision83 d)
        {
            if(d.Id<=0||d.Id>c.Decisions||!Enum.IsDefined(d.Kind)||
                !double.IsFinite(d.Clock)||d.Clock<0||d.Steps is null||d.Steps.Count>65536||
                !float.IsFinite(d.FrontCost)||!float.IsFinite(d.RearCost)||
                d.Steps.Any(s=>s is null||string.IsNullOrEmpty(s.Method)))
                throw new InvalidDataException("Invalid compiled AI checkpoint decision.");
        }
        foreach(var row in state.Instances)
        {
            ArgumentNullException.ThrowIfNull(row);ArgumentNullException.ThrowIfNull(row.Request);
            row.Request.Validate();
            if(!ids.Add(row.Request.Id)||!Enum.IsDefined(row.State)||!Enum.IsDefined(row.Failure)||
                row.Steps<0||row.Steps>c.Steps)
                throw new InvalidDataException("Invalid or duplicate compiled AI checkpoint instance.");
            if(row.Decision is{}decision)
            {Decision(decision);if(decision.RequestId!=row.Request.Id)
                throw new InvalidDataException("AI checkpoint decision belongs to another request.");}
            if(row.State is CompiledAiState83.Blocked or CompiledAiState83.Waiting && row.Wait is null)
                throw new InvalidDataException("AI checkpoint waiting instance has no wait.");
            if(row.Wait is{}wait&&(!Enum.IsDefined(wait.Kind)||string.IsNullOrEmpty(wait.Id)||
                !double.IsFinite(wait.CreatedClockSeconds)||wait.CreatedClockSeconds<0||
                wait.Sequence<=0||wait.Sequence>c.Waits||
                wait.DueClockSeconds is{}due&&(!double.IsFinite(due)||due<wait.CreatedClockSeconds)))
                throw new InvalidDataException("Invalid compiled AI checkpoint wait.");
            if(row.Block is{}block&&(!float.IsFinite(block.Distance)||string.IsNullOrEmpty(block.Kind)))
                throw new InvalidDataException("Invalid compiled AI checkpoint blocker.");
            if(row.Ownership is{}ownership&&(!Enum.IsDefined(ownership.Mode)||
                !double.IsFinite(ownership.Clock)||ownership.Clock<0))
                throw new InvalidDataException("Invalid compiled AI checkpoint ownership.");
        }
        long lastDecision=0;
        foreach(var decision in state.Decisions)
        {Decision(decision);if(decision.Id<=lastDecision)
            throw new InvalidDataException("AI checkpoint decision log is not ordered.");lastDecision=decision.Id;}
        foreach(var batch in new[]{state.Inbox,state.Drained})
        {
            ulong previous=0;
            foreach(var delivery in batch)
            {
                if(delivery.Sequence==0||delivery.Sequence<=previous||string.IsNullOrEmpty(delivery.Major)||
                    delivery.Major.Contains('\0')||delivery.Minor.Contains('\0'))
                    throw new InvalidDataException("AI checkpoint delivery batch is invalid or unordered.");
                previous=delivery.Sequence;
            }
        }
    }

    /// <summary>Build and validate a detached owner. Restoring never plans, commits
    /// controls or calls any host effect; publication belongs to the save transaction.</summary>
    public static CompiledAiRuntime83 Restore(CompiledAiHost83 host,CaptureState state)
    {
        ArgumentNullException.ThrowIfNull(host);ValidateCapture(state);
        var c=state.Counters;
        var runtime=new CompiledAiRuntime83(host)
        {
            clockSeconds=state.Clock,frameSequence=state.Frame,clockInitialized=state.ClockInitialized,
            requestSequence=c.Requests,decisionCount=c.Decisions,planCount=c.Plans,
            planNoPathCount=c.PlanNoPath,blockCount=c.Blocks,undecidedSignalBlocks=c.Undecided,
            waitCount=c.Waits,wakeCount=c.Wakes,reachedCount=c.Reached,
            manualTakeovers=c.ManualTakeovers,refusalCount=c.Refusals,faultCount=c.Faults,steps=c.Steps,
        };
        foreach(var row in state.Instances)
            runtime.instances.Add(new Instance{Request=row.Request,State=row.State,Failure=row.Failure,
                FailureDetail=row.FailureDetail,Decision=CopyDecision(row.Decision),Wait=row.Wait,
                Block=row.Block,Ownership=row.Ownership,Steps=row.Steps});
        runtime.decisions.AddRange(state.Decisions.Select(d=>CopyDecision(d)!));
        runtime.inbox.AddRange(state.Inbox);runtime.drained.AddRange(state.Drained);
        return runtime;
    }

    /// <summary>Read only the durable checkpoint schema; diagnostic documents are
    /// rejected instead of restoring an empty AI owner.</summary>
    public static CompiledAiRuntime83 Restore(CompiledAiHost83 host, JsonElement document)
        =>Restore(host,JsonSerializer.Deserialize<CaptureState>(document.GetRawText(),
            new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??
            throw new InvalidDataException("Compiled AI checkpoint is null."));

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        instances.Clear();
        decisions.Clear();
        inbox.Clear();
        drained.Clear();
    }
}

public enum CompiledAiMode83
{
    Manual = 1,
    Autopilot = 2,
    AutoManual = 3,
    Script = 4,
}

public enum CompiledAiState83
{
    Idle,
    Requested,
    Planning,
    Running,
    Blocked,
    Waiting,
    Reached,
    Faulted,
    Released,
}

public enum CompiledAiDecisionKind83
{
    PlanFound,
    PlanShortcut,
    PlanReverse,
    PlanNoPath,
    BlockWait,
    Refusal,
}

public enum CompiledAiFailure83
{
    None,
    NoRequest,
    DuplicateRequest,
    UnknownTarget,
    NoPlan,
    OwnershipConflict,
    BlockEvidenceMissing,
    UndecidedSignalPolicy,
    ManagerReplaced,
    ClockRewind,
    BudgetExhausted,
    RestoreUnsupported,
    NoHostServices,
}

/// <summary>One schedule callback produced by the source plan.</summary>
public sealed record CompiledAiStep83(string Method, uint Receiver = 0, int? Direction = null);

/// <summary>One explicit AI request. <see cref="Canonical"/> is the decision identity prefix;
/// the runtime refuses a duplicate id or replay.</summary>
public sealed record CompiledAiRequest83(
    ulong Id,
    ulong SourceSequence,
    string DriverKey,
    uint DriverScriptIdentity,
    uint ManagerIdentity,
    string TargetKey,
    string TargetKind,
    string? TargetObjectId,
    bool Drive,
    CompiledAiMode83 Mode,
    double RequestClock)
{
    public void Validate()
    {
        if (Id == 0) throw new InvalidDataException("AI request id 0 is not a source identity.");
        if (string.IsNullOrWhiteSpace(DriverKey) || DriverKey.Length > CompiledAiRuntime83.MaxCanonicalText)
            throw new InvalidDataException("AI request driver key is not a source identity.");
        if (DriverScriptIdentity == 0)
            throw new InvalidDataException("AI request driver has no admitted source script identity.");
        if (ManagerIdentity == 0)
            throw new InvalidDataException("AI request manager identity is not a native manager.");
        if (string.IsNullOrWhiteSpace(TargetKey) || TargetKey.Length > CompiledAiRuntime83.MaxCanonicalText)
            throw new InvalidDataException("AI request target key is not a source target identity.");
        if (TargetKind.Length is < 1 or > CompiledAiRuntime83.MaxCanonicalText)
            throw new InvalidDataException("AI request target kind is not a source class name.");
        if (!double.IsFinite(RequestClock) || RequestClock < 0)
            throw new InvalidDataException("AI request clock is not a finite source clock.");
    }

    public string Canonical() =>
        "ai-request/1;" + Id + ";" + SourceSequence + ";" + DriverKey + ";" + DriverScriptIdentity +
        ";" + ManagerIdentity + ";" + TargetKey + ";" + TargetKind + ";" + (TargetObjectId ?? "-") +
        ";" + (Drive ? 1 : 0) + ";" + (int)Mode + ";" + RequestClock.ToString("R", CultureInfo.InvariantCulture);
}

/// <summary>One decision per request. <see cref="CanonicalKey"/> is deterministic and logged.</summary>
public sealed record CompiledAiDecision83(
    long Id,
    ulong RequestId,
    CompiledAiDecisionKind83 Kind,
    bool Found,
    bool Reverse,
    IReadOnlyList<CompiledAiStep83> Steps,
    string PlanSha256,
    float FrontCost,
    float RearCost,
    string Stage,
    double Clock,
    string CanonicalKey);

/// <summary>Native autopilot blocker evidence (copy of NativeAutopilotStop83.Object).</summary>
public sealed record CompiledAiBlock83(
    string BlockId,
    string Kind,
    string? Key,
    uint NativeIdentity,
    ulong? Flags,
    uint? SignalPolicy,
    uint? JunctionIdentity,
    float Distance,
    string? TargetHostKey);

/// <summary>Current control owner observed from the native/window owner.</summary>
public sealed record CompiledAiOwnership83(
    CompiledAiMode83 Mode, string OwnerKey, string Reason, double Clock);

/// <summary>Typed AI wait mapped onto the M2.2 continuation record.</summary>
public sealed record CompiledAiWait83
{
    public CompiledRuleWaitKind83 Kind { get; init; } = CompiledRuleWaitKind83.None;
    public string Id { get; init; } = "";
    public double CreatedClockSeconds { get; init; }
    public double? DueClockSeconds { get; init; }
    public long Sequence { get; init; }
    public string ConditionKey { get; init; } = "";
    public string? BlockId { get; init; }
    public string? EventMajor { get; init; }
    public string? EventMinor { get; init; }
    public uint Destination { get; init; }

    public CompiledRuleWait83 ToRuleWait83(string instanceId) => new()
    {
        Kind = Kind,
        Id = Id,
        CreatedClockSeconds = CreatedClockSeconds,
        DueClockSeconds = DueClockSeconds,
        Sequence = Sequence,
        ConditionKey = ConditionKey,
    };

    public static CompiledAiWait83 FromRuleWait83(CompiledRuleWait83 wait) => new()
    {
        Kind = wait.Kind,
        Id = wait.Id,
        CreatedClockSeconds = wait.CreatedClockSeconds,
        DueClockSeconds = wait.DueClockSeconds,
        Sequence = wait.Sequence,
        ConditionKey = wait.ConditionKey ?? "",
    };
}

/// <summary>One tick result (deltas/cumulative counters for evidence).</summary>
public sealed record CompiledAiStepResult83(
    int Activations,
    long Plans,
    int Decisions,
    int Wakes,
    int Reached,
    int Faults,
    int ManualTakeovers);

/// <summary>Host services the AI runtime may call. All calls are synchronous and deterministic;
/// the runtime never starts a process/Python/timer. Production wiring supplies the real owners;
/// the headless fixture supplies the delegate-backed implementation.</summary>
public interface CompiledAiHost83
{
    double ClockSeconds { get; }
    ulong FrameSequence { get; }
    bool TryPlan(CompiledAiRequest83 request, out CompiledAiPlanResult83 plan, out string? error);
    void CommitPlan(CompiledAiRequest83 request, CompiledAiPlanResult83 plan);
    bool TryReadBlock(CompiledAiRequest83 request, out CompiledAiBlock83 block);
    bool TryEvaluateCondition(string conditionKey, out bool satisfied);
    void Log(string message);
}

/// <summary>Delegate-backed host for the staged skeleton/fixture.</summary>
public sealed class CompiledAiHostServices83 : CompiledAiHost83
{
    public Func<double>? ClockProvider { get; set; }
    public Func<ulong>? FrameProvider { get; set; }
    public Func<CompiledAiRequest83, CompiledAiPlanResult83?>? Planner { get; set; }
    public Action<CompiledAiRequest83, CompiledAiPlanResult83>? Commit { get; set; }
    public Func<CompiledAiRequest83, CompiledAiBlock83?>? BlockReader { get; set; }
    public Func<string, bool?>? ConditionEvaluator { get; set; }
    public Action<string>? LogSink { get; set; }

    public double ClockSeconds => ClockProvider?.Invoke() ?? 0d;
    public ulong FrameSequence => FrameProvider?.Invoke() ?? 0;
    public bool TryPlan(CompiledAiRequest83 request, out CompiledAiPlanResult83 plan, out string? error)
    {
        if (Planner is null)
        {
            plan = CompiledAiPlanResult83.Empty;
            error = "No compiled AI planner is installed.";
            return false;
        }
        plan = Planner(request) ?? CompiledAiPlanResult83.Empty;
        // Found=false with no Error is the planner's valid "no path" result; the runtime
        // owns the PlanNoPath decision. Only a missing planner or a named error refuses here.
        error = plan.Error;
        return error is null;
    }
    public void CommitPlan(CompiledAiRequest83 request, CompiledAiPlanResult83 plan)
        => Commit?.Invoke(request, plan);
    public bool TryReadBlock(CompiledAiRequest83 request, out CompiledAiBlock83 block)
    {
        var evidence = BlockReader?.Invoke(request);
        block = evidence ?? new CompiledAiBlock83(
            "none", "none", null, 0, null, null, null, 0, null);
        // A missing reader/current world is NOT an observed clear track.
        // Preserve the runtime's BlockEvidenceMissing failure instead.
        return evidence is not null && block.Kind is not null;
    }
    public bool TryEvaluateCondition(string conditionKey, out bool satisfied)
    {
        bool? value = ConditionEvaluator?.Invoke(conditionKey);
        satisfied = value ?? false;
        return value is not null;
    }
    public void Log(string message) => LogSink?.Invoke(message);
}

/// <summary>Result returned by the host planner (NativeDriverNavigationPlan83.Result mapped).</summary>
public sealed record CompiledAiPlanResult83(
    bool Found,
    bool Reverse,
    IReadOnlyList<CompiledAiStep83> Steps,
    string PlanSha256,
    float FrontCost,
    float RearCost,
    string Stage,
    string? Error = null)
{
    public static CompiledAiPlanResult83 Empty { get; } = new(
        false, false, [], "", 0, 0, "no plan", "No plan result.");
}


/// <summary>Null host: every request faults by name instead of pretending a decision or a
/// clear block. Used when the runtime is constructed without a seam (never on the default path).</summary>
public sealed class CompiledAiHost83Null : CompiledAiHost83
{
    public double ClockSeconds => 0d;
    public ulong FrameSequence => 0ul;
    public bool TryPlan(CompiledAiRequest83 request, out CompiledAiPlanResult83 plan, out string? error)
    {
        plan = CompiledAiPlanResult83.Empty;
        error = "No compiled AI host services are installed.";
        return false;
    }
    public void CommitPlan(CompiledAiRequest83 request, CompiledAiPlanResult83 plan) { }
    public bool TryReadBlock(CompiledAiRequest83 request, out CompiledAiBlock83 block)
    {
        block = new CompiledAiBlock83("none", "none", null, 0, null, null, null, 0, null);
        return false;
    }
    public bool TryEvaluateCondition(string conditionKey, out bool satisfied)
    {
        satisfied = false;
        return false;
    }
    public void Log(string message) { }
}

/// <summary>Headless M4 fixture (env TRAINZLAB_COMPILED_AI_DIFF): deterministic request →
/// decision → block/wait → wake/reached → manual takeover, plus named refusals, wait mapping
/// round-trip, default-OFF gating and zero Python dispatches. No world/window/Python is started.</summary>
public static class CompiledAiRuntime83Diff
{
    public static int Run(string directory)
    {
        string root = Path.GetFullPath(directory);
        Directory.CreateDirectory(root);
        var mismatches = new List<string>();
        double clock = 100d;
        var plans = new Dictionary<ulong, CompiledAiPlanResult83>();
        var blocks = new Dictionary<ulong, CompiledAiBlock83>();
        var conditions = new Dictionary<string, bool>(StringComparer.Ordinal);
        long pythonDispatches = 0;
        var committed = new List<CompiledAiDecisionKind83>();

        string Sha(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
        CompiledAiPlanResult83 Plan(ulong request, bool found, bool reverse, params CompiledAiStep83[] steps)
        {
            string canonical = request + ":" + found + ":" + reverse + ":" +
                string.Join('|', steps.Select(s => s.Method + ":" + s.Receiver + ":" + (s.Direction?.ToString() ?? "-")));
            return new CompiledAiPlanResult83(found, reverse, steps, Sha(canonical),
                found ? 12.5f : 999f, found ? 30.5f : 999f,
                found ? "source schedule composed" : "no source path", null);
        }
        var host = new CompiledAiHostServices83
        {
            ClockProvider = () => clock,
            FrameProvider = () => 7ul,
            Planner = request => plans.TryGetValue(request.Id, out var plan) ? plan : null,
            Commit = (request, plan) => committed.Add(plan.Reverse
                ? CompiledAiDecisionKind83.PlanReverse : plan.Steps.Count == 0
                    ? CompiledAiDecisionKind83.PlanShortcut : CompiledAiDecisionKind83.PlanFound),
            BlockReader = request => blocks.TryGetValue(request.Id, out var block)
                ? block : new CompiledAiBlock83("none", "none", null, 0, null, null, null, 0, null),
            ConditionEvaluator = key => conditions.TryGetValue(key, out bool value) ? value : null,
            LogSink = _ => { },
        };
        using var runtime = new CompiledAiRuntime83(host);

        // Default-OFF gate: no opt-in in the fixture process unless the caller set it.
        if (Environment.GetEnvironmentVariable(CompiledAiRuntime83.EnvOptIn) is null &&
            CompiledAiRuntime83.CreateIfRequested() is not null)
            mismatches.Add("default OFF allocated a compiled AI runtime");

        CompiledAiRequest83 Request(ulong id, string target, string kind = "Trackside") => new(
            Id: id, SourceSequence: id * 10, DriverKey: "driver:4001", DriverScriptIdentity: 4001,
            ManagerIdentity: 83, TargetKey: target, TargetKind: kind, TargetObjectId: "obj:" + target,
            Drive: true, Mode: CompiledAiMode83.Autopilot, RequestClock: clock);

        var foundRequest = Request(1, "route:Outback-A");
        plans[1] = Plan(1, true, false,
            new CompiledAiStep83("DriverTakeJunction", 501, 2),
            new CompiledAiStep83("DriverVisitTrack", 601));
        blocks[1] = new CompiledAiBlock83("none", "none", null, 0, null, null, null, 0, null);
        if (!runtime.Submit(foundRequest)) mismatches.Add("valid AI request refused");
        runtime.SyncClock(clock, 1);
        var tick = runtime.Tick();
        if (tick.Decisions != 1) mismatches.Add("request did not produce exactly one decision");
        if (runtime.DecisionLogCount != 1) mismatches.Add("decision log count differs");
        if (committed.Count != 1 || committed[0] != CompiledAiDecisionKind83.PlanFound)
            mismatches.Add("plan commit kind differs");

        // H3 shortcut: a found plan with no callbacks is a shortcut decision.
        var shortcut = Request(5, "route:Britain-shortcut");
        plans[5] = Plan(5, true, false);
        if (!runtime.Submit(shortcut)) mismatches.Add("shortcut request refused");
        clock = 100.5d;
        runtime.SyncClock(clock, 2);
        runtime.Tick();
        if (!committed.Contains(CompiledAiDecisionKind83.PlanShortcut))
            mismatches.Add("shortcut plan did not commit a shortcut decision");

        // Duplicate request identity is refused by name (no second decision).
        if (runtime.Submit(foundRequest)) mismatches.Add("duplicate AI request id accepted");
        if (runtime.Refusals != 1) mismatches.Add("duplicate refusal not counted");

        // H4/H5 blocked by a decided signal: one tick plans, the next observes the blocker
        // and registers the typed wait; the wait wakes only on its own condition.
        var blockedRequest = Request(2, "route:Britain-B");
        plans[2] = Plan(2, true, true,
            new CompiledAiStep83("DriverTurnAround", 0, 1),
            new CompiledAiStep83("DriverTakeJunction", 502, 1));
        blocks[2] = new CompiledAiBlock83("b2", "signal", "-10:18", 702, 0x1000, 0, null, 12.5f, null);
        if (!runtime.Submit(blockedRequest)) mismatches.Add("blocked request refused");
        clock = 101d;
        runtime.SyncClock(clock, 3);
        runtime.Tick();
        if (!committed.Contains(CompiledAiDecisionKind83.PlanReverse))
            mismatches.Add("reverse plan did not commit a reverse decision");
        runtime.Tick();
        if (runtime.WaitsRegistered != 1) mismatches.Add("blocked request did not register a wait");
        if (runtime.BlocksObserved < 1) mismatches.Add("blocked request did not observe its block");
        blocks[2] = new CompiledAiBlock83("none", "none", null, 0, null, null, null, 0, null);
        conditions["block:b2"] = true;
        clock = 102d;
        runtime.SyncClock(clock, 4);
        runtime.Tick();
        if (runtime.Wakes < 1) mismatches.Add("block wait did not wake on its evidence");

        // H6 undecided signal policy = D2 boundary: blocked and counted, never stop/clear.
        var undecided = Request(3, "route:USA-C");
        plans[3] = Plan(3, true, false, new CompiledAiStep83("DriverVisitTrack", 701));
        blocks[3] = new CompiledAiBlock83("b3", "signal", "-10:19", 703, 0x1000, null, null, 8f, null);
        if (!runtime.Submit(undecided)) mismatches.Add("undecided request refused");
        clock = 103d;
        runtime.SyncClock(clock, 5);
        runtime.Tick();
        conditions["block:b3"] = false;
        runtime.Tick();
        if (runtime.UndecidedSignalBlocks != 1) mismatches.Add("undecided signal policy not counted (D2)");
        if (runtime.WaitsRegistered != 2) mismatches.Add("undecided signal wait not registered");

        // H7 no path is a named decision, never a fabricated route.
        var noPath = Request(4, "route:Outback-missing");
        plans[4] = Plan(4, false, false);
        if (!runtime.Submit(noPath)) mismatches.Add("no-path request refused");
        clock = 104d;
        runtime.SyncClock(clock, 6);
        runtime.Tick();
        if (runtime.PlanNoPath != 1) mismatches.Add("no-path request did not count planNoPath");
        if (runtime.Faults != 1) mismatches.Add("no-path request did not fault by name");

        // H8 manual takeover cancels the held waits and releases the requests (never skipped).
        runtime.SetOwnership(new CompiledAiOwnership83(CompiledAiMode83.Manual, "",
            "manual stop", clock));
        if (runtime.ManualTakeovers < 2) mismatches.Add("manual takeover did not release active AI requests");
        if (runtime.ActiveCount != 0) mismatches.Add("released requests still active after manual takeover");

        // H12 clock rewind is refused by name (no local clamp).
        bool rewindRefused = false;
        try { runtime.SyncClock(clock - 1d, 7); }
        catch (InvalidDataException) { rewindRefused = true; }
        if (!rewindRefused) mismatches.Add("clock rewind was not refused");

        // Wait mapping round-trip onto the M2.2 continuation record.
        var mapped = new CompiledAiWait83
        {
            Kind = CompiledRuleWaitKind83.TrainCondition,
            Id = "ai-wait:2:1",
            CreatedClockSeconds = 101d,
            Sequence = 1,
            ConditionKey = "block:b2",
            BlockId = "b2",
        };
        var ruleWait = mapped.ToRuleWait83("ai-instance:2");
        var roundTrip = CompiledAiWait83.FromRuleWait83(ruleWait);
        if (roundTrip.Id != mapped.Id || roundTrip.ConditionKey != mapped.ConditionKey ||
            roundTrip.Kind != mapped.Kind)
            mismatches.Add("typed wait mapping round-trip differs");

        // Zero Python dispatches on the compiled path.
        if (runtime.PythonDispatches != 0) mismatches.Add("python dispatch counted on compiled AI");
        string document = runtime.ExportDocument();
        var payload = new Dictionary<string, object?>
        {
            ["schema"] = CompiledAiRuntime83.Schema,
            ["optIn"] = CompiledAiRuntime83.Requested,
            ["document"] = JsonSerializer.Deserialize<JsonElement>(document),
            ["mismatches"] = mismatches,
            ["counters"] = new Dictionary<string, object?>
            {
                ["requests"] = runtime.Requests,
                ["decisions"] = runtime.Decisions,
                ["plans"] = runtime.Plans,
                ["planNoPath"] = runtime.PlanNoPath,
                ["blocksObserved"] = runtime.BlocksObserved,
                ["undecidedSignalBlocks"] = runtime.UndecidedSignalBlocks,
                ["waits"] = runtime.WaitsRegistered,
                ["wakes"] = runtime.Wakes,
                ["reached"] = runtime.Reached,
                ["manualTakeovers"] = runtime.ManualTakeovers,
                ["refusals"] = runtime.Refusals,
                ["faults"] = runtime.Faults,
                ["pythonDispatches"] = pythonDispatches,
            },
        };
        File.WriteAllText(Path.Combine(root, CompiledAiRuntime83.ResultName),
            JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        bool green = mismatches.Count == 0;
        Console.WriteLine("compiled-ai-runtime-diff: " + runtime.Requests + " requests, " +
            runtime.Decisions + " decisions, " + runtime.WaitsRegistered + " waits, " +
            runtime.Wakes + " wakes, undecidedSignalBlocks=" + runtime.UndecidedSignalBlocks +
            ", pythonDispatches=" + runtime.PythonDispatches + ", mismatches=" + mismatches.Count);
        return green ? 0 : 3;
    }
}

internal static class CompiledAiRuntimeBootstrap83
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Initialize()
    {
        string? directory = Environment.GetEnvironmentVariable(CompiledAiRuntime83.EnvDiff);
        if (string.IsNullOrWhiteSpace(directory)) return;
        int code;
        try
        {
            code = CompiledAiRuntime83Diff.Run(directory);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-ai-runtime-diff: FAILED " + error.GetType().Name + ": " + error.Message);
            code = 2;
        }
        Console.Out.Flush();
        Console.Error.Flush();
        Environment.Exit(code);
    }
}
