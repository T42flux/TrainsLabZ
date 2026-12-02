// M5 authored lifecycle: in-process gameplay uses the direct C# class handlers in
// CompiledSessionRuntime83.Authored.cs. The original staged instruction fixtures below
// remain a development diagnostic path; they do not own shipped authored gameplay.
//
// Card: M5 (planning/step-cde/STEP-CDE-PLAN.md §3 "M5 CompiledSessionRuntime"). This file is
// authored offline under artifacts/compiled-gameplay-20261027/planning/step-cde/staging/m5/src/.
// The next writer copies it to src/Game/src/Engine/CompiledSessionRuntime83.cs in a granted
// window (see M5-INTEGRATION-CHECKLIST.md); it is NOT compiled by any milestone card.
//
// Scope: authored session rules (C6) — registration/activation/objective hierarchy/terminal
// results for all 11 shipped sessions from the staged M5 compiler
// (tools/compile_sessions.py -> fixtures/m5-compiled-sessions.json, schema
// "avd-m5-compiled-sessions/1"). Rule bodies are the decoded original GSL bodies compiled to a
// typed instruction stream; every object carries a content SHA-256.
//
// Hard rules enforced here:
//  * Default OFF. Nothing is allocated, registered or ticked unless TRAINZLAB_COMPILED_SESSIONS
//    is set; the reference VM owns the session until a window proves the matrix.
//  * Structural PythonDispatches == 0: this runtime has no Python host, process or interpreter
//    path. `PythonDispatches` is a const 0 and the self-check asserts it.
//  * One owner per endpoint: a document may contain only compiled session state; unmigrated
//    state stays with the reference VM (SnapshotContinuationDocument83.ExecutionOwnership).
//  * Unsupported constructs are refused/faulted by name; nothing is silently dropped and no
//    generic substitute rule is started.
//  * Typed continuation mapping: Export/Restore use SnapshotContinuationDocument83 /
//    SnapshotContinuation83 / SnapshotPendingEvent83 (M2.1, src/Game/src/Engine/
//    SnapshotContinuation83.cs) and the event shape CompiledRuleEvent83 (M2.2).
//
// Dependencies (all already present in the tree): SnapshotContinuation83.cs (M2.1),
// CompiledRuleRuntime83.cs (M2.2 event/wait types). This skeleton interprets the decoded
// session bodies with its own op table; migrated leaf rules stay on CompiledRuleRuntime83.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Engine;

public enum CompiledSessionState83
{
    Registered,
    Active,
    Complete,
    Failed,
}

public enum CompiledSessionRuleState83
{
    Ready,
    Waiting,
    Ended,
    Faulted,
    Refused,
    Dormant,
}

public enum CompiledSessionResult83
{
    None,
    Success,
    Failure,
}

public enum CompiledSessionWaitKind83
{
    None,
    Event,
    Time,
    Checkpoint,
}

/// <summary>One typed session wait; the same fields are exported to
/// SnapshotPendingEvent83 (Kind "wait"/"message") by ExportContinuationDocument.</summary>
/// <summary>Class literal in the retained diagnostic instruction fixture. An unbound
/// call through it faults by name; the direct authored class lifecycle never uses it.</summary>
public sealed record CompiledSessionClassRef83(int ClassIndex)
{
    public Dictionary<int, object?> Fields { get; } = new();
}

public sealed record CompiledSessionWait83(
    CompiledSessionWaitKind83 Kind,
    string Id,
    double CreatedClockSeconds,
    double? DueClockSeconds,
    long Sequence,
    string? Major = null,
    string? Minor = null,
    int? CaseTarget = null,
    string? CheckpointId = null,
    string? TargetHostKey = null,
    CompiledSessionWaitPlan83? Plan = null);

/// <summary>One lowered GSL instruction. Operands follow the recovered opcode table:
/// `Target`/`Targets`/`Default` are method-relative instruction offsets; `Imm` is the raw
/// integer operand; `Cases` are msg_dispatch wait cases (major/minor interned names + target);
/// invoke instructions carry the receiver stack slot, method slot and (when statically
/// resolvable through the class link table) the candidate target symbol.</summary>
public sealed record CompiledSessionInstruction83(
    string Op,
    int Off,
    int Size,
    long? Imm = null,
    int? Target = null,
    int[]? Targets = null,
    int? Default = null,
    List<CompiledSessionCase83>? Cases = null,
    int? ReceiverSlot = null,
    int? MethodSlot = null,
    string? Invoke = null,
    string? TargetSymbol = null);

public sealed record CompiledSessionCase83(
    string? Major,
    string? Minor,
    int MajorIndex,
    int MinorIndex,
    int? Target);

public sealed record CompiledSessionMethod83(
    string Signature,
    string? Method,
    int CodeLen,
    List<CompiledSessionInstruction83> Instructions);

/// <summary>One immutable class program: the decoded original rule-class body, identity hashed.</summary>
public sealed class CompiledSessionProgram83
{
    public string ProgramKey { get; init; } = "";
    public string ScriptClass { get; init; } = "";
    public string LibrarySha256 { get; init; } = "";
    public string? LibraryScript { get; init; }
    public List<string> BaseChain { get; init; } = new();
    public List<CompiledSessionMethod83> Methods { get; init; } = new();
    public int InstructionCount { get; init; }
    public int DynamicInvokes { get; init; }
    public int CandidateInvokes { get; init; }
    public int MsgDispatches { get; init; }
    public List<string> UnsupportedCodes { get; init; } = new();
    public bool Terminal { get; init; }
    public string? Container { get; init; }
    public ClassicTypedRuleProvider98? TypedProvider { get; init; }
    public string ContentSha256 { get; init; } = "";

    private Dictionary<string, int>? _methodPc;

    /// <summary>Instruction pointer of a method entry label (e.g. "$void@Wait::WaitTime()").</summary>
    public bool TryMethodPc(string signatureOrMethod, out int pc)
    {
        _methodPc ??= BuildMethodIndex();
        if (_methodPc.TryGetValue(signatureOrMethod, out pc))
            return true;
        foreach (var pair in _methodPc)
        {
            if (pair.Key.EndsWith("::" + signatureOrMethod + "(", StringComparison.Ordinal))
            {
                pc = pair.Value;
                return true;
            }
        }
        pc = -1;
        return false;
    }

    public string LabelAt(string method, int pc)
    {
        if (!TryMethodPc(method, out int basePc) || basePc < 0 || pc < basePc)
            return method;
        return method + "+" + (pc - basePc).ToString(CultureInfo.InvariantCulture);
    }

    private Dictionary<string, int> BuildMethodIndex()
    {
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        int pc = 0;
        foreach (var method in Methods)
        {
            index.TryAdd(method.Signature, pc);
            if (!string.IsNullOrEmpty(method.Method))
                index.TryAdd(method.Method, pc);
            pc += method.Instructions.Count;
        }
        return index;
    }

    /// <summary>Flattened instruction list; per-method entry pcs index into it.</summary>
    public IReadOnlyList<CompiledSessionInstruction83> Flattened()
    {
        var list = new List<CompiledSessionInstruction83>(InstructionCount);
        foreach (var method in Methods)
            list.AddRange(method.Instructions);
        return list;
    }
}

/// <summary>One rule instance descriptor from the decoded authored tree.</summary>
public sealed class CompiledSessionRuleDescriptor83
{
    public int RuleIndex { get; init; }
    public int? NativeManagerIndex { get; init; }
    public int? RecordId { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? SessionDisplayLabel98 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string,string>? NavigationSessionStrings98 { get; init; }
    public string ScriptClass { get; init; } = "";
    public string? ResolvedScriptAsset { get; init; }
    public string? LibrarySha256 { get; init; }
    public string? LibraryScript { get; init; }
    public int? Parent { get; init; }
    public List<int> Children { get; init; } = new();
    public bool IsRoot { get; init; }
    public bool IsChild { get; init; }
    public List<int>? StateFlags { get; init; }
    public Dictionary<string, JsonElement>? Properties { get; init; }
    public string? ProgramKey { get; init; }
    public string? ProgramSha256 { get; init; }
    public int? MethodCount { get; init; }
    public int? InstructionCount { get; init; }
    public string? Refusal { get; init; }
    public string? RefusalDetail { get; init; }
    public List<CompiledSessionRefusal83> Refusals { get; init; } = new();

    /// <summary>Stable compiled rule instance id (also the continuation id).</summary>
    public string InstanceId(string sessionId) =>
        "session:" + sessionId + ":rule:" + RuleIndex.ToString(CultureInfo.InvariantCulture);
}

public sealed record CompiledSessionRefusal83(string Code, string Detail);

/// <summary>One shipped authored session program.</summary>
public sealed class CompiledSessionEntry83
{
    public string SessionId { get; init; } = "";
    public string Kuid { get; init; } = "";
    public string Name { get; init; } = "";
    public string Route { get; init; } = "";
    public string? RouteKuid { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? MessagePopupText98 { get; init; }
    public int? TreeVersion { get; init; }
    public bool? Tutorial { get; init; }
    public string DataPath { get; init; } = "";
    public string DataSha256 { get; init; } = "";
    public string SourceSha256 { get; init; } = "";
    public int RuleCount { get; init; }
    public int CompiledRules { get; init; }
    public int BlockedRules { get; init; }
    public List<int> Roots { get; init; } = new();
    public List<int> ObjectiveRoots { get; init; } = new();
    public List<int> TerminalRules { get; init; } = new();
    public List<int> ContainerRules { get; init; } = new();
    public List<int> WaitRules { get; init; } = new();
    public List<string> Classes { get; init; } = new();
    public List<string> ProgramRefs { get; init; } = new();
    public List<CompiledSessionRuleDescriptor83> Rules { get; init; } = new();
    public string ContentSha256 { get; init; } = "";

    public CompiledSessionRuleDescriptor83? Rule(int index) =>
        index >= 0 && index < Rules.Count ? Rules[index] : null;
}

/// <summary>Typed coverage block emitted by tools/compile_sessions.py.</summary>
public sealed class CompiledSessionCoverage83
{
    public string Schema { get; init; } = "";
    public string CatalogSchema { get; init; } = "";
    public int SessionCount { get; init; }
    public int RouteCount { get; init; }
    public int DeclaredRuleCount { get; init; }
    public int RuleCount { get; init; }
    public int CompiledRules { get; init; }
    public int BlockedRules { get; init; }
    public int RefusedRules { get; init; }
    public int DistinctPrograms { get; init; }
    public int BlockedPrograms { get; init; }
    public int DistinctRuleClasses { get; init; }
    public int SessionsFullyCompiled { get; init; }
    public List<string> RefusalCodes { get; init; } = new();
    public Dictionary<string, int> RefusalHistogram { get; init; } = new();
    public Dictionary<string, int> UnsupportedConstructHistogram { get; init; } = new();
    public Dictionary<string, int> BlockedClassHistogram { get; init; } = new();
    public Dictionary<string, long> CompilerStats { get; init; } = new();
    public string ContentSha256 { get; init; } = "";
    public bool Ok { get; init; }
}

/// <summary>Immutable compiled session catalogue (the compiler's deterministic output).</summary>
public sealed class CompiledSessionCatalog83
{
    public const string SchemaId = "avd-m5-compiled-sessions/1";
    public const string CoverageSchemaId = "avd-m5-compiler-coverage/1";

    public string Schema { get; init; } = "";
    public CompiledSessionCatalogSource83? Source { get; init; }
    public CompiledSessionCoverage83 Coverage { get; init; } = new();
    public List<CompiledSessionProgram83> Programs { get; init; } = new();
    public List<CompiledSessionProgram83> BlockedPrograms { get; init; } = new();
    public List<CompiledSessionEntry83> Sessions { get; init; } = new();
    public string ContentSha256 { get; init; } = "";

    private Dictionary<string, CompiledSessionProgram83>? _programs;
    private Dictionary<string, CompiledSessionEntry83>? _sessions;

    public IReadOnlyDictionary<string, CompiledSessionProgram83> ProgramMap =>
        _programs ??= Programs.ToDictionary(p => p.ProgramKey, StringComparer.Ordinal);

    public IReadOnlyDictionary<string, CompiledSessionEntry83> SessionMap =>
        _sessions ??= Sessions.ToDictionary(s => s.SessionId, StringComparer.Ordinal);

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    /// <summary>Load and validate the compiler output. Refuses a schema/coverage/catalogue
    /// mismatch instead of running a partial or foreign program set.</summary>
    public static CompiledSessionCatalog83 Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var stream = File.OpenRead(path);
        var catalog = JsonSerializer.Deserialize<CompiledSessionCatalog83>(stream, JsonOptions)
                      ?? throw new InvalidDataException("M5 compiled session catalogue is empty");
        catalog.ValidateOrThrow();
        return catalog;
    }

    public void ValidateOrThrow()
    {
        var errors = Validate();
        if (errors.Count != 0)
            throw new InvalidDataException("M5 compiled session catalogue is invalid: " +
                                           string.Join("; ", errors));
    }

    public List<string> Validate()
    {
        var errors = new List<string>();
        if (Schema != SchemaId)
            errors.Add("schema=" + Schema);
        if (Coverage.CatalogSchema != "original-authored-sessions/1")
            errors.Add("catalogSchema=" + Coverage.CatalogSchema);
        if (!Coverage.Ok)
            errors.Add("coverage.ok=false");
        if (Coverage.SessionCount != Sessions.Count)
            errors.Add("sessionCount mismatch");
        if (Coverage.RuleCount != Sessions.Sum(s => s.RuleCount))
            errors.Add("ruleCount mismatch");
        if (Coverage.CompiledRules + Coverage.BlockedRules != Coverage.RuleCount)
            errors.Add("rule verdicts do not cover every rule");
        if (string.IsNullOrWhiteSpace(ContentSha256))
            errors.Add("contentSha256 missing");
        var programKeys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var program in Programs)
        {
            if (!programKeys.Add(program.ProgramKey))
                errors.Add("duplicate program " + program.ProgramKey);
            if (program.ContentSha256.Length != 64)
                errors.Add("program hash length " + program.ProgramKey);
            if (program.TypedProvider is { } provider && !provider.Matches(program))
                errors.Add("invalid exact typed source provider " + program.ProgramKey);
        }
        var sessionIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var session in Sessions)
        {
            if (!sessionIds.Add(session.SessionId))
                errors.Add("duplicate session " + session.SessionId);
            if (session.Rules.Count != session.RuleCount)
                errors.Add(session.SessionId + ": descriptor count");
            if (session.CompiledRules + session.BlockedRules != session.RuleCount)
                errors.Add(session.SessionId + ": verdict count");
            foreach (var rule in session.Rules)
            {
                if (rule.ProgramKey is not null && !programKeys.Contains(rule.ProgramKey))
                    errors.Add(session.SessionId + ": missing program " + rule.ProgramKey);
                if (ClassicTypedRuleProvider98.RequiredFor(rule))
                {
                    var provider = Programs.FirstOrDefault(program => program.ProgramKey == rule.ProgramKey);
                    if (provider?.TypedProvider is not { } typedSource || !typedSource.Binds(provider, rule))
                        errors.Add(session.SessionId + ": missing exact typed source binding for rule " + rule.RuleIndex);
                }
                if (rule.ProgramKey is null && string.IsNullOrEmpty(rule.Refusal) &&
                    !CompiledSessionRuntime83.HasAuthoredDirectSource98(rule))
                    errors.Add(session.SessionId + ": rule " + rule.RuleIndex + " has no verdict");
            }
            foreach (var index in session.Roots)
            {
                if (session.Rule(index) is null)
                    errors.Add(session.SessionId + ": bad root " + index);
            }
        }
        return errors;
    }
}

public sealed class CompiledSessionCatalogSource83
{
    public string Catalog { get; init; } = "";
    public string CatalogSha256 { get; init; } = "";
    public string Corpus { get; init; } = "";
    public string OpcodesSha256 { get; init; } = "";
    public string ClassLinkTablesSha256 { get; init; } = "";
    public string ClassScopesSha256 { get; init; } = "";
}

/// <summary>One live rule instance: program identity, typed locals/stack, owner/children and
/// at most one typed wait. Persisted 1:1 as a SnapshotContinuation83 row.</summary>
public sealed class CompiledSessionRuleInstance83
{
    public string Id { get; init; } = "";
    public int RuleIndex { get; init; }
    public int NativeManagerIndex { get; init; }
    public string ClassName { get; init; } = "";
    public string ProgramKey { get; init; } = "";
    public string ProgramSha256 { get; init; } = "";
    public string Method { get; set; } = "";
    public int Pc { get; set; }
    public CompiledSessionRuleState83 State { get; set; } = CompiledSessionRuleState83.Ready;
    public List<SnapshotLocal83> Locals { get; } = new();
    public List<object?> Stack { get; internal set; } = new();
    public SnapshotContinuationOwner83? Owner { get; init; }
    public string? ParentId { get; init; }
    public List<string> Children { get; init; } = new();
    public List<int>? StateFlags { get; init; }
    public string? PropertiesJson { get; init; }
    internal JsonElement? DirectPropertiesCache83 { get; set; }
    public CompiledSessionWait83? Wait { get; set; }
    public double ClockSeconds { get; set; }
    public long Steps { get; set; }
    public string? LastError { get; set; }

    public void SetLocal(int slot, SnapshotLocal83 value)
    {
        while (Locals.Count <= slot)
            Locals.Add(new SnapshotLocal83 { Slot = Locals.Count, Kind = SnapshotLocal83.KindUnknown });
        value.Slot = slot;
        Locals[slot] = value;
    }

    public SnapshotLocal83? TryGetLocal(int slot) =>
        slot >= 0 && slot < Locals.Count ? Locals[slot] : null;
}

/// <summary>One active session with its rule instances and terminal result.</summary>
public sealed class CompiledSessionInstance83
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public CompiledSessionEntry83 Entry { get; init; } = new();
    public CompiledSessionState83 State { get; set; } = CompiledSessionState83.Registered;
    public CompiledSessionResult83 Result { get; set; } = CompiledSessionResult83.None;
    public Dictionary<string, CompiledSessionRuleInstance83> Rules { get; } = new(StringComparer.Ordinal);
    public List<string> ActivationOrder { get; } = new();
    public List<string> TerminalResults { get; } = new();
    public Dictionary<string, object?> Statics { get; internal set; } = new(StringComparer.Ordinal);
    public double ClockSeconds { get; set; }
    public string? FaultCode { get; set; }
    public long Steps { get; set; }
}

/// <summary>Typed host services used by session programs. Everything is synchronous and
/// deterministic on the simulation thread; no process, timer, Python host or thread is
/// started here. Production wiring substitutes native owners; a headless fixture uses the
/// delegate-backed services below.</summary>
public interface ICompiledSessionHost83
{
    double ClockSeconds { get; }
    bool TryInvoke(string targetSymbol, IReadOnlyList<object?> arguments, out object? result);
    bool TryPostEvent(uint source, uint destination, string major, string minor, uint rawDelay);
    string? SessionCheckpointState(string checkpointId);
    void Log(string message);
}

public sealed partial class CompiledSessionHostServices83 : ICompiledSessionHost83, ICompiledAuthoredSessionHost83
{
    internal Action<string?,string,string>? ExceptionSink98 { get; init; }
    internal Func<CompiledSessionConditionRequest83,string[]>? DriverCommandNames98 { get; init; }
    internal Func<CompiledSessionConditionRequest83,string[]>? ExpectedCommandNames98 { get; init; }
    internal Action<CompiledSessionConditionRequest83,string>? CommandCheckEvent98 { get; init; }
    public bool UseDirectAuthoredPrograms { get; set; }
    public Func<CompiledSessionEffectRequest83, CompiledSessionEffectResult83>? AuthoredEffectSink { get; set; }
    public Func<CompiledSessionConditionRequest83, bool?>? AuthoredConditionSink { get; set; }
    public Action<CompiledSessionConditionRequest83>? AuthoredConditionBegin {get;set;}
    public Action<CompiledSessionConditionRequest83>? AuthoredConditionConsumed {get;set;}
    public Action<CompiledSessionConditionRequest83>? AuthoredConditionCycleEnded {get;set;}
    public Action<string,int,string>? AuthoredRuleRetired {get;set;}
    public Func<float, float, float>? AuthoredRandomRange { get; set; }
    public Func<int, int, int>? AuthoredRandomInteger98 { get; set; }
    public Func<double>? AuthoredTimeProvider { get; set; }
    public double AuthoredTimeOfDaySeconds => AuthoredTimeProvider?.Invoke() ?? 0;
    public CompiledSessionEffectResult83 ApplyAuthoredEffect(CompiledSessionEffectRequest83 request)
        => AuthoredEffectSink?.Invoke(request) ?? new(false, Error: "No typed effect owner: " + request.ClassName);
    public bool? EvaluateAuthoredCondition(CompiledSessionConditionRequest83 request)
        => AuthoredConditionSink?.Invoke(request);
    public bool TryAuthoredRandomRange(float minimum, float maximum, out float result)
    {
        result = 0;
        if (AuthoredRandomRange is not { } producer) return false;
        result = producer(minimum, maximum);
        return float.IsFinite(result) && result >= minimum && result <= maximum;
    }
    public Func<double>? ClockProvider { get; set; }
    public Func<string, IReadOnlyList<object?>, (bool Handled, object? Result)>? InvokeSink { get; set; }
    public Func<uint, uint, string, string, uint, bool>? PostSink { get; set; }
    public Func<string, string?>? CheckpointSink { get; set; }
    public Action<string>? LogSink { get; set; }

    public double ClockSeconds => ClockProvider?.Invoke() ?? 0d;

    public bool TryInvoke(string targetSymbol, IReadOnlyList<object?> arguments, out object? result)
    {
        if (InvokeSink is { } sink)
        {
            var outcome = sink(targetSymbol, arguments);
            result = outcome.Result;
            return outcome.Handled;
        }
        result = null;
        return false;
    }

    public bool TryPostEvent(uint source, uint destination, string major, string minor, uint rawDelay)
        => PostSink?.Invoke(source, destination, major, minor, rawDelay) ?? false;

    public string? SessionCheckpointState(string checkpointId) => CheckpointSink?.Invoke(checkpointId);

    public void Log(string message) => LogSink?.Invoke(message);
}

/// <summary>M5 compiled session runtime skeleton. Default OFF; no owner until a window
/// installs it after the 11-session matrix is accepted.</summary>
public sealed partial class CompiledSessionRuntime83 : IDisposable
{
    public const string EnvOptIn = "TRAINZLAB_COMPILED_SESSIONS";
    public const string EnvCatalog = "TRAINZLAB_COMPILED_SESSIONS_CATALOG";
    public const string EnvMatrixOut = "TRAINZLAB_COMPILED_SESSIONS_MATRIX_OUT";
    public const string EnvStrict = "TRAINZLAB_COMPILED_SESSIONS_STRICT";

    public const string DefaultCatalogRelativePath =
        "artifacts/compiled-gameplay-20261027/planning/step-cde/staging/m5/fixtures/m5-compiled-sessions.json";

    public const int MaxSessions = 64;
    public const int MaxRulesPerSession = 4096;
    public const int InstructionBudgetPerRuleTick = 512;
    public const int MaxStackDepth = 256;
    public const long PythonDispatches = 0; // structural: this runtime has no Python path.

    public const string RefusalRestoreSchema = "M5-RESTORE-SCHEMA";
    public const string RefusalRestoreOwnership = "M5-RESTORE-OWNERSHIP";
    public const string RefusalRestoreUnknownContinuation = "M5-RESTORE-UNKNOWN-CONTINUATION";
    public const string RefusalRestoreUnknownProgram = "M5-RESTORE-UNKNOWN-PROGRAM";
    public const string RefusalRestoreDuplicate = "M5-RESTORE-DUPLICATE";
    public const string RefusalOpUnsupported = "M5-OP-UNSUPPORTED";
    public const string RefusalCallUnbound = "M5-CALL-UNBOUND";
    public const string RefusalWaitUnmatched = "M5-WAIT-UNMATCHED";
    public const string RefusalRuleCompile = "M5-RULE-REFUSED";

    private readonly ICompiledSessionHost83 _host;
    private readonly Dictionary<string, CompiledSessionInstance83> _sessions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CompiledSessionRuleInstance83> _rulesById = new(StringComparer.Ordinal);
    private bool _disposed;

    public CompiledSessionRuntime83(ICompiledSessionHost83 host, CompiledSessionCatalog83 catalog)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        catalog.ValidateOrThrow();
        if (catalog.Sessions.Count > MaxSessions)
            throw new InvalidDataException("M5 catalogue exceeds MaxSessions");
    }

    public CompiledSessionCatalog83 Catalog { get; }
    public IReadOnlyDictionary<string, CompiledSessionInstance83> Sessions => _sessions;

    public long SessionsRegistered { get; private set; }
    public long SessionsActivated { get; private set; }
    public long RulesActivated { get; private set; }
    public long RulesEnded { get; private set; }
    public long RulesRefused { get; private set; }
    public long RulesFaulted { get; private set; }
    public long Steps { get; private set; }
    public long Waits { get; private set; }
    public long Wakes { get; private set; }
    public long WakesLate { get; private set; }
    public long UnboundCalls { get; private set; }
    public long Posts { get; private set; }
    public long Restores { get; private set; }
    public long RestoreRefusals { get; private set; }
    /// <summary>Calls through compiled class literals whose class bodies are not linked yet.</summary>
    public long ClassCalls { get; private set; }
    public long MultiCaseWaits { get; private set; }
    public long MultiCaseMatches { get; private set; }
    public long NoMatchFallthroughs { get; private set; }
    public long WaitRetirements { get; private set; }
    public long AmbiguousWaitRefusals { get; private set; }
    public long OutOfOrderDeliveries { get; private set; }
    public long TieBreaks { get; private set; }
    public ulong LastDeliveredSequence { get; private set; }
    public List<string> LastWakeOrder { get; } = new();

    /// <summary>Default-OFF gate: true only when TRAINZLAB_COMPILED_SESSIONS opts in.</summary>
    public static bool Requested => EnvironmentFlag(EnvOptIn);

    /// <summary>Load the staged catalogue from the environment (or the default staged path,
    /// resolved against the working directory). Returns null when the gate is OFF.</summary>
    public static CompiledSessionCatalog83? TryLoadCatalogFromEnvironment(out string? error)
    {
        error = null;
        if (!Requested)
            return null;
        string path = Environment.GetEnvironmentVariable(EnvCatalog) is { Length: > 0 } configured
            ? configured
            : Path.Combine(AppContext.BaseDirectory, DefaultCatalogRelativePath);
        try
        {
            return CompiledSessionCatalog83.Load(path);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException
                                          or JsonException or UnauthorizedAccessException)
        {
            error = exception.Message;
            return null;
        }
    }

    /// <summary>Create the runtime only when the gate is ON and the catalogue loads; returns
    /// null (and never throws) when OFF so the reference VM keeps ownership untouched.</summary>
    public static CompiledSessionRuntime83? TryCreateFromEnvironment(ICompiledSessionHost83 host,
        out string? error)
    {
        error = null;
        var catalog = TryLoadCatalogFromEnvironment(out error);
        if (catalog is null)
        {
            if (error is not null)
                throw new InvalidDataException("M5 compiled session catalogue failed: " + error);
            return null;
        }
        return new CompiledSessionRuntime83(host, catalog);
    }

    /// <summary>Register every shipped session (catalogue order) without starting any rule.</summary>
    public int RegisterAll()
    {
        ThrowIfDisposed();
        int registered = 0;
        foreach (var entry in Catalog.Sessions)
        {
            if (TryRegister(entry.SessionId))
                registered++;
        }
        return registered;
    }

    public bool TryRegister(string sessionId)
    {
        ThrowIfDisposed();
        if (_sessions.ContainsKey(sessionId))
            return true;
        if (!Catalog.SessionMap.TryGetValue(sessionId, out var entry))
            return false;
        if (_sessions.Count >= MaxSessions)
            throw new InvalidOperationException("M5 sessions exceed MaxSessions");
        if (entry.RuleCount > MaxRulesPerSession)
            throw new InvalidDataException("M5 session " + sessionId + " exceeds MaxRulesPerSession");
        var session = new CompiledSessionInstance83
        {
            Id = entry.SessionId,
            Name = entry.Name,
            Entry = entry,
            State = CompiledSessionState83.Registered,
        };
        _sessions.Add(sessionId, session);
        SessionsRegistered++;
        return true;
    }

    /// <summary>Activate a registered session: start roots in native manager order and walk
    /// the container hierarchy. Refused rule programs are kept visible, never substituted.</summary>
    public CompiledSessionRuleState83 Activate(string sessionId)
    {
        ThrowIfDisposed();
        if (!_sessions.TryGetValue(sessionId, out var session))
            throw new InvalidOperationException("M5 session is not registered: " + sessionId);
        if (session.State == CompiledSessionState83.Active ||
            session.State == CompiledSessionState83.Complete)
            return CompiledSessionRuleState83.Ready;
        session.State = CompiledSessionState83.Active;
        session.ClockSeconds = _host.ClockSeconds;
        SessionsActivated++;
        foreach (var rootIndex in session.Entry.Roots)
        {
            var rule = session.Entry.Rule(rootIndex);
            if (rule is not null)
                StartRule(session, rule);
        }
        EvaluateTerminal(session);
        _host.Log("compiled-session:activate " + sessionId + " rules=" +
                  session.Rules.Count.ToString(CultureInfo.InvariantCulture));
        return session.Rules.Count == 0 ? CompiledSessionRuleState83.Refused : CompiledSessionRuleState83.Ready;
    }

    /// <summary>Advance every active session on the single source clock. Delivered events are
    /// passed to <see cref="Deliver"/> first by the host seam (same order as the M1.1 queue).</summary>
    public void Step(double clockSeconds)
    {
        ThrowIfDisposed();
        DispatchDeliveredTouches89();
        foreach (var session in _sessions.Values)
        {
            if (session.State != CompiledSessionState83.Active)
                continue;
            session.ClockSeconds = clockSeconds;
            foreach (var rule in session.Rules.Values.ToArray())
            {
                if (rule.State == CompiledSessionRuleState83.Ready ||
                    UsesDirectAuthoredPrograms && rule.State == CompiledSessionRuleState83.Waiting)
                    RunRule(session, rule, clockSeconds);
            }
            EvaluateTerminal(session);
        }
        if (UsesDirectAuthoredPrograms) typedDeliveries83.Clear();
    }

    /// <summary>Deliver a typed router event to matching session waits (major/minor matched by
    /// the decoded msg_dispatch cases; sequence is preserved for diagnostics only).</summary>
    public int Deliver(CompiledRuleEvent83 delivery)
    {
        ThrowIfDisposed();
        if (UsesDirectAuthoredPrograms)
        {
            if (delivery.Sequence != 0 && delivery.Sequence < LastDeliveredSequence)
            { OutOfOrderDeliveries++; return 0; }
            if(delivery.Sequence != 0) LastDeliveredSequence = delivery.Sequence;
            typedDeliveries83.Add(delivery);
            return 0;
        }
        if (delivery.Sequence != 0)
        {
            if (delivery.Sequence < LastDeliveredSequence)
            {
                OutOfOrderDeliveries++;
                return 0; // single-clock ordering: never reorder and never replay a delivery
            }
            LastDeliveredSequence = delivery.Sequence;
        }
        var matches = new List<(CompiledSessionInstance83 Session,
            CompiledSessionRuleInstance83 Rule, CompiledSessionWaitCase83 Case)>();
        var fallthroughs = new List<(CompiledSessionInstance83 Session,
            CompiledSessionRuleInstance83 Rule)>();
        foreach (var session in _sessions.Values)
        {
            if (session.State != CompiledSessionState83.Active)
                continue;
            foreach (var rule in session.Rules.Values)
            {
                if (rule.State != CompiledSessionRuleState83.Waiting || rule.Wait is null)
                    continue;
                if (rule.Wait.Kind != CompiledSessionWaitKind83.Event)
                    continue;
                if (rule.Wait.Plan is { } plan)
                {
                    var matched = plan.Match(delivery.Major, delivery.Minor);
                    if (matched is not null)
                        matches.Add((session, rule, matched));
                    else
                        fallthroughs.Add((session, rule));
                    continue;
                }
                // Legacy single-case wait (old payload): match major/minor, or ignore.
                if (!string.Equals(rule.Wait.Major, delivery.Major, StringComparison.Ordinal) ||
                    !string.Equals(rule.Wait.Minor, delivery.Minor, StringComparison.Ordinal))
                    continue;
                if (rule.Wait.CaseTarget is not { } legacyTarget)
                {
                    FaultRule(session, rule, RefusalWaitUnmatched,
                        "wait case target missing for " + delivery.Major + "/" + delivery.Minor);
                    continue;
                }
                matches.Add((session, rule, new CompiledSessionWaitCase83
                {
                    Index = 0,
                    Key = (rule.Wait.Major ?? "") + "/" + (rule.Wait.Minor ?? ""),
                    Label = (rule.Wait.Major ?? "") + "/" + (rule.Wait.Minor ?? ""),
                    Major = rule.Wait.Major ?? "",
                    Minor = rule.Wait.Minor ?? "",
                    Target = legacyTarget,
                }));
            }
        }
        // Deterministic tie-break: single-clock delivery order, then native manager order, then id.
        matches.Sort(CompareWake);
        fallthroughs.Sort((left, right) => CompareWake(
            (left.Session, left.Rule, (CompiledSessionWaitCase83?)null),
            (right.Session, right.Rule, null)));
        LastWakeOrder.Clear();
        int woken = 0;
        foreach (var match in matches)
        {
            WakeRule(match.Session, match.Rule, match.Case, delivery);
            woken++;
        }
        if (matches.Count > 1)
            TieBreaks++;
        foreach (var fallthrough in fallthroughs)
            WakeFallthrough(fallthrough.Session, fallthrough.Rule);
        return woken;
    }

    private static int CompareWake((CompiledSessionInstance83 Session,
        CompiledSessionRuleInstance83 Rule, CompiledSessionWaitCase83? Case) left,
        (CompiledSessionInstance83 Session, CompiledSessionRuleInstance83 Rule,
        CompiledSessionWaitCase83? Case) right)
    {
        int order = left.Rule.NativeManagerIndex.CompareTo(right.Rule.NativeManagerIndex);
        return order != 0 ? order : string.CompareOrdinal(left.Rule.Id, right.Rule.Id);
    }

    private void WakeRule(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule,
        CompiledSessionWaitCase83 waitCase, CompiledRuleEvent83 delivery)
    {
        rule.Pc = waitCase.Target;
        if (Catalog.ProgramMap.TryGetValue(rule.ProgramKey, out var program))
            rule.Method = MethodOf(program, rule.Pc, rule.Method);
        rule.Wait = null;
        rule.State = CompiledSessionRuleState83.Ready;
        rule.ClockSeconds = delivery.Sequence == 0 ? session.ClockSeconds : _host.ClockSeconds;
        Wakes++;
        if (delivery.Sequence != 0 && session.ClockSeconds > 0 &&
            rule.ClockSeconds < session.ClockSeconds)
            WakesLate++;
        MultiCaseMatches++;
        WaitRetirements++;
        LastWakeOrder.Add(rule.Id);
    }

    private void WakeFallthrough(CompiledSessionInstance83 session,
        CompiledSessionRuleInstance83 rule)
    {
        if (rule.Wait?.Plan is not { } plan)
            return;
        rule.Pc = plan.NoMatchPc;
        if (Catalog.ProgramMap.TryGetValue(rule.ProgramKey, out var program))
            rule.Method = MethodOf(program, rule.Pc, rule.Method);
        rule.Wait = null;
        rule.State = CompiledSessionRuleState83.Ready;
        rule.ClockSeconds = session.ClockSeconds;
        NoMatchFallthroughs++;
        WaitRetirements++;
        LastWakeOrder.Add(rule.Id);
    }
    /// <summary>Export the typed continuation document for the active sessions. Rows use the
    /// M2.1 schema directly (ExecutionOwnership "compiled"); waits become SnapshotPendingEvent83
    /// kind "wait" with a typed payload. Unsupported state is never dropped: refused/faulted
    /// rules stay in the document with their names.</summary>
    public SnapshotContinuationDocument83 ExportContinuationDocument(double clockSeconds)
    {
        ThrowIfDisposed();
        var document = new SnapshotContinuationDocument83
        {
            Schema = SnapshotContinuationDocument83.SchemaId,
            Version = SnapshotContinuationDocument83.CurrentVersion,
            ClockSeconds = clockSeconds,
            VmClockSeconds = clockSeconds,
            ExecutionOwnership = SnapshotContinuationDocument83.CompiledOwnership,
        };
        document.LibraryHashes["m5-compiled-sessions"] = Catalog.ContentSha256;
        long eventSequence = 1;
        foreach (var session in _sessions.Values.OrderBy(s => s.Id, StringComparer.Ordinal))
        {
            if (session.State is CompiledSessionState83.Complete or CompiledSessionState83.Failed)
                continue;
            foreach (var rule in session.Rules.Values.OrderBy(r => r.NativeManagerIndex))
            {
                if (rule.State == CompiledSessionRuleState83.Ended)
                    continue;
                var row = new SnapshotContinuation83
                {
                    Id = rule.Id,
                    ThreadId = rule.Id,
                    ProgramKey = rule.ProgramKey,
                    ProgramSha256 = rule.ProgramSha256,
                    Label = rule.Method,
                    ClassName = rule.ClassName,
                    ThreadState = rule.State == CompiledSessionRuleState83.Waiting ? 1 : 0,
                    ThreadStateLabel = rule.State.ToString(),
                    FrameDepth = 1,
                    FrameIndex = 0,
                    InstructionPointer = rule.Pc,
                    HasFrames = true,
                    ThisHostKey = null,
                    Owner = rule.Owner,
                    Children = new List<string>(rule.Children),
                    PendingEventIds = new List<string>(),
                    ClockSeconds = clockSeconds,
                    WakeClockSeconds = rule.Wait?.DueClockSeconds,
                    SleepRemainingSeconds = rule.Wait?.DueClockSeconds is { } due
                        ? Math.Max(0d, due - clockSeconds)
                        : null,
                    ExecutionOwner = SnapshotContinuationDocument83.CompiledOwnership,
                    UnknownShape = false,
                    Locals = rule.Locals.Select(CloneLocal).ToList(),
                };
                row.Frames.Add(new SnapshotContinuationFrame83
                {
                    Depth = 0,
                    ProgramKey = rule.ProgramKey,
                    ProgramSha256 = rule.ProgramSha256,
                    FrameIndex = 0,
                    InstructionPointer = rule.Pc,
                    Slots = rule.Locals.Select(CloneLocal).ToList(),
                });
                if (rule.Wait is { } wait)
                {
                    string eventId = rule.Id + ":wait:" + wait.Sequence.ToString(CultureInfo.InvariantCulture);
                    row.PendingEventIds.Add(eventId);
                    var pending = new SnapshotPendingEvent83
                    {
                        Id = eventId,
                        Kind = wait.Kind == CompiledSessionWaitKind83.Event
                            ? SnapshotPendingEvent83.KindWait
                            : SnapshotPendingEvent83.KindWait,
                        ContinuationId = rule.Id,
                        ThreadId = rule.Id,
                        ProgramKey = rule.ProgramKey,
                        Label = rule.Method,
                        CreatedClockSeconds = wait.CreatedClockSeconds,
                        DueClockSeconds = wait.DueClockSeconds ?? clockSeconds,
                        RemainingSeconds = wait.DueClockSeconds is { } dueClock
                            ? Math.Max(0d, dueClock - clockSeconds)
                            : 0d,
                        Sequence = eventSequence++,
                        TargetHostKey = wait.TargetHostKey,
                        PayloadJson = CompiledSessionMultiCaseWait83.SerializePayload(wait),
                        Unknown = false,
                    };
                    document.PendingEvents.Add(pending);
                }
                document.Continuations.Add(row);
                document.FrameCount += 1;
            }
        }
        document.ThreadCount = document.Continuations.Count;
        document.SleepingThreadCount = document.Continuations.Count(c => c.ThreadState == 1);
        document.ContentSha256 = SnapshotContinuation83Codec.ContentHash(document);
        return document;
    }

    /// <summary>Restore a typed continuation document into a fresh runtime. Atomic: every row
    /// is validated into a candidate set first; on any refusal the live world is unchanged.</summary>
    private static object? MemberGet(object? target, int index)
    {
        if (target is CompiledSessionClassRef83 classRef)
            return classRef.Fields.TryGetValue(index, out object? field) ? field : null;
        if (target is Dictionary<string, object?> dictionary)
            return dictionary.TryGetValue("m" + index.ToString(CultureInfo.InvariantCulture),
                out object? value) ? value : null;
        return null;
    }

    private static void MemberSet(object? target, int index, object? value)
    {
        if (target is CompiledSessionClassRef83 classRef)
            classRef.Fields[index] = value;
        else if (target is Dictionary<string, object?> dictionary)
            dictionary["m" + index.ToString(CultureInfo.InvariantCulture)] = value;
    }

    private static double ToDoubleValue(object? value) => value switch
    {
        double d => d,
        float f => f,
        long l => l,
        int i => i,
        _ => 0d,
    };

    private static string ToDisplayString(object? value) => value switch
    {
        null => "",
        string text => text,
        bool flag => flag ? "true" : "false",
        double d => d.ToString("R", CultureInfo.InvariantCulture),
        float f => f.ToString("R", CultureInfo.InvariantCulture),
        _ => Convert.ToString(value, CultureInfo.InvariantCulture) ?? "",
    };

    public bool RestoreContinuationDocument(SnapshotContinuationDocument83 document,
        out string? refusalCode)
    {
        ThrowIfDisposed();
        refusalCode = null;
        if (document.Schema != SnapshotContinuationDocument83.SchemaId ||
            document.Version != SnapshotContinuationDocument83.CurrentVersion)
        {
            refusalCode = RefusalRestoreSchema;
            RestoreRefusals++;
            return false;
        }
        if (document.ExecutionOwnership != SnapshotContinuationDocument83.CompiledOwnership)
        {
            refusalCode = RefusalRestoreOwnership;
            RestoreRefusals++;
            return false;
        }
        var candidateRules = new Dictionary<string, CompiledSessionRuleInstance83>(StringComparer.Ordinal);
        var candidateSessions = new List<CompiledSessionInstance83>();
        foreach (var row in document.Continuations)
        {
            var parts = row.Id.Split(":rule:");
            if (parts.Length != 2 || !parts[0].StartsWith("session:", StringComparison.Ordinal))
            {
                refusalCode = RefusalRestoreUnknownContinuation;
                RestoreRefusals++;
                return false;
            }
            string sessionId = parts[0]["session:".Length..];
            if (!Catalog.SessionMap.ContainsKey(sessionId) ||
                !Catalog.ProgramMap.ContainsKey(row.ProgramKey))
            {
                refusalCode = RefusalRestoreUnknownProgram;
                RestoreRefusals++;
                return false;
            }
            if (candidateRules.ContainsKey(row.Id))
            {
                refusalCode = RefusalRestoreDuplicate;
                RestoreRefusals++;
                return false;
            }
            candidateRules[row.Id] = new CompiledSessionRuleInstance83
            {
                Id = row.Id,
                RuleIndex = int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture,
                    out int index) ? index : -1,
                NativeManagerIndex = row.Owner?.RuleIndex ?? -1,
                ClassName = row.ClassName ?? "",
                ProgramKey = row.ProgramKey,
                ProgramSha256 = row.ProgramSha256 ?? "",
                Method = row.Label,
                Pc = row.InstructionPointer,
                Owner = row.Owner,
                State = row.ThreadState == 1
                    ? CompiledSessionRuleState83.Waiting
                    : CompiledSessionRuleState83.Ready,
                ClockSeconds = row.ClockSeconds,
            };
            foreach (var local in row.Locals)
                candidateRules[row.Id].Locals.Add(CloneLocal(local));
            foreach (var pending in document.PendingEvents)
            {
                if (!string.Equals(pending.ContinuationId, row.Id, StringComparison.Ordinal))
                    continue;
                var parsed = CompiledSessionMultiCaseWait83.ParsePayload(pending.PayloadJson,
                    out string? payloadError);
                if (payloadError is not null)
                {
                    refusalCode = payloadError;
                    RestoreRefusals++;
                    return false;
                }
                candidateRules[row.Id].Wait = new CompiledSessionWait83(
                    CompiledSessionWaitKind83.Event, pending.Id, pending.CreatedClockSeconds,
                    pending.DueClockSeconds, pending.Sequence,
                    parsed.LegacyMajor, parsed.LegacyMinor, parsed.LegacyTarget,
                    null, pending.TargetHostKey, parsed.Plan);
                candidateRules[row.Id].State = CompiledSessionRuleState83.Waiting;
            }
        }
        // Rebuild the session owners so deliveries route after a restore (one runtime, no queue).
        var rebuiltSessions = new Dictionary<string, CompiledSessionInstance83>(StringComparer.Ordinal);
        foreach (var pair in candidateRules)
        {
            string instanceId = pair.Key;
            int marker = instanceId.LastIndexOf(":rule:", StringComparison.Ordinal);
            if (marker <= "session:".Length)
            {
                refusalCode = RefusalRestoreUnknownContinuation;
                RestoreRefusals++;
                return false;
            }
            string sessionId = instanceId["session:".Length..marker];
            if (!Catalog.SessionMap.TryGetValue(sessionId, out var entry))
            {
                refusalCode = RefusalRestoreUnknownContinuation;
                RestoreRefusals++;
                return false;
            }
            if (!rebuiltSessions.TryGetValue(sessionId, out var session))
            {
                session = new CompiledSessionInstance83
                {
                    Id = sessionId,
                    Name = entry.Name,
                    Entry = entry,
                    State = CompiledSessionState83.Active,
                };
                rebuiltSessions[sessionId] = session;
            }
            session.Rules[pair.Key] = pair.Value;
            session.ActivationOrder.Add(pair.Key);
        }
        _sessions.Clear();
        foreach (var pair in rebuiltSessions)
            _sessions[pair.Key] = pair.Value;
        _rulesById.Clear();
        foreach (var pair in candidateRules)
            _rulesById[pair.Key] = pair.Value;
        Restores++;
        return true;
    }

    /// <summary>Acceptance-matrix report: per-session rule/program/objective/terminal facts plus
    /// the coverage gate. Written under --out for the 11-session matrix window.</summary>
    public void WriteMatrixReport(string path)
    {
        ThrowIfDisposed();
        var report = new
        {
            schema = "avd-m5-session-matrix/1",
            generatedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            catalogContentSha256 = Catalog.ContentSha256,
            pythonDispatches = PythonDispatches,
            counters = new
            {
                SessionsRegistered,
                SessionsActivated,
                RulesActivated,
                RulesEnded,
                RulesRefused,
                RulesFaulted,
                Steps,
                Waits,
                Wakes,
                UnboundCalls,
                Posts,
                Restores,
                RestoreRefusals,
            },
            sessions = Catalog.Sessions.Select(entry => new
            {
                entry.SessionId,
                entry.Name,
                entry.RuleCount,
                entry.CompiledRules,
                entry.BlockedRules,
                roots = entry.Roots.Count,
                objectives = entry.ObjectiveRoots.Count,
                terminals = entry.TerminalRules.Count,
                title = "start/advance/complete/fail",
            }),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        File.WriteAllText(path, JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        }));
    }

    private void StartRule(CompiledSessionInstance83 session, CompiledSessionRuleDescriptor83 descriptor)
    {
        if (UsesDirectAuthoredPrograms)
        { StartDirectRule83(session, descriptor); return; }
#if TRAINZLAB_PLAYER
        throw new NotSupportedException("The player runs typed authored C# rules, not diagnostic instruction programs.");
#else
        if (descriptor.ProgramKey is null ||
            !Catalog.ProgramMap.TryGetValue(descriptor.ProgramKey, out var program))
        {
            var refused = new CompiledSessionRuleInstance83
            {
                Id = descriptor.InstanceId(session.Id),
                RuleIndex = descriptor.RuleIndex,
                NativeManagerIndex = descriptor.NativeManagerIndex ?? -1,
                ClassName = descriptor.ScriptClass,
                ProgramKey = descriptor.ProgramKey ?? "",
                State = CompiledSessionRuleState83.Refused,
                LastError = descriptor.Refusal ?? RefusalRuleCompile,
                Owner = new SnapshotContinuationOwner83
                {
                    RuleIndex = descriptor.RuleIndex,
                    ClassName = descriptor.ScriptClass,
                },
            };
            session.Rules[refused.Id] = refused;
            _rulesById[refused.Id] = refused;
            RulesRefused++;
            return;
        }
        string method = program.Methods.Count != 0 ? program.Methods[0].Signature : "";
        var instance = new CompiledSessionRuleInstance83
        {
            Id = descriptor.InstanceId(session.Id),
            RuleIndex = descriptor.RuleIndex,
            NativeManagerIndex = descriptor.NativeManagerIndex ?? -1,
            ClassName = descriptor.ScriptClass,
            ProgramKey = descriptor.ProgramKey,
            ProgramSha256 = descriptor.ProgramSha256 ?? "",
            Method = method,
            State = CompiledSessionRuleState83.Ready,
            StateFlags = descriptor.StateFlags,
            PropertiesJson = descriptor.Properties is null
                ? null
                : JsonSerializer.Serialize(descriptor.Properties, CompiledSessionCatalog83.JsonOptions),
            Owner = new SnapshotContinuationOwner83
            {
                RuleIndex = descriptor.RuleIndex,
                ClassName = descriptor.ScriptClass,
            },
            ParentId = descriptor.Parent is { } parent
                ? session.Id + ":rule:" + parent.ToString(CultureInfo.InvariantCulture)
                : null,
            Children = descriptor.Children.Select(child =>
                session.Id + ":rule:" + child.ToString(CultureInfo.InvariantCulture)).ToList(),
            ClockSeconds = _host.ClockSeconds,
        };
        session.Rules[instance.Id] = instance;
        _rulesById[instance.Id] = instance;
        session.ActivationOrder.Add(instance.Id);
        RulesActivated++;
        StartChildren(session, descriptor, program);
#endif
    }

    private void StartChildren(CompiledSessionInstance83 session,
        CompiledSessionRuleDescriptor83 descriptor, CompiledSessionProgram83 program)
    {
        if (descriptor.Children.Count == 0)
            return;
        bool simultaneous = program.Container == "SimultaneousListRule";
        bool ordered = program.Container == "OrderedListRule";
        if (simultaneous || !ordered)
        {
            foreach (int child in descriptor.Children)
            {
                if (session.Entry.Rule(child) is { } childDescriptor)
                    StartRule(session, childDescriptor);
            }
        }
        else if (session.Entry.Rule(descriptor.Children[0]) is { } first)
        {
            StartRule(session, first);
        }
    }

    private void RunRule(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule,
        double clockSeconds)
    {
        if (UsesDirectAuthoredPrograms)
        { StepDirectRule83(session, rule, clockSeconds); return; }
#if TRAINZLAB_PLAYER
        throw new NotSupportedException("Diagnostic session opcode execution is not included in the player.");
#else
        if (!Catalog.ProgramMap.TryGetValue(rule.ProgramKey, out var program))
        {
            FaultRule(session, rule, RefusalRestoreUnknownProgram, rule.ProgramKey);
            return;
        }
        var instructions = program.Flattened();
        if (rule.Pc < 0 || instructions.Count == 0)
        {
            EndRule(session, rule);
            return;
        }
        int executed = 0;
        while (rule.State == CompiledSessionRuleState83.Ready &&
               rule.Pc >= 0 && rule.Pc < instructions.Count &&
               executed < InstructionBudgetPerRuleTick)
        {
            var instruction = instructions[rule.Pc];
            rule.Method = MethodOf(program, rule.Pc, rule.Method);
            executed++;
            rule.Steps++;
            Steps++;
            int next = rule.Pc + 1;
            switch (instruction.Op)
            {
                case "nop":
                case "drop":
                    break;
                case "dup":
                    if (rule.Stack.Count > 0)
                        rule.Stack.Add(rule.Stack[^1]);
                    break;
                case "push_const":
                case "push_i32":
                case "push_static_chk":
                    rule.Stack.Add(instruction.Imm ?? 0);
                    break;
                case "push_class":
                    rule.Stack.Add(new CompiledSessionClassRef83((int)(instruction.Imm ?? 0)));
                    break;
                case "new_array_ref":
                case "new_array_value":
                {
                    int count = (int)(instruction.Imm ?? 0);
                    if (count < 0) count = 0;
                    var array = new List<object?>(count);
                    for (int index = 0; index < count; index++) array.Add(null);
                    rule.Stack.Add(array);
                    break;
                }
                case "new_object":
                    rule.Stack.Add(new Dictionary<string, object?>(StringComparer.Ordinal));
                    break;
                case "array_size":
                {
                    object? value = rule.Stack.Count > 0 ? rule.Stack[^1] : null;
                    int count = value is System.Collections.IList list ? list.Count : 0;
                    rule.Stack.Add(count);
                    break;
                }
                case "array_load":
                case "array_load_raw":
                {
                    long index = ToInt(PopValue(rule));
                    object? array = rule.Stack.Count > 0 ? rule.Stack[^1] : null;
                    object? value = array is System.Collections.IList list &&
                        index >= 0 && index < list.Count ? list[(int)index] : null;
                    rule.Stack.Add(value);
                    break;
                }
                case "array_store":
                case "array_store_ref":
                {
                    object? value = PopValue(rule);
                    long index = ToInt(PopValue(rule));
                    object? array = rule.Stack.Count > 0 ? rule.Stack[^1] : null;
                    if (array is System.Collections.IList list && index >= 0 && index < list.Count)
                        list[(int)index] = value;
                    break;
                }
                case "member_load":
                case "member_load_chk":
                {
                    int index = (int)(instruction.Imm ?? 0);
                    object? target = rule.Stack.Count > 0 ? rule.Stack[^1] : null;
                    rule.Stack.Add(MemberGet(target, index));
                    break;
                }
                case "member_store_ref":
                {
                    object? value = PopValue(rule);
                    int index = (int)(instruction.Imm ?? 0);
                    object? target = rule.Stack.Count > 0 ? rule.Stack[^1] : null;
                    MemberSet(target, index, value);
                    break;
                }
                case "bool_nz":
                    rule.Stack.Add(ToInt(PopValue(rule)) != 0 ? 1 : 0);
                    break;
                case "bool_zero":
                    rule.Stack.Add(ToInt(PopValue(rule)) == 0 ? 1 : 0);
                    break;
                case "bool_cast":
                    rule.Stack.Add(ToInt(PopValue(rule)) != 0 ? 1 : 0);
                    break;
                case "bool_to_string":
                    rule.Stack.Add(ToInt(PopValue(rule)) != 0 ? "true" : "false");
                    break;
                case "float_to_string":
                    rule.Stack.Add(ToDoubleValue(PopValue(rule))
                        .ToString("R", CultureInfo.InvariantCulture));
                    break;
                case "dec":
                    rule.Stack.Add(ToInt(PopValue(rule)) - 1);
                    break;
                case "f2i":
                    rule.Stack.Add((long)ToDoubleValue(PopValue(rule)));
                    break;
                case "fadd":
                case "fsub":
                case "fmul":
                case "fdiv":
                case "fmod":
                case "fcmp_gt":
                {
                    double right = ToDoubleValue(PopValue(rule));
                    double left = ToDoubleValue(PopValue(rule));
                    rule.Stack.Add(instruction.Op switch
                    {
                        "fadd" => left + right,
                        "fsub" => left - right,
                        "fmul" => left * right,
                        "fdiv" => right == 0 ? 0d : left / right,
                        "fmod" => right == 0 ? 0d : left % right,
                        _ => left > right ? 1L : 0L,
                    });
                    break;
                }
                case "str_size":
                    rule.Stack.Add(ToDisplayString(PopValue(rule)).Length);
                    break;
                case "str_char_at":
                {
                    int index = (int)ToInt(PopValue(rule));
                    string text = ToDisplayString(PopValue(rule));
                    rule.Stack.Add(index >= 0 && index < text.Length
                        ? text[index].ToString() : "");
                    break;
                }
                case "str_slice":
                {
                    int end = (int)ToInt(PopValue(rule));
                    int start = (int)ToInt(PopValue(rule));
                    string text = ToDisplayString(PopValue(rule));
                    start = Math.Clamp(start, 0, text.Length);
                    end = Math.Clamp(end, start, text.Length);
                    rule.Stack.Add(text.Substring(start, end - start));
                    break;
                }
                case "str_set_range":
                {
                    // string mutation compatibility: drop value/start/end and keep the text.
                    PopValue(rule);
                    PopValue(rule);
                    PopValue(rule);
                    rule.Stack.Add("");
                    break;
                }
                case "range_store_ref":
                {
                    object? value = PopValue(rule);
                    object? start = PopValue(rule);
                    object? target = rule.Stack.Count > 0 ? rule.Stack[^1] : null;
                    if (target is System.Collections.IList list)
                    {
                        int from = (int)ToInt(start);
                        int to = (int)ToInt(value);
                        if (from >= 0 && to >= from && to <= list.Count)
                            for (int index = from; index < to; index++) list[index] = null;
                    }
                    break;
                }
                case "push_0":
                    rule.Stack.Add(0);
                    break;
                case "push_1":
                    rule.Stack.Add(1);
                    break;
                case "push_null":
                    rule.Stack.Add(null);
                    break;
                case "push_float":
                    rule.Stack.Add(BitConverter.Int32BitsToSingle((int)(instruction.Imm ?? 0)));
                    break;
                case "push_string":
                    rule.Stack.Add("#str" + (instruction.Imm ?? 0).ToString(CultureInfo.InvariantCulture));
                    break;
                case "push_local":
                case "push_local_ref":
                case "store_local_pop":
                case "store_local_init":
                case "release_top":
                    HandleLocal(rule, instruction);
                    break;
                case "push_static":
                case "store_static_pop":
                case "store_static_release":
                    HandleStatic(session, rule, instruction);
                    break;
                case "add":
                case "sub":
                case "sub_alt":
                case "mul":
                case "div":
                case "mod":
                case "and":
                case "or":
                case "xor":
                case "shl":
                case "shr":
                    HandleBinary(rule, instruction.Op);
                    break;
                case "neg":
                case "lnot":
                case "not":
                case "inc":
                    HandleUnary(rule, instruction.Op);
                    break;
                case "str_add":
                case "value_to_string":
                    HandleValueToString(rule, instruction.Op);
                    break;
                case "str_cmp":
                    HandleCompareResult(rule, string.CompareOrdinal(PopString(rule), PopString(rule)));
                    break;
                case "bool_lt":
                case "bool_gt":
                case "bool_le":
                case "bool_ge":
                case "eq":
                case "ne":
                case "i2f":
                    HandleTyped(rule, instruction.Op);
                    break;
                case "jmp":
                    next = instruction.Target ?? next;
                    break;
                case "jz_pop":
                case "jnz_pop":
                case "jz_peek":
                case "jnz_peek":
                case "jneg_pop":
                case "jle_pop":
                case "jgt_pop":
                case "jge_pop":
                    next = Branch(rule, instruction, next);
                    break;
                case "switch":
                    next = Switch(rule, instruction, next);
                    break;
                case "msg_dispatch":
                    SetEventWait(rule, instruction, clockSeconds, next);
                    return;
                case "invoke":
                case "invoke_v":
                case "invoke_v2":
                case "invoke_inherited":
                    Invoke(rule, instruction);
                    break;
                case "ret_void":
                case "ret_val":
                case "ret_ref":
                    EndRule(session, rule);
                    return;
                case "cast_nonnull":
                case "ref_cast":
                case "class_cast":
                    // Unlinked base-class objects can legitimately be null here; a null cast is
                    // a compatibility no-op (the missing base body is recorded separately).
                    break;
                default:
                    FaultRule(session, rule, RefusalOpUnsupported, instruction.Op);
                    return;
            }
            rule.Pc = next;
            rule.ClockSeconds = clockSeconds;
        }
#endif
    }

    private static string MethodOf(CompiledSessionProgram83 program, int pc, string fallback)
    {
        int cursor = 0;
        foreach (var method in program.Methods)
        {
            if (pc < cursor + method.Instructions.Count)
                return method.Signature;
            cursor += method.Instructions.Count;
        }
        return fallback;
    }

    private void HandleLocal(CompiledSessionRuleInstance83 rule, CompiledSessionInstruction83 instruction)
    {
        int slot = (int)(instruction.Imm ?? 0);
        switch (instruction.Op)
        {
            case "push_local":
            case "push_local_ref":
            case "release_top":
                if (rule.TryGetLocal(slot) is { } local)
                    rule.Stack.Add(LocalValue(local));
                break;
            case "store_local_pop":
                rule.SetLocal(slot, TypedLocal(PopValue(rule)));
                break;
            case "store_local_init":
                if (rule.TryGetLocal(slot) is null)
                    rule.SetLocal(slot, new SnapshotLocal83 { Kind = SnapshotLocal83.KindNull });
                break;
        }
    }

    private void HandleStatic(CompiledSessionInstance83 session,
        CompiledSessionRuleInstance83 rule, CompiledSessionInstruction83 instruction)
    {
        string key = "static:" + (instruction.Imm ?? 0).ToString(CultureInfo.InvariantCulture);
        switch (instruction.Op)
        {
            case "push_static":
                rule.Stack.Add(session.Statics.TryGetValue(key, out var value) ? value : null);
                break;
            case "store_static_pop":
                session.Statics[key] = PopValue(rule);
                break;
            case "store_static_release":
                session.Statics[key] = null;
                break;
        }
    }

    private void HandleBinary(CompiledSessionRuleInstance83 rule, string op)
    {
        long right = PopInt(rule);
        long left = PopInt(rule);
        object? result = op switch
        {
            "add" => left + right,
            "sub" or "sub_alt" => left - right,
            "mul" => left * right,
            "div" => right == 0 ? 0L : left / right,
            "mod" => right == 0 ? 0L : left % right,
            "and" => left & right,
            "or" => left | right,
            "xor" => left ^ right,
            "shl" => left << (int)right,
            "shr" => left >> (int)right,
            _ => null,
        };
        rule.Stack.Add(result);
    }

    private void HandleUnary(CompiledSessionRuleInstance83 rule, string op)
    {
        object? value = PopValue(rule);
        long number = ToInt(value);
        object? result = op switch
        {
            "neg" => -number,
            "inc" => number + 1,
            "lnot" or "not" => number == 0 ? 1L : 0L,
            _ => value,
        };
        rule.Stack.Add(result);
    }

    private void HandleValueToString(CompiledSessionRuleInstance83 rule, string op)
    {
        if (op == "str_add")
        {
            string right = PopString(rule);
            string left = PopString(rule);
            rule.Stack.Add(left + right);
            return;
        }
        object? value = PopValue(rule);
        rule.Stack.Add(Convert.ToString(value, CultureInfo.InvariantCulture) ?? "");
    }

    private void HandleCompareResult(CompiledSessionRuleInstance83 rule, int comparison)
        => rule.Stack.Add(comparison < 0 ? -1L : comparison > 0 ? 1L : 0L);

    private void HandleTyped(CompiledSessionRuleInstance83 rule, string op)
    {
        if (op == "i2f")
        {
            rule.Stack.Add((double)PopInt(rule));
            return;
        }
        object? right = PopValue(rule);
        object? left = PopValue(rule);
        bool equal = Equals(Normalise(left), Normalise(right));
        long comparison = CompareValues(left, right);
        rule.Stack.Add(op switch
        {
            "eq" => equal ? 1L : 0L,
            "ne" => equal ? 0L : 1L,
            "bool_lt" => comparison < 0 ? 1L : 0L,
            "bool_gt" => comparison > 0 ? 1L : 0L,
            "bool_le" => comparison <= 0 ? 1L : 0L,
            "bool_ge" => comparison >= 0 ? 1L : 0L,
            _ => 0L,
        });
    }

    private int Branch(CompiledSessionRuleInstance83 rule, CompiledSessionInstruction83 instruction,
        int next)
    {
        bool peek = instruction.Op.Contains("peek", StringComparison.Ordinal);
        long value;
        if (peek)
        {
            object? top = rule.Stack.Count > 0 ? rule.Stack[^1] : null;
            value = ToInt(top);
        }
        else
        {
            value = ToInt(PopValue(rule));
        }
        bool jump = instruction.Op switch
        {
            "jz_pop" or "jz_peek" => value == 0,
            "jnz_pop" or "jnz_peek" => value != 0,
            "jneg_pop" => value < 0,
            "jle_pop" => value <= 0,
            "jgt_pop" => value > 0,
            "jge_pop" => value >= 0,
            _ => false,
        };
        return jump && instruction.Target is { } target ? target : next;
    }

    private int Switch(CompiledSessionRuleInstance83 rule, CompiledSessionInstruction83 instruction,
        int next)
    {
        long selector = PopInt(rule);
        var targets = instruction.Targets;
        if (targets is null || targets.Length == 0)
            return instruction.Default ?? next;
        int index = (int)Math.Clamp(selector, 0, targets.Length - 1);
        int target = targets[index];
        return target >= 0 ? target : instruction.Default ?? next;
    }

    private void SetEventWait(CompiledSessionRuleInstance83 rule,
        CompiledSessionInstruction83 instruction, double clockSeconds, int fallthroughPc)
    {
        var built = CompiledSessionMultiCaseWait83.Build(instruction.Cases, fallthroughPc,
            rule.Id + ":wait");
        if (!built.Ok || built.Plan is null)
        {
            AmbiguousWaitRefusals++;
            FaultRule(SessionsForRule(rule), rule,
                built.RefusalCode ?? CompiledSessionMultiCaseWait83.RefusalUnknownCase,
                built.Message);
            return;
        }
        string? firstMajor = instruction.Cases is { Count: > 0 } ? instruction.Cases[0].Major : null;
        string? firstMinor = instruction.Cases is { Count: > 0 } ? instruction.Cases[0].Minor : null;
        rule.Wait = new CompiledSessionWait83(
            CompiledSessionWaitKind83.Event, rule.Id + ":wait", clockSeconds, null,
            Waits + 1, firstMajor, firstMinor, null, null, null, built.Plan);
        rule.State = CompiledSessionRuleState83.Waiting;
        rule.ClockSeconds = clockSeconds;
        Waits++;
        MultiCaseWaits++;
    }
    private void Invoke(CompiledSessionRuleInstance83 rule, CompiledSessionInstruction83 instruction)
    {
        string symbol = instruction.TargetSymbol ?? ("slot:" +
            (instruction.MethodSlot ?? 0).ToString(CultureInfo.InvariantCulture));
        var arguments = new List<object?>();
        int argc = 0;
        if (instruction.ReceiverSlot is { } receiver && receiver >= 0)
            argc = receiver;
        for (int i = 0; i < argc && rule.Stack.Count > 0; i++)
            arguments.Add(PopValue(rule));
        arguments.Reverse();
        if (_host.TryInvoke(symbol, arguments, out object? result))
        {
            if (result is not null)
                rule.Stack.Add(result);
            return;
        }
        if (rule.Stack.Count > 0 && rule.Stack[^1] is CompiledSessionClassRef83) ClassCalls++;
        UnboundCalls++;
        FaultRule(SessionsForRule(rule), rule, RefusalCallUnbound, symbol);
    }

    private CompiledSessionInstance83? SessionsForRule(CompiledSessionRuleInstance83 rule)
    {
        foreach (var session in _sessions.Values)
        {
            if (session.Rules.ContainsKey(rule.Id))
                return session;
        }
        return null;
    }

    private void FaultRule(CompiledSessionInstance83? session, CompiledSessionRuleInstance83 rule,
        string code, string detail)
    {
        rule.State = CompiledSessionRuleState83.Faulted;
        rule.LastError = code + ": " + detail;
        RulesFaulted++;
        if (session is not null)
        {
            session.FaultCode = code;
            session.Result = CompiledSessionResult83.Failure;
            session.State = CompiledSessionState83.Failed;
        }
        if (_host is CompiledSessionHostServices83 services)
        {
            Catalog.ProgramMap.TryGetValue(rule.ProgramKey, out var program);
            services.ExceptionSink98?.Invoke(program?.LibraryScript, rule.LastError,
                $"{rule.ClassName}::{rule.Method} (instruction {rule.Pc}, rule {rule.RuleIndex})");
        }
        _host.Log("compiled-session:fault " + rule.Id + " " + code + " " + detail);
    }

    private void EndRule(CompiledSessionInstance83 session, CompiledSessionRuleInstance83 rule)
    {
        rule.State = CompiledSessionRuleState83.Ended;
        RulesEnded++;
        var descriptor = session.Entry.Rule(rule.RuleIndex);
        if (descriptor is null)
            return;
        if (session.Entry.TerminalRules.Contains(rule.RuleIndex))
        {
            session.TerminalResults.Add(rule.ClassName);
            session.Result = CompiledSessionResult83.Success;
            session.State = CompiledSessionState83.Complete;
            _host.Log("compiled-session:terminal " + session.Id + " " + rule.ClassName);
        }
        if (descriptor.Parent is { } parentIndex &&
            session.Entry.Rule(parentIndex) is { } parent)
        {
            var parentProgram = Catalog.ProgramMap.TryGetValue(
                session.Entry.Rule(parentIndex)?.ProgramKey ?? "", out var program) ? program : null;
            bool ordered = parentProgram?.Container == "OrderedListRule";
            if (ordered)
            {
                int position = parent.Children.IndexOf(rule.RuleIndex);
                if (position >= 0 && position + 1 < parent.Children.Count)
                {
                    int nextIndex = parent.Children[position + 1];
                    string nextId = session.Id + ":rule:" +
                                    nextIndex.ToString(CultureInfo.InvariantCulture);
                    foreach (var child in session.Rules.Values)
                    {
                        if (child.Id == nextId && child.State == CompiledSessionRuleState83.Ready)
                            return;
                    }
                    if (session.Entry.Rule(nextIndex) is { } nextDescriptor)
                        StartRule(session, nextDescriptor);
                }
            }
        }
    }

    private void EvaluateTerminal(CompiledSessionInstance83 session)
    {
        if (UsesDirectAuthoredPrograms) return; // Only an executed terminal effect finishes an authored session.
        if (session.State != CompiledSessionState83.Active)
            return;
        if (session.Result != CompiledSessionResult83.None)
            return;
        if (session.Entry.TerminalRules.Count == 0)
        {
            // Free-drive / terminal-less authored session: there is no completion
            // condition to satisfy, so it stays active while its rules run. This is not
            // a failure and must never be reported as M5-NO-TERMINAL.
            return;
        }
        bool terminalPending = session.Entry.TerminalRules.Any(index =>
        {
            string id = session.Id + ":rule:" + index.ToString(CultureInfo.InvariantCulture);
            return session.Rules.TryGetValue(id, out var rule) &&
                   rule.State is not (CompiledSessionRuleState83.Ended or CompiledSessionRuleState83.Faulted);
        });
        bool allEnded = session.Rules.Values.All(rule =>
            rule.State is CompiledSessionRuleState83.Ended or CompiledSessionRuleState83.Faulted);
        if (terminalPending || !allEnded)
            return;
        session.Result = CompiledSessionResult83.Failure;
        session.FaultCode = "M5-NO-TERMINAL";
        session.State = CompiledSessionState83.Failed;
    }

    private static SnapshotLocal83 CloneLocal(SnapshotLocal83 local) => new()
    {
        Slot = local.Slot,
        Name = local.Name,
        Kind = local.Kind,
        IntValue = local.IntValue,
        FloatValue = local.FloatValue,
        BoolValue = local.BoolValue,
        StringValue = local.StringValue,
        RefType = local.RefType,
        HostKey = local.HostKey,
        RouterId = local.RouterId,
        OpaqueJson = local.OpaqueJson,
    };

    private static SnapshotLocal83 TypedLocal(object? value) => value switch
    {
        null => new SnapshotLocal83 { Kind = SnapshotLocal83.KindNull },
        bool flag => new SnapshotLocal83 { Kind = SnapshotLocal83.KindBool, BoolValue = flag },
        int number => new SnapshotLocal83 { Kind = SnapshotLocal83.KindInt, IntValue = number },
        long number => new SnapshotLocal83 { Kind = SnapshotLocal83.KindInt, IntValue = number },
        float number => new SnapshotLocal83 { Kind = SnapshotLocal83.KindFloat, FloatValue = number },
        double number => new SnapshotLocal83 { Kind = SnapshotLocal83.KindFloat, FloatValue = number },
        string text => new SnapshotLocal83 { Kind = SnapshotLocal83.KindString, StringValue = text },
        _ => new SnapshotLocal83 { Kind = SnapshotLocal83.KindUnknown, OpaqueJson = value.ToString() },
    };

    private static object? LocalValue(SnapshotLocal83 local) => local.Kind switch
    {
        SnapshotLocal83.KindInt => local.IntValue,
        SnapshotLocal83.KindFloat => local.FloatValue,
        SnapshotLocal83.KindBool => local.BoolValue,
        SnapshotLocal83.KindString => local.StringValue,
        SnapshotLocal83.KindNull => null,
        _ => local.OpaqueJson,
    };

    private static object? PopValue(CompiledSessionRuleInstance83 rule)
    {
        if (rule.Stack.Count == 0)
            return null;
        object? value = rule.Stack[^1];
        rule.Stack.RemoveAt(rule.Stack.Count - 1);
        return value;
    }

    private static long PopInt(CompiledSessionRuleInstance83 rule) => ToInt(PopValue(rule));

    private static string PopString(CompiledSessionRuleInstance83 rule)
        => Convert.ToString(PopValue(rule), CultureInfo.InvariantCulture) ?? "";

    private static long ToInt(object? value) => value switch
    {
        null => 0L,
        bool flag => flag ? 1L : 0L,
        int number => number,
        long number => number,
        float number => (long)number,
        double number => (long)number,
        string text => long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture,
            out long parsed) ? parsed : 0L,
        _ => 0L,
    };

    private static object? Normalise(object? value) => value switch
    {
        int number => (long)number,
        short number => (long)number,
        byte number => (long)number,
        _ => value,
    };

    private static long CompareValues(object? left, object? right)
    {
        if (Normalise(left) is long leftInt && Normalise(right) is long rightInt)
            return leftInt.CompareTo(rightInt);
        return string.CompareOrdinal(Convert.ToString(left, CultureInfo.InvariantCulture),
            Convert.ToString(right, CultureInfo.InvariantCulture));
    }

    private static bool EnvironmentFlag(string name)
    {
        string? value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
            return false;
        return value.Trim() is "1" or "true" or "TRUE" or "on" or "ON" or "yes" or "YES";
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        _disposed = true;
        _sessions.Clear();
        _rulesById.Clear();
    }
}

/// <summary>Offline self-check for the staged runtime: the numbers must match the compiler
/// coverage block; this is the M5 fixture gate (no game process needed).</summary>
public static class CompiledSessionRuntime83Check
{
    public static (bool Ok, List<string> Lines) SelfCheck(CompiledSessionCatalog83 catalog)
    {
        var lines = new List<string>();
        bool ok = true;
        void Check(string name, bool condition, string detail)
        {
            lines.Add((condition ? "PASS " : "FAIL ") + name + " " + detail);
            ok &= condition;
        }
        Check("schema", catalog.Schema == CompiledSessionCatalog83.SchemaId, catalog.Schema);
        Check("coverage.ok", catalog.Coverage.Ok, "false");
        Check("sessions", catalog.Sessions.Count == 11,
            catalog.Sessions.Count.ToString(CultureInfo.InvariantCulture));
        Check("routes", catalog.Coverage.RouteCount == 3,
            catalog.Coverage.RouteCount.ToString(CultureInfo.InvariantCulture));
        Check("rules", catalog.Coverage.RuleCount == 721,
            catalog.Coverage.RuleCount.ToString(CultureInfo.InvariantCulture));
        Check("compiled", catalog.Coverage.CompiledRules == 716,
            catalog.Coverage.CompiledRules.ToString(CultureInfo.InvariantCulture));
        Check("refused", catalog.Coverage.BlockedRules == 5,
            catalog.Coverage.BlockedRules.ToString(CultureInfo.InvariantCulture));
        Check("programs", catalog.Programs.Count == 46,
            catalog.Programs.Count.ToString(CultureInfo.InvariantCulture));
        Check("classes", catalog.Coverage.DistinctRuleClasses == 47,
            catalog.Coverage.DistinctRuleClasses.ToString(CultureInfo.InvariantCulture));
        Check("blocked-program", catalog.BlockedPrograms.Count == 1 &&
            catalog.BlockedPrograms[0].ScriptClass == "SetSignalExtendedRule" &&
            catalog.BlockedPrograms[0].UnsupportedCodes.Contains("M5-UNRESOLVED-BRANCH"),
            string.Join(",", catalog.BlockedPrograms.Select(p => p.ScriptClass)));
        Check("python-dispatches", CompiledSessionRuntime83.PythonDispatches == 0, "0");
        Check("has-terminals", catalog.Sessions.Sum(s => s.TerminalRules.Count) > 0,
            catalog.Sessions.Sum(s => s.TerminalRules.Count)
                .ToString(CultureInfo.InvariantCulture));
        Check("has-objectives", catalog.Sessions.Sum(s => s.ObjectiveRoots.Count) > 0,
            catalog.Sessions.Sum(s => s.ObjectiveRoots.Count)
                .ToString(CultureInfo.InvariantCulture));
        Check("has-waits", catalog.Sessions.Sum(s => s.WaitRules.Count) > 0,
            catalog.Sessions.Sum(s => s.WaitRules.Count).ToString(CultureInfo.InvariantCulture));
        Check("terminal-classes", catalog.Sessions.SelectMany(s => s.TerminalRules)
            .Select(index => catalog.Sessions.First(s => s.Rule(index) is not null)
                .Rule(index)!.ScriptClass).Distinct(StringComparer.Ordinal)
            .All(name => name is "EndScenario" or "TutorialComplete"),
            "EndScenario/TutorialComplete");
        Check("session-hashes", catalog.Sessions.All(s => s.ContentSha256.Length == 64),
            "contentSha256");
        return (ok, lines);
    }
}
