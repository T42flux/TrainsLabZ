// M2.2 (Step C/D/E plan, milestone M2 continuation) — STAGED SOURCE, NOT PART OF THE BUILD.
//
// This file is prepared offline under
//   artifacts/compiled-gameplay-20261027/planning/step-cde/staging/
// and must be copied to
//   src/Game/src/Engine/CompiledRuleRuntime83.cs
// by the next writer (see INTEGRATION-CHECKLIST.md). It is not compiled, packed,
// shipped or executed by this preparation card; no existing source file is edited.
//
// Compiled rule/wait runtime skeleton for the typed rule documents produced by
// M2.1 (`SnapshotContinuation83`, schema trainzlab-continuation/1).
//
// Execution model: a compiled rule program is a flat instruction list with source
// labels; one typed rule instance owns a current label + instruction pointer (pc),
// typed locals (SnapshotLocal83), owner/children host identity and at most one
// pending wait. Instances are stepped only on the single authoritative simulation
// clock; a wait suspends the instance and is re-evaluated when its kind becomes
// satisfied. Waits are persisted in the typed continuation document:
//   * Time waits  -> continuation WakeClockSeconds/SleepRemainingSeconds plus one
//                    typed pending event (kind "wait"), matching the reference
//                    capture law of SnapshotContinuation83Codec (M2.1).
//   * Event / RouteObject / TrainCondition / SessionCheckpoint waits have no due
//     clock. They are carried in the continuation as a typed descriptor local so
//     no pending event with a due clock is fabricated (a due-at-save-clock event
//     would violate the M2.1 "no early fire" restore rule). See RULE-RUNTIME-DESIGN.md.
//
// Default OFF. `TRAINZLAB_COMPILED_RULES` is the explicit opt-in (1|on|verify|own);
// with no value (or 0|off) the host seam never allocates the runtime, so the
// reference VM path is byte-identical to before. `TRAINZLAB_COMPILED_RULES_DIFF=<dir>`
// runs the headless acceptance fixture before Main and exits with 0 green /
// 2 failure / 3 mismatch (same convention as CompiledEventRuntime83). The fixture
// reads the real M2.1 mission-checkpoint wait (clock 137.5 s, remaining
// 89.78333333333333 s, program "wait", label Wait.$void@Wait::WaitTime()).
//
// No Python dispatch exists on this path: migrated rules execute C# instructions
// only, and the runtime exposes a structural PythonDispatches==0 counter.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Instruction opcodes understood by the M2.2 compiled rule runtime.
/// The set is deliberately small: it covers state-machine flow, wait suspension and
/// typed posts. Later milestones extend it (M3 command bodies, M5 authored session
/// objectives); unsupported reference operations must not be claimed as migrated.</summary>
public enum CompiledRuleOp83
{
    Nop,
    Goto,
    JumpIfIntZero,
    SetIntLocal,
    SetFloatLocal,
    Post,
    WaitTime,
    WaitEvent,
    WaitRouteObject,
    WaitTrainCondition,
    WaitSessionCheckpoint,
    End,
    Fault,
}

public enum CompiledRuleWaitKind83
{
    None,
    Time,
    Event,
    RouteObject,
    TrainCondition,
    SessionCheckpoint,
}

public enum CompiledRuleState83
{
    /// <summary>Runnable; executes on the next tick for this instance.</summary>
    Ready,
    /// <summary>Suspended on one typed wait.</summary>
    Waiting,
    /// <summary>Program reached End (or a terminal instruction marked as done).</summary>
    Ended,
    /// <summary>Program faulted; the instance is kept (never silently dropped) and reported.</summary>
    Faulted,
}

public enum CompiledRuleWakeReason83
{
    TimeDue,
    EventMatched,
    RouteObjectReady,
    TrainConditionMet,
    SessionCheckpointReached,
}

/// <summary>One compiled instruction. <see cref="A"/>/<see cref="B"/> are int
/// operands (local slot, jump target, destination identity); <see cref="Text"/>/
/// <see cref="Text2"/> are interned-name operands (message major/minor, object or
/// condition key, fault code); <see cref="Number"/> is a float literal (unused by
/// wait-time, which reads its delay from a typed float local).</summary>
public sealed record CompiledRuleInstruction83(CompiledRuleOp83 Op, string? Label = null,
    int A = 0, int B = 0, string? Text = null, string? Text2 = null, double Number = 0);

/// <summary>An immutable compiled rule program (deterministic identity + instruction
/// list). <see cref="ProgramSha256"/> is the content hash recorded in the typed
/// continuation document so a restore cannot run a different program.</summary>
public sealed class CompiledRuleProgram83
{
    public string ProgramKey { get; }
    public string ProgramSha256 { get; }
    public string EntryLabel { get; }
    public IReadOnlyList<CompiledRuleInstruction83> Instructions { get; }

    private CompiledRuleProgram83(string programKey, string entryLabel,
        IReadOnlyList<CompiledRuleInstruction83> instructions, string sha256)
    {
        ProgramKey = programKey;
        EntryLabel = entryLabel;
        Instructions = instructions;
        ProgramSha256 = sha256;
    }

    /// <summary>Create a program and compute its deterministic identity.</summary>
    public static CompiledRuleProgram83 Create(string programKey, string entryLabel,
        params CompiledRuleInstruction83[] instructions)
    {
        if (string.IsNullOrWhiteSpace(programKey))
            throw new ArgumentException("A compiled rule program needs a program key.", nameof(programKey));
        if (string.IsNullOrWhiteSpace(entryLabel))
            throw new ArgumentException("A compiled rule program needs an entry label.", nameof(entryLabel));
        ArgumentNullException.ThrowIfNull(instructions);
        if (instructions.Length == 0)
            throw new ArgumentException("A compiled rule program has at least one instruction.",
                nameof(instructions));
        string canonical = BuildCanonical(programKey, entryLabel, instructions);
        return new CompiledRuleProgram83(programKey, entryLabel, instructions,
            SnapshotContinuation83Codec.Sha256Hex(canonical));
    }

    private static string BuildCanonical(string programKey, string entryLabel,
        IReadOnlyList<CompiledRuleInstruction83> instructions)
    {
        var builder = new StringBuilder();
        builder.Append("compiled-rule-program/1;key=").Append(programKey)
            .Append(";entry=").Append(entryLabel);
        for (int index = 0; index < instructions.Count; index++)
        {
            CompiledRuleInstruction83 instruction = instructions[index];
            builder.Append(";i=").Append(index)
                .Append(':').Append(instruction.Op)
                .Append(':').Append(instruction.A)
                .Append(':').Append(instruction.B)
                .Append(':').Append(instruction.Text ?? "")
                .Append(':').Append(instruction.Text2 ?? "")
                .Append(':').Append(instruction.Number.ToString("R", CultureInfo.InvariantCulture))
                .Append(':').Append(instruction.Label ?? "");
        }
        return builder.ToString();
    }

    /// <summary>The label that owns an instruction pointer: the nearest preceding
    /// instruction carrying a label, else the entry label. This approximates the
    /// interpreter's per-frame runtime label; exact label semantics are validated by
    /// the M2 continuation-order acceptance case, not assumed here.</summary>
    public string LabelAt(int pc)
    {
        if (Instructions.Count == 0) return EntryLabel;
        int index = Math.Clamp(pc, 0, Instructions.Count - 1);
        for (int position = index; position >= 0; position--)
            if (Instructions[position].Label is { Length: > 0 } label)
                return label;
        return EntryLabel;
    }

    public bool TryLabelPc(string label, out int pc)
    {
        for (int index = 0; index < Instructions.Count; index++)
        {
            if (string.Equals(Instructions[index].Label, label, StringComparison.Ordinal))
            {
                pc = index;
                return true;
            }
        }
        pc = -1;
        return false;
    }
}

/// <summary>A typed event delivery observed on the single clock. The host seam maps
/// `NativeScriptRouter.Delivery` (sequence + posted message) onto this record; the
/// runtime matches event waits by major/minor names and optional destination.</summary>
public sealed record CompiledRuleEvent83(ulong Sequence, uint Source, uint Destination,
    string Major, string Minor);

public sealed record CompiledRuleWake83(string InstanceId, string WaitId,
    CompiledRuleWakeReason83 Reason, double ClockSeconds, long WaitSequence,
    string? EventMajor = null, string? EventMinor = null, ulong? EventSequence = null);

/// <summary>One typed wait held by a suspended rule instance.</summary>
public sealed class CompiledRuleWait83
{
    public CompiledRuleWaitKind83 Kind { get; init; } = CompiledRuleWaitKind83.None;
    public string Id { get; init; } = "";
    public double CreatedClockSeconds { get; init; }
    /// <summary>Absolute source-clock due time for time waits; null for condition waits.</summary>
    public double? DueClockSeconds { get; init; }
    public long Sequence { get; init; }
    public string? TargetHostKey { get; init; }
    public string? Major { get; init; }
    public string? Minor { get; init; }
    public uint Destination { get; init; }
    public string? ObjectKey { get; init; }
    public string? ConditionKey { get; init; }
    public string? TrainKey { get; init; }
    public string? CheckpointId { get; init; }
}

/// <summary>One typed rule instance: program identity, current label/pc, typed
/// locals, owner/children hierarchy and at most one pending wait.</summary>
public sealed class CompiledRuleInstance83
{
    public string Id { get; set; } = "";
    public string ProgramKey { get; set; } = "";
    public string Label { get; set; } = "";
    public int Pc { get; set; }
    public CompiledRuleState83 State { get; set; } = CompiledRuleState83.Ready;
    public List<SnapshotLocal83> Locals { get; set; } = new();
    public SnapshotContinuationOwner83? Owner { get; set; }
    public List<string> Children { get; set; } = new();
    public CompiledRuleWait83? Wait { get; set; }
    /// <summary>Clock at the last suspension/step (capture law: CreatedClock = clock).</summary>
    public double ClockSeconds { get; set; }
    public long Steps { get; set; }
    public long Wakes { get; set; }
    public string? LastError { get; set; }
}

/// <summary>Typed owner services the runtime may call. Everything is synchronous and
/// deterministic on the simulation thread; the runtime never starts a process, a
/// Python host or a timer. All members are safe to leave unimplemented for the M2.2
/// fixture; production wiring is M5/M6 work.</summary>
public interface CompiledRuleHost83
{
    /// <summary>The authoritative simulation clock used only for diagnostics; the
    /// runtime clock is installed by SyncClock from the same owner clock.</summary>
    double ClockSeconds { get; }
    bool TryResolveRouteObject(string objectKey);
    bool TryResolveTrainCondition(string conditionKey, string trainKey);
    string? SessionCheckpointState(string checkpointId);
    /// <summary>Post a typed event on the ordered/acked M1.1 queue. Returns false when
    /// no queue is installed; the runtime then faults the rule by name instead of
    /// pretending a delivery happened.</summary>
    bool TryPost(uint source, uint destination, string major, string minor, uint rawDelay);
    void Log(string message);
}

/// <summary>Delegate-backed host services so the skeleton (and the headless fixture)
/// can run without the native world. Production wiring substitutes real owners.</summary>
public sealed class CompiledRuleHostServices83 : CompiledRuleHost83
{
    public Func<double>? ClockProvider { get; set; }
    public Func<string, bool>? RouteObjectResolver { get; set; }
    public Func<string, string, bool>? TrainConditionResolver { get; set; }
    public Func<string, string?>? SessionCheckpointProvider { get; set; }
    public Func<uint, uint, string, string, uint, bool>? PostSink { get; set; }
    public Action<string>? LogSink { get; set; }
    internal Action<string?,string,string>? ExceptionSink98 { get; init; }

    public double ClockSeconds => ClockProvider?.Invoke() ?? 0d;
    public bool TryResolveRouteObject(string objectKey) => RouteObjectResolver?.Invoke(objectKey) ?? false;
    public bool TryResolveTrainCondition(string conditionKey, string trainKey)
        => TrainConditionResolver?.Invoke(conditionKey, trainKey) ?? false;
    public string? SessionCheckpointState(string checkpointId) => SessionCheckpointProvider?.Invoke(checkpointId);
    public bool TryPost(uint source, uint destination, string major, string minor, uint rawDelay)
        => PostSink?.Invoke(source, destination, major, minor, rawDelay) ?? false;
    public void Log(string message) => LogSink?.Invoke(message);
}

/// <summary>Result of one clock advance: how many instances executed, how many wakes
/// fired and how many posts the programs emitted.</summary>
public sealed record CompiledRuleStepResult83(int Activations, int Wakes, int Steps,
    int Completed, int Faulted, int Posts)
{
    public static CompiledRuleStepResult83 Empty { get; } = new(0, 0, 0, 0, 0, 0);
}

/// <summary>
/// M2.2 compiled rule/wait runtime skeleton.
///
/// <para>Default OFF. <see cref="Requested"/> is parsed once per process from
/// <see cref="EnvOptIn"/>; <see cref="CreateIfRequested"/> returns null when the
/// opt-in is absent, so a host seam calls it only when requested.</para>
///
/// <para>State machine law: on every tick the runtime wakes instances whose wait is
/// satisfied in a deterministic order (event-satisfied in delivery-sequence order,
/// then time waits by due clock / registration sequence / instance id, then
/// condition waits by registration sequence / id), then executes each runnable
/// instance until it suspends or ends. A program cannot run uncontrolled: each
/// activation is bounded by <see cref="InstructionBudget"/> and the runtime refuses
/// re-entrant advancement.</para>
/// </summary>
public sealed partial class CompiledRuleRuntime83 : IDisposable
{
    public const string EnvOptIn = "TRAINZLAB_COMPILED_RULES";
    public const string EnvDiff = "TRAINZLAB_COMPILED_RULES_DIFF";
    public const string EnvFixture = "TRAINZLAB_COMPILED_RULES_FIXTURE";
    public const string EnvWaitSource = "TRAINZLAB_COMPILED_RULES_WAIT_SOURCE";
    public const string EnvStrict = "TRAINZLAB_COMPILED_RULES_STRICT";

    /// <summary>Typed local used to carry a wait that has no due clock (event,
    /// route object, train condition, session checkpoint). It sits above the
    /// interpreter slot range so it can never collide with a migrated local.</summary>
    public const int WaitDescriptorSlot = 4096;
    public const string WaitDescriptorLocalName = "compiled-wait";

    public const int InstructionBudget = 512;
    public const int MaxInstances = 65536;
    /// <summary>Diagnostic wake log bound; counters keep the totals.</summary>
    public const int MaxWakeLog = 4096;

    private readonly CompiledRuleHost83 host;
    private readonly Dictionary<string, CompiledRuleProgram83> programs =
        new(StringComparer.Ordinal);
    private readonly List<CompiledRuleInstance83> instances = new();
    private readonly List<CompiledRuleWake83> wakes = new();
    private readonly List<CompiledRuleEvent83> pendingDeliveries = new();
    private double clockSeconds;
    private long waitSequence;
    private int instanceSequence;
    private long activationCount;
    private int advanceDepth;
    private bool disposed;

    public CompiledRuleRuntime83(CompiledRuleHost83? host = null)
    {
        this.host = host ?? new CompiledRuleHost83Null();
    }

    /// <summary>Explicit opt-in parsed once per process; an unknown value is reported
    /// and treated as OFF rather than crashing startup.</summary>
    public static string RequestedMode { get; } = ParseMode(
        Environment.GetEnvironmentVariable(EnvOptIn));

    public static bool Requested => RequestedMode != "off";

    private static string ParseMode(string? raw)
    {
        string value = (raw ?? "").Trim().ToLowerInvariant();
        switch (value)
        {
            case "" or "0" or "off" or "false" or "no":
                return "off";
            case "1" or "on" or "true" or "yes" or "verify":
                return "verify";
            case "own" or "compiled" or "normal":
                return "own";
            default:
                Console.Error.WriteLine("compiled-rules: unknown " + EnvOptIn + " value '" +
                    raw + "'; compiled rule runtime stays OFF.");
                return "off";
        }
    }

    public IReadOnlyList<CompiledRuleInstance83> Instances => instances;
    public IReadOnlyList<CompiledRuleWake83> WakeLog => wakes;
    public IReadOnlyDictionary<string, CompiledRuleProgram83> Programs => programs;
    public double ClockSeconds => clockSeconds;
    public int InstanceCount => instances.Count;
    public int WaitingCount => instances.Count(i => i.State == CompiledRuleState83.Waiting);
    public int ReadyCount => instances.Count(i => i.State == CompiledRuleState83.Ready);
    public int EndedCount => instances.Count(i => i.State == CompiledRuleState83.Ended);
    public int FaultedCount => instances.Count(i => i.State == CompiledRuleState83.Faulted);

    public long Steps { get; private set; }
    public long Activations => activationCount;
    public long WaitsRegistered { get; private set; }
    public long Wakes { get; private set; }
    public long ConditionPolls { get; private set; }
    public long EventsObserved { get; private set; }
    public long PostsIssued { get; private set; }
    public long Faults { get; private set; }
    public long InstructionBudgetExceeded { get; private set; }
    public long Refusals { get; private set; }
    public long Captures { get; private set; }
    public long Restores { get; private set; }
    /// <summary>Structurally zero: the compiled rule path has no Python dispatch.</summary>
    public long PythonDispatches => 0;

    /// <summary>True when this runtime was produced by Restore from a typed document.</summary>
    public bool RestoredFromDocument { get; private set; }

    /// <summary>Materialise the runtime only when the explicit opt-in is active. The
    /// host seam calls this once; the default OFF path gets null and behaves as before.</summary>
    public static CompiledRuleRuntime83? CreateIfRequested(CompiledRuleHost83? host = null)
        => Requested ? new CompiledRuleRuntime83(host) : null;

    public void Register(CompiledRuleProgram83 program)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(program);
        if (programs.TryGetValue(program.ProgramKey, out CompiledRuleProgram83? existing))
        {
            if (existing.ProgramSha256 != program.ProgramSha256)
                throw new InvalidDataException("Compiled rule program '" + program.ProgramKey +
                    "' is already registered with different content; refusing an ambiguous program identity.");
            return;
        }
        programs[program.ProgramKey] = program;
    }

    /// <summary>Create a fresh runnable instance. Ids are deterministic per runtime:
    /// <c>rule:&lt;program&gt;:&lt;n&gt;</c>; a restore installs the saved ids verbatim.</summary>
    public CompiledRuleInstance83 CreateInstance(string programKey, string? hostKey = null,
        string? className = null, IEnumerable<string>? children = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!programs.TryGetValue(programKey, out CompiledRuleProgram83? program))
            throw new InvalidDataException("Compiled rule program '" + programKey + "' is not registered.");
        if (instances.Count >= MaxInstances)
            throw new InvalidDataException("Compiled rule instance limit reached.");
        int index = 0;
        if (program.TryLabelPc(program.EntryLabel, out int entryPc)) index = entryPc;
        var instance = new CompiledRuleInstance83
        {
            Id = "rule:" + programKey + ":" + (++instanceSequence).ToString(CultureInfo.InvariantCulture),
            ProgramKey = program.ProgramKey,
            Label = program.EntryLabel,
            Pc = index,
            State = CompiledRuleState83.Ready,
            Owner = hostKey is null ? null : new SnapshotContinuationOwner83
            {
                HostKey = hostKey,
                ClassName = className,
            },
            Children = children is null ? new List<string>() : children.ToList(),
            ClockSeconds = clockSeconds,
        };
        instances.Add(instance);
        return instance;
    }

    public CompiledRuleInstance83? Find(string id)
        => instances.FirstOrDefault(i => string.Equals(i.Id, id, StringComparison.Ordinal));

    /// <summary>Integrated mode: install the single authoritative clock before
    /// evaluating due waits. A backwards clock is refused (save/restore installs a
    /// restored clock through Restore, not by rewinding a live runtime).</summary>
    public void SyncClock(double clock)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!double.IsFinite(clock) || clock < 0)
            throw new InvalidDataException("Compiled rule clock is not a finite non-negative second count.");
        if (clock < clockSeconds)
            throw new InvalidDataException("Compiled rule clock may not rewind (" +
                clockSeconds.ToString("R", CultureInfo.InvariantCulture) + " -> " +
                clock.ToString("R", CultureInfo.InvariantCulture) + ").");
        clockSeconds = clock;
    }

    /// <summary>Standalone/headless mode: advance the runtime-owned clock by the
    /// outer elapsed seconds, then evaluate due waits.</summary>
    public CompiledRuleStepResult83 Advance(double outerElapsed,
        IReadOnlyList<CompiledRuleEvent83>? deliveredEvents = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!double.IsFinite(outerElapsed) || outerElapsed < 0)
            throw new InvalidDataException("Compiled rule outer elapsed is not finite and non-negative.");
        clockSeconds += outerElapsed;
        return Evaluate(deliveredEvents);
    }

    /// <summary>Evaluate due waits at the current (already synced) clock.</summary>
    public CompiledRuleStepResult83 Tick(IReadOnlyList<CompiledRuleEvent83>? deliveredEvents = null)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        return Evaluate(deliveredEvents);
    }

    /// <summary>Queue typed event deliveries for the next evaluation (the host seam
    /// calls this with this tick's router deliveries before Tick).</summary>
    public void ObserveEvents(IReadOnlyList<CompiledRuleEvent83> deliveredEvents)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        ArgumentNullException.ThrowIfNull(deliveredEvents);
        pendingDeliveries.AddRange(deliveredEvents);
    }

    private CompiledRuleStepResult83 Evaluate(IReadOnlyList<CompiledRuleEvent83>? deliveredEvents)
    {
        if (advanceDepth != 0)
        {
            Refusals++;
            throw new InvalidOperationException(
                "Compiled rule advancement is not re-entrant; host services must not tick the runtime.");
        }
        advanceDepth++;
        try
        {
            var deliveries = new List<CompiledRuleEvent83>(pendingDeliveries);
            pendingDeliveries.Clear();
            if (deliveredEvents is not null) deliveries.AddRange(deliveredEvents);
            EventsObserved += deliveries.Count;

            List<(CompiledRuleInstance83 Instance, CompiledRuleWakeReason83 Reason,
                CompiledRuleEvent83? Event)> due = CollectDue(deliveries);
            int activations = 0, wakeCount = 0, steps = 0, completed = 0, faulted = 0, posts = 0;
            foreach ((CompiledRuleInstance83 instance, CompiledRuleWakeReason83 reason,
                         CompiledRuleEvent83? matched) in due)
            {
                if (instance.State != CompiledRuleState83.Waiting || instance.Wait is null)
                    continue;
                CompiledRuleWait83 wait = instance.Wait;
                instance.Wait = null;
                instance.State = CompiledRuleState83.Ready;
                instance.Wakes++;
                wakeCount++;
                var record = new CompiledRuleWake83(instance.Id, wait.Id, reason, clockSeconds,
                    wait.Sequence, matched?.Major, matched?.Minor, matched?.Sequence);
                if (wakes.Count < MaxWakeLog) wakes.Add(record);
                Wakes++;
                activations += ExecuteUntilSuspended(instance, ref steps, ref completed,
                    ref faulted, ref posts);
            }
            // Instances that were created Ready (or restored Ready) execute this tick too.
            foreach (CompiledRuleInstance83 instance in instances.ToArray())
                if (instance.State == CompiledRuleState83.Ready)
                    activations += ExecuteUntilSuspended(instance, ref steps, ref completed,
                        ref faulted, ref posts);
            activationCount += activations;
            return new CompiledRuleStepResult83(activations, wakeCount, steps, completed,
                faulted, posts);
        }
        finally
        {
            advanceDepth--;
        }
    }

    private List<(CompiledRuleInstance83, CompiledRuleWakeReason83, CompiledRuleEvent83?)>
        CollectDue(List<CompiledRuleEvent83> deliveries)
    {
        var eventWakes = new List<(CompiledRuleInstance83, CompiledRuleWakeReason83,
            CompiledRuleEvent83?)>();
        var timeWakes = new List<(CompiledRuleInstance83, CompiledRuleWakeReason83,
            CompiledRuleEvent83?)>();
        var conditionWakes = new List<(CompiledRuleInstance83, CompiledRuleWakeReason83,
            CompiledRuleEvent83?)>();
        foreach (CompiledRuleInstance83 instance in instances)
        {
            if (instance.State != CompiledRuleState83.Waiting || instance.Wait is not { } wait)
                continue;
            switch (wait.Kind)
            {
                case CompiledRuleWaitKind83.Time:
                {
                    if (wait.DueClockSeconds is { } due && clockSeconds >= due)
                        timeWakes.Add((instance, CompiledRuleWakeReason83.TimeDue, null));
                    break;
                }
                case CompiledRuleWaitKind83.Event:
                {
                    CompiledRuleEvent83? match = deliveries.FirstOrDefault(delivery =>
                        string.Equals(delivery.Major, wait.Major, StringComparison.Ordinal) &&
                        (string.IsNullOrEmpty(wait.Minor) ||
                         string.Equals(delivery.Minor, wait.Minor, StringComparison.Ordinal)) &&
                        (wait.Destination == 0 || delivery.Destination == wait.Destination));
                    if (match is not null)
                        eventWakes.Add((instance, CompiledRuleWakeReason83.EventMatched, match));
                    break;
                }
                case CompiledRuleWaitKind83.RouteObject:
                {
                    ConditionPolls++;
                    if (wait.ObjectKey is { Length: > 0 } key && host.TryResolveRouteObject(key))
                        conditionWakes.Add((instance, CompiledRuleWakeReason83.RouteObjectReady, null));
                    break;
                }
                case CompiledRuleWaitKind83.TrainCondition:
                {
                    ConditionPolls++;
                    if (wait.ConditionKey is { Length: > 0 } condition &&
                        wait.TrainKey is { Length: > 0 } train &&
                        host.TryResolveTrainCondition(condition, train))
                        conditionWakes.Add((instance, CompiledRuleWakeReason83.TrainConditionMet, null));
                    break;
                }
                case CompiledRuleWaitKind83.SessionCheckpoint:
                {
                    ConditionPolls++;
                    if (wait.CheckpointId is { Length: > 0 } checkpoint &&
                        host.SessionCheckpointState(checkpoint) is not null)
                        conditionWakes.Add((instance, CompiledRuleWakeReason83.SessionCheckpointReached, null));
                    break;
                }
            }
        }
        eventWakes.Sort((left, right) =>
        {
            int byEvent = Nullable.Compare(left.Item3?.Sequence, right.Item3?.Sequence);
            return byEvent != 0 ? byEvent : StringComparer.Ordinal.Compare(
                left.Item1.Id, right.Item1.Id);
        });
        timeWakes.Sort((left, right) =>
        {
            int byDue = Comparer<double>.Default.Compare(
                left.Item1.Wait?.DueClockSeconds ?? double.MaxValue,
                right.Item1.Wait?.DueClockSeconds ?? double.MaxValue);
            if (byDue != 0) return byDue;
            int bySequence = Comparer<long>.Default.Compare(
                left.Item1.Wait?.Sequence ?? 0, right.Item1.Wait?.Sequence ?? 0);
            return bySequence != 0 ? bySequence : StringComparer.Ordinal.Compare(
                left.Item1.Id, right.Item1.Id);
        });
        conditionWakes.Sort((left, right) =>
        {
            int bySequence = Comparer<long>.Default.Compare(
                left.Item1.Wait?.Sequence ?? 0, right.Item1.Wait?.Sequence ?? 0);
            return bySequence != 0 ? bySequence : StringComparer.Ordinal.Compare(
                left.Item1.Id, right.Item1.Id);
        });
        // Ordering law (see RULE-RUNTIME-DESIGN.md section 3): deliveries that arrived
        // in this tick wake their event waits first, then time waits due at this clock,
        // then condition waits. Ties are broken by registration sequence then instance id.
        eventWakes.AddRange(timeWakes);
        eventWakes.AddRange(conditionWakes);
        return eventWakes;
    }

    private int ExecuteUntilSuspended(CompiledRuleInstance83 instance, ref int steps,
        ref int completed, ref int faulted, ref int posts)
    {
#if TRAINZLAB_PLAYER
        throw new NotSupportedException("Diagnostic rule opcode programs are research-only; player rules have typed C# lifecycle owners.");
#else
        if (!programs.TryGetValue(instance.ProgramKey, out CompiledRuleProgram83? program))
        {
            Fault(instance, "program-missing", "Compiled rule program '" +
                instance.ProgramKey + "' is not registered.");
            faulted++;
            return 1;
        }
        int executed = 0;
        while (instance.State == CompiledRuleState83.Ready)
        {
            if (executed >= InstructionBudget)
            {
                InstructionBudgetExceeded++;
                Fault(instance, "instruction-budget", "Compiled rule '" + instance.Id +
                    "' exceeded " + InstructionBudget + " instructions in one activation.");
                faulted++;
                break;
            }
            if (instance.Pc < 0 || instance.Pc >= program.Instructions.Count)
            {
                Fault(instance, "pc-out-of-range", "Compiled rule '" + instance.Id +
                    "' pc " + instance.Pc + " is outside program '" + instance.ProgramKey + "'.");
                faulted++;
                break;
            }
            CompiledRuleInstruction83 instruction = program.Instructions[instance.Pc];
            instance.Steps++;
            Steps++;
            steps++;
            executed++;
            switch (instruction.Op)
            {
                case CompiledRuleOp83.Nop:
                    Advance(instance, program);
                    break;
                case CompiledRuleOp83.Goto:
                    Jump(instance, program, instruction.A);
                    break;
                case CompiledRuleOp83.JumpIfIntZero:
                {
                    long value = ReadInt(instance, instruction.A);
                    if (value == 0) Jump(instance, program, instruction.B);
                    else Advance(instance, program);
                    break;
                }
                case CompiledRuleOp83.SetIntLocal:
                    WriteInt(instance, instruction.A, instruction.B);
                    Advance(instance, program);
                    break;
                case CompiledRuleOp83.SetFloatLocal:
                    WriteFloat(instance, instruction.A, instruction.Number);
                    Advance(instance, program);
                    break;
                case CompiledRuleOp83.Post:
                {
                    string major = instruction.Text ?? "";
                    if (major.Length == 0)
                    {
                        Fault(instance, "bad-post", "Compiled rule '" + instance.Id +
                            "' posts an event without a major name.");
                        faulted++;
                        goto Finished;
                    }
                    uint rawDelay = instruction.Number > 0
                        ? unchecked((uint)Math.Min(instruction.Number, uint.MaxValue))
                        : 0u;
                    bool posted = host.TryPost(unchecked((uint)instruction.B),
                        unchecked((uint)instruction.A), major, instruction.Text2 ?? "", rawDelay);
                    if (!posted)
                    {
                        Fault(instance, "post-refused", "Compiled rule '" + instance.Id +
                            "' post '" + major + "' was refused; no ordered event queue is installed.");
                        faulted++;
                        goto Finished;
                    }
                    posts++;
                    PostsIssued++;
                    Advance(instance, program);
                    break;
                }
                case CompiledRuleOp83.WaitTime:
                {
                    SnapshotLocal83? slot = FindLocal(instance, instruction.A);
                    if (slot is not { Kind: SnapshotLocal83.KindFloat } ||
                        slot.FloatValue is not { } seconds ||
                        !double.IsFinite(seconds) || seconds < 0)
                    {
                        Fault(instance, "bad-wait-time", "Compiled rule '" + instance.Id +
                            "' WaitTime slot " + instruction.A +
                            " is not a typed finite non-negative float local.");
                        faulted++;
                        goto Finished;
                    }
                    double created = clockSeconds;
                    var wait = new CompiledRuleWait83
                    {
                        Kind = CompiledRuleWaitKind83.Time,
                        Id = "w:" + instance.Id,
                        CreatedClockSeconds = created,
                        DueClockSeconds = created + seconds,
                        Sequence = NextWaitSequence(),
                        TargetHostKey = instance.Owner?.HostKey,
                    };
                    Advance(instance, program);
                    Suspend(instance, wait);
                    break;
                }
                case CompiledRuleOp83.WaitEvent:
                {
                    if (instruction.B != 0)
                    {
                        Fault(instance, "unsupported-event-timeout",
                            "Compiled rule '" + instance.Id +
                            "' uses an event timeout; the M2.2 instruction set supports indefinite event waits only.");
                        faulted++;
                        goto Finished;
                    }
                    var wait = new CompiledRuleWait83
                    {
                        Kind = CompiledRuleWaitKind83.Event,
                        Id = "e:" + instance.Id,
                        CreatedClockSeconds = clockSeconds,
                        Sequence = NextWaitSequence(),
                        TargetHostKey = instance.Owner?.HostKey,
                        Major = instruction.Text ?? "",
                        Minor = instruction.Text2,
                        Destination = unchecked((uint)instruction.A),
                    };
                    Advance(instance, program);
                    Suspend(instance, wait);
                    break;
                }
                case CompiledRuleOp83.WaitRouteObject:
                {
                    var wait = new CompiledRuleWait83
                    {
                        Kind = CompiledRuleWaitKind83.RouteObject,
                        Id = "o:" + instance.Id,
                        CreatedClockSeconds = clockSeconds,
                        Sequence = NextWaitSequence(),
                        TargetHostKey = instance.Owner?.HostKey,
                        ObjectKey = instruction.Text ?? "",
                    };
                    Advance(instance, program);
                    Suspend(instance, wait);
                    break;
                }
                case CompiledRuleOp83.WaitTrainCondition:
                {
                    var wait = new CompiledRuleWait83
                    {
                        Kind = CompiledRuleWaitKind83.TrainCondition,
                        Id = "c:" + instance.Id,
                        CreatedClockSeconds = clockSeconds,
                        Sequence = NextWaitSequence(),
                        TargetHostKey = instance.Owner?.HostKey,
                        ConditionKey = instruction.Text ?? "",
                        TrainKey = instruction.Text2 ?? "",
                    };
                    Advance(instance, program);
                    Suspend(instance, wait);
                    break;
                }
                case CompiledRuleOp83.WaitSessionCheckpoint:
                {
                    var wait = new CompiledRuleWait83
                    {
                        Kind = CompiledRuleWaitKind83.SessionCheckpoint,
                        Id = "s:" + instance.Id,
                        CreatedClockSeconds = clockSeconds,
                        Sequence = NextWaitSequence(),
                        TargetHostKey = instance.Owner?.HostKey,
                        CheckpointId = instruction.Text ?? "",
                    };
                    Advance(instance, program);
                    Suspend(instance, wait);
                    break;
                }
                case CompiledRuleOp83.End:
                    instance.State = CompiledRuleState83.Ended;
                    instance.Wait = null;
                    completed++;
                    goto Finished;
                case CompiledRuleOp83.Fault:
                    Fault(instance, instruction.Text ?? "explicit-fault",
                        "Compiled rule '" + instance.Id + "' faulted at pc " + instance.Pc + ".");
                    faulted++;
                    goto Finished;
                default:
                    Fault(instance, "unknown-op", "Compiled rule '" + instance.Id +
                        "' encountered opcode " + instruction.Op + ".");
                    faulted++;
                    goto Finished;
            }
        }
        Finished:
        instance.ClockSeconds = clockSeconds;
        return executed == 0 ? 1 : executed;
#endif
    }

    private long NextWaitSequence() => ++waitSequence;

    private void Suspend(CompiledRuleInstance83 instance, CompiledRuleWait83 wait)
    {
        instance.Wait = wait;
        instance.State = CompiledRuleState83.Waiting;
        instance.ClockSeconds = clockSeconds;
        WaitsRegistered++;
        if (wait.Kind != CompiledRuleWaitKind83.Time)
            host.Log("compiled-rule condition wait registered by " + instance.Id + ": " +
                wait.Kind.ToString());
    }

    private void Fault(CompiledRuleInstance83 instance, string code, string message)
    {
        instance.State = CompiledRuleState83.Faulted;
        instance.Wait = null;
        instance.LastError = code + ": " + message;
        Faults++;
        if (host is CompiledRuleHostServices83 services)
            services.ExceptionSink98?.Invoke(null, instance.LastError,
                $"{instance.ProgramKey}::{instance.Label} (instruction {instance.Pc})");
        host.Log("compiled-rule fault " + instance.Id + ": " + instance.LastError);
    }

    private static void Advance(CompiledRuleInstance83 instance, CompiledRuleProgram83 program)
    {
        instance.Pc++;
        instance.Label = program.LabelAt(instance.Pc);
    }

    private static void Jump(CompiledRuleInstance83 instance, CompiledRuleProgram83 program, int target)
    {
        if (target < 0 || target > program.Instructions.Count)
            throw new InvalidDataException("Compiled rule '" + instance.Id +
                "' jump target " + target + " is outside program '" + program.ProgramKey + "'.");
        instance.Pc = target;
        instance.Label = program.LabelAt(instance.Pc);
    }

    private long ReadInt(CompiledRuleInstance83 instance, int slot)
    {
        SnapshotLocal83? local = FindLocal(instance, slot);
        return local?.Kind switch
        {
            SnapshotLocal83.KindInt => local.IntValue ?? 0,
            SnapshotLocal83.KindBool => local.BoolValue == true ? 1 : 0,
            SnapshotLocal83.KindFloat => (long)(local.FloatValue ?? 0),
            _ => 0,
        };
    }

    private double ReadFloat(CompiledRuleInstance83 instance, int slot)
    {
        SnapshotLocal83? local = FindLocal(instance, slot);
        return local?.Kind switch
        {
            SnapshotLocal83.KindFloat => local.FloatValue ?? 0d,
            SnapshotLocal83.KindInt => local.IntValue ?? 0d,
            _ => 0d,
        };
    }

    private static void WriteInt(CompiledRuleInstance83 instance, int slot, long value)
    {
        SnapshotLocal83? local = FindLocal(instance, slot);
        if (local is null)
        {
            local = new SnapshotLocal83 { Slot = slot };
            instance.Locals.Add(local);
        }
        local.Kind = SnapshotLocal83.KindInt;
        local.IntValue = value;
        local.FloatValue = null;
        local.BoolValue = null;
        local.StringValue = null;
        local.OpaqueJson = null;
    }

    private static void WriteFloat(CompiledRuleInstance83 instance, int slot, double value)
    {
        SnapshotLocal83? local = FindLocal(instance, slot);
        if (local is null)
        {
            local = new SnapshotLocal83 { Slot = slot };
            instance.Locals.Add(local);
        }
        local.Kind = SnapshotLocal83.KindFloat;
        local.FloatValue = value;
        local.IntValue = null;
        local.BoolValue = null;
        local.StringValue = null;
        local.OpaqueJson = null;
    }

    private static SnapshotLocal83? FindLocal(CompiledRuleInstance83 instance, int slot)
        => instance.Locals.FirstOrDefault(local => local.Slot == slot &&
                                                   local.Name != WaitDescriptorLocalName);

    // ---------------------------------------------------------------------
    // Capture: compiled instances -> typed continuation document (M2.1 schema)
    // ---------------------------------------------------------------------

    /// <summary>Export the runtime's durable state as the M2.1 typed continuation
    /// document with <see cref="SnapshotContinuationDocument83.CompiledOwnership"/>.
    /// A waiting time wait produces one typed pending event with the reference capture
    /// law (created = current clock, due = clock + remaining, sequence = thread state);
    /// condition waits are carried in a descriptor local and produce no pending event.
    /// </summary>
    public SnapshotContinuationDocument83 ExportDocument(double sessionClockSeconds)
    {
        ObjectDisposedException.ThrowIf(disposed, this);
        if (!double.IsFinite(sessionClockSeconds) || sessionClockSeconds < 0)
            throw new InvalidDataException("Compiled rule capture clock is not finite.");
        if (sessionClockSeconds < clockSeconds)
            throw new InvalidDataException("Compiled rule capture clock precedes the runtime clock.");
        double captureClock = sessionClockSeconds;
        var document = new SnapshotContinuationDocument83
        {
            ClockSeconds = captureClock,
            VmClockSeconds = captureClock,
            VmSchema = null,
            ExecutionOwnership = SnapshotContinuationDocument83.CompiledOwnership,
        };
        foreach (CompiledRuleProgram83 program in programs.Values)
            document.LibraryHashes[program.ProgramKey] = program.ProgramSha256;
        var ordered = instances.OrderBy(instance => instance.Id, StringComparer.Ordinal).ToArray();
        foreach (CompiledRuleInstance83 instance in ordered)
        {
            CompiledRuleProgram83 program = programs.TryGetValue(instance.ProgramKey,
                out CompiledRuleProgram83? found)
                ? found
                : throw new InvalidDataException("Compiled rule capture found an unregistered program '" +
                    instance.ProgramKey + "'.");
            List<SnapshotLocal83> locals = instance.Locals
                .Where(local => local.Name != WaitDescriptorLocalName)
                .Select(CloneLocal)
                .ToList();
            var row = new SnapshotContinuation83
            {
                Id = instance.Id,
                ThreadId = instance.Id,
                ProgramKey = program.ProgramKey,
                ProgramSha256 = program.ProgramSha256,
                Label = instance.Label,
                ClassName = instance.Owner?.ClassName ?? "CompiledRule",
                ThreadState = ThreadStateOf(instance.State),
                ThreadStateLabel = instance.State.ToString(),
                FrameDepth = 1,
                FrameIndex = 0,
                InstructionPointer = instance.Pc,
                HasFrames = true,
                Locals = locals,
                Frames = new List<SnapshotContinuationFrame83>
                {
                    new()
                    {
                        Depth = 0,
                        ProgramKey = program.ProgramKey,
                        ProgramSha256 = program.ProgramSha256,
                        FrameIndex = 0,
                        InstructionPointer = instance.Pc,
                        Slots = locals.Select(CloneLocal).ToList(),
                        ThisHostKey = instance.Owner?.HostKey,
                        ThisRouterId = instance.Owner?.RouterId,
                    },
                },
                ThisHostKey = instance.Owner?.HostKey,
                ThisRouterId = instance.Owner?.RouterId,
                Owner = instance.Owner,
                Children = instance.Children.ToList(),
                ClockSeconds = captureClock,
                ExecutionOwner = SnapshotContinuationDocument83.CompiledOwnership,
            };
            if (instance.State == CompiledRuleState83.Waiting && instance.Wait is { } wait)
            {
                if (wait.Kind == CompiledRuleWaitKind83.Time)
                {
                    double due = wait.DueClockSeconds
                        ?? throw new InvalidDataException("Compiled time wait has no due clock.");
                    double remaining = due - captureClock;
                    if (!(remaining > 0))
                        throw new InvalidDataException("Compiled time wait '" + wait.Id +
                            "' is already due at capture (remaining " +
                            remaining.ToString("R", CultureInfo.InvariantCulture) +
                            "); it must fire before a save is taken.");
                    // Stable pending-event identity: a restored wait keeps the saved id
                    // verbatim (migration may carry the reference id); a fresh wait uses the
                    // deterministic instance id. The exported id and the descriptor WaitId
                    // must agree so capture -> restore -> capture is byte-identical.
                    string eventId = string.IsNullOrEmpty(wait.Id) ? "w:" + instance.Id : wait.Id;
                    row.WakeClockSeconds = due;
                    row.SleepRemainingSeconds = remaining;
                    row.PendingEventIds.Add(eventId);
                    document.PendingEvents.Add(new SnapshotPendingEvent83
                    {
                        Id = eventId,
                        Kind = SnapshotPendingEvent83.KindWait,
                        ContinuationId = row.Id,
                        ThreadId = row.ThreadId,
                        ProgramKey = program.ProgramKey,
                        Label = row.Label,
                        CreatedClockSeconds = captureClock,
                        DueClockSeconds = due,
                        RemainingSeconds = remaining,
                        Sequence = row.ThreadState,
                        TargetHostKey = instance.Owner?.HostKey,
                        PayloadJson = TimeWaitDescriptor(wait),
                        Unknown = false,
                    });
                }
                else
                {
                    row.Locals.Add(new SnapshotLocal83
                    {
                        Slot = WaitDescriptorSlot,
                        Name = WaitDescriptorLocalName,
                        Kind = SnapshotLocal83.KindString,
                        StringValue = ConditionWaitDescriptor(wait),
                    });
                }
            }
            document.Continuations.Add(row);
        }
        document.ThreadCount = document.Continuations.Count;
        document.FrameCount = document.Continuations.Count;
        document.SleepingThreadCount = document.Continuations.Count(c =>
            c.ThreadState == ThreadStateOf(CompiledRuleState83.Waiting));
        document.QueueMessageCount = 0;
        document.ContentSha256 = SnapshotContinuation83Codec.ContentHash(document);
        ValidateOwnDocument(document);
        Captures++;
        return document;
    }

    private static string TimeWaitDescriptor(CompiledRuleWait83 wait)
        => JsonSerializer.Serialize(new CompiledRuleWaitDescriptor83
        {
            Kind = "time",
            WaitId = wait.Id,
            Sequence = wait.Sequence,
        });

    private static string ConditionWaitDescriptor(CompiledRuleWait83 wait)
        => JsonSerializer.Serialize(new CompiledRuleWaitDescriptor83
        {
            Kind = DescriptorKindOf(wait.Kind),
            WaitId = wait.Id,
            Sequence = wait.Sequence,
            Major = wait.Major,
            Minor = wait.Minor,
            Destination = wait.Destination,
            ObjectKey = wait.ObjectKey,
            ConditionKey = wait.ConditionKey,
            TrainKey = wait.TrainKey,
            CheckpointId = wait.CheckpointId,
        });

    private static string DescriptorKindOf(CompiledRuleWaitKind83 kind) => kind switch
    {
        CompiledRuleWaitKind83.Event => "event",
        CompiledRuleWaitKind83.RouteObject => "route-object",
        CompiledRuleWaitKind83.TrainCondition => "train-condition",
        CompiledRuleWaitKind83.SessionCheckpoint => "session-checkpoint",
        _ => "time",
    };

    private void ValidateOwnDocument(SnapshotContinuationDocument83 document)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (SnapshotContinuation83 row in document.Continuations)
            if (!ids.Add(row.Id))
                throw new InvalidDataException("Compiled rule capture produced a duplicate id '" +
                    row.Id + "'.");
        var eventIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (SnapshotPendingEvent83 pending in document.PendingEvents)
        {
            if (!eventIds.Add(pending.Id))
                throw new InvalidDataException("Compiled rule capture produced a duplicate pending event '" +
                    pending.Id + "'.");
            if (!double.IsFinite(pending.CreatedClockSeconds) ||
                !double.IsFinite(pending.DueClockSeconds) ||
                !double.IsFinite(pending.RemainingSeconds) ||
                !(pending.DueClockSeconds > document.ClockSeconds))
                throw new InvalidDataException("Compiled rule capture produced a pending event not due " +
                    "after the capture clock ('" + pending.Id + "').");
            // Same 1e-9 consistency law as SnapshotContinuation83Codec.ValidateDocument
            // (the due clock is derived by double arithmetic and is not required to be
            // bit-identical to created+remaining).
            if (Math.Abs(pending.DueClockSeconds -
                    (pending.CreatedClockSeconds + pending.RemainingSeconds)) > 1e-9)
                throw new InvalidDataException("Compiled rule capture produced an inconsistent due clock " +
                    "('" + pending.Id + "').");
        }
    }

    private static int ThreadStateOf(CompiledRuleState83 state) => state switch
    {
        CompiledRuleState83.Ready => 0,
        CompiledRuleState83.Waiting => 1,
        CompiledRuleState83.Ended => 2,
        CompiledRuleState83.Faulted => 3,
        _ => 0,
    };

    private static CompiledRuleState83 StateOfThreadState(int threadState) => threadState switch
    {
        0 => CompiledRuleState83.Ready,
        1 => CompiledRuleState83.Waiting,
        2 => CompiledRuleState83.Ended,
        3 => CompiledRuleState83.Faulted,
        _ => throw new InvalidDataException("Compiled rule continuation has unknown thread state " +
            threadState + "."),
    };

    private static SnapshotLocal83 CloneLocal(SnapshotLocal83 source) => new()
    {
        Slot = source.Slot,
        Name = source.Name,
        Kind = source.Kind,
        IntValue = source.IntValue,
        FloatValue = source.FloatValue,
        BoolValue = source.BoolValue,
        StringValue = source.StringValue,
        RefType = source.RefType,
        HostKey = source.HostKey,
        RouterId = source.RouterId,
        OpaqueJson = source.OpaqueJson,
    };

    // ---------------------------------------------------------------------
    // Restore: typed continuation document -> live compiled runtime
    // ---------------------------------------------------------------------

    /// <summary>Restore a compiled-ownership typed document into a fresh runtime.
    /// Every identity is validated before any state is installed (program identity,
    /// label/pc bounds, wait linkage, clock consistency and content hash). The
    /// document must contain only continuations whose program is registered; the
    /// migration contract is one owner per continuation (M6 merges/refuses the rest).</summary>
    public static CompiledRuleRuntime83 Restore(SnapshotContinuationDocument83 document,
        IReadOnlyDictionary<string, CompiledRuleProgram83> programs,
        CompiledRuleHost83? host = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(programs);
        if (document.Schema != SnapshotContinuationDocument83.SchemaId)
            throw new InvalidDataException("Compiled rule restore refused: schema '" +
                document.Schema + "' is not '" + SnapshotContinuationDocument83.SchemaId + "'.");
        if (document.Version < 1 || document.Version > SnapshotContinuationDocument83.CurrentVersion)
            throw new InvalidDataException("Compiled rule restore refused: version " + document.Version +
                " is outside 1.." + SnapshotContinuationDocument83.CurrentVersion + ".");
        if (document.ExecutionOwnership != SnapshotContinuationDocument83.CompiledOwnership)
            throw new InvalidDataException("Compiled rule restore refused: document execution ownership '" +
                document.ExecutionOwnership + "' is not '" +
                SnapshotContinuationDocument83.CompiledOwnership + "'.");
        if (!double.IsFinite(document.ClockSeconds))
            throw new InvalidDataException("Compiled rule restore refused: clock is not finite.");
        if (document.ContentSha256 is { Length: > 0 } savedHash &&
            !string.Equals(savedHash, SnapshotContinuation83Codec.ContentHash(document),
                StringComparison.Ordinal))
            throw new InvalidDataException("Compiled rule restore refused: content hash does not match " +
                "the typed document bytes.");
        foreach (CompiledRuleProgram83 program in programs.Values)
            if (document.LibraryHashes.TryGetValue(program.ProgramKey, out string? hash) &&
                !string.IsNullOrEmpty(hash) && hash != program.ProgramSha256)
                throw new InvalidDataException("Compiled rule restore refused: program '" +
                    program.ProgramKey + "' content hash differs from the saved document.");
        var runtime = new CompiledRuleRuntime83(host);
        foreach (CompiledRuleProgram83 program in programs.Values) runtime.programs[program.ProgramKey] = program;
        var pendingByEventId = document.PendingEvents.ToDictionary(pending => pending.Id,
            StringComparer.Ordinal);
        var referencedEvents = new HashSet<string>(StringComparer.Ordinal);
        foreach (SnapshotContinuation83 row in document.Continuations)
        {
            if (string.IsNullOrWhiteSpace(row.Id))
                throw new InvalidDataException("Compiled rule restore refused: continuation with empty id.");
            if (!programs.TryGetValue(row.ProgramKey, out CompiledRuleProgram83? program))
                throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                    row.Id + "' has unmigrated program '" + row.ProgramKey +
                    "'; the compiled document may only contain migrated continuations.");
            if (!string.IsNullOrEmpty(row.ProgramSha256) &&
                row.ProgramSha256 != program.ProgramSha256)
                throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                    row.Id + "' program hash differs from the registered program.");
            CompiledRuleState83 state = StateOfThreadState(row.ThreadState);
            if (row.InstructionPointer < 0 || row.InstructionPointer > program.Instructions.Count)
                throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                    row.Id + "' pc " + row.InstructionPointer + " is outside program '" +
                    program.ProgramKey + "'.");
            var instance = new CompiledRuleInstance83
            {
                Id = row.Id,
                ProgramKey = program.ProgramKey,
                Label = string.IsNullOrEmpty(row.Label) ? program.LabelAt(row.InstructionPointer) : row.Label,
                Pc = row.InstructionPointer,
                State = state,
                Owner = CloneOwner(row.Owner),
                Children = row.Children.ToList(),
                ClockSeconds = document.ClockSeconds,
            };
            foreach (SnapshotLocal83 local in row.Locals)
            {
                if (local.Name == WaitDescriptorLocalName) continue;
                if (local.Slot < 0 || local.Slot == WaitDescriptorSlot)
                    throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                        row.Id + "' has an invalid local slot " + local.Slot + ".");
                instance.Locals.Add(CloneLocal(local));
            }
            if (state == CompiledRuleState83.Waiting)
            {
                if (row.WakeClockSeconds is { } wake || row.SleepRemainingSeconds is { } sleep)
                {
                    if (row.WakeClockSeconds is not { } due || row.SleepRemainingSeconds is not { } remaining)
                        throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                            row.Id + "' has a half time-wait (wake/remaining must both be present).");
                    if (!double.IsFinite(due) || !double.IsFinite(remaining) || !(remaining > 0))
                        throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                            row.Id + "' time wait has a non-positive remaining time.");
                    if (Math.Abs(due - (document.ClockSeconds + remaining)) > 1e-9)
                        throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                            row.Id + "' wake clock does not equal restore clock + remaining.");
                    SnapshotPendingEvent83? pending = row.PendingEventIds
                        .Select(id => pendingByEventId.TryGetValue(id, out SnapshotPendingEvent83? found)
                            ? found : null)
                        .FirstOrDefault(found => found is not null &&
                            found.Kind == SnapshotPendingEvent83.KindWait);
                    if (pending is null)
                        throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                            row.Id + "' time wait has no typed pending event.");
                    if (pending.DueClockSeconds != due ||
                        pending.RemainingSeconds != remaining ||
                        pending.ContinuationId != row.Id)
                        throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                            row.Id + "' pending event does not match its wake fields.");
                    referencedEvents.Add(pending.Id);
                    instance.Wait = new CompiledRuleWait83
                    {
                        Kind = CompiledRuleWaitKind83.Time,
                        Id = pending.Id,
                        CreatedClockSeconds = pending.CreatedClockSeconds,
                        DueClockSeconds = due,
                        Sequence = pending.Sequence,
                        TargetHostKey = pending.TargetHostKey,
                    };
                }
                else
                {
                    SnapshotLocal83? descriptor = row.Locals
                        .FirstOrDefault(local => local.Name == WaitDescriptorLocalName &&
                            local.Kind == SnapshotLocal83.KindString);
                    if (descriptor?.StringValue is not { Length: > 0 } payload)
                        throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                            row.Id + "' waiting condition has no typed wait descriptor.");
                    CompiledRuleWaitDescriptor83? parsed;
                    try
                    {
                        parsed = JsonSerializer.Deserialize<CompiledRuleWaitDescriptor83>(payload);
                    }
                    catch (JsonException error)
                    {
                        throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                            row.Id + "' wait descriptor is not readable: " + error.Message);
                    }
                    if (parsed is null || string.IsNullOrEmpty(parsed.WaitId))
                        throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                            row.Id + "' wait descriptor is incomplete.");
                    instance.Wait = new CompiledRuleWait83
                    {
                        Kind = WaitKindOfDescriptor(parsed.Kind, row.Id),
                        Id = parsed.WaitId,
                        CreatedClockSeconds = document.ClockSeconds,
                        Sequence = parsed.Sequence,
                        TargetHostKey = row.Owner?.HostKey,
                        Major = parsed.Major,
                        Minor = parsed.Minor,
                        Destination = parsed.Destination,
                        ObjectKey = parsed.ObjectKey,
                        ConditionKey = parsed.ConditionKey,
                        TrainKey = parsed.TrainKey,
                        CheckpointId = parsed.CheckpointId,
                    };
                }
            }
            else if (row.PendingEventIds.Count != 0)
            {
                throw new InvalidDataException("Compiled rule restore refused: non-waiting continuation '" +
                    row.Id + "' claims pending events.");
            }
            runtime.instances.Add(instance);
            if (instance.Wait is { } wait && wait.Sequence > runtime.waitSequence)
                runtime.waitSequence = wait.Sequence;
        }
        foreach (SnapshotPendingEvent83 pending in document.PendingEvents)
        {
            if (pending.Kind == SnapshotPendingEvent83.KindWait && referencedEvents.Contains(pending.Id))
                continue;
            throw new InvalidDataException("Compiled rule restore refused: pending event '" + pending.Id +
                "' has no migrated owning continuation (M6 owns unmigrated pending state).");
        }
        runtime.clockSeconds = document.ClockSeconds;
        runtime.RestoredFromDocument = true;
        runtime.Restores = 1;
        runtime.instanceSequence = runtime.instances.Count;
        return runtime;
    }

    private static CompiledRuleWaitKind83 WaitKindOfDescriptor(string? kind, string rowId) =>
        kind switch
        {
            "event" => CompiledRuleWaitKind83.Event,
            "route-object" => CompiledRuleWaitKind83.RouteObject,
            "train-condition" => CompiledRuleWaitKind83.TrainCondition,
            "session-checkpoint" => CompiledRuleWaitKind83.SessionCheckpoint,
            _ => throw new InvalidDataException("Compiled rule restore refused: continuation '" +
                rowId + "' has unknown wait kind '" + kind + "'."),
        };

    private static SnapshotContinuationOwner83? CloneOwner(SnapshotContinuationOwner83? owner)
        => owner is null
            ? null
            : new SnapshotContinuationOwner83
            {
                HostKey = owner.HostKey,
                RuleIndex = owner.RuleIndex,
                ClassName = owner.ClassName,
                RouterId = owner.RouterId,
                ParentHostKey = owner.ParentHostKey,
            };

    // ---------------------------------------------------------------------
    // Diagnostics
    // ---------------------------------------------------------------------

    public IReadOnlyDictionary<string, long> CounterSnapshot() => new Dictionary<string, long>
    {
        ["instances"] = instances.Count,
        ["ready"] = ReadyCount,
        ["waiting"] = WaitingCount,
        ["ended"] = EndedCount,
        ["faulted"] = FaultedCount,
        ["steps"] = Steps,
        ["activations"] = Activations,
        ["waitsRegistered"] = WaitsRegistered,
        ["wakes"] = Wakes,
        ["conditionPolls"] = ConditionPolls,
        ["eventsObserved"] = EventsObserved,
        ["postsIssued"] = PostsIssued,
        ["faults"] = Faults,
        ["instructionBudgetExceeded"] = InstructionBudgetExceeded,
        ["refusals"] = Refusals,
        ["captures"] = Captures,
        ["restores"] = Restores,
        ["pythonDispatches"] = PythonDispatches,
    };

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        instances.Clear();
        programs.Clear();
        wakes.Clear();
        pendingDeliveries.Clear();
    }

    private sealed class CompiledRuleHost83Null : CompiledRuleHost83
    {
        public double ClockSeconds => 0d;
        public bool TryResolveRouteObject(string objectKey) => false;
        public bool TryResolveTrainCondition(string conditionKey, string trainKey) => false;
        public string? SessionCheckpointState(string checkpointId) => null;
        public bool TryPost(uint source, uint destination, string major, string minor,
            uint rawDelay) => false;
        public void Log(string message) { }
    }
}

/// <summary>Serialized wait descriptor for waits that have no due clock. It lives in
/// the continuation's typed-local list at <see cref="CompiledRuleRuntime83.WaitDescriptorSlot"/>.</summary>
public sealed class CompiledRuleWaitDescriptor83
{
    public string? Kind { get; set; }
    public string? WaitId { get; set; }
    public long Sequence { get; set; }
    public string? Major { get; set; }
    public string? Minor { get; set; }
    public uint Destination { get; set; }
    public string? ObjectKey { get; set; }
    public string? ConditionKey { get; set; }
    public string? TrainKey { get; set; }
    public string? CheckpointId { get; set; }
}

/// <summary>
/// Headless M2.2 acceptance fixture (TRAINZLAB_COMPILED_RULES_DIFF). It does not use
/// the live world: it reads the real M2.1 mission-checkpoint wait, migrates that one
/// continuation into a compiled continuation document, proves the typed document
/// contract (validation, pending-event law, canonical round trip), executes the
/// known-answer fire schedule on the single clock, exercises one real event wait plus
/// the ordering tie-break, and runs the refusal matrix (failing-first negatives).
/// </summary>
public static class CompiledRuleRuntime83Check
{
    public const string EvidenceSchema = "avd-m2.2-compiled-rules-diff/1";
    public const string MissionProgramKey = "wait";
    public const string MissionLabel = "Wait.$void@Wait::WaitTime()";
    public const string MissionOwnerHostKey = "session-rule:447264-100004:43";
    public const string MissionOwnerClassName = "Wait";
    public const string DefaultFixtureRelative =
        "artifacts/compiled-gameplay-20261027/session-m2/fixtures/mission-wait.vmstatics.json";

    public static int Run(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory.CreateDirectory(directory);
        var checks = new Dictionary<string, object?>(StringComparer.Ordinal);
        var counters = new Dictionary<string, long>();
        var report = new Dictionary<string, object?>(StringComparer.Ordinal);
        try
        {
            double missionClock = SnapshotContinuation83Acceptance.MissionClockSeconds;
            double missionRemaining = SnapshotContinuation83Acceptance.MissionWaitSeconds;
            string? fixturePath = ResolveFixture();
            var fixtureRow = new Dictionary<string, object?>();
            bool fixtureOk = false;
            string? fixtureError = null;
            SnapshotContinuationDocument83? reference = null;
            try
            {
                if (fixturePath is null)
                    throw new FileNotFoundException(
                        "M2.2 fixture not found; set TRAINZLAB_COMPILED_RULES_FIXTURE or run from the " +
                        "TrainsLabZ root (expected " + DefaultFixtureRelative + ").");
                string vmStatics = File.ReadAllText(fixturePath);
                fixtureRow["path"] = fixturePath;
                fixtureRow["sha256"] = Sha256File(fixturePath);
                reference = SnapshotContinuation83Codec.Capture(vmStatics, missionClock,
                    out string reason);
                if (reference is null) throw new InvalidDataException(reason);
                fixtureRow["threads"] = reference.ThreadCount;
                fixtureRow["frames"] = reference.FrameCount;
                fixtureRow["sleepingThreads"] = reference.SleepingThreadCount;
                fixtureRow["contentSha256"] = reference.ContentSha256;
                fixtureOk = true;
            }
            catch (Exception error)
            {
                fixtureError = error.GetType().Name + ": " + error.Message;
            }
            checks["fixtureCapture"] = Row(fixtureOk, fixtureError ??
                ("typed capture from " + (fixturePath ?? "<missing>")));
            report["fixture"] = fixtureRow;
            if (!fixtureOk || reference is null) return WriteFailure(directory, report, checks,
                "fixture capture failed: " + fixtureError, code: 2);

            // 1. The real mission wait row (known answer from M2.1 evidence).
            SnapshotPendingEvent83? referenceWait = reference.PendingEvents.FirstOrDefault(pending =>
                pending.Kind == SnapshotPendingEvent83.KindWait &&
                Math.Abs(pending.RemainingSeconds - missionRemaining) < 1e-12);
            SnapshotContinuation83? referenceRow = referenceWait?.ContinuationId is { } continuationId
                ? reference.Continuations.FirstOrDefault(row => row.Id == continuationId)
                : null;
            SnapshotLocal83? delaySlot = referenceRow?.Locals.FirstOrDefault(local =>
                local.Kind == SnapshotLocal83.KindFloat);
            bool referenceOk = referenceWait is not null && referenceRow is not null &&
                delaySlot?.FloatValue == 90.0 &&
                referenceRow.Label.Contains("Wait::WaitTime", StringComparison.Ordinal) &&
                referenceRow.ProgramKey == MissionProgramKey &&
                referenceRow.Owner?.HostKey == MissionOwnerHostKey &&
                referenceRow.Owner?.ClassName == MissionOwnerClassName &&
                referenceWait.DueClockSeconds == missionClock + missionRemaining;
            checks["referenceMissionWait"] = Row(referenceOk,
                referenceRow is null ? "mission wait continuation not found" :
                "id=" + referenceRow.Id + " label=" + referenceRow.Label +
                " program=" + referenceRow.ProgramKey + " refPc=" + referenceRow.InstructionPointer +
                " frameIndex=" + referenceRow.FrameIndex + " owner=" +
                (referenceRow.Owner?.HostKey ?? "") + " due=" +
                (referenceWait?.DueClockSeconds ?? double.NaN).ToString("R", CultureInfo.InvariantCulture) +
                " remaining=" + (referenceWait?.RemainingSeconds ?? double.NaN)
                    .ToString("R", CultureInfo.InvariantCulture));
            if (!referenceOk || referenceWait is null || referenceRow is null)
                return WriteFailure(directory, report, checks, "reference mission wait row incomplete");

            // 2. Build the compiled program for the migrated Wait rule. The reference
            //    interpreter pc (112) maps to the compiled label entry; the instruction
            //    set is the M2.2 subset, not a port of the Python bytecode.
            CompiledRuleProgram83 waitProgram = CompiledRuleProgram83.Create(
                MissionProgramKey, MissionLabel,
                new CompiledRuleInstruction83(CompiledRuleOp83.WaitTime, MissionLabel, A: 1),
                new CompiledRuleInstruction83(CompiledRuleOp83.End, MissionLabel));
            var programs = new Dictionary<string, CompiledRuleProgram83>(StringComparer.Ordinal)
            {
                [waitProgram.ProgramKey] = waitProgram,
            };
            report["program"] = new Dictionary<string, object?>
            {
                ["programKey"] = waitProgram.ProgramKey,
                ["programSha256"] = waitProgram.ProgramSha256,
                ["instructions"] = waitProgram.Instructions.Count,
                ["referenceInterpreterPc"] = referenceRow.InstructionPointer,
                ["compiledWaitInstructionPc"] = 0,
                ["compiledResumePc"] = 1,
                ["pcMapping"] = "reference (library,label,frameIndex,pc) -> compiled (program,label,pc); " +
                    "reference pc 112 is interpreter bytecode inside Wait::WaitTime, compiled WaitTime is " +
                    "instruction 0 and the saved waiting continuation resumes at instruction 1 (End)",
            };

            // 3. Migration: one reference continuation -> one compiled continuation
            //    document. Only the migrated row is in the compiled document (one owner
            //    per continuation; M6 merges unmigrated rows).
            SnapshotContinuationDocument83 missionDocument = BuildMissionDocument(reference,
                referenceRow, referenceWait, waitProgram, missionClock);
            SnapshotContinuationValidation83 validation =
                SnapshotContinuation83Codec.ValidateDocument(new SessionSnapshotDoc
                {
                    SimClock = missionClock,
                    Continuations83 = missionDocument,
                    PendingEvents = SnapshotContinuation83Codec.MaterialisePendingEvents(missionDocument),
                });
            checks["migratedDocumentValid"] = Row(validation.Ok, validation.Message +
                " ownership=" + missionDocument.ExecutionOwnership);
            report["migratedDocument"] = new Dictionary<string, object?>
            {
                ["executionOwnership"] = missionDocument.ExecutionOwnership,
                ["clock"] = missionDocument.ClockSeconds,
                ["continuations"] = missionDocument.Continuations.Count,
                ["pendingEvents"] = missionDocument.PendingEvents.Count,
                ["contentSha256"] = missionDocument.ContentSha256,
                ["validateDocumentOk"] = validation.Ok,
            };
            if (!validation.Ok) return WriteFailure(directory, report, checks,
                "migrated document failed ValidateDocument: " + validation.Message);

            // 4. Restore into the runtime and prove the wake fields survived.
            CompiledRuleRuntime83 runtime = CompiledRuleRuntime83.Restore(missionDocument, programs);
            CompiledRuleInstance83? instance = runtime.Find(referenceRow.Id);
            bool restoredOk = instance is { State: CompiledRuleState83.Waiting } &&
                instance.Wait is { Kind: CompiledRuleWaitKind83.Time } wait &&
                wait.DueClockSeconds == missionClock + missionRemaining &&
                Math.Abs((wait.DueClockSeconds!.Value - missionClock) - missionRemaining) < 1e-9 &&
                runtime.ClockSeconds == missionClock &&
                runtime.PythonDispatches == 0;
            checks["restoredWait"] = Row(restoredOk, instance is null
                ? "restored instance not found"
                : "state=" + instance.State + " due=" + (instance.Wait?.DueClockSeconds ?? double.NaN)
                    .ToString("R", CultureInfo.InvariantCulture) + " runtimeClock=" +
                  runtime.ClockSeconds.ToString("R", CultureInfo.InvariantCulture));
            if (!restoredOk) return WriteFailure(directory, report, checks, "restored wait incomplete");
            counters["restores"] = runtime.Restores;

            // 5. Capture law: export at the save clock and compare the typed fields with
            //    the reference row (label/program/owner/due/remaining/local slots).
            SnapshotContinuationDocument83 exported = runtime.ExportDocument(missionClock);
            SnapshotPendingEvent83? exportedWait = exported.PendingEvents
                .FirstOrDefault(pending => pending.Kind == SnapshotPendingEvent83.KindWait);
            SnapshotContinuation83? exportedRow = exportedWait?.ContinuationId is { } exportedId
                ? exported.Continuations.FirstOrDefault(row => row.Id == exportedId)
                : null;
            double exportedRemaining = exportedWait?.RemainingSeconds ?? double.NaN;
            bool lawOk = exported.ExecutionOwnership ==
                    SnapshotContinuationDocument83.CompiledOwnership &&
                exportedRow is not null && exportedWait is not null &&
                exportedRow.Label == referenceRow.Label &&
                exportedRow.ProgramKey == MissionProgramKey &&
                exportedRow.Owner?.HostKey == MissionOwnerHostKey &&
                exportedRow.Owner?.ClassName == MissionOwnerClassName &&
                exportedWait.Kind == SnapshotPendingEvent83.KindWait &&
                exportedWait.DueClockSeconds == referenceWait.DueClockSeconds &&
                Math.Abs(exportedRemaining - missionRemaining) <= 1e-9 &&
                exportedWait.Sequence == referenceWait.Sequence &&
                exportedWait.CreatedClockSeconds == missionClock &&
                exportedWait.RemainingSeconds == exportedRow.SleepRemainingSeconds &&
                exportedWait.DueClockSeconds == exportedRow.WakeClockSeconds &&
                LocalSlotsEqual(exportedRow, referenceRow);
            checks["captureLaw"] = Row(lawOk,
                "due=" + (exportedWait?.DueClockSeconds ?? double.NaN)
                    .ToString("R", CultureInfo.InvariantCulture) +
                " (ref " + referenceWait.DueClockSeconds.ToString("R", CultureInfo.InvariantCulture) + ")" +
                " remaining=" + exportedRemaining.ToString("R", CultureInfo.InvariantCulture) +
                " (ref " + missionRemaining.ToString("R", CultureInfo.InvariantCulture) + ")" +
                " sequence=" + (exportedWait?.Sequence ?? -1) + " ownership=" +
                exported.ExecutionOwnership);
            counters["captures"] = runtime.Captures;
            report["compiledWait"] = new Dictionary<string, object?>
            {
                ["continuationId"] = exportedRow?.Id,
                ["label"] = exportedRow?.Label,
                ["programKey"] = exportedRow?.ProgramKey,
                ["programSha256"] = exportedRow?.ProgramSha256,
                ["compiledPc"] = exportedRow?.InstructionPointer,
                ["referencePc"] = referenceRow.InstructionPointer,
                ["ownerHostKey"] = exportedRow?.Owner?.HostKey,
                ["ownerClassName"] = exportedRow?.Owner?.ClassName,
                ["threadState"] = exportedRow?.ThreadState,
                ["wakeClock"] = exportedWait?.DueClockSeconds,
                ["remaining"] = exportedWait?.RemainingSeconds,
                ["sequence"] = exportedWait?.Sequence,
                ["exactReferenceDue"] = exportedWait?.DueClockSeconds == referenceWait.DueClockSeconds,
                ["remainingDelta"] = exportedRemaining - missionRemaining,
            };
            if (!lawOk) return WriteFailure(directory, report, checks,
                "compiled capture law does not match the reference wait row");

            // 6. Canonical round trip through the typed document (serialize -> parse ->
            //    serialize byte identity) and through the runtime (export -> import ->
            //    export content identity at the same clock).
            string canonical = SnapshotContinuation83Codec.SerializeCanonical(exported);
            SnapshotContinuationDocument83? clone = JsonSerializer.Deserialize<
                SnapshotContinuationDocument83>(canonical,
                SnapshotContinuation83Codec.CanonicalJson);
            bool byteIdentical = clone is not null &&
                string.Equals(canonical, SnapshotContinuation83Codec.SerializeCanonical(clone),
                    StringComparison.Ordinal) &&
                SnapshotContinuation83Codec.ContentHash(clone) ==
                SnapshotContinuation83Codec.ContentHash(exported);
            CompiledRuleRuntime83 reimported = CompiledRuleRuntime83.Restore(exported, programs);
            SnapshotContinuationDocument83 reexported = reimported.ExportDocument(missionClock);
            string reexportedCanonical = SnapshotContinuation83Codec.SerializeCanonical(reexported);
            bool runtimeRoundTrip = SnapshotContinuation83Codec.ContentHash(reexported) ==
                SnapshotContinuation83Codec.ContentHash(exported) &&
                reexportedCanonical == canonical;
            int roundTripDiff = -1;
            if (!runtimeRoundTrip)
            {
                int limit = Math.Min(reexportedCanonical.Length, canonical.Length);
                for (int index = 0; index < limit; index++)
                    if (reexportedCanonical[index] != canonical[index]) { roundTripDiff = index; break; }
                if (roundTripDiff < 0 && reexportedCanonical.Length != canonical.Length)
                    roundTripDiff = limit;
            }
            checks["canonicalRoundTrip"] = Row(byteIdentical && runtimeRoundTrip,
                "canonicalBytes=" + Encoding.UTF8.GetByteCount(canonical) +
                " byteIdentical=" + byteIdentical + " runtimeRoundTrip=" + runtimeRoundTrip +
                " contentSha256=" + exported.ContentSha256);
            report["roundTrip"] = new Dictionary<string, object?>
            {
                ["byteIdentical"] = byteIdentical,
                ["runtimeRoundTrip"] = runtimeRoundTrip,
                ["contentSha256"] = exported.ContentSha256,
                ["canonicalBytes"] = Encoding.UTF8.GetByteCount(canonical),
                ["diffIndex"] = roundTripDiff,
                ["exportedCanonical"] = runtimeRoundTrip ? null : canonical,
                ["reexportedCanonical"] = runtimeRoundTrip ? null : reexportedCanonical,
            };

            // 7. Known-answer fire schedule on the single clock. The due clock
            //    (137.5 + 89.78333333333333 = 227.28333333333333) lands exactly on a
            //    60 Hz tick, so the schedule is 0 before / 1 at / 0 after, and the
            //    runtime must not fire late or twice.
            double due = referenceWait.DueClockSeconds;
            int firesBefore = 0, firesAt = 0, firesAfter = 0;
            double fireClock = double.NaN;
            for (long tick = 1; tick <= 7000; tick++)
            {
                double clock = missionClock + tick / 60.0;
                reimported.SyncClock(clock);
                CompiledRuleStepResult83 step = reimported.Tick();
                if (step.Wakes == 0) continue;
                fireClock = clock;
                if (clock < due) firesBefore++;
                else if (clock == due) firesAt++;
                else firesAfter++;
            }
            bool scheduleOk = firesBefore == 0 && firesAt == 1 && firesAfter == 0 &&
                fireClock == due && reimported.Wakes == 1;
            CompiledRuleInstance83? fired = reimported.Find(referenceRow.Id);
            bool endOk = fired is { State: CompiledRuleState83.Ended };
            checks["fireScheduleExact"] = Row(scheduleOk && endOk,
                "before=" + firesBefore + " at=" + firesAt + " after=" + firesAfter +
                " fireClock=" + fireClock.ToString("R", CultureInfo.InvariantCulture) +
                " due=" + due.ToString("R", CultureInfo.InvariantCulture) +
                " wakes=" + reimported.Wakes + " endState=" + (fired?.State.ToString() ?? "?"));
            report["schedule"] = new Dictionary<string, object?>
            {
                ["clock"] = missionClock,
                ["due"] = due,
                ["fireClock"] = fireClock,
                ["firesBeforeDue"] = firesBefore,
                ["firesAtDue"] = firesAt,
                ["firesAfterDue"] = firesAfter,
                ["wakes"] = reimported.Wakes,
                ["endedState"] = fired?.State.ToString(),
                ["pythonDispatches"] = reimported.PythonDispatches,
            };
            counters["scheduleWakes"] = reimported.Wakes;

            // 8. Advance-driven path: dt = 1/60 s accumulated by the caller must fire
            //    once, never before the due clock, and no more than one tick late.
            CompiledRuleRuntime83 advanced = CompiledRuleRuntime83.Restore(exported, programs);
            double advancedClock = missionClock;
            double advancedFire = double.NaN;
            int advancedFires = 0;
            for (int tick = 0; tick < 7000; tick++)
            {
                advancedClock += 1.0 / 60.0;
                CompiledRuleStepResult83 step = advanced.Advance(1.0 / 60.0);
                if (step.Wakes > 0 && advancedFires++ == 0) advancedFire = advanced.ClockSeconds;
            }
            bool advanceOk = advancedFires == 1 && advancedFire >= due - 1e-12 &&
                advancedFire - due < 1.0 / 60.0 + 1e-12;
            checks["fireScheduleAdvanceDriven"] = Row(advanceOk,
                "fires=" + advancedFires + " fireClock=" +
                advancedFire.ToString("R", CultureInfo.InvariantCulture) +
                " due=" + due.ToString("R", CultureInfo.InvariantCulture) +
                " lateness=" + (advancedFire - due).ToString("R", CultureInfo.InvariantCulture));

            // 9. Independent schema checks: no pending event is due at the save clock
            //    (M2.1 no-early-fire law) and exactly one fires through the due clock.
            int atSave = SnapshotContinuation83Codec.FiresBetween(exported, missionClock,
                missionClock).Count;
            int throughDue = SnapshotContinuation83Codec.FiresBetween(exported, missionClock, due)
                .Count(pending => pending.Id == exportedWait?.Id);
            checks["noEarlyFireLaw"] = Row(atSave == 0 && throughDue == 1,
                "firesAtSaveClock=" + atSave + " firesThroughDue=" + throughDue +
                " nextDue=" + (exported.PendingEvents.FirstOrDefault()?.DueClockSeconds ?? double.NaN)
                    .ToString("R", CultureInfo.InvariantCulture));
            report["schemaValidation"] = new Dictionary<string, object?>
            {
                ["firesAtSaveClock"] = atSave,
                ["firesThroughDue"] = throughDue,
                ["validateDocumentOk"] = validation.Ok,
                ["pendingEventCount"] = exported.PendingEvents.Count,
            };

            // 10. Real event wait: a rule suspended on a typed event must not produce a
            //     pending event with a due clock (it would violate no-early-fire), must
            //     carry its wait in the descriptor local, and must wake only for the
            //     matching delivered event.
            CompiledRuleProgram83 eventProgram = CompiledRuleProgram83.Create(
                "mission-event", "Mission.$void@Mission::WaitEvent()",
                new CompiledRuleInstruction83(CompiledRuleOp83.WaitEvent,
                    "Mission.$void@Mission::WaitEvent()", Text: "mission-complete", Text2: "done"),
                new CompiledRuleInstruction83(CompiledRuleOp83.End,
                    "Mission.$void@Mission::WaitEvent()"));
            var runtimeEvent = new CompiledRuleRuntime83();
            runtimeEvent.Register(eventProgram);
            CompiledRuleInstance83 eventInstance = runtimeEvent.CreateInstance("mission-event",
                "session-rule:447264-100004:44", "Mission");
            _ = eventInstance;
            runtimeEvent.SyncClock(missionClock);
            runtimeEvent.Tick();
            SnapshotContinuationDocument83 eventDocument = runtimeEvent.ExportDocument(missionClock);
            SnapshotContinuation83 eventRow = eventDocument.Continuations.Single();
            bool descriptorOk = eventRow.Locals.Any(local =>
                    local.Name == CompiledRuleRuntime83.WaitDescriptorLocalName &&
                    local.Kind == SnapshotLocal83.KindString &&
                    local.StringValue is { Length: > 0 }) &&
                eventDocument.PendingEvents.Count == 0 &&
                eventRow.PendingEventIds.Count == 0;
            SnapshotContinuationValidation83 eventValidation =
                SnapshotContinuation83Codec.ValidateDocument(new SessionSnapshotDoc
                {
                    SimClock = missionClock,
                    Continuations83 = eventDocument,
                    PendingEvents = SnapshotContinuation83Codec.MaterialisePendingEvents(eventDocument),
                });
            SnapshotContinuationDocument83 eventClone = JsonSerializer.Deserialize<
                SnapshotContinuationDocument83>(
                    SnapshotContinuation83Codec.SerializeCanonical(eventDocument),
                    SnapshotContinuation83Codec.CanonicalJson)!;
            CompiledRuleRuntime83 eventRuntime = CompiledRuleRuntime83.Restore(eventClone,
                new Dictionary<string, CompiledRuleProgram83>(StringComparer.Ordinal)
                {
                    [eventProgram.ProgramKey] = eventProgram,
                });
            CompiledRuleInstance83 restoredEvent = eventRuntime.Instances.Single();
            eventRuntime.SyncClock(missionClock);
            eventRuntime.ObserveEvents(new[]
            {
                new CompiledRuleEvent83(7, 1, 0, "unrelated", "x"),
            });
            eventRuntime.Tick();
            bool ignoredUnmatched = eventRuntime.Wakes == 0 &&
                restoredEvent.State == CompiledRuleState83.Waiting;
            eventRuntime.ObserveEvents(new[]
            {
                new CompiledRuleEvent83(8, 1, 0, "mission-complete", "done"),
            });
            eventRuntime.Tick();
            bool wokeMatched = eventRuntime.Wakes == 1 &&
                restoredEvent.State == CompiledRuleState83.Ended;
            checks["eventWaitCondition"] = Row(descriptorOk && eventValidation.Ok &&
                ignoredUnmatched && wokeMatched,
                "descriptor=" + descriptorOk + " pendingEvents=" + eventDocument.PendingEvents.Count +
                " validateOk=" + eventValidation.Ok + " ignoredUnmatched=" + ignoredUnmatched +
                " wokeMatched=" + wokeMatched);
            report["eventWait"] = new Dictionary<string, object?>
            {
                ["pendingEvents"] = eventDocument.PendingEvents.Count,
                ["descriptorLocal"] = descriptorOk,
                ["validateOk"] = eventValidation.Ok,
                ["ignoredUnmatched"] = ignoredUnmatched,
                ["wokeMatched"] = wokeMatched,
                ["pythonDispatches"] = eventRuntime.PythonDispatches,
            };

            // 11. Ordering tie-break: when one event wait and one time wait become due
            //     at the same clock, the event wakes first (delivery-before-wake law).
            CompiledRuleProgram83 orderProgram = CompiledRuleProgram83.Create(
                "order", "Order.$void@Order::Run()",
                new CompiledRuleInstruction83(CompiledRuleOp83.WaitTime, "Order.$void@Order::Run()", A: 1),
                new CompiledRuleInstruction83(CompiledRuleOp83.End, "Order.$void@Order::Run()"));
            CompiledRuleProgram83 eventOrderProgram = CompiledRuleProgram83.Create(
                "order-event", "OrderEvent.$void@OrderEvent::Run()",
                new CompiledRuleInstruction83(CompiledRuleOp83.WaitEvent,
                    "OrderEvent.$void@OrderEvent::Run()", Text: "tie", Text2: "due"),
                new CompiledRuleInstruction83(CompiledRuleOp83.End,
                    "OrderEvent.$void@OrderEvent::Run()"));
            var tieRuntime = new CompiledRuleRuntime83();
            tieRuntime.Register(orderProgram);
            tieRuntime.Register(eventOrderProgram);
            CompiledRuleInstance83 tieTime = tieRuntime.CreateInstance("order");
            tieTime.Locals.Add(new SnapshotLocal83
                { Slot = 1, Kind = SnapshotLocal83.KindFloat, FloatValue = 2.0 });
            CompiledRuleInstance83 tieEvent = tieRuntime.CreateInstance("order-event");
            tieRuntime.SyncClock(0);
            tieRuntime.Tick();
            tieRuntime.ObserveEvents(new[] { new CompiledRuleEvent83(1, 0, 0, "tie", "due") });
            tieRuntime.SyncClock(2.0);
            tieRuntime.Tick();
            string[] order = tieRuntime.WakeLog.Select(wake => wake.InstanceId).ToArray();
            bool orderOk = tieRuntime.WakeLog.Count == 2 &&
                order[0] == tieEvent.Id && order[1] == tieTime.Id;
            checks["wakeOrderingTieBreak"] = Row(orderOk,
                "order=" + string.Join(",", order) +
                " reasons=" + string.Join(",", tieRuntime.WakeLog.Select(wake => wake.Reason.ToString())));
            report["ordering"] = new Dictionary<string, object?>
            {
                ["law"] = "event deliveries wake before time waits due at the same clock; " +
                    "ties by wait registration sequence then instance id",
                ["order"] = order,
                ["ok"] = orderOk,
            };

            // 12. Gating: default OFF allocates nothing.
            bool gateOk;
            string gateDetail;
            if (Environment.GetEnvironmentVariable(CompiledRuleRuntime83.EnvOptIn) is null or { Length: 0 })
            {
                gateOk = CompiledRuleRuntime83.RequestedMode == "off" &&
                    CompiledRuleRuntime83.CreateIfRequested() is null;
                gateDetail = "opt-in unset: mode=" + CompiledRuleRuntime83.RequestedMode +
                    " createIfRequested=null";
            }
            else
            {
                gateOk = CompiledRuleRuntime83.RequestedMode != "off" &&
                    CompiledRuleRuntime83.CreateIfRequested() is not null;
                gateDetail = "opt-in set: mode=" + CompiledRuleRuntime83.RequestedMode +
                    " createIfRequested!=null";
            }
            checks["defaultOffGating"] = Row(gateOk, gateDetail);

            // 13. Refusal matrix (failing-first negatives). Every mutation must be
            //     refused before any state is installed.
            var negatives = new List<object>();
            void Negative(string id, Action mutation, string expected)
            {
                bool refused = false;
                string detail;
                try
                {
                    mutation();
                    detail = "no refusal";
                }
                catch (Exception error) when (error is InvalidDataException or
                    NotSupportedException or ArgumentException or JsonException)
                {
                    refused = true;
                    detail = error.GetType().Name + ": " + error.Message;
                }
                negatives.Add(new Dictionary<string, object?>
                {
                    ["id"] = id,
                    ["expected"] = expected,
                    ["refused"] = refused,
                    ["detail"] = detail,
                });
            }
            Negative("pending-wait-missing",
                () => CompiledRuleRuntime83.Restore(CloneWithoutPendingEvents(exported), programs),
                "a time wait with no typed pending event must be refused");
            Negative("pending-due-tampered",
                () => CompiledRuleRuntime83.Restore(MutatePendingDue(exported, 0.5), programs),
                "a pending due clock that disagrees with the wake fields must be refused");
            Negative("program-sha-tampered",
                () => CompiledRuleRuntime83.Restore(MutateProgramSha(exported), programs),
                "a continuation program hash that differs from the registered program must be refused");
            Negative("program-missing",
                () => CompiledRuleRuntime83.Restore(MutateProgramKey(exported), programs),
                "a continuation whose program is not registered must be refused");
            Negative("ownership-reference",
                () => CompiledRuleRuntime83.Restore(MutateOwnership(exported), programs),
                "a reference-vm document must not be adopted by the compiled runtime");
            Negative("clock-before-wake",
                () => CompiledRuleRuntime83.Restore(MutateClock(exported, missionClock - 1.0), programs),
                "a document clock that breaks wake=clock+remaining must be refused");
            Negative("content-hash-tampered",
                () => CompiledRuleRuntime83.Restore(MutateContentHash(exported), programs),
                "a content hash that does not match the document bytes must be refused");
            bool negativesOk = negatives.All(row =>
            {
                var table = (Dictionary<string, object?>)row;
                return table["refused"] is true;
            });
            checks["refusals"] = Row(negativesOk, negatives.Count + " negative mutations exercised");
            report["negativeTests"] = negatives;
            counters["negativeTests"] = negatives.Count;

            // 14. Late-due refusal: a wait already due at capture must not be saved.
            var lateRuntime = CompiledRuleRuntime83.Restore(exported, programs);
            lateRuntime.SyncClock(due + 1.0);
            bool lateRefused = false;
            try { lateRuntime.ExportDocument(due + 1.0); }
            catch (InvalidDataException) { lateRefused = true; }
            checks["refuseDueWaitCapture"] = Row(lateRefused && lateRuntime.Wakes == 0,
                "due wait captured after its due clock refused=" + lateRefused +
                " (a due wait must fire before a save)");

            counters["fixtureChecks"] = checks.Count;
            counters["failedChecks"] = checks.Count(pair =>
            {
                var table = (Dictionary<string, object?>)pair.Value!;
                return table["ok"] is not true;
            });
            bool ok = checks.All(pair => ((Dictionary<string, object?>)pair.Value!)["ok"] is true);
            counters["ok"] = ok ? 1 : 0;
            report["schema"] = EvidenceSchema;
            report["generatedUtc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            report["ok"] = ok;
            report["counters"] = counters;
            report["checks"] = checks;
            report["optInEnv"] = CompiledRuleRuntime83.EnvOptIn;
            report["requestedMode"] = CompiledRuleRuntime83.RequestedMode;
            report["runtimeCounters"] = new Dictionary<string, long>
            {
                ["captureRuntimeSteps"] = runtime.Steps,
                ["scheduleRuntimeSteps"] = reimported.Steps,
                ["restoredWaits"] = reimported.WaitsRegistered,
                ["pythonDispatches"] = reimported.PythonDispatches,
            };
            WriteReport(directory, report);
            return ok ? 0 : 3;
        }
        catch (Exception error)
        {
            report["schema"] = EvidenceSchema;
            report["generatedUtc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
            report["ok"] = false;
            report["exception"] = error.GetType().Name + ": " + error.Message;
            report["exceptionStack"] = error.StackTrace;
            checks["fixture"] = Row(false, error.GetType().Name + ": " + error.Message);
            report["checks"] = checks;
            WriteReport(directory, report);
            return 2;
        }
    }

    private static Dictionary<string, object?> Row(bool ok, string detail) => new()
    {
        ["ok"] = ok,
        ["detail"] = detail,
    };

    private static int WriteFailure(string directory, Dictionary<string, object?> report,
        Dictionary<string, object?> checks, string message, int code = 3)
    {
        report["schema"] = EvidenceSchema;
        report["generatedUtc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);
        report["ok"] = false;
        report["failure"] = message;
        report["checks"] = checks;
        WriteReport(directory, report);
        Console.Error.WriteLine("compiled-rules-diff: FAILED " + message);
        return code;
    }

    private static void WriteReport(string directory, Dictionary<string, object?> report)
    {
        string json = JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true,
        });
        string name = "compiled-rules-diff.json";
        File.WriteAllText(Path.Combine(directory, name), json);
        string unique = "compiled-rules-diff-" +
            DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff", CultureInfo.InvariantCulture) + ".json";
        File.WriteAllText(Path.Combine(directory, unique), json);
        var summary = new StringBuilder();
        summary.AppendLine("# M2.2 compiled rule runtime diff — " +
            (report.TryGetValue("ok", out object? ok) && ok is true ? "GREEN" : "RED"));
        if (report.TryGetValue("checks", out object? checks) &&
            checks is Dictionary<string, object?> table)
            foreach (KeyValuePair<string, object?> pair in table)
            {
                var row = (Dictionary<string, object?>)pair.Value!;
                summary.AppendLine("- " + (row["ok"] is true ? "PASS " : "FAIL ") + pair.Key +
                    " — " + row["detail"]);
            }
        File.WriteAllText(Path.Combine(directory, "compiled-rules-diff.md"), summary.ToString());
        Console.Out.WriteLine("compiled-rules-diff: " +
            (report.TryGetValue("ok", out object? green) && green is true
                ? "GREEN (0 mismatches)"
                : "RED (see compiled-rules-diff.json)"));
        Console.Out.WriteLine("compiled-rules-diff evidence: " +
            Path.Combine(directory, name));
    }

    private static SnapshotContinuationDocument83 BuildMissionDocument(
        SnapshotContinuationDocument83 reference, SnapshotContinuation83 row,
        SnapshotPendingEvent83 wait, CompiledRuleProgram83 program, double clock)
    {
        var document = new SnapshotContinuationDocument83
        {
            ClockSeconds = clock,
            VmClockSeconds = clock,
            ExecutionOwnership = SnapshotContinuationDocument83.CompiledOwnership,
        };
        document.LibraryHashes[program.ProgramKey] = program.ProgramSha256;
        var compiledRow = new SnapshotContinuation83
        {
            Id = row.Id,
            ThreadId = row.ThreadId,
            ProgramKey = program.ProgramKey,
            ProgramSha256 = program.ProgramSha256,
            Label = row.Label,
            ClassName = row.ClassName,
            ThreadState = row.ThreadState,
            ThreadStateLabel = row.ThreadStateLabel,
            FrameDepth = 1,
            FrameIndex = 0,
            // A compiled waiting continuation stores the instruction to execute after
            // the wait (the runtime advances pc before suspending). The reference
            // interpreter pc 112 is inside Wait::WaitTime and maps to the compiled
            // WaitTime instruction at pc 0; the resume instruction is pc 1 (End).
            InstructionPointer = 1,
            HasFrames = true,
            Locals = row.Locals.Where(local => local.Name !=
                    CompiledRuleRuntime83.WaitDescriptorLocalName)
                .Select(CloneLocal).ToList(),
            Frames = new List<SnapshotContinuationFrame83>
            {
                new()
                {
                    Depth = 0,
                    ProgramKey = program.ProgramKey,
                    ProgramSha256 = program.ProgramSha256,
                    FrameIndex = 0,
                    InstructionPointer = 1,
                    Slots = row.Locals.Where(local => local.Name !=
                            CompiledRuleRuntime83.WaitDescriptorLocalName)
                        .Select(CloneLocal).ToList(),
                    ThisHostKey = row.Owner?.HostKey,
                    ThisRouterId = row.Owner?.RouterId,
                },
            },
            ThisHostKey = row.Owner?.HostKey,
            ThisRouterId = row.Owner?.RouterId,
            Owner = CloneOwner(row.Owner),
            Children = row.Children.ToList(),
            ClockSeconds = clock,
            WakeClockSeconds = wait.DueClockSeconds,
            SleepRemainingSeconds = wait.RemainingSeconds,
            ExecutionOwner = SnapshotContinuationDocument83.CompiledOwnership,
            PendingEventIds = { wait.Id },
        };
        document.Continuations.Add(compiledRow);
        document.PendingEvents.Add(new SnapshotPendingEvent83
        {
            Id = wait.Id,
            Kind = SnapshotPendingEvent83.KindWait,
            ContinuationId = compiledRow.Id,
            ThreadId = compiledRow.ThreadId,
            ProgramKey = program.ProgramKey,
            Label = compiledRow.Label,
            CreatedClockSeconds = clock,
            DueClockSeconds = wait.DueClockSeconds,
            RemainingSeconds = wait.RemainingSeconds,
            Sequence = compiledRow.ThreadState,
            TargetHostKey = row.Owner?.HostKey,
            PayloadJson = JsonSerializer.Serialize(new CompiledRuleWaitDescriptor83
            {
                Kind = "time",
                WaitId = wait.Id,
                Sequence = wait.Sequence,
            }),
            Unknown = false,
        });
        document.ThreadCount = 1;
        document.FrameCount = 1;
        document.SleepingThreadCount = 1;
        document.ContentSha256 = SnapshotContinuation83Codec.ContentHash(document);
        return document;
    }

    private static SnapshotContinuationDocument83 CloneWithoutPendingEvents(
        SnapshotContinuationDocument83 source)
    {
        SnapshotContinuationDocument83 clone = CloneDocument(source);
        clone.PendingEvents.Clear();
        foreach (SnapshotContinuation83 row in clone.Continuations) row.PendingEventIds.Clear();
        clone.ContentSha256 = SnapshotContinuation83Codec.ContentHash(clone);
        return clone;
    }

    private static SnapshotContinuationDocument83 MutatePendingDue(
        SnapshotContinuationDocument83 source, double delta)
    {
        SnapshotContinuationDocument83 clone = CloneDocument(source);
        SnapshotPendingEvent83 pending = clone.PendingEvents
            .First(p => p.Kind == SnapshotPendingEvent83.KindWait);
        pending.DueClockSeconds += delta;
        clone.ContentSha256 = SnapshotContinuation83Codec.ContentHash(clone);
        return clone;
    }

    private static SnapshotContinuationDocument83 MutateProgramSha(
        SnapshotContinuationDocument83 source)
    {
        SnapshotContinuationDocument83 clone = CloneDocument(source);
        clone.Continuations[0].ProgramSha256 = new string('0', 64);
        clone.ContentSha256 = SnapshotContinuation83Codec.ContentHash(clone);
        return clone;
    }

    private static SnapshotContinuationDocument83 MutateProgramKey(
        SnapshotContinuationDocument83 source)
    {
        SnapshotContinuationDocument83 clone = CloneDocument(source);
        clone.Continuations[0].ProgramKey = "unmigrated-program";
        clone.ContentSha256 = SnapshotContinuation83Codec.ContentHash(clone);
        return clone;
    }

    private static SnapshotContinuationDocument83 MutateOwnership(
        SnapshotContinuationDocument83 source)
    {
        SnapshotContinuationDocument83 clone = CloneDocument(source);
        clone.ExecutionOwnership = SnapshotContinuationDocument83.ReferenceVmOwnership;
        clone.ContentSha256 = SnapshotContinuation83Codec.ContentHash(clone);
        return clone;
    }

    private static SnapshotContinuationDocument83 MutateClock(
        SnapshotContinuationDocument83 source, double clock)
    {
        SnapshotContinuationDocument83 clone = CloneDocument(source);
        clone.ClockSeconds = clock;
        clone.VmClockSeconds = clock;
        clone.ContentSha256 = SnapshotContinuation83Codec.ContentHash(clone);
        return clone;
    }

    private static SnapshotContinuationDocument83 MutateContentHash(
        SnapshotContinuationDocument83 source)
    {
        SnapshotContinuationDocument83 clone = CloneDocument(source);
        clone.ContentSha256 = new string('f', 64);
        return clone;
    }

    private static SnapshotContinuationDocument83 CloneDocument(
        SnapshotContinuationDocument83 source)
        => JsonSerializer.Deserialize<SnapshotContinuationDocument83>(
            SnapshotContinuation83Codec.SerializeCanonical(source),
            SnapshotContinuation83Codec.CanonicalJson) ??
            throw new InvalidDataException("compiled-document clone failed");

    private static SnapshotContinuationOwner83? CloneOwner(SnapshotContinuationOwner83? owner)
        => owner is null ? null : new SnapshotContinuationOwner83
        {
            HostKey = owner.HostKey,
            RuleIndex = owner.RuleIndex,
            ClassName = owner.ClassName,
            RouterId = owner.RouterId,
            ParentHostKey = owner.ParentHostKey,
        };

    private static SnapshotLocal83 CloneLocal(SnapshotLocal83 source) => new()
    {
        Slot = source.Slot,
        Name = source.Name,
        Kind = source.Kind,
        IntValue = source.IntValue,
        FloatValue = source.FloatValue,
        BoolValue = source.BoolValue,
        StringValue = source.StringValue,
        RefType = source.RefType,
        HostKey = source.HostKey,
        RouterId = source.RouterId,
        OpaqueJson = source.OpaqueJson,
    };

    private static bool LocalSlotsEqual(SnapshotContinuation83 compiled,
        SnapshotContinuation83 reference)
    {
        var left = compiled.Locals.Where(local => local.Name !=
                CompiledRuleRuntime83.WaitDescriptorLocalName)
            .OrderBy(local => local.Slot).ToArray();
        var right = reference.Locals.OrderBy(local => local.Slot).ToArray();
        if (left.Length != right.Length) return false;
        for (int index = 0; index < left.Length; index++)
        {
            SnapshotLocal83 a = left[index];
            SnapshotLocal83 b = right[index];
            if (a.Slot != b.Slot || a.Kind != b.Kind || a.IntValue != b.IntValue ||
                a.FloatValue != b.FloatValue || a.BoolValue != b.BoolValue ||
                a.StringValue != b.StringValue || a.RefType != b.RefType ||
                a.HostKey != b.HostKey || a.RouterId != b.RouterId)
                return false;
        }
        return true;
    }

    private static string Sha256File(string path)
        => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private static string? ResolveFixture()
    {
        string? configured = Environment.GetEnvironmentVariable(CompiledRuleRuntime83.EnvFixture);
        if (!string.IsNullOrWhiteSpace(configured))
            return File.Exists(configured) ? Path.GetFullPath(configured) : configured;
        DirectoryInfo? directory = new(Directory.GetCurrentDirectory());
        for (int depth = 0; directory is not null && depth < 6; depth++, directory = directory.Parent)
        {
            string candidate = Path.Combine(directory.FullName,
                DefaultFixtureRelative.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate)) return candidate;
        }
        string baseCandidate = Path.Combine(AppContext.BaseDirectory,
            DefaultFixtureRelative.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(baseCandidate) ? baseCandidate : null;
    }
}

/// <summary>Headless fixture bootstrap. Runs before <c>Main</c> only when
/// <c>TRAINZLAB_COMPILED_RULES_DIFF</c> names an output directory; the process then
/// exits with the fixture result (0 green, 2 usage/failure, 3 mismatch). With the
/// variable unset this is one environment read and no behaviour change. No
/// Program.cs edit is required (same convention as the M1.1 event diff).</summary>
internal static class CompiledRuleRuntimeBootstrap83
{
    [System.Runtime.CompilerServices.ModuleInitializer]
    internal static void Initialize()
    {
        string? directory = Environment.GetEnvironmentVariable(CompiledRuleRuntime83.EnvDiff);
        if (string.IsNullOrWhiteSpace(directory)) return;
        int code;
        try
        {
            code = CompiledRuleRuntime83Check.Run(directory);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-rules-diff: FAILED " +
                error.GetType().Name + ": " + error.Message);
            code = 2;
        }
        Console.Out.Flush();
        Console.Error.Flush();
        Environment.Exit(code);
    }
}
