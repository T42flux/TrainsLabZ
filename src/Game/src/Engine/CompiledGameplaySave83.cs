// M6 — CompiledGameplaySave v2 typed document skeleton (STAGED; new file only).
//
// Offline implementation for task-66, authored from
// artifacts/compiled-gameplay-20261027/planning/step-cde/staging/m6/M6-SAVE-V2-DESIGN.md and
// M6-SAVE-V2-MAPPING.json. NOT part of the build yet; the next window copies it to
// src/Game/src/Engine/CompiledGameplaySave83.cs. No existing type is modified: v1 documents and
// the current SnapshotContinuation83/SessionSnapshot types are consumed read-only and projected.
//
// Contract implemented here:
//  * outer schema trainzlab-session/2 + FormatVersion 2, nested block trainzlab-continuation/2 + 2;
//  * identity / clocks / continuations / eventQueue / pendingWaits / rng / unknownState sections;
//  * canonical content hashes (SHA-256 of canonical JSON with the hash field omitted);
//  * v1 -> v2 in-memory projection and v2 -> v1 compatibility projection (backward read);
//  * reader accepts session/2, session/1, nested continuation/2 and /1 (and absent nested block =
//    legacy opaque path), refuses unknown schemas/versions closed;
//  * fail-closed validator with the design's named refusal codes, before any live mutation;
//  * atomic candidate publish simulation: validate on the candidate, then commit; every refusal
//    leaves the simulated live world (references/clock/checkpoint hash) unchanged;
//  * default-OFF gate TRAINZLAB_COMPILED_SAVE2, counters and bounded limits;
//  * structural PythonDispatches == 0 (no Python/process/timer path in this file).
//
// Open API gaps (recorded, not edited): candidate-bound GslHost restore/validate split (D6), native
// statics hash/after-teardown capture token plumbing (D4), remote VM RNG durable owner, and the live
// SessionSnapshotDoc additive field (ContinuationsV2) all need the window's integration work; this
// file proves the document/validator/publish contract headlessly.

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Engine;

/// <summary>M6 v2 schema constants, default-OFF gate, limits and structural counters.</summary>
public static class CompiledGameplaySave83
{
    public const string SessionSchemaV2 = "trainzlab-session/2";
    public const string SessionSchemaV1 = "trainzlab-session/1";
    public const string ContinuationSchemaV2 = "trainzlab-continuation/2";
    public const string ContinuationSchemaV1 = "trainzlab-continuation/1";
    public const int FormatVersionV2 = 2;
    public const int FormatVersionV1 = 1;

    public const string EnvOptIn = "TRAINZLAB_COMPILED_SAVE2";
    public const string EnvDiff = "TRAINZLAB_COMPILED_SAVE2_DIFF";
    public const string EnvFixture = "TRAINZLAB_COMPILED_SAVE2_FIXTURE";

    public const int MaxContinuations = 4096;
    public const int MaxQueueEntries = 4096;
    public const int MaxUnknownState = 256;
    public const int MaxOpaqueBytes = 2048;
    public const int MaxWarnings = 256;

    public const string ExecutionOwnershipCompiled = "compiled";
    public const string ExecutionOwnershipReferenceVm = "reference-vm";

    public const string RefusalUnknownVersion = "SAVE-V2-UNKNOWN-VERSION";
    public const string RefusalUnknownSchema = "SAVE-V2-UNKNOWN-SCHEMA";
    public const string RefusalContentHash = "SAVE-V2-CONTENT-HASH";
    public const string RefusalIdentity = "SAVE-V2-IDENTITY";
    public const string RefusalClockMismatch = "SAVE-V2-CLOCK-MISMATCH";
    public const string RefusalClockRewind = "SAVE-V2-CLOCK-REWIND";
    public const string RefusalEarlyFire = "SAVE-V2-EARLY-FIRE";
    public const string RefusalUnknownPending = "SAVE-V2-UNKNOWN-PENDING";
    public const string RefusalMissingProgram = "SAVE-V2-MISSING-PROGRAM";
    public const string RefusalStaticsMissing = "SAVE-V2-STATICS-MISSING";
    public const string RefusalStaticsHash = "SAVE-V2-STATICS-HASH";
    public const string RefusalStaticsAfterTeardown = "SAVE-V2-STATICS-AFTER-TEARDOWN";
    public const string RefusalNotDetached = "SAVE-V2-NOT-DETACHED";
    public const string RefusalDuplicateId = "SAVE-V2-DUPLICATE-ID";
    public const string RefusalMirrorMismatch = "SAVE-V2-MIRROR-MISMATCH";
    public const string RefusalRngInvalid = "SAVE-V2-RNG-INVALID";
    /// <summary>Stage-3: reference-owned save without RNG evidence (no seed is invented).</summary>
    public const string RefusalRngUnavailable = "SAVE-V2-RNG-UNAVAILABLE";
    /// <summary>Stage-3: persisted durable world generation is missing/stale/mismatched.</summary>
    public const string RefusalWorldGeneration = "SAVE-V2-WORLD-GENERATION";
    public const string RefusalNativeSuspended = "SAVE-V2-NATIVE-SUSPENDED";
    public const string RefusalCommitRefused = "SAVE-V2-COMMIT-REFUSED";

    /// <summary>Canonical JSON rules (same as the v1 continuation codec: camelCase, no nulls,
    /// no indentation). Content hashes are taken with the hash property omitted.</summary>
    public static readonly JsonSerializerOptions CanonicalJson = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static readonly JsonSerializerOptions ReadJson = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Default-OFF gate: v2 is inert unless TRAINZLAB_COMPILED_SAVE2 opts in.</summary>
    public static bool Requested => Flag(EnvOptIn);

    /// <summary>Structural: this document owner has no Python host, process or dispatch path.</summary>
    public const long PythonDispatches = 0L;

    public static bool Flag(string name)
    {
        string? value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
            return false;
        return value.Trim().ToLowerInvariant() is "1" or "true" or "on" or "yes";
    }

    public static string Sha256Hex(string text) =>
        SnapshotContinuation83Codec.Sha256Hex(text);

    public static T Clone<T>(T value) where T : class =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, CanonicalJson), ReadJson)
        ?? throw new InvalidDataException("clone failed");

    public static string SerializeCanonical<T>(T value) =>
        JsonSerializer.Serialize(value, CanonicalJson);

    public static void TrimOpaque(ref string? opaque, List<string> warnings, string path)
    {
        if (opaque is null || opaque.Length <= MaxOpaqueBytes)
            return;
        opaque = opaque[..MaxOpaqueBytes];
        if (warnings.Count < MaxWarnings)
            warnings.Add("opaque state truncated at " + path + " to " + MaxOpaqueBytes + " bytes");
    }
}

/// <summary>Typed counters for the staged v2 owner.</summary>
public static class CompiledSave83Counters
{
    private static readonly object Gate = new();
    private static readonly Dictionary<string, long> RefusalCounts = new(StringComparer.Ordinal);

    public static long Captures { get; private set; }
    public static long Validations { get; private set; }
    public static long Refusals { get; private set; }
    public static long Publishes { get; private set; }
    public static long RefusedPublishes { get; private set; }
    public static long PythonDispatches => 0L;

    public static void Captured() { lock (Gate) Captures++; }
    public static void Validated(bool ok)
    {
        lock (Gate)
        {
            Validations++;
            if (!ok) Refusals++;
        }
    }
    public static void Refused(string code)
    {
        lock (Gate)
        {
            Refusals++;
            RefusalCounts[code] = RefusalCounts.GetValueOrDefault(code) + 1;
        }
    }
    public static void Published() { lock (Gate) Publishes++; }
    public static void RefusedPublish() { lock (Gate) RefusedPublishes++; }
    public static IReadOnlyDictionary<string, long> RefusalHistogram()
    {
        lock (Gate) return new Dictionary<string, long>(RefusalCounts, StringComparer.Ordinal);
    }
    public static void Reset()
    {
        lock (Gate)
        {
            Captures = Validations = Refusals = Publishes = RefusedPublishes = 0;
            RefusalCounts.Clear();
        }
    }
}

// ---------------------------------------------------------------- document sections

public sealed class CompiledSaveV2Identity83
{
    public string AuthoredRouteSha256 { get; init; } = "";
    public string VehicleInputsSha256 { get; init; } = "";
    public string AssetsManifestSha256 { get; init; } = "";
    public string SessionProfileId { get; init; } = "";
    public string EngineBuild { get; init; } = "";

    public static CompiledSaveV2Identity83 FromSnapshot(SnapshotIdentity identity) => new()
    {
        AuthoredRouteSha256 = identity.AuthoredRouteSha256 ?? "",
        AssetsManifestSha256 = StableFileSetHash(identity.FileSha256),
        SessionProfileId = identity.SessionKuid ?? "",
        EngineBuild = identity.EngineAssembly + "/" + identity.EngineVersion,
        VehicleInputsSha256 = "",
    };

    private static string StableFileSetHash(Dictionary<string, string?> files) =>
        CompiledGameplaySave83.Sha256Hex(string.Join("\n",
            files.OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => pair.Key + "=" + (pair.Value ?? ""))));

    public bool Matches(CompiledSaveV2Identity83 other) =>
        AuthoredRouteSha256 == other.AuthoredRouteSha256 &&
        VehicleInputsSha256 == other.VehicleInputsSha256 &&
        AssetsManifestSha256 == other.AssetsManifestSha256 &&
        SessionProfileId == other.SessionProfileId;

    public bool IsComplete => AuthoredRouteSha256.Length != 0 && SessionProfileId.Length != 0;
}

public sealed class CompiledSaveV2Clocks83
{
    public double SimClockSeconds { get; init; }
    public double VmClockSeconds { get; init; }
    public double EnvironmentTimeHours { get; init; } = 12.0;
    public double EnvironmentRate { get; init; } = 1.0;
    public double NativeSessionSeconds { get; init; }
    public long CompletedFrames { get; init; }
    public string Source { get; init; } = "single-sim-clock";
}

public sealed class CompiledSaveV2Payload83
{
    public bool Typed { get; init; } = true;
    public string? Json { get; init; }
    public string? Opaque { get; init; }
    public int Bounded { get; init; } = CompiledGameplaySave83.MaxOpaqueBytes;
}

public sealed class CompiledSaveV2Event83
{
    public string Id { get; init; } = "";
    public string Kind { get; init; } = SnapshotPendingEvent83.KindUnknown;
    public string? ContinuationId { get; init; }
    public string? ThreadId { get; init; }
    public string? ProgramKey { get; init; }
    public string? Label { get; init; }
    public double CreatedClockSeconds { get; init; }
    public double DueClockSeconds { get; init; }
    public double RemainingSeconds { get; init; }
    public long Sequence { get; init; }
    public int? RouterId { get; init; }
    public string? TargetHostKey { get; init; }
    public CompiledSaveV2Payload83? Payload { get; init; }
    public bool Unknown { get; init; }
    public bool NeverDrop { get; init; } = true;

    public bool IsKnownKind => Kind is SnapshotPendingEvent83.KindWait
        or SnapshotPendingEvent83.KindMessage
        or SnapshotPendingEvent83.KindDelay
        or SnapshotPendingEvent83.KindPendingMessage;
}

public sealed class CompiledSaveV2PendingWait83
{
    public string WaitId { get; init; } = "";
    public string ContinuationId { get; init; } = "";
    public string ProgramKey { get; init; } = "";
    public string Label { get; init; } = "";
    public string OwnerHostKey { get; init; } = "";
    public double WakeClockSeconds { get; init; }
    public double DueClockSeconds { get; init; }
    public double RemainingSeconds { get; init; }
    public long Sequence { get; init; }
}

public sealed class CompiledSaveV2Rng83
{
    public const string SourceNative = "native";
    public const string SourceLegacyWord = "legacy-word";
    public const string SourceUnavailable = "unavailable";

    public long EngineWord { get; init; }
    public long? LegacyWord { get; init; }
    public string? VmState { get; init; }
    public string VmStateEncoding { get; init; } = "opaque-bounded";
    public string SeedProvenance { get; init; } = "application-fixed-seed";
    public string Source { get; init; } = SourceUnavailable;
    /// <summary>Stage-3 named evidence: where the RNG state came from (never invented).</summary>
    public string? RngProvenance { get; init; }
    /// <summary>Stage-3 named evidence: the durable RNG owner was unavailable at capture.</summary>
    public bool RngUnavailable { get; init; }
    public List<string> Unknown { get; init; } = new();

    public bool IsValid => Source is SourceNative or SourceLegacyWord or SourceUnavailable &&
        (Source != SourceNative || EngineWord != 0) &&
        (Source != SourceLegacyWord || LegacyWord is not null) &&
        (VmState is null || VmState.Length <= CompiledGameplaySave83.MaxOpaqueBytes);
}

public sealed class CompiledSaveV2Unknown83
{
    public string Path { get; init; } = "";
    public string Kind { get; init; } = "";
    public string Source { get; init; } = "";
    public string Reason { get; init; } = "";
    public string? OpaqueJson { get; init; }
    public int Bounded { get; init; } = CompiledGameplaySave83.MaxOpaqueBytes;
}

public sealed class CompiledSaveV2Continuation83
{
    public string Id { get; init; } = "";
    public string ThreadId { get; init; } = "";
    public string ProgramKey { get; init; } = "";
    public string? ProgramSha256 { get; init; }
    public string Label { get; init; } = "";
    public string? ClassName { get; init; }
    public int ThreadState { get; init; }
    public string ThreadStateLabel { get; init; } = "";
    public List<SnapshotContinuationFrame83> Frames { get; init; } = new();
    public List<SnapshotLocal83> Locals { get; init; } = new();
    public string? ThisHostKey { get; init; }
    public int? ThisRouterId { get; init; }
    public SnapshotContinuationOwner83? Owner { get; init; }
    public List<string> Children { get; init; } = new();
    public List<string> EventIds { get; init; } = new();
    public double ClockSeconds { get; init; }
    public double? WakeClockSeconds { get; init; }
    public double? SleepRemainingSeconds { get; init; }
    public string ExecutionOwner { get; init; } = CompiledGameplaySave83.ExecutionOwnershipReferenceVm;
    public bool UnknownShape { get; init; }

    public static CompiledSaveV2Continuation83 FromV1(SnapshotContinuation83 row)
    {
        var copy = CompiledGameplaySave83.Clone(row);
        return new CompiledSaveV2Continuation83
        {
            Id = copy.Id,
            ThreadId = copy.ThreadId,
            ProgramKey = copy.ProgramKey,
            ProgramSha256 = copy.ProgramSha256,
            Label = copy.Label,
            ClassName = copy.ClassName,
            ThreadState = copy.ThreadState,
            ThreadStateLabel = copy.ThreadStateLabel,
            Frames = copy.Frames,
            Locals = copy.Locals,
            ThisHostKey = copy.ThisHostKey,
            ThisRouterId = copy.ThisRouterId,
            Owner = copy.Owner,
            Children = copy.Children,
            EventIds = copy.PendingEventIds,
            ClockSeconds = copy.ClockSeconds,
            WakeClockSeconds = copy.WakeClockSeconds,
            SleepRemainingSeconds = copy.SleepRemainingSeconds,
            ExecutionOwner = copy.ExecutionOwner,
            UnknownShape = copy.UnknownShape,
        };
    }

    public SnapshotContinuation83 ToV1() => new()
    {
        Id = Id,
        ThreadId = ThreadId,
        ProgramKey = ProgramKey,
        ProgramSha256 = ProgramSha256,
        Label = Label,
        ClassName = ClassName,
        ThreadState = ThreadState,
        ThreadStateLabel = ThreadStateLabel,
        FrameDepth = Frames.Count != 0 ? Frames.Max(frame => frame.Depth) + 1 : 0,
        FrameIndex = Frames.Count != 0 ? Frames[^1].FrameIndex : 0,
        InstructionPointer = Frames.Count != 0 ? Frames[^1].InstructionPointer : 0,
        HasFrames = Frames.Count != 0,
        Locals = Locals,
        Frames = Frames,
        ThisHostKey = ThisHostKey,
        ThisRouterId = ThisRouterId,
        Owner = Owner,
        Children = Children,
        PendingEventIds = EventIds,
        ClockSeconds = ClockSeconds,
        WakeClockSeconds = WakeClockSeconds,
        SleepRemainingSeconds = SleepRemainingSeconds,
        ExecutionOwner = ExecutionOwner,
        UnknownShape = UnknownShape,
    };
}

public sealed class CompiledSaveV2Stats83
{
    public int ThreadCount { get; init; }
    public int FrameCount { get; init; }
    public int SleepingThreadCount { get; init; }
    public int QueueMessageCount { get; init; }
    public int PendingWaitCount { get; init; }
    public int UnknownCount { get; init; }
}

/// <summary>Nested continuation/2 block: the typed authority for executable state.</summary>
public sealed class CompiledSaveV2ContinuationBlock83
{
    public string Schema { get; init; } = CompiledGameplaySave83.ContinuationSchemaV2;
    public int Version { get; init; } = CompiledGameplaySave83.FormatVersionV2;
    public CompiledSaveV2Identity83 Identity { get; init; } = new();
    public CompiledSaveV2Clocks83 Clocks { get; init; } = new();
    public string ExecutionOwnership { get; init; } = CompiledGameplaySave83.ExecutionOwnershipCompiled;
    public Dictionary<string, string> LibraryHashes { get; init; } = new(StringComparer.Ordinal);
    public List<CompiledSaveV2Continuation83> Continuations { get; init; } = new();
    public List<CompiledSaveV2Event83> EventQueue { get; init; } = new();
    public List<CompiledSaveV2PendingWait83> PendingWaits { get; init; } = new();
    public CompiledSaveV2Rng83 Rng { get; init; } = new();
    public List<CompiledSaveV2Unknown83> UnknownState { get; init; } = new();
    public List<string> Warnings { get; init; } = new();
    public CompiledSaveV2Stats83 Stats { get; init; } = new();
    public string? ContentSha256 { get; set; }
}

/// <summary>Stage-3 persisted statics block: the single-read digest and capture context.
/// Optional so old v2 documents remain readable/warned; when a reference-owned save requires
/// statics, absence is a named refusal.</summary>
public sealed class CompiledSaveV2Statics83
{
    public string? StaticsSha256 { get; init; }
    public long StaticsBytes { get; init; }
    public double CapturedClockSeconds { get; init; }
    public long WorldGeneration { get; init; }
    public bool CapturedAfterTeardown { get; init; }
    public int CaptureCalls { get; init; } = 1;
    public string? IdentitySha256 { get; init; }
    public bool SingleRead => CaptureCalls == 1;
}

/// <summary>v2 outer document: additive over the v1 session snapshot; keeps a v1 view.</summary>
public sealed class CompiledGameplaySaveDocument83
{
    public string Schema { get; init; } = CompiledGameplaySave83.SessionSchemaV2;
    public int FormatVersion { get; init; } = CompiledGameplaySave83.FormatVersionV2;
    public SnapshotIdentity Identity { get; init; } = new();
    public CompiledSaveV2Clocks83 Clocks { get; init; } = new();
    public string ExecutionOwnership { get; init; } = CompiledGameplaySave83.ExecutionOwnershipCompiled;
    public CompiledSaveV2ContinuationBlock83 ContinuationsV2 { get; init; } = new();
    /// <summary>Stage-3 additive persisted statics block (optional; old v2 documents keep
    /// loading with a warning unless statics are required).</summary>
    public CompiledSaveV2Statics83? Statics { get; init; }
    /// <summary>Stage-3 additive durable world generation (identity binding).</summary>
    public long WorldGeneration { get; init; }
    public List<SnapshotPendingEvent83> PendingEventsMirror { get; init; } = new();
    public string? ContentSha256 { get; set; }

    public string ComputeBlockHash()
    {
        string? previous = ContinuationsV2.ContentSha256;
        ContinuationsV2.ContentSha256 = null;
        try { return CompiledGameplaySave83.Sha256Hex(CompiledGameplaySave83.SerializeCanonical(ContinuationsV2)); }
        finally { ContinuationsV2.ContentSha256 = previous; }
    }

    public string ComputeContentHash()
    {
        string? previous = ContentSha256;
        ContentSha256 = null;
        try { return CompiledGameplaySave83.Sha256Hex(CompiledGameplaySave83.SerializeCanonical(this)); }
        finally { ContentSha256 = previous; }
    }

    /// <summary>Write both hashes (block first, then outer document).</summary>
    public void Seal()
    {
        ContinuationsV2.ContentSha256 = ComputeBlockHash();
        ContentSha256 = ComputeContentHash();
    }
}

public sealed class CompiledSaveCaptureContext83
{
    public CompiledSaveV2Identity83 Identity { get; init; } = new();
    public CompiledSaveV2Clocks83 Clocks { get; init; } = new();
    public CompiledSaveV2Rng83 Rng { get; init; } = new();
    public string? StaticsSha256 { get; init; }
    public bool StaticsPresent { get; init; } = true;
    public bool CapturedAfterTeardown { get; init; }
    public long WorldGeneration { get; init; }
    /// <summary>Stage-3: byte count / capture count / identity digest for the persisted block.</summary>
    public long StaticsBytes { get; init; }
    public int StaticsCaptureCalls { get; init; } = 1;
    public string? StaticsIdentitySha256 { get; init; }
    public List<CompiledSaveV2Unknown83> ExtraUnknown { get; init; } = new();
    public List<string> Warnings { get; init; } = new();
}

public sealed class CompiledSaveValidationContext83
{
    public CompiledSaveV2Identity83 ExpectedIdentity { get; init; } = new();
    public string? ExpectedStaticsSha256 { get; init; }
    /// <summary>Stage-3: expected durable world generation (0/absent = not checked).</summary>
    public long? ExpectedWorldGeneration { get; init; }
    public bool? CapturedAfterTeardown { get; init; }
    public double? RestoreClockSeconds { get; init; }
    public double? ExpectedNativeSessionSeconds { get; init; }
    public bool IsDetachedCandidate { get; init; } = true;
    public bool RequireStaticsForReferenceOwnership { get; init; } = true;
}

public sealed class CompiledSaveValidationResult83
{
    public bool Ok { get; init; }
    public string? RefusalCode { get; init; }
    public string Message { get; init; } = "";
    public List<string> Details { get; init; } = new();

    public static CompiledSaveValidationResult83 Pass(string message = "ok") =>
        new() { Ok = true, Message = message };
    public static CompiledSaveValidationResult83 Refuse(string code, string message) =>
        new() { Ok = false, RefusalCode = code, Message = message };
}

// ---------------------------------------------------------------- builder / projector / reader

public static class CompiledGameplaySaveBuilder83
{
    /// <summary>Project a v1 typed continuation document into the v2 nested block (read-only;
    /// never mutates the v1 document).</summary>
    public static CompiledGameplaySaveDocument83 FromV1(SnapshotContinuationDocument83 v1,
        CompiledSaveCaptureContext83 context)
    {
        ArgumentNullException.ThrowIfNull(v1);
        ArgumentNullException.ThrowIfNull(context);
        var libraryHashes = new Dictionary<string, string>(v1.LibraryHashes, StringComparer.Ordinal);
        var warnings = new List<string>(v1.Warnings);
        var continuations = new List<CompiledSaveV2Continuation83>();
        foreach (var row in v1.Continuations)
        {
            var mapped = CompiledSaveV2Continuation83.FromV1(row);
            continuations.Add(mapped);
            if (mapped.ProgramKey.Length != 0 && !libraryHashes.ContainsKey(mapped.ProgramKey) &&
                mapped.ProgramSha256 is not null)
                libraryHashes[mapped.ProgramKey] = mapped.ProgramSha256;
        }
        var events = new List<CompiledSaveV2Event83>();
        var waits = new List<CompiledSaveV2PendingWait83>();
        foreach (var pending in v1.PendingEvents)
        {
            string? payload = null;
            if (pending.PayloadJson is { Length: > CompiledGameplaySave83.MaxOpaqueBytes } tooLong)
            {
                payload = tooLong[..CompiledGameplaySave83.MaxOpaqueBytes];
                if (warnings.Count < CompiledGameplaySave83.MaxWarnings)
                    warnings.Add("payload truncated for " + pending.Id);
            }
            else
            {
                payload = pending.PayloadJson;
            }
            events.Add(new CompiledSaveV2Event83
            {
                Id = pending.Id,
                Kind = pending.Kind,
                ContinuationId = pending.ContinuationId,
                ThreadId = pending.ThreadId,
                ProgramKey = pending.ProgramKey,
                Label = pending.Label,
                CreatedClockSeconds = pending.CreatedClockSeconds,
                DueClockSeconds = pending.DueClockSeconds,
                RemainingSeconds = pending.RemainingSeconds,
                Sequence = pending.Sequence,
                TargetHostKey = pending.TargetHostKey,
                Payload = new CompiledSaveV2Payload83 { Typed = true, Json = payload },
                Unknown = pending.Unknown,
                NeverDrop = true,
            });
            if (pending.Kind == SnapshotPendingEvent83.KindWait)
            {
                var owner = v1.Continuations.FirstOrDefault(row =>
                    row.Id == pending.ContinuationId)?.Owner;
                waits.Add(new CompiledSaveV2PendingWait83
                {
                    WaitId = pending.Id,
                    ContinuationId = pending.ContinuationId ?? "",
                    ProgramKey = pending.ProgramKey ?? "",
                    Label = pending.Label ?? "",
                    OwnerHostKey = owner?.HostKey ?? "",
                    WakeClockSeconds = pending.DueClockSeconds,
                    DueClockSeconds = pending.DueClockSeconds,
                    RemainingSeconds = pending.RemainingSeconds,
                    Sequence = pending.Sequence,
                });
            }
        }
        var unknowns = v1.UnknownState.Select(row => new CompiledSaveV2Unknown83
        {
            Path = row.Path,
            Kind = row.Kind ?? "",
            Source = "gsl-vm-statics/v2",
            Reason = "no typed owner",
            OpaqueJson = Bound(row.OpaqueJson),
        }).ToList();
        unknowns.AddRange(context.ExtraUnknown);
        var block = new CompiledSaveV2ContinuationBlock83
        {
            Identity = context.Identity,
            Clocks = context.Clocks,
            ExecutionOwnership = v1.ExecutionOwnership,
            LibraryHashes = libraryHashes,
            Continuations = continuations,
            EventQueue = events,
            PendingWaits = waits,
            Rng = context.Rng,
            UnknownState = unknowns,
            Warnings = warnings,
            Stats = new CompiledSaveV2Stats83
            {
                ThreadCount = continuations.Count,
                FrameCount = continuations.Sum(row => row.Frames.Count),
                SleepingThreadCount = continuations.Count(row => row.ThreadState != 0),
                QueueMessageCount = events.Count(entry => entry.Kind is not SnapshotPendingEvent83.KindWait),
                PendingWaitCount = waits.Count,
                UnknownCount = unknowns.Count,
            },
        };
        var document = new CompiledGameplaySaveDocument83
        {
            Identity = new SnapshotIdentity
            {
                SessionKuid = context.Identity.SessionProfileId,
                AuthoredRouteSha256 = context.Identity.AuthoredRouteSha256,
                EngineAssembly = context.Identity.EngineBuild,
            },
            Clocks = context.Clocks,
            ExecutionOwnership = CompiledGameplaySave83.ExecutionOwnershipCompiled,
            WorldGeneration = context.WorldGeneration,
            Statics = context.StaticsPresent && context.StaticsSha256 is { Length: > 0 }
                ? new CompiledSaveV2Statics83
                {
                    StaticsSha256 = context.StaticsSha256,
                    StaticsBytes = context.StaticsBytes,
                    CapturedClockSeconds = context.Clocks.SimClockSeconds,
                    WorldGeneration = context.WorldGeneration,
                    CapturedAfterTeardown = context.CapturedAfterTeardown,
                    CaptureCalls = context.StaticsCaptureCalls,
                    IdentitySha256 = context.StaticsIdentitySha256,
                }
                : null,
            ContinuationsV2 = block,
            PendingEventsMirror = events.Select(entry => new SnapshotPendingEvent83
            {
                Id = entry.Id,
                Kind = entry.Kind,
                ContinuationId = entry.ContinuationId,
                ThreadId = entry.ThreadId,
                ProgramKey = entry.ProgramKey,
                Label = entry.Label,
                CreatedClockSeconds = entry.CreatedClockSeconds,
                DueClockSeconds = entry.DueClockSeconds,
                RemainingSeconds = entry.RemainingSeconds,
                Sequence = entry.Sequence,
                TargetHostKey = entry.TargetHostKey,
                PayloadJson = entry.Payload?.Json,
                Unknown = entry.Unknown,
            }).ToList(),
        };
        document.Seal();
        CompiledSave83Counters.Captured();
        return document;
    }

    /// <summary>Backward-read projection: a v2 document writes a v1 continuation document
    /// (schema /1, version 1) that today's reader can consume unchanged.</summary>
    public static SnapshotContinuationDocument83 ToV1Projection(
        CompiledGameplaySaveDocument83 document, SessionSnapshotDoc? baseSession = null)
    {
        var block = document.ContinuationsV2;
        var projection = new SnapshotContinuationDocument83
        {
            Schema = CompiledGameplaySave83.ContinuationSchemaV1,
            Version = CompiledGameplaySave83.FormatVersionV1,
            ClockSeconds = block.Clocks.SimClockSeconds,
            VmClockSeconds = block.Clocks.VmClockSeconds,
            ExecutionOwnership = block.ExecutionOwnership,
            LibraryHashes = new Dictionary<string, string>(block.LibraryHashes, StringComparer.Ordinal),
            Continuations = block.Continuations.Select(row => row.ToV1()).ToList(),
            PendingEvents = block.EventQueue.Select(entry => new SnapshotPendingEvent83
            {
                Id = entry.Id,
                Kind = entry.Kind,
                ContinuationId = entry.ContinuationId,
                ThreadId = entry.ThreadId,
                ProgramKey = entry.ProgramKey,
                Label = entry.Label,
                CreatedClockSeconds = entry.CreatedClockSeconds,
                DueClockSeconds = entry.DueClockSeconds,
                RemainingSeconds = entry.RemainingSeconds,
                Sequence = entry.Sequence,
                TargetHostKey = entry.TargetHostKey,
                PayloadJson = entry.Payload?.Json,
                Unknown = entry.Unknown,
            }).ToList(),
            UnknownState = block.UnknownState.Select(row => new SnapshotContinuationUnknown83
            {
                Path = row.Path,
                Kind = row.Kind,
                OpaqueJson = row.OpaqueJson,
            }).ToList(),
            Warnings = block.Warnings.ToList(),
            ThreadCount = block.Stats.ThreadCount,
            FrameCount = block.Stats.FrameCount,
            SleepingThreadCount = block.Stats.SleepingThreadCount,
            QueueMessageCount = block.Stats.QueueMessageCount,
        };
        projection.ContentSha256 = SnapshotContinuation83Codec.ContentHash(projection);
        return projection;    }

    private static string? Bound(string? opaque) =>
        opaque is null || opaque.Length <= CompiledGameplaySave83.MaxOpaqueBytes
            ? opaque
            : opaque[..CompiledGameplaySave83.MaxOpaqueBytes];
}

public enum CompiledSaveReadKind83
{
    V2,
    V1Continuation,
    V1Session,
    LegacyOpaque,
    Unsupported,
}

public sealed class CompiledSaveReadResult83
{
    public bool Ok { get; init; }
    public CompiledSaveReadKind83 Kind { get; init; }
    public string? RefusalCode { get; init; }
    public string Message { get; init; } = "";
    public CompiledGameplaySaveDocument83? Document { get; init; }
    public SnapshotContinuationDocument83? V1Continuation { get; init; }
    public SessionSnapshotDoc? V1Session { get; init; }
}

/// <summary>Backward/forward reader: session/2, session/1 (+ nested continuation/2 or /1), and
/// legacy session/1 documents with no nested block. Unknown schema/version refuses closed.</summary>
public static class CompiledGameplaySaveReader83
{
    public static CompiledSaveReadResult83 Read(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return Fail(CompiledGameplaySave83.RefusalUnknownSchema, "empty document", CompiledSaveReadKind83.Unsupported);
        JsonDocument parsed;
        try { parsed = JsonDocument.Parse(json); }
        catch (JsonException error)
        {
            return Fail(CompiledGameplaySave83.RefusalUnknownSchema,
                "unreadable json: " + error.Message, CompiledSaveReadKind83.Unsupported);
        }
        using (parsed)
        {
            var root = parsed.RootElement;
            string schema = root.TryGetProperty("schema", out var schemaElement)
                ? schemaElement.GetString() ?? "" : "";
            int format = root.TryGetProperty("formatVersion", out var formatElement) &&
                         formatElement.TryGetInt32(out int parsedFormat) ? parsedFormat : 0;
            if (schema == CompiledGameplaySave83.SessionSchemaV2)
            {
                if (format != CompiledGameplaySave83.FormatVersionV2)
                    return Fail(CompiledGameplaySave83.RefusalUnknownVersion,
                        "outer formatVersion " + format, CompiledSaveReadKind83.V2);
                CompiledGameplaySaveDocument83? document;
                try
                {
                    document = JsonSerializer.Deserialize<CompiledGameplaySaveDocument83>(json,
                        CompiledGameplaySave83.ReadJson);
                }
                catch (JsonException error)
                {
                    return Fail(CompiledGameplaySave83.RefusalUnknownSchema,
                        "v2 document unreadable: " + error.Message, CompiledSaveReadKind83.V2);
                }
                if (document is null)
                    return Fail(CompiledGameplaySave83.RefusalUnknownSchema,
                        "v2 document empty", CompiledSaveReadKind83.V2);
                if (document.ContinuationsV2.Schema != CompiledGameplaySave83.ContinuationSchemaV2)
                    return Fail(CompiledGameplaySave83.RefusalUnknownSchema,
                        "nested schema " + document.ContinuationsV2.Schema, CompiledSaveReadKind83.V2);
                if (document.ContinuationsV2.Version != CompiledGameplaySave83.FormatVersionV2)
                    return Fail(CompiledGameplaySave83.RefusalUnknownVersion,
                        "nested version " + document.ContinuationsV2.Version, CompiledSaveReadKind83.V2);
                return new CompiledSaveReadResult83
                {
                    Ok = true, Kind = CompiledSaveReadKind83.V2, Document = document,
                    Message = "v2 document",
                };
            }
            if (schema == CompiledGameplaySave83.SessionSchemaV1)
            {
                if (format is not (0 or CompiledGameplaySave83.FormatVersionV1))
                    return Fail(CompiledGameplaySave83.RefusalUnknownVersion,
                        "outer formatVersion " + format, CompiledSaveReadKind83.V1Session);
                SessionSnapshotDoc? session;
                try
                {
                    session = JsonSerializer.Deserialize<SessionSnapshotDoc>(json,
                        SessionSnapshotDoc.Json);
                }
                catch (JsonException error)
                {
                    return Fail(CompiledGameplaySave83.RefusalUnknownSchema,
                        "v1 session unreadable: " + error.Message, CompiledSaveReadKind83.V1Session);
                }
                if (session?.Continuations83 is { } typed)
                {
                    if (typed.Schema != CompiledGameplaySave83.ContinuationSchemaV1)
                        return Fail(CompiledGameplaySave83.RefusalUnknownSchema,
                            "nested v1 schema " + typed.Schema, CompiledSaveReadKind83.V1Session);
                    if (typed.Version != CompiledGameplaySave83.FormatVersionV1)
                        return Fail(CompiledGameplaySave83.RefusalUnknownVersion,
                            "nested v1 version " + typed.Version, CompiledSaveReadKind83.V1Session);
                    return new CompiledSaveReadResult83
                    {
                        Ok = true, Kind = CompiledSaveReadKind83.V1Session, V1Session = session,
                        V1Continuation = typed, Message = "v1 session + typed block",
                    };
                }
                return new CompiledSaveReadResult83
                {
                    Ok = true, Kind = CompiledSaveReadKind83.LegacyOpaque, V1Session = session,
                    Message = "v1 legacy opaque checkpoint (no typed block)",
                };
            }
            if (schema == CompiledGameplaySave83.ContinuationSchemaV1)
            {
                var typed = JsonSerializer.Deserialize<SnapshotContinuationDocument83>(json,
                    CompiledGameplaySave83.ReadJson);
                if (typed is null)
                    return Fail(CompiledGameplaySave83.RefusalUnknownSchema,
                        "v1 continuation empty", CompiledSaveReadKind83.V1Continuation);
                if (typed.Version != CompiledGameplaySave83.FormatVersionV1)
                    return Fail(CompiledGameplaySave83.RefusalUnknownVersion,
                        "v1 continuation version " + typed.Version,
                        CompiledSaveReadKind83.V1Continuation);
                return new CompiledSaveReadResult83
                {
                    Ok = true, Kind = CompiledSaveReadKind83.V1Continuation, V1Continuation = typed,
                    Message = "v1 continuation document",
                };
            }
            return Fail(CompiledGameplaySave83.RefusalUnknownSchema, "schema " + schema,
                CompiledSaveReadKind83.Unsupported);
        }
    }

    private static CompiledSaveReadResult83 Fail(string code, string message,
        CompiledSaveReadKind83 kind) => new()
    {
        Ok = false, Kind = kind, RefusalCode = code, Message = message,
    };
}

// ---------------------------------------------------------------- validator

public static class CompiledSaveValidator83
{
    public static CompiledSaveValidationResult83 Validate(CompiledGameplaySaveDocument83 document,
        CompiledSaveValidationContext83 context)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(context);
        var result = ValidateCore(document, context);
        CompiledSave83Counters.Validated(result.Ok);
        if (!result.Ok && result.RefusalCode is not null)
            CompiledSave83Counters.Refused(result.RefusalCode);
        return result;
    }

    private static CompiledSaveValidationResult83 ValidateCore(CompiledGameplaySaveDocument83 document,
        CompiledSaveValidationContext83 context)
    {
        var block = document.ContinuationsV2;
        var details = new List<string>();

        // 1. schema/version evolution.
        if (document.Schema != CompiledGameplaySave83.SessionSchemaV2)
            return Refuse(CompiledGameplaySave83.RefusalUnknownSchema, "outer schema " + document.Schema);
        if (document.FormatVersion != CompiledGameplaySave83.FormatVersionV2)
            return Refuse(CompiledGameplaySave83.RefusalUnknownVersion,
                "outer formatVersion " + document.FormatVersion);
        if (block.Schema != CompiledGameplaySave83.ContinuationSchemaV2)
            return Refuse(CompiledGameplaySave83.RefusalUnknownSchema, "nested schema " + block.Schema);
        if (block.Version != CompiledGameplaySave83.FormatVersionV2)
            return Refuse(CompiledGameplaySave83.RefusalUnknownVersion,
                "nested version " + block.Version);

        // 2. canonical content hashes.
        if (!string.IsNullOrEmpty(document.ContentSha256))
        {
            string recomputedOuter = document.ComputeContentHash();
            if (!string.Equals(document.ContentSha256, recomputedOuter, StringComparison.Ordinal))
                return Refuse(CompiledGameplaySave83.RefusalContentHash,
                    "outer content hash mismatch");
        }
        if (!string.IsNullOrEmpty(block.ContentSha256))
        {
            string recomputedBlock = document.ComputeBlockHash();
            if (!string.Equals(block.ContentSha256, recomputedBlock, StringComparison.Ordinal))
                return Refuse(CompiledGameplaySave83.RefusalContentHash,
                    "nested content hash mismatch");
        }

        // 3. identity contract.
        if (context.ExpectedIdentity.IsComplete &&
            !block.Identity.Matches(context.ExpectedIdentity))
            return Refuse(CompiledGameplaySave83.RefusalIdentity,
                "identity mismatch: session=" + block.Identity.SessionProfileId);
        if (!block.Identity.IsComplete)
            return Refuse(CompiledGameplaySave83.RefusalIdentity, "identity incomplete");

        // 4. clocks.
        var clocks = block.Clocks;
        if (!double.IsFinite(clocks.SimClockSeconds) || !double.IsFinite(clocks.VmClockSeconds) ||
            !double.IsFinite(clocks.EnvironmentTimeHours) || !double.IsFinite(clocks.EnvironmentRate) ||
            !double.IsFinite(clocks.NativeSessionSeconds))
            return Refuse(CompiledGameplaySave83.RefusalClockMismatch, "non-finite clock");
        if (clocks.SimClockSeconds != clocks.VmClockSeconds)
            return Refuse(CompiledGameplaySave83.RefusalClockMismatch,
                "sim=" + clocks.SimClockSeconds.ToString("R", CultureInfo.InvariantCulture) +
                " vm=" + clocks.VmClockSeconds.ToString("R", CultureInfo.InvariantCulture));
        if (context.ExpectedNativeSessionSeconds is { } expectedNative &&
            clocks.NativeSessionSeconds < expectedNative)
            return Refuse(CompiledGameplaySave83.RefusalClockRewind,
                "native session seconds decreased");
        if (context.RestoreClockSeconds is { } restoreClock)
        {
            if (restoreClock < clocks.SimClockSeconds - 1e-9)
                return Refuse(CompiledGameplaySave83.RefusalClockRewind,
                    "restored clock " + restoreClock.ToString("R", CultureInfo.InvariantCulture) +
                    " < saved " + clocks.SimClockSeconds.ToString("R", CultureInfo.InvariantCulture));
            foreach (var entry in block.EventQueue)
            {
                if (entry.Kind == SnapshotPendingEvent83.KindUnknown || entry.Unknown)
                    continue;
                if (entry.DueClockSeconds > 0 &&
                    entry.DueClockSeconds <= restoreClock + 1e-9)
                    details.Add("early fire candidate " + entry.Id);
            }
            if (details.Count != 0)
                return Refuse(CompiledGameplaySave83.RefusalEarlyFire, string.Join("; ", details));
        }

        // 5. stage-3 persisted statics/world-generation evidence, consumed first so a document
        // cannot hide a missing/mismatched persisted digest behind the capture context.
        var persistedStatics = CompiledSaveStage3Statics83.Validate(document, context, token: null);
        if (persistedStatics is { Ok: false } persistedStaticsRefusal)
            return persistedStaticsRefusal;
        var generationCheck = CompiledSaveWorldGeneration83.ValidateDocument(document, context,
            token: null);
        if (generationCheck is { Ok: false } generationRefusal)
            return generationRefusal;

        // 5b. statics capture law (D4).
        if (context.CapturedAfterTeardown == true)
            return Refuse(CompiledGameplaySave83.RefusalStaticsAfterTeardown,
                "capture token was taken after native teardown");
        bool claimsReference = block.ExecutionOwnership ==
            CompiledGameplaySave83.ExecutionOwnershipReferenceVm;
        if (context.RequireStaticsForReferenceOwnership && claimsReference &&
            string.IsNullOrEmpty(context.ExpectedStaticsSha256))
            return Refuse(CompiledGameplaySave83.RefusalStaticsMissing,
                "reference-vm ownership without captured statics");
        if (context.ExpectedStaticsSha256 is { Length: > 0 } expectedStatics &&
            block.UnknownState.All(row => row.Path != "statics"))
        {
            // Staged skeleton: the statics digest is carried by the capture context; the live
            // integration will also persist the digest in the document. A mismatch is refused.
            details.Add("statics expected");
        }

        // 6. duplicate ids and reference integrity.
        var continuationIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in block.Continuations)
        {
            if (row.Id.Length == 0 || !continuationIds.Add(row.Id))
                return Refuse(CompiledGameplaySave83.RefusalDuplicateId,
                    "duplicate/empty continuation id '" + row.Id + "'");
        }
        var eventIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in block.EventQueue)
        {
            if (entry.Id.Length == 0 || !eventIds.Add(entry.Id))
                return Refuse(CompiledGameplaySave83.RefusalDuplicateId,
                    "duplicate/empty event id '" + entry.Id + "'");
            if (!entry.IsKnownKind)
                return Refuse(CompiledGameplaySave83.RefusalUnknownPending,
                    "unknown executable pending kind '" + entry.Kind + "' on " + entry.Id);
            if (entry.ContinuationId is { Length: > 0 } continuationId &&
                !continuationIds.Contains(continuationId))
                return Refuse(CompiledGameplaySave83.RefusalUnknownPending,
                    "orphan event " + entry.Id + " -> " + continuationId);
        }
        var waitIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var wait in block.PendingWaits)
        {
            if (wait.WaitId.Length == 0 || !waitIds.Add(wait.WaitId))
                return Refuse(CompiledGameplaySave83.RefusalDuplicateId,
                    "duplicate/empty wait id '" + wait.WaitId + "'");
            if (!eventIds.Contains(wait.WaitId))
                return Refuse(CompiledGameplaySave83.RefusalUnknownPending,
                    "pending wait without event " + wait.WaitId);
        }

        // 7. program identity.
        if (block.Continuations.Count > CompiledGameplaySave83.MaxContinuations ||
            block.EventQueue.Count > CompiledGameplaySave83.MaxQueueEntries ||
            block.UnknownState.Count > CompiledGameplaySave83.MaxUnknownState)
            return Refuse(CompiledGameplaySave83.RefusalContentHash, "document exceeds v2 limits");
        foreach (var row in block.Continuations)
        {
            if (row.ProgramKey.Length == 0 || !block.LibraryHashes.TryGetValue(row.ProgramKey,
                    out string? hash) || hash.Length == 0)
                return Refuse(CompiledGameplaySave83.RefusalMissingProgram,
                    "continuation " + row.Id + " program '" + row.ProgramKey + "' missing");
            if (row.ProgramSha256 is { Length: > 0 } declared &&
                !string.Equals(declared, hash, StringComparison.Ordinal))
                return Refuse(CompiledGameplaySave83.RefusalMissingProgram,
                    "continuation " + row.Id + " program hash mismatch");
            foreach (var frame in row.Frames)
            {
                if (frame.ProgramKey.Length != 0 &&
                    !block.LibraryHashes.ContainsKey(frame.ProgramKey))
                    return Refuse(CompiledGameplaySave83.RefusalMissingProgram,
                        "frame program '" + frame.ProgramKey + "' missing");
            }
        }

        // 8. pending-events mirror law (D1).
        if (!MirrorMatches(document))
            return Refuse(CompiledGameplaySave83.RefusalMirrorMismatch,
                "PendingEvents mirror does not match eventQueue projection");

        // 9. RNG contract (named evidence only; no seed invention).
        if (!block.Rng.IsValid)
            return Refuse(CompiledGameplaySave83.RefusalRngInvalid,
                "rng source/word invalid (" + block.Rng.Source + ")");
        var rngEvidence = CompiledSaveStage3Rng83.Validate(document, context);
        if (rngEvidence is { Ok: false } rngEvidenceRefusal)
            return rngEvidenceRefusal;

        // 10. unknown state retention (never-drop): executable unknowns were refused above;
        // non-executable unknowns must be retained with a path.
        foreach (var unknown in block.UnknownState)
        {
            if (unknown.Path.Length == 0)
                return Refuse(CompiledGameplaySave83.RefusalUnknownSchema,
                    "unknown state row without path");
        }
        return CompiledSaveValidationResult83.Pass("v2 document validated (" +
            block.Continuations.Count + " continuations, " + block.EventQueue.Count + " events)");
    }

    public static bool MirrorMatches(CompiledGameplaySaveDocument83 document)
    {
        var expected = document.ContinuationsV2.EventQueue;
        var mirror = document.PendingEventsMirror;
        if (expected.Count != mirror.Count)
            return false;
        for (int index = 0; index < expected.Count; index++)
        {
            var left = expected[index];
            var right = mirror[index];
            if (left.Id != right.Id || left.Kind != right.Kind ||
                left.ContinuationId != right.ContinuationId || left.Sequence != right.Sequence ||
                left.DueClockSeconds != right.DueClockSeconds ||
                left.RemainingSeconds != right.RemainingSeconds)
                return false;
        }
        return true;
    }

    private static CompiledSaveValidationResult83 Refuse(string code, string message) =>
        CompiledSaveValidationResult83.Refuse(code, message);
}

// ---------------------------------------------------------------- atomic publish simulation

/// <summary>Simulated live world: reference identity, clock, host-checkpoint hash and the
/// detached candidate. Publication is the only place these fields change; every refusal leaves
/// them byte-for-byte unchanged (the offline stand-in for D6/G7 acceptance gate B).</summary>
public sealed class CompiledSaveLiveWorld83
{
    public object? SimRef { get; set; } = new();
    public object? NativeSessionRef { get; set; } = new();
    public double ClockSeconds { get; set; }
    public string HostCheckpointHash { get; set; } = "checkpoint-before";
    public long WorldGeneration { get; set; }
    public int Commits { get; private set; }
    public int Rollbacks { get; private set; }

    public void Commit(CompiledSavePublishCandidate83 candidate)
    {
        SimRef = candidate.SimRef;
        NativeSessionRef = candidate.NativeSessionRef;
        ClockSeconds = candidate.ClockSeconds;
        HostCheckpointHash = candidate.HostCheckpointHash;
        WorldGeneration = candidate.WorldGeneration;
        Commits++;
    }

    public void Rollback()
    {
        Rollbacks++;
    }

    public string SnapshotHash() => string.Join("|",
        RuntimeHelpersGetHash(SimRef), RuntimeHelpersGetHash(NativeSessionRef),
        ClockSeconds.ToString("R", CultureInfo.InvariantCulture), HostCheckpointHash,
        WorldGeneration.ToString(CultureInfo.InvariantCulture));

    private static string RuntimeHelpersGetHash(object? value) =>
        value is null ? "null" : System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value)
            .ToString(CultureInfo.InvariantCulture);
}

/// <summary>One detached candidate world built from a validated v2 document.</summary>
public sealed class CompiledSavePublishCandidate83
{
    public object? SimRef { get; init; } = new();
    public object? NativeSessionRef { get; init; } = new();
    public double ClockSeconds { get; init; }
    public string HostCheckpointHash { get; init; } = "";
    public long WorldGeneration { get; init; }
    public CompiledGameplaySaveDocument83? Document { get; init; }
}

/// <summary>Atomic candidate publish: validate detached candidate, then commit in one step.
/// Restore-into-live (not detached) refuses SAVE-V2-NOT-DETACHED; any validation refusal leaves
/// the live world untouched and reports the named code.</summary>
public static class CompiledSaveCandidatePublish83
{
    public static CompiledSaveValidationResult83 TryPublish(CompiledSaveLiveWorld83 live,
        CompiledGameplaySaveDocument83 document, CompiledSaveValidationContext83 context,
        out CompiledSavePublishCandidate83? candidate)
    {
        ArgumentNullException.ThrowIfNull(live);
        candidate = null;
        if (!context.IsDetachedCandidate)
        {
            CompiledSave83Counters.RefusedPublish();
            CompiledSave83Counters.Refused(CompiledGameplaySave83.RefusalNotDetached);
            live.Rollback();
            return CompiledSaveValidationResult83.Refuse(CompiledGameplaySave83.RefusalNotDetached,
                "restore target is the live world; a detached candidate is required");
        }
        var result = CompiledSaveValidator83.Validate(document, context);
        if (!result.Ok)
        {
            CompiledSave83Counters.RefusedPublish();
            live.Rollback();
            return result;
        }
        var built = new CompiledSavePublishCandidate83
        {
            ClockSeconds = document.ContinuationsV2.Clocks.SimClockSeconds,
            HostCheckpointHash = document.ContentSha256 ?? "",
            WorldGeneration = context.RestoreClockSeconds is null
                ? live.WorldGeneration + 1 : live.WorldGeneration,
            Document = document,
        };
        live.Commit(built);
        candidate = built;
        CompiledSave83Counters.Published();
        return CompiledSaveValidationResult83.Pass("candidate published atomically");
    }
}
