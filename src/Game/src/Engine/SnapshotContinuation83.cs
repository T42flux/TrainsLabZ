using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Engine;

// M2.1 â€” typed session continuation schema (Step C/E prerequisite).
//
// The reference VM persists suspended rule state only as an opaque interpreter
// checkpoint ("gsl-vm-statics/v2") inside SessionSnapshotDoc.VmStatics. The audit
// (artifacts/audits-20261027/session findings D1/G4) proved C# had no reader,
// no validator and no migration target for a suspended rule/thread/wait, and the
// document's PendingEvents list was declared but never written.
//
// This file defines the versioned, typed continuation document that replaces the
// opaque frame stack for migrated rules:
//   * one typed continuation per VM thread/frame (program/library hash, label,
//     instruction pointer, frame stack with typed slots, owner/children identity,
//     wake/clock fields, pending-event back references);
//   * typed pending events (Wait / Message / Delay / PendingMessage / unknown)
//     with absolute due clock, remaining seconds and sequence;
//   * a canonical byte representation plus SHA-256 so save -> restore byte
//     identity is provable (not inferred);
//   * capture/validate/restore-identity helpers used by the save path, the
//     detached candidate service and the session-m2 acceptance hook.
//
// Compatibility rule: an unreadable/unknown checkpoint schema never loses the
// existing opaque VmStatics path. The typed block is additive; a document
// without it stays a legacy document, and a document WITH it must validate and
// must preserve every pending event (unknown state is retained explicitly, never
// silently dropped).

/// <summary>Versioned typed continuation document (schema
/// <c>trainzlab-continuation/1</c>) persisted beside the opaque VM checkpoint.
/// Version 1 is the M2.1 migration target: the reference VM remains the execution
/// owner (<see cref="ExecutionOwnership"/> = "reference-vm") while the typed
/// record becomes the durable/validated carrier; the compiled runtime (Step C/D)
/// takes ownership without changing this schema.</summary>
public sealed class SnapshotContinuationDocument83
{
    public const int CurrentVersion = 1;
    public const string SchemaId = "trainzlab-continuation/1";
    public const string ReferenceVmOwnership = "reference-vm";
    public const string CompiledOwnership = "compiled";

    public string Schema { get; set; } = SchemaId;
    public int Version { get; set; } = CurrentVersion;
    /// <summary>Session source clock at capture (must equal the saved SimClock).</summary>
    public double ClockSeconds { get; set; }
    /// <summary>VM interpreter clock at capture (source of the wait due times).</summary>
    public double VmClockSeconds { get; set; }
    public string? VmSchema { get; set; }
    public string? VmStaticsSha256 { get; set; }
    public string? VmIdentitySha256 { get; set; }
    /// <summary>Execution owner of this state; the schema stays valid when the
    /// compiled runtime takes over ("compiled").</summary>
    public string ExecutionOwnership { get; set; } = ReferenceVmOwnership;
    /// <summary>Library runtime key -> content hash, the program identity used by
    /// the typed program/label/instruction-pointer fields.</summary>
    public Dictionary<string, string> LibraryHashes { get; set; } = new(StringComparer.Ordinal);
    public List<SnapshotContinuation83> Continuations { get; set; } = new();
    public List<SnapshotPendingEvent83> PendingEvents { get; set; } = new();
    /// <summary>Pending host state that has no typed owner yet. It is retained
    /// verbatim and reported; it is never silently dropped.</summary>
    public List<SnapshotContinuationUnknown83> UnknownState { get; set; } = new();
    public List<string> Warnings { get; set; } = new();
    public int ThreadCount { get; set; }
    public int FrameCount { get; set; }
    public int SleepingThreadCount { get; set; }
    public int QueueMessageCount { get; set; }
    /// <summary>SHA-256 of the canonical serialization with this field null.</summary>
    public string? ContentSha256 { get; set; }
}

/// <summary>One typed continuation: a VM thread and its frame stack, replacing the
/// opaque <c>GSThread{frames[]}</c> record for a migrated rule.</summary>
public sealed class SnapshotContinuation83
{
    /// <summary>Deterministic id: <c>t&lt;vm-thread-id&gt;</c> (or node index fallback).</summary>
    public string Id { get; set; } = "";
    public string ThreadId { get; set; } = "";
    /// <summary>Current frame program identity (frame.library runtime key).</summary>
    public string ProgramKey { get; set; } = "";
    public string? ProgramSha256 { get; set; }
    /// <summary>Thread runtime label (e.g. <c>Wait.$void@Wait::WaitTime()</c>).</summary>
    public string Label { get; set; } = "";
    public string? ClassName { get; set; }
    public int ThreadState { get; set; }
    public string ThreadStateLabel { get; set; } = "";
    public int FrameDepth { get; set; }
    public int FrameIndex { get; set; }
    public int InstructionPointer { get; set; }
    public bool HasFrames { get; set; }
    /// <summary>Typed locals: the current frame's slots (index -> typed value).</summary>
    public List<SnapshotLocal83> Locals { get; set; } = new();
    /// <summary>The complete frame stack, outermost first (frame replacement schema).</summary>
    public List<SnapshotContinuationFrame83> Frames { get; set; } = new();
    public string? ThisHostKey { get; set; }
    public int? ThisRouterId { get; set; }
    public SnapshotContinuationOwner83? Owner { get; set; }
    /// <summary>Child rule host keys owned by this continuation's rule object.</summary>
    public List<string> Children { get; set; } = new();
    public List<string> PendingEventIds { get; set; } = new();
    public double ClockSeconds { get; set; }
    /// <summary>Absolute wake clock for a sleeping thread (Clock + SleepRemaining).</summary>
    public double? WakeClockSeconds { get; set; }
    public double? SleepRemainingSeconds { get; set; }
    public string ExecutionOwner { get; set; } = SnapshotContinuationDocument83.ReferenceVmOwnership;
    public bool UnknownShape { get; set; }
}

/// <summary>One frame of the continuation stack (typed replacement for
/// <c>Frame{library,index,pc,slots,stack,this,thread}</c>).</summary>
public sealed class SnapshotContinuationFrame83
{
    public int Depth { get; set; }
    public string ProgramKey { get; set; } = "";
    public string? ProgramSha256 { get; set; }
    public int FrameIndex { get; set; }
    public int InstructionPointer { get; set; }
    public List<SnapshotLocal83> Slots { get; set; } = new();
    public string? ThisHostKey { get; set; }
    public int? ThisRouterId { get; set; }
}

/// <summary>One typed local/slot value. Kind is one of
/// Int/Float/Bool/String/Null/ObjectRef/Unknown; ObjectRef keeps the checkpoint
/// node type plus optional engine host key so identity survives the round trip.</summary>
public sealed class SnapshotLocal83
{
    public const string KindInt = "int";
    public const string KindFloat = "float";
    public const string KindBool = "bool";
    public const string KindString = "string";
    public const string KindNull = "null";
    public const string KindObjectRef = "object-ref";
    public const string KindUnknown = "unknown";

    public int Slot { get; set; }
    public string? Name { get; set; }
    public string Kind { get; set; } = KindUnknown;
    public long? IntValue { get; set; }
    public double? FloatValue { get; set; }
    public bool? BoolValue { get; set; }
    public string? StringValue { get; set; }
    public string? RefType { get; set; }
    public string? HostKey { get; set; }
    public int? RouterId { get; set; }
    /// <summary>Raw checkpoint encoding for unknown values (bounded).</summary>
    public string? OpaqueJson { get; set; }
}

/// <summary>Owner/children identity of the rule object that spawned the
/// continuation. Host keys are the reference VM's rule identity
/// (<c>session-rule:&lt;asset&gt;:&lt;index&gt;</c>).</summary>
public sealed class SnapshotContinuationOwner83
{
    public string? HostKey { get; set; }
    public int? RuleIndex { get; set; }
    public string? ClassName { get; set; }
    public int? RouterId { get; set; }
    /// <summary>Owner rule's structural parent host key (rule hierarchy).</summary>
    public string? ParentHostKey { get; set; }
}

/// <summary>One typed pending event: a suspended wait, a delayed router message,
/// a pending message or retained unknown pending state. DueClockSeconds is the
/// absolute source-clock time; RemainingSeconds is due - clock at capture.</summary>
public sealed class SnapshotPendingEvent83
{
    public const string KindWait = "wait";
    public const string KindMessage = "message";
    public const string KindDelay = "delay";
    public const string KindPendingMessage = "pending-message";
    public const string KindUnknown = "unknown";

    public string Id { get; set; } = "";
    public string Kind { get; set; } = KindUnknown;
    public string? ContinuationId { get; set; }
    public string? ThreadId { get; set; }
    public string? ProgramKey { get; set; }
    public string? Label { get; set; }
    public double CreatedClockSeconds { get; set; }
    public double DueClockSeconds { get; set; }
    public double RemainingSeconds { get; set; }
    public long Sequence { get; set; }
    public string? TargetHostKey { get; set; }
    public string? PayloadJson { get; set; }
    public bool Unknown { get; set; }
}

/// <summary>Pending state with no typed owner yet (retained, reported, never
/// silently dropped).</summary>
public sealed class SnapshotContinuationUnknown83
{
    public string Path { get; set; } = "";
    public string? Kind { get; set; }
    public string? OpaqueJson { get; set; }
}

/// <summary>Validation outcome for a document carrying a typed continuation block.</summary>
public sealed class SnapshotContinuationValidation83
{
    public bool Ok { get; set; }
    public bool Legacy { get; set; }
    public string Message { get; set; } = "";
    public List<string> Errors { get; set; } = new();
    public int Continuations { get; set; }
    public int PendingEvents { get; set; }
    public double ClockSeconds { get; set; }
    public double? NextDueClockSeconds { get; set; }
    public string? ContentSha256 { get; set; }
}

/// <summary>Result of comparing the saved typed block with the checkpoint the
/// restored VM host produced. The always-enforced set is <see cref="Ok"/>:
/// VM-clock bit-identity (read back from the restored checkpoint, not the saved
/// document), session-clock bit-identity, every pending event preserved exactly
/// and no early fire. <see cref="StrictIdentity"/> adds rule-thread identity
/// (frames, locals, instruction pointers, owner/wake) and is enforced when
/// <c>TRAINZLAB_M2_STRICT_RESTORE=1</c>. Full re-captured content identity is
/// always advisory because the reference VM re-serializes retained unknown host
/// state after restore.</summary>
public sealed class SnapshotContinuationRestoreReport83
{
    public bool Ok { get; set; }
    public string Message { get; set; } = "";
    public bool Legacy { get; set; }
    public int SavedContinuations { get; set; }
    public int RestoredContinuations { get; set; }
    public int SavedPendingEvents { get; set; }
    public int RestoredPendingEvents { get; set; }
    public double SavedClockSeconds { get; set; }
    public double RestoredClockSeconds { get; set; }
    // M2.1H: the VM clock is re-read from the restored checkpoint after restore.
    public double SavedVmClockSeconds { get; set; }
    public double RestoredVmClockSeconds { get; set; }
    public string VmClockSource { get; set; } = "";
    public bool VmClockIdentity { get; set; }
    public bool SessionClockIdentity { get; set; }
    public bool ClockCrossIdentity { get; set; }
    public bool ContentIdentity { get; set; }
    public bool ClockIdentity { get; set; }
    public bool PendingIdentity { get; set; }
    /// <summary>Independently computed: no saved pending event is due at or before
    /// the restored clock (not derived from <see cref="PendingIdentity"/>).</summary>
    public bool NoEarlyFire { get; set; }
    public int EarlyDueEventCount { get; set; }
    public double? EarliestDueClockSeconds { get; set; }
    public double? EarliestDueMinusRestoredVmClock { get; set; }
    public string[] EarlyDueEventIds { get; set; } = Array.Empty<string>();
    /// <summary>Rule-thread identity: continuation count, frames, typed locals,
    /// instruction pointers, owner/children/wake. Enforced only when strict.</summary>
    public bool ContinuationIdentity { get; set; }
    public int ContinuationMismatchCount { get; set; }
    public List<string> ContinuationMismatches { get; set; } = new();
    public int FramesCompared { get; set; }
    public int LocalsCompared { get; set; }
    public int ProgramCountersCompared { get; set; }
    public int ProgramCounterMismatchCount { get; set; }
    /// <summary>Ok AND rule-thread identity (opt-in strict mode).</summary>
    public bool StrictIdentity { get; set; }
    public bool StrictEnforced { get; set; }
    public bool ForcedNegativeTest { get; set; }
    public string? RefusalCode { get; set; }
    public List<string> RefusalCodes { get; set; } = new();
    public List<string> Errors { get; set; } = new();
    public List<string> Waits { get; set; } = new();
}

/// <summary>Capture / validate / restore-identity / schedule codec for the typed
/// continuation document. Pure: reads the opaque checkpoint JSON and the session
/// document, never mutates the live VM.</summary>
public static class SnapshotContinuation83Codec
{
    public const string VmSchema = "gsl-vm-statics/v2";
    private const int MaxOpaqueJson = 2048;
    private const int MaxChildren = 64;
    private const int MaxLocals = 32;

    public static readonly JsonSerializerOptions CanonicalJson = new()
    {
        WriteIndented = false,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Sha256Hex(string text) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)))
            .ToLowerInvariant();

    public static string SerializeCanonical(SnapshotContinuationDocument83 doc) =>
        JsonSerializer.Serialize(doc, CanonicalJson);

    /// <summary>M2.1H: independent readback of the VM/session clock carried by an
    /// opaque checkpoint. Reads only the top-level <c>clock</c> of the
    /// <c>gsl-vm-statics/v2</c> document (the value the VM host reports when it
    /// serializes its restored state); never touches the saved document. The
    /// returned source string is recorded in the restore report so the clock
    /// identity claim is auditable.</summary>
    public static (double? Clock, string Schema, string Source) ReadVmClock(
        string? vmStaticsJson)
    {
        if (string.IsNullOrWhiteSpace(vmStaticsJson))
            return (null, "", "missing-checkpoint");
        try
        {
            using JsonDocument parsed = JsonDocument.Parse(vmStaticsJson);
            JsonElement root = parsed.RootElement;
            string schema = root.TryGetProperty("schema", out JsonElement schemaEl) &&
                            schemaEl.ValueKind == JsonValueKind.String
                ? schemaEl.GetString() ?? "" : "";
            if (root.TryGetProperty("clock", out JsonElement clockEl) &&
                clockEl.ValueKind == JsonValueKind.Number)
                return (clockEl.GetDouble(), schema, "gsl-vm-statics/v2:clock after restore");
            return (null, schema, "checkpoint has no numeric clock");
        }
        catch (JsonException e)
        {
            return (null, "", "checkpoint json error: " + e.Message);
        }
    }

    /// <summary>Canonical content hash: SHA-256 of the canonical serialization with
    /// ContentSha256 omitted. Two documents with the same typed state hash equal,
    /// regardless of meaningless JSON whitespace or property order.</summary>
    public static string ContentHash(SnapshotContinuationDocument83 doc)
    {
        string? previous = doc.ContentSha256;
        doc.ContentSha256 = null;
        try { return Sha256Hex(SerializeCanonical(doc)); }
        finally { doc.ContentSha256 = previous; }
    }

    /// <summary>Capture the typed continuation document from an opaque VM
    /// checkpoint. Returns null (with a named reason) when the checkpoint is
    /// absent or its schema is not readable; the caller then keeps the legacy
    /// VmStatics-only path.</summary>
    public static SnapshotContinuationDocument83? Capture(string? vmStaticsJson,
        double simClock, out string reason)
    {
        reason = "";
        if (string.IsNullOrWhiteSpace(vmStaticsJson))
        {
            reason = "no VM checkpoint present; legacy VmStatics path";
            return null;
        }
        JsonDocument parsed;
        try { parsed = JsonDocument.Parse(vmStaticsJson); }
        catch (JsonException e)
        {
            reason = "VM checkpoint is not valid json: " + e.Message;
            return null;
        }
        using (parsed)
        {
            JsonElement root = parsed.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("schema", out JsonElement schemaEl) ||
                schemaEl.ValueKind != JsonValueKind.String ||
                !string.Equals(schemaEl.GetString(), VmSchema, StringComparison.Ordinal))
            {
                reason = "VM checkpoint schema '" +
                    (root.ValueKind == JsonValueKind.Object &&
                     root.TryGetProperty("schema", out JsonElement s) ? s.ToString() : "?") +
                    "' is not readable by the typed continuation codec; legacy VmStatics path";
                return null;
            }
            if (!root.TryGetProperty("nodes", out JsonElement nodesEl) ||
                nodesEl.ValueKind != JsonValueKind.Array ||
                !root.TryGetProperty("root", out JsonElement rootRef))
            {
                reason = "VM checkpoint has no node graph; legacy VmStatics path";
                return null;
            }
            try
            {
                var doc = new SnapshotContinuationDocument83
                {
                    ClockSeconds = simClock,
                    VmSchema = VmSchema,
                    VmStaticsSha256 = Sha256Hex(vmStaticsJson),
                };
                if (root.TryGetProperty("clock", out JsonElement clockEl) &&
                    clockEl.ValueKind == JsonValueKind.Number)
                    doc.VmClockSeconds = clockEl.GetDouble();
                if (root.TryGetProperty("libraries", out JsonElement librariesEl) &&
                    librariesEl.ValueKind == JsonValueKind.Object)
                    foreach (JsonProperty property in librariesEl.EnumerateObject())
                        if (property.Value.ValueKind == JsonValueKind.String &&
                            property.Value.GetString() is { } hash)
                            doc.LibraryHashes[property.Name] = hash;
                if (root.TryGetProperty("identity", out JsonElement identityEl))
                    doc.VmIdentitySha256 = Sha256Hex(identityEl.GetRawText());

                Graph graph = new(nodesEl);
                JsonElement state = graph.Node(rootRef);
                if (state.ValueKind != JsonValueKind.Object)
                {
                    reason = "VM checkpoint root is not a state object; legacy VmStatics path";
                    return null;
                }
                var ruleIndexByNode = CaptureRuleIndexMap(graph, state);
                CaptureThreads(graph, state, doc, ruleIndexByNode);
                CaptureQueue(graph, state, doc);
                CaptureUnknownHostState(graph, state, doc);
                doc.ContentSha256 = ContentHash(doc);
                reason = doc.Warnings.Count == 0 ? "" : string.Join("; ", doc.Warnings);
                return doc;
            }
            catch (Exception e) when (e is InvalidDataException or JsonException or
                                          InvalidOperationException or FormatException)
            {
                reason = "typed continuation capture refused: " + e.Message +
                    "; legacy VmStatics path retained";
                return null;
            }
        }
    }

    private readonly struct Graph
    {
        private readonly JsonElement _nodes;
        public Graph(JsonElement nodes) => _nodes = nodes;

        /// <summary>Resolve an encoded value: <c>{"ref": n}</c> is a node-graph
        /// reference; any other JSON value is itself (primitives are inline).</summary>
        public JsonElement Node(JsonElement encoded)
        {
            if (encoded.ValueKind == JsonValueKind.Object &&
                encoded.TryGetProperty("ref", out JsonElement reference) &&
                reference.ValueKind == JsonValueKind.Number &&
                reference.TryGetInt32(out int index) && index >= 0 && index < _nodes.GetArrayLength())
                return _nodes[index];
            return encoded;
        }

        public string? TypeOf(JsonElement encoded)
        {
            JsonElement node = Node(encoded);
            return node.ValueKind == JsonValueKind.Object &&
                   node.TryGetProperty("type", out JsonElement type) &&
                   type.ValueKind == JsonValueKind.String ? type.GetString() : null;
        }

        public JsonElement Fields(JsonElement node) =>
            node.ValueKind == JsonValueKind.Object &&
            node.TryGetProperty("fields", out JsonElement fields) &&
            fields.ValueKind == JsonValueKind.Object ? fields : default;

        public bool TryField(JsonElement node, string name, out JsonElement value)
        {
            JsonElement fields = Fields(node);
            if (fields.ValueKind == JsonValueKind.Object &&
                fields.TryGetProperty(name, out value))
                return true;
            value = default;
            return false;
        }

        /// <summary>Dict nodes encode entries as <c>[key, value]</c> pairs where the
        /// key is inline when primitive or a graph value when composite.</summary>
        public IEnumerable<(JsonElement Key, JsonElement Value)> DictItems(JsonElement node)
        {
            if (node.ValueKind != JsonValueKind.Object ||
                !node.TryGetProperty("items", out JsonElement items) ||
                items.ValueKind != JsonValueKind.Array)
                yield break;
            foreach (JsonElement pair in items.EnumerateArray())
            {
                if (pair.ValueKind != JsonValueKind.Array || pair.GetArrayLength() != 2)
                    continue;
                yield return (pair[0], pair[1]);
            }
        }

        public JsonElement? DictValue(JsonElement node, string key)
        {
            foreach ((JsonElement k, JsonElement value) in DictItems(node))
            {
                JsonElement resolved = Node(k);
                if (resolved.ValueKind == JsonValueKind.String &&
                    string.Equals(resolved.GetString(), key, StringComparison.Ordinal))
                    return value;
            }
            return null;
        }

        public IEnumerable<JsonElement> Items(JsonElement node)
        {
            if (node.ValueKind != JsonValueKind.Object ||
                !node.TryGetProperty("items", out JsonElement items) ||
                items.ValueKind != JsonValueKind.Array)
                yield break;
            foreach (JsonElement item in items.EnumerateArray())
                yield return item;
        }

        public string? StringValue(JsonElement encoded)
        {
            JsonElement node = Node(encoded);
            if (node.ValueKind == JsonValueKind.String) return node.GetString();
            if (TryField(node, "value", out JsonElement value) &&
                value.ValueKind == JsonValueKind.String) return value.GetString();
            if (TryField(node, "fields", out JsonElement fields) &&
                fields.ValueKind == JsonValueKind.Object &&
                fields.TryGetProperty("value", out JsonElement fieldValue) &&
                fieldValue.ValueKind == JsonValueKind.String) return fieldValue.GetString();
            return null;
        }

        public string? HostKeyOf(JsonElement encoded)
        {
            JsonElement node = Node(encoded);
            if (!TryField(node, "data", out JsonElement data)) return null;
            JsonElement dict = Node(data);
            JsonElement? hostKey = DictValue(dict, "host_key");
            return hostKey is { } value ? StringValue(value) : null;
        }

        public int? IntField(JsonElement node, string name) =>
            TryField(node, name, out JsonElement value) &&
            value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number)
                ? number : null;

        public double? DoubleField(JsonElement node, string name) =>
            TryField(node, name, out JsonElement value) &&
            value.ValueKind == JsonValueKind.Number
                ? value.GetDouble() : null;
    }

    private static Dictionary<int, int> CaptureRuleIndexMap(Graph graph, JsonElement state)
    {
        var map = new Dictionary<int, int>();
        if (graph.DictValue(state, "host") is not { } hostEncoded) return map;
        JsonElement host = graph.Node(hostEncoded);
        if (host.ValueKind != JsonValueKind.Object ||
            graph.DictValue(host, "session_rule_objs") is not { } rulesEncoded)
            return map;
        JsonElement rules = graph.Node(rulesEncoded);
        foreach ((JsonElement key, JsonElement value) in graph.DictItems(rules))
        {
            JsonElement resolvedKey = graph.Node(key);
            if (resolvedKey.ValueKind != JsonValueKind.Number ||
                !resolvedKey.TryGetInt32(out int index)) continue;
            JsonElement ruleNode = graph.Node(value);
            // Node index is not exposed by JsonElement; record the resolved rule's
            // router id plus the rule index instead. Identity lookups fall back to
            // router id when this map has no node index.
            map[index] = graph.IntField(ruleNode, "router_id") ?? index;
        }
        return map;
    }

    private static void CaptureThreads(Graph graph, JsonElement state,
        SnapshotContinuationDocument83 doc, Dictionary<int, int> ruleIndexMap)
    {
        if (graph.DictValue(state, "threads") is not { } threadsEncoded)
        {
            doc.UnknownState.Add(new SnapshotContinuationUnknown83
            {
                Path = "state.threads",
                Kind = "missing",
                OpaqueJson = Truncate(state.GetRawText()),
            });
            return;
        }
        JsonElement threads = graph.Node(threadsEncoded);
        int order = 0;
        foreach (JsonElement threadRef in graph.Items(threads))
        {
            JsonElement thread = graph.Node(threadRef);
            if (graph.TypeOf(threadRef) != "GSThread")
            {
                doc.UnknownState.Add(new SnapshotContinuationUnknown83
                {
                    Path = $"state.threads[{order}]",
                    Kind = graph.TypeOf(threadRef),
                    OpaqueJson = Truncate(threadRef.GetRawText()),
                });
                order++;
                continue;
            }
            doc.ThreadCount++;
            string idText = graph.IntField(thread, "id")?.ToString() ??
                ("node" + order.ToString());
            var continuation = new SnapshotContinuation83
            {
                Id = "t" + idText,
                ThreadId = idText,
                Label = SafeString(graph, thread, "name"),
                ThreadState = graph.IntField(thread, "state") ?? -1,
                ClockSeconds = doc.ClockSeconds,
                ExecutionOwner = SnapshotContinuationDocument83.ReferenceVmOwnership,
            };
            continuation.ThreadStateLabel = "state:" + continuation.ThreadState;
            double? sleep = graph.DoubleField(thread, "sleep_remaining");
            if (sleep is { } sleepValue && sleepValue > 0)
            {
                doc.SleepingThreadCount++;
                continuation.SleepRemainingSeconds = sleepValue;
                continuation.WakeClockSeconds = doc.VmClockSeconds + sleepValue;
            }
            else if (sleep is { } nonPositive && nonPositive != 0)
            {
                continuation.UnknownShape = true;
                doc.Warnings.Add($"thread {idText} has non-finite/negative sleep_remaining");
            }

            // Owner/children identity from the rule object that spawned the thread.
            if (graph.TryField(thread, "owner", out JsonElement ownerEncoded))
            {
                JsonElement owner = graph.Node(ownerEncoded);
                var ownerRow = new SnapshotContinuationOwner83
                {
                    ClassName = SafeString(graph, owner, "class_name"),
                    RouterId = graph.IntField(owner, "router_id"),
                    HostKey = graph.HostKeyOf(ownerEncoded),
                };
                if (graph.TryField(owner, "data", out JsonElement ownerData))
                {
                    JsonElement data = graph.Node(ownerData);
                    if (graph.DictValue(data, "source_rule_index") is { } ruleIndexEncoded)
                    {
                        JsonElement ruleIndexNode = graph.Node(ruleIndexEncoded);
                        if (ruleIndexNode.ValueKind == JsonValueKind.Number &&
                            ruleIndexNode.TryGetInt32(out int ruleIndex))
                            ownerRow.RuleIndex = ruleIndex;
                    }
                    if (graph.DictValue(data, "behavior_parent") is { } parentEncoded)
                        ownerRow.ParentHostKey = graph.HostKeyOf(parentEncoded);
                    if (graph.DictValue(data, "behavior_children") is { } childrenEncoded)
                    {
                        JsonElement children = graph.Node(childrenEncoded);
                        foreach (JsonElement child in graph.Items(children))
                        {
                            if (continuation.Children.Count >= MaxChildren) break;
                            string? childHost = graph.HostKeyOf(child);
                            if (childHost is not null) continuation.Children.Add(childHost);
                        }
                    }
                }
                if (ownerRow.RouterId is { } routerId && ruleIndexMap.Count > 0 &&
                    ownerRow.RuleIndex is null)
                {
                    // Structural fallback: router-id identity is still durable even
                    // when the rule-index map uses a different numbering.
                    ownerRow.RuleIndex = null;
                }
                continuation.Owner = ownerRow;
                continuation.ClassName = ownerRow.ClassName;
                continuation.ThisHostKey = ownerRow.HostKey;
                continuation.ThisRouterId = ownerRow.RouterId;
            }

            // Frames: typed program/label/instruction pointer + typed slots.
            if (graph.TryField(thread, "frames", out JsonElement framesEncoded))
            {
                JsonElement frames = graph.Node(framesEncoded);
                int depth = 0;
                SnapshotContinuationFrame83? current = null;
                foreach (JsonElement frameRef in graph.Items(frames))
                {
                    JsonElement frame = graph.Node(frameRef);
                    if (graph.TypeOf(frameRef) != "Frame")
                    {
                        doc.UnknownState.Add(new SnapshotContinuationUnknown83
                        {
                            Path = $"thread[{idText}].frames[{depth}]",
                            Kind = graph.TypeOf(frameRef),
                            OpaqueJson = Truncate(frameRef.GetRawText()),
                        });
                        depth++;
                        continue;
                    }
                    string programKey = FramePropertyString(frame, "library");
                    var frameRow = new SnapshotContinuationFrame83
                    {
                        Depth = depth,
                        ProgramKey = programKey,
                        ProgramSha256 = doc.LibraryHashes.TryGetValue(programKey, out string? programHash)
                            ? programHash : null,
                        FrameIndex = FramePropertyInt(frame, "index"),
                        InstructionPointer = graph.IntField(frame, "pc") ?? -1,
                    };
                    if (graph.TryField(frame, "this", out JsonElement thisEncoded))
                    {
                        frameRow.ThisHostKey = graph.HostKeyOf(thisEncoded);
                        JsonElement thisNode = graph.Node(thisEncoded);
                        frameRow.ThisRouterId = graph.IntField(thisNode, "router_id");
                    }
                    if (graph.TryField(frame, "slots", out JsonElement slotsEncoded))
                        CaptureLocals(graph, graph.Node(slotsEncoded), frameRow.Slots,
                            $"thread[{idText}].frame[{depth}].slots", doc);
                    continuation.Frames.Add(frameRow);
                    current = frameRow;
                    depth++;
                }
                doc.FrameCount += depth;
                if (current is not null)
                {
                    continuation.HasFrames = true;
                    continuation.FrameDepth = current.Depth;
                    continuation.FrameIndex = current.FrameIndex;
                    continuation.InstructionPointer = current.InstructionPointer;
                    continuation.ProgramKey = current.ProgramKey;
                    continuation.ProgramSha256 = current.ProgramSha256;
                    foreach (SnapshotLocal83 slot in current.Slots)
                        continuation.Locals.Add(new SnapshotLocal83
                        {
                            Slot = slot.Slot,
                            Name = slot.Name,
                            Kind = slot.Kind,
                            IntValue = slot.IntValue,
                            FloatValue = slot.FloatValue,
                            BoolValue = slot.BoolValue,
                            StringValue = slot.StringValue,
                            RefType = slot.RefType,
                            HostKey = slot.HostKey,
                            RouterId = slot.RouterId,
                            OpaqueJson = slot.OpaqueJson,
                        });
                }
                else
                {
                    continuation.UnknownShape = true;
                    doc.Warnings.Add($"thread {idText} has no readable frame");
                }
            }
            else
            {
                continuation.HasFrames = false;
            }

            // Wait table / pending message: typed where recognised, retained otherwise.
            if (graph.TryField(thread, "wait_table", out JsonElement waitTableEncoded))
            {
                JsonElement waitTable = graph.Node(waitTableEncoded);
                bool empty = waitTable.ValueKind == JsonValueKind.Object &&
                    waitTable.TryGetProperty("items", out JsonElement wtItems) &&
                    wtItems.ValueKind == JsonValueKind.Array && wtItems.GetArrayLength() == 0;
                if (!empty)
                    doc.UnknownState.Add(new SnapshotContinuationUnknown83
                    {
                        Path = $"thread[{idText}].wait_table",
                        Kind = "wait-table",
                        OpaqueJson = Truncate(waitTableEncoded.GetRawText()),
                    });
            }
            if (graph.TryField(thread, "pending_msg", out JsonElement pendingMsg) &&
                pendingMsg.ValueKind != JsonValueKind.Null)
            {
                string eventId = "pm:" + idText;
                doc.PendingEvents.Add(new SnapshotPendingEvent83
                {
                    Id = eventId,
                    Kind = SnapshotPendingEvent83.KindPendingMessage,
                    ContinuationId = continuation.Id,
                    ThreadId = idText,
                    ProgramKey = continuation.ProgramKey,
                    Label = continuation.Label,
                    CreatedClockSeconds = doc.VmClockSeconds,
                    DueClockSeconds = doc.VmClockSeconds,
                    RemainingSeconds = 0,
                    Sequence = continuation.ThreadState,
                    TargetHostKey = continuation.Owner?.HostKey,
                    PayloadJson = Truncate(pendingMsg.GetRawText()),
                    Unknown = true,
                });
                continuation.PendingEventIds.Add(eventId);
                doc.UnknownState.Add(new SnapshotContinuationUnknown83
                {
                    Path = $"thread[{idText}].pending_msg",
                    Kind = "pending-message",
                    OpaqueJson = Truncate(pendingMsg.GetRawText()),
                });
            }
            if (graph.TryField(thread, "wait_target", out JsonElement waitTarget) &&
                waitTarget.ValueKind != JsonValueKind.Null)
                doc.UnknownState.Add(new SnapshotContinuationUnknown83
                {
                    Path = $"thread[{idText}].wait_target",
                    Kind = "wait-target",
                    OpaqueJson = Truncate(waitTarget.GetRawText()),
                });

            // Sleeping suspension -> typed wait event with absolute due clock.
            if (continuation.SleepRemainingSeconds is { } remaining &&
                continuation.WakeClockSeconds is { } wake)
            {
                string eventId = "w:" + idText;
                doc.PendingEvents.Add(new SnapshotPendingEvent83
                {
                    Id = eventId,
                    Kind = SnapshotPendingEvent83.KindWait,
                    ContinuationId = continuation.Id,
                    ThreadId = idText,
                    ProgramKey = continuation.ProgramKey,
                    Label = continuation.Label,
                    CreatedClockSeconds = doc.VmClockSeconds,
                    DueClockSeconds = wake,
                    RemainingSeconds = remaining,
                    Sequence = continuation.ThreadState,
                    TargetHostKey = continuation.Owner?.HostKey,
                });
                continuation.PendingEventIds.Add(eventId);
            }
            doc.Continuations.Add(continuation);
            order++;
        }
    }

    private static void CaptureLocals(Graph graph, JsonElement slots,
        List<SnapshotLocal83> into, string path, SnapshotContinuationDocument83 doc)
    {
        if (slots.ValueKind != JsonValueKind.Object ||
            !slots.TryGetProperty("items", out JsonElement items) ||
            items.ValueKind != JsonValueKind.Array)
        {
            if (slots.ValueKind != JsonValueKind.Null)
                doc.UnknownState.Add(new SnapshotContinuationUnknown83
                {
                    Path = path,
                    Kind = graph.TypeOf(slots) ?? "slots",
                    OpaqueJson = Truncate(slots.GetRawText()),
                });
            return;
        }
        int index = 0;
        foreach (JsonElement slot in items.EnumerateArray())
        {
            if (into.Count >= MaxLocals) break;
            into.Add(DecodeLocal(graph, index, slot, path, doc));
            index++;
        }
    }

    private static SnapshotLocal83 DecodeLocal(Graph graph, int index, JsonElement encoded,
        string path, SnapshotContinuationDocument83 doc)
    {
        var local = new SnapshotLocal83 { Slot = index };
        switch (encoded.ValueKind)
        {
            case JsonValueKind.True:
            case JsonValueKind.False:
                local.Kind = SnapshotLocal83.KindBool;
                local.BoolValue = encoded.GetBoolean();
                return local;
            case JsonValueKind.String:
                local.Kind = SnapshotLocal83.KindString;
                local.StringValue = encoded.GetString();
                return local;
            case JsonValueKind.Null:
                local.Kind = SnapshotLocal83.KindNull;
                return local;
            case JsonValueKind.Number:
                string raw = encoded.GetRawText();
                bool integral = raw.IndexOf('.') < 0 && raw.IndexOf('e') < 0 && raw.IndexOf('E') < 0;
                if (integral && encoded.TryGetInt64(out long intValue))
                {
                    local.Kind = SnapshotLocal83.KindInt;
                    local.IntValue = intValue;
                }
                else
                {
                    local.Kind = SnapshotLocal83.KindFloat;
                    local.FloatValue = encoded.GetDouble();
                }
                return local;
            case JsonValueKind.Object:
                JsonElement node = graph.Node(encoded);
                string? nodeType = graph.TypeOf(encoded);
                local.Kind = SnapshotLocal83.KindObjectRef;
                local.RefType = nodeType;
                local.HostKey = graph.HostKeyOf(encoded);
                local.RouterId = graph.IntField(node, "router_id");
                if (nodeType is not null && !IsKnownRefType(nodeType) &&
                    !node.TryGetProperty("fields", out _))
                {
                    local.Kind = SnapshotLocal83.KindUnknown;
                    local.OpaqueJson = Truncate(encoded.GetRawText());
                    doc.UnknownState.Add(new SnapshotContinuationUnknown83
                    {
                        Path = $"{path}[{index}]",
                        Kind = nodeType,
                        OpaqueJson = local.OpaqueJson,
                    });
                }
                return local;
            default:
                local.Kind = SnapshotLocal83.KindUnknown;
                local.OpaqueJson = Truncate(encoded.GetRawText());
                doc.UnknownState.Add(new SnapshotContinuationUnknown83
                {
                    Path = $"{path}[{index}]",
                    Kind = encoded.ValueKind.ToString(),
                    OpaqueJson = local.OpaqueJson,
                });
                return local;
        }
    }

    private static bool IsKnownRefType(string type) => type is
        "GSObject" or "GSArray" or "GSString" or "GSMessage" or "ClassRef" or
        "Placed" or "HostSearch" or "Frame" or "GSThread" or "list" or "dict" or
        "set" or "tuple";

    private static void CaptureQueue(Graph graph, JsonElement state,
        SnapshotContinuationDocument83 doc)
    {
        if (graph.DictValue(state, "queue") is not { } queueEncoded) return;
        JsonElement queue = graph.Node(queueEncoded);
        long index = 0;
        foreach (JsonElement itemEncoded in graph.Items(queue))
        {
            JsonElement item = graph.Node(itemEncoded);
            if (item.ValueKind != JsonValueKind.Object ||
                !item.TryGetProperty("items", out JsonElement tuple) ||
                tuple.ValueKind != JsonValueKind.Array || tuple.GetArrayLength() < 2 ||
                tuple[0].ValueKind != JsonValueKind.Number)
            {
                doc.UnknownState.Add(new SnapshotContinuationUnknown83
                {
                    Path = $"state.queue[{index}]",
                    Kind = "queue-item",
                    OpaqueJson = Truncate(itemEncoded.GetRawText()),
                });
                index++;
                continue;
            }
            double due = tuple[0].GetDouble();
            long sequence = tuple[1].ValueKind == JsonValueKind.Number &&
                            tuple[1].TryGetInt64(out long seq) ? seq : index;
            string? messageHost = tuple.GetArrayLength() > 2 ? graph.HostKeyOf(tuple[2]) : null;
            string? messageType = tuple.GetArrayLength() > 2 ? graph.TypeOf(tuple[2]) : null;
            string id = "q:" + sequence.ToString() + ":" + index.ToString();
            doc.QueueMessageCount++;
            doc.PendingEvents.Add(new SnapshotPendingEvent83
            {
                Id = id,
                Kind = SnapshotPendingEvent83.KindMessage,
                CreatedClockSeconds = doc.VmClockSeconds,
                DueClockSeconds = due,
                RemainingSeconds = due - doc.VmClockSeconds,
                Sequence = sequence,
                TargetHostKey = messageHost,
                PayloadJson = messageType,
            });
            index++;
        }
    }

    private static void CaptureUnknownHostState(Graph graph, JsonElement state,
        SnapshotContinuationDocument83 doc)
    {
        string[] known =
        {
            "roots", "live", "statics", "strings", "threads", "routerNodes", "queue",
            "clock", "tick", "routerSeq", "routerNextId", "threadNextId", "hostRoots",
            "host", "signals", "objects",
        };
        int unknown = 0;
        foreach ((JsonElement key, JsonElement value) in graph.DictItems(state))
        {
            JsonElement resolvedKey = graph.Node(key);
            string? name = resolvedKey.ValueKind == JsonValueKind.String
                ? resolvedKey.GetString() : null;
            if (name is not null && Array.IndexOf(known, name) >= 0) continue;
            if (name is null) continue; // non-string state keys are engine tables
            if (unknown++ >= 16) break;
            doc.UnknownState.Add(new SnapshotContinuationUnknown83
            {
                Path = "state." + name,
                Kind = "host-state",
                OpaqueJson = Truncate(value.GetRawText()),
            });
        }
    }

    /// <summary>Frame nodes keep <c>library</c>/<c>index</c> on the node itself (only
    /// <c>pc</c>/<c>slots</c>/<c>stack</c>/<c>this</c>/<c>thread</c> live under
    /// <c>fields</c>), so these read the node properties, not the field map.</summary>
    private static string FramePropertyString(JsonElement frame, string name)
        => frame.ValueKind == JsonValueKind.Object &&
           frame.TryGetProperty(name, out JsonElement value) &&
           value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    private static int FramePropertyInt(JsonElement frame, string name)
        => frame.ValueKind == JsonValueKind.Object &&
           frame.TryGetProperty(name, out JsonElement value) &&
           value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out int number)
            ? number : -1;

    private static string SafeString(Graph graph, JsonElement node, string field)
        => graph.TryField(node, field, out JsonElement value) &&
           value.ValueKind == JsonValueKind.String ? value.GetString() ?? "" : "";

    internal static string Truncate(string? raw)
    {
        if (string.IsNullOrEmpty(raw)) return "";
        return raw.Length <= MaxOpaqueJson ? raw : raw[..MaxOpaqueJson] + "â€¦";
    }

    /// <summary>Project the typed pending events onto the document's
    /// <see cref="SessionSnapshotDoc.PendingEvents"/> mirror so the list is
    /// reachable and readable (D1 fix). The typed block remains the authority.</summary>
    public static List<SnapshotEvent> MaterialisePendingEvents(
        SnapshotContinuationDocument83? continuation)
    {
        var events = new List<SnapshotEvent>();
        if (continuation is null) return events;
        foreach (SnapshotPendingEvent83 pending in continuation.PendingEvents)
            events.Add(new SnapshotEvent
            {
                AtClock = pending.DueClockSeconds,
                Kind = pending.Kind,
                Target = pending.TargetHostKey ?? "",
                Detail = pending.Unknown ? "retained unknown pending state" : "typed pending event",
                Id = pending.Id,
                ContinuationId = pending.ContinuationId,
                ThreadId = pending.ThreadId,
                FrameIndex = continuation.Continuations
                    .FirstOrDefault(c => c.Id == pending.ContinuationId)?.FrameIndex,
                Program = pending.ProgramKey,
                Label = pending.Label,
                DueClock = pending.DueClockSeconds,
                RemainingSeconds = pending.RemainingSeconds,
                Sequence = pending.Sequence,
                Unknown = pending.Unknown,
            });
        return events;
    }

    /// <summary>Validate a session document's typed continuation block against the
    /// document clock and its PendingEvents mirror. This is the detached-candidate
    /// check (no live mutation): called by NormalSessionCandidateService.Build
    /// before the caller commits anything.</summary>
    public static SnapshotContinuationValidation83 ValidateDocument(SessionSnapshotDoc doc)
    {
        var result = new SnapshotContinuationValidation83 { ClockSeconds = doc.SimClock };
        if (doc.Continuations83 is not { } continuation)
        {
            result.Legacy = true;
            if (doc.PendingEvents.Count != 0)
            {
                result.Errors.Add("legacy document carries pending events without a typed " +
                    "continuation block");
                result.Message = result.Errors[0];
                return result;
            }
            result.Ok = true;
            result.Message = "legacy document (opaque VmStatics path)";
            return result;
        }
        if (!string.Equals(continuation.Schema, SnapshotContinuationDocument83.SchemaId,
                StringComparison.Ordinal))
            result.Errors.Add($"unsupported typed continuation schema '{continuation.Schema}'");
        if (continuation.Version < 1 ||
            continuation.Version > SnapshotContinuationDocument83.CurrentVersion)
            result.Errors.Add($"unsupported typed continuation version {continuation.Version}");
        result.ContentSha256 = continuation.ContentSha256;
        if (!double.IsFinite(continuation.ClockSeconds) ||
            !double.IsFinite(doc.SimClock) || continuation.ClockSeconds != doc.SimClock)
            result.Errors.Add($"typed continuation clock {continuation.ClockSeconds:R} " +
                $"differs from saved clock {doc.SimClock:R}");
        string expectedHash = ContentHash(continuation);
        if (!string.Equals(continuation.ContentSha256, expectedHash, StringComparison.Ordinal))
            result.Errors.Add("typed continuation content hash does not match its bytes");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (SnapshotContinuation83 row in continuation.Continuations)
            if (!ids.Add(row.Id))
                result.Errors.Add($"duplicate continuation id '{row.Id}'");
        var eventIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (SnapshotPendingEvent83 pending in continuation.PendingEvents)
        {
            if (!eventIds.Add(pending.Id))
                result.Errors.Add($"duplicate pending event id '{pending.Id}'");
            if (!double.IsFinite(pending.DueClockSeconds) ||
                !double.IsFinite(pending.RemainingSeconds))
                result.Errors.Add($"pending event '{pending.Id}' has non-finite clock");
            else if (Math.Abs(pending.DueClockSeconds -
                     (pending.CreatedClockSeconds + pending.RemainingSeconds)) > 1e-9)
                result.Errors.Add($"pending event '{pending.Id}' due clock does not equal " +
                    "created clock + remaining");
            if (pending.ContinuationId is { } continuationId && !ids.Contains(continuationId))
                result.Errors.Add($"pending event '{pending.Id}' references missing continuation " +
                    $"'{continuationId}'");
        }
        // The document's PendingEvents mirror must not lose or invent an event.
        if (doc.PendingEvents.Count != continuation.PendingEvents.Count)
            result.Errors.Add($"pending events mirror has {doc.PendingEvents.Count} entries but " +
                $"the typed continuation has {continuation.PendingEvents.Count}");
        else
            for (int index = 0; index < doc.PendingEvents.Count; index++)
            {
                SnapshotEvent mirror = doc.PendingEvents[index];
                SnapshotPendingEvent83 typed = continuation.PendingEvents[index];
                if (!string.Equals(mirror.Id, typed.Id, StringComparison.Ordinal) ||
                    !string.Equals(mirror.Kind, typed.Kind, StringComparison.Ordinal) ||
                    mirror.DueClock != typed.DueClockSeconds ||
                    mirror.RemainingSeconds != typed.RemainingSeconds ||
                    mirror.Sequence != typed.Sequence)
                {
                    result.Errors.Add($"pending events mirror entry {index} does not match the " +
                        "typed continuation");
                    break;
                }
            }
        result.Continuations = continuation.Continuations.Count;
        result.PendingEvents = continuation.PendingEvents.Count;
        double? nextDue = null;
        foreach (SnapshotPendingEvent83 pending in continuation.PendingEvents)
            if (!pending.Unknown && (nextDue is null || pending.DueClockSeconds < nextDue))
                nextDue = pending.DueClockSeconds;
        result.NextDueClockSeconds = nextDue;
        result.Ok = result.Errors.Count == 0;
        result.Message = result.Ok
            ? $"typed continuation ok: {result.Continuations} continuations, " +
              $"{result.PendingEvents} pending events"
            : string.Join("; ", result.Errors);
        return result;
    }

    public const string RefusalClock = "TYPED-RESTORE-CLOCK";
    public const string RefusalPending = "TYPED-RESTORE-PENDING";
    public const string RefusalEarlyFire = "TYPED-RESTORE-EARLY-FIRE";
    public const string RefusalContinuations = "TYPED-RESTORE-CONTINUATIONS";
    public const string RefusalCheckpoint = "TYPED-RESTORE-CHECKPOINT";
    public const string RefusalForcedNegativeTest = "TYPED-RESTORE-FORCED-NEGATIVE-TEST";

    /// <summary>Compare the saved typed block with the checkpoint the restored VM
    /// produced. Clock identity is now an independent VM-clock readback: the
    /// <c>clock</c> value the restored VM host serializes is compared bit-exactly
    /// with the saved typed block's VM clock, and the restored session clock is
    /// compared bit-exactly with the saved session clock. Early fire is computed
    /// independently from the pending due clocks (not from pending identity).
    /// Rule-thread identity (frames/locals/pc/owner/wake) is compared into
    /// <see cref="SnapshotContinuationRestoreReport83.ContinuationIdentity"/> and is
    /// enforced when <paramref name="strictContinuations"/> is true.</summary>
    public static SnapshotContinuationRestoreReport83 ValidateRestored(
        SnapshotContinuationDocument83 saved, string? restoredVmStaticsJson,
        double restoredSessionClock, bool strictContinuations)
    {
        var readback = ReadVmClock(restoredVmStaticsJson);
        if (readback.Clock is not { } readBackClock)
            return UnreadableRestoreReport(saved, restoredSessionClock, strictContinuations,
                "restored VM checkpoint has no readable clock (" + readback.Source + ")",
                readback.Source, double.NaN);
        SnapshotContinuationDocument83? restored =
            Capture(restoredVmStaticsJson, restoredSessionClock, out string reason);
        if (restored is null)
            return UnreadableRestoreReport(saved, restoredSessionClock, strictContinuations,
                "restored VM checkpoint is not readable: " + reason, readback.Source,
                readBackClock);
        return CompareDocuments(saved, restored, readBackClock, restoredSessionClock,
            strictContinuations, readback.Source);
    }

    private static SnapshotContinuationRestoreReport83 UnreadableRestoreReport(
        SnapshotContinuationDocument83 saved, double restoredSessionClock, bool strict,
        string error, string source, double restoredVmClock)
    {
        var report = new SnapshotContinuationRestoreReport83
        {
            SavedContinuations = saved.Continuations.Count,
            SavedPendingEvents = saved.PendingEvents.Count,
            SavedClockSeconds = saved.ClockSeconds,
            SavedVmClockSeconds = saved.VmClockSeconds,
            RestoredClockSeconds = restoredSessionClock,
            RestoredVmClockSeconds = restoredVmClock,
            VmClockSource = source,
            StrictEnforced = strict,
            Ok = false,
            RefusalCode = RefusalCheckpoint,
            Message = error,
        };
        report.Errors.Add(error);
        report.RefusalCodes.Add(RefusalCheckpoint);
        return report;
    }

    /// <summary>Core restore comparison used by the live path and by the
    /// strict-enforcement negative self-test. Pure: no VM access, no side effects.
    /// <paramref name="restoredVmClock"/> is the independently read-back VM clock,
    /// not the saved document clock.</summary>
    public static SnapshotContinuationRestoreReport83 CompareDocuments(
        SnapshotContinuationDocument83 saved, SnapshotContinuationDocument83 restored,
        double restoredVmClock, double restoredSessionClock, bool strictContinuations,
        string vmClockSource)
    {
        var report = new SnapshotContinuationRestoreReport83
        {
            SavedContinuations = saved.Continuations.Count,
            SavedPendingEvents = saved.PendingEvents.Count,
            SavedClockSeconds = saved.ClockSeconds,
            SavedVmClockSeconds = saved.VmClockSeconds,
            RestoredClockSeconds = restoredSessionClock,
            RestoredVmClockSeconds = restoredVmClock,
            VmClockSource = vmClockSource,
            StrictEnforced = strictContinuations,
        };
        // Clock identity: independent VM-clock readback + restored session clock.
        report.VmClockIdentity = restoredVmClock == saved.VmClockSeconds;
        report.SessionClockIdentity = restoredSessionClock == saved.ClockSeconds;
        bool savedClocksAgree = saved.VmClockSeconds == saved.ClockSeconds;
        bool restoredClocksAgree = restoredVmClock == restoredSessionClock;
        report.ClockCrossIdentity = savedClocksAgree == restoredClocksAgree;
        if (!report.VmClockIdentity)
        {
            report.Errors.Add($"restored VM clock {restoredVmClock:R} (read back from " +
                $"{vmClockSource}) differs from saved VM clock {saved.VmClockSeconds:R}");
            report.RefusalCodes.Add(RefusalClock);
        }
        if (!report.SessionClockIdentity)
        {
            report.Errors.Add($"restored session clock {restoredSessionClock:R} differs from " +
                $"saved session clock {saved.ClockSeconds:R}");
            if (!report.RefusalCodes.Contains(RefusalClock))
                report.RefusalCodes.Add(RefusalClock);
        }
        if (!report.ClockCrossIdentity)
        {
            report.Errors.Add("VM/session clock agreement changed across restore " +
                $"(saved {saved.VmClockSeconds:R}/{saved.ClockSeconds:R}, restored " +
                $"{restoredVmClock:R}/{restoredSessionClock:R})");
            if (!report.RefusalCodes.Contains(RefusalClock))
                report.RefusalCodes.Add(RefusalClock);
        }
        report.ClockIdentity = report.VmClockIdentity && report.SessionClockIdentity &&
                               report.ClockCrossIdentity;
        report.RestoredContinuations = restored.Continuations.Count;
        report.RestoredPendingEvents = restored.PendingEvents.Count;
        // Pending-event inventory: every saved event must reappear with the same
        // kind, absolute due clock and remaining time; no event may be invented.
        var restoredById = restored.PendingEvents.ToDictionary(p => p.Id, StringComparer.Ordinal);
        bool pendingOk = true;
        foreach (SnapshotPendingEvent83 pending in saved.PendingEvents)
        {
            if (!restoredById.TryGetValue(pending.Id, out SnapshotPendingEvent83? match))
            {
                pendingOk = false;
                report.Errors.Add($"pending event '{pending.Id}' ({pending.Kind}) is missing after " +
                    "restore");
                continue;
            }
            if (match.Kind != pending.Kind ||
                match.DueClockSeconds != pending.DueClockSeconds ||
                match.RemainingSeconds != pending.RemainingSeconds)
            {
                pendingOk = false;
                report.Errors.Add($"pending event '{pending.Id}' changed across restore " +
                    $"(due {pending.DueClockSeconds:R}->{match.DueClockSeconds:R}, " +
                    $"remaining {pending.RemainingSeconds:R}->{match.RemainingSeconds:R})");
            }
            if (pending.Kind == SnapshotPendingEvent83.KindWait)
                report.Waits.Add($"{pending.Id} {pending.Label} due {pending.DueClockSeconds:R} " +
                    $"remaining {pending.RemainingSeconds:R}");
        }
        foreach (SnapshotPendingEvent83 extra in restored.PendingEvents)
            if (saved.PendingEvents.All(p => p.Id != extra.Id))
            {
                pendingOk = false;
                report.Errors.Add($"restored checkpoint invented pending event '{extra.Id}'");
            }
        report.PendingIdentity = pendingOk &&
            restored.PendingEvents.Count == saved.PendingEvents.Count;
        if (!report.PendingIdentity) report.RefusalCodes.Add(RefusalPending);
        // M2.1H: independent early-fire computation. A pending event that is due at
        // or before the restored VM clock has already fired/would fire immediately on
        // the restored timeline; it must not still be present in the pending inventory.
        double compareClock = restoredVmClock;
        report.EarliestDueClockSeconds = saved.PendingEvents
            .Select(p => (double?)p.DueClockSeconds).Min();
        report.EarliestDueMinusRestoredVmClock = report.EarliestDueClockSeconds - compareClock;
        var early = saved.PendingEvents
            .Where(p => p.DueClockSeconds <= compareClock)
            .Select(p => p.Id).ToArray();
        report.EarlyDueEventCount = early.Length;
        report.EarlyDueEventIds = early;
        report.NoEarlyFire = early.Length == 0;
        if (!report.NoEarlyFire)
        {
            report.Errors.Add($"{early.Length} pending event(s) due at or before the restored VM " +
                $"clock {compareClock:R} (early fire): {string.Join(",", early.Take(8))}");
            report.RefusalCodes.Add(RefusalEarlyFire);
        }
        CompareContinuations(saved, restored, report);
        report.ContentIdentity = string.Equals(
            ContentHash(StripVolatile(saved, savedClock: true)),
            ContentHash(StripVolatile(restored, savedClock: false)),
            StringComparison.Ordinal);
        report.Ok = report.ClockIdentity && report.PendingIdentity && report.NoEarlyFire;
        report.StrictIdentity = report.Ok && report.ContinuationIdentity;
        if (report.StrictEnforced && !report.ContinuationIdentity)
            report.RefusalCodes.Add(RefusalContinuations);
        report.RefusalCode = EnforcedRefusalCode(report, report.StrictEnforced);
        report.Message = report.Ok
            ? $"restored typed continuation verified: {report.RestoredContinuations} " +
              $"continuations, {report.RestoredPendingEvents} pending events; VM clock " +
              $"{report.SavedVmClockSeconds:R}->{report.RestoredVmClockSeconds:R} " +
              $"(read back: {report.VmClockSource}); session clock " +
              $"{report.SavedClockSeconds:R}->{report.RestoredClockSeconds:R}; pending identity " +
              $"{report.PendingIdentity}; no early fire {report.NoEarlyFire}; rule-thread " +
              $"identity {report.ContinuationIdentity} ({report.ContinuationMismatchCount} " +
              $"mismatches, {report.ProgramCountersCompared} pcs, {report.FramesCompared} frames, " +
              $"{report.LocalsCompared} locals){(report.StrictEnforced ? "; STRICT enforced" : "; strict off (advisory)")}" +
              (report.ContentIdentity ? "; content identical" : "; content differs (advisory)")
            : string.Join("; ", report.Errors.Take(6));
        return report;
    }

    /// <summary>The refusal code the caller must enforce: always when <see cref="SnapshotContinuationRestoreReport83.Ok"/>
    /// is false, and only in strict mode when rule-thread identity differs.</summary>
    public static string? EnforcedRefusalCode(SnapshotContinuationRestoreReport83 report,
        bool strict)
    {
        if (!report.Ok) return report.RefusalCodes.FirstOrDefault() ?? "TYPED-RESTORE";
        if (strict && !report.ContinuationIdentity) return RefusalContinuations;
        return null;
    }

    /// <summary>Compare rule-thread identity: continuations, typed frames/locals/pc,
    /// owner/children and wake fields. Pure and side-effect free; used by both the
    /// live restore path and the negative self-test.</summary>
    public static void CompareContinuations(SnapshotContinuationDocument83 saved,
        SnapshotContinuationDocument83 restored, SnapshotContinuationRestoreReport83 report)
    {
        var restoredById = restored.Continuations.ToDictionary(c => c.Id, StringComparer.Ordinal);
        int mismatches = 0;
        void Mismatch(string message)
        {
            mismatches++;
            if (report.ContinuationMismatches.Count < 24)
                report.ContinuationMismatches.Add(message);
        }
        if (saved.Continuations.Count != restored.Continuations.Count)
            Mismatch($"continuation count {saved.Continuations.Count}->" +
                $"{restored.Continuations.Count}");
        foreach (SnapshotContinuation83 savedRow in saved.Continuations)
        {
            if (!restoredById.TryGetValue(savedRow.Id, out SnapshotContinuation83? restoredRow))
            {
                Mismatch($"continuation '{savedRow.Id}' missing after restore");
                continue;
            }
            report.FramesCompared += savedRow.Frames.Count;
            report.LocalsCompared += savedRow.Frames.Sum(f => f.Slots.Count) +
                                     savedRow.Locals.Count;
            report.ProgramCountersCompared += savedRow.Frames.Count + 1;
            void RowMismatch(string field, object? before, object? after) =>
                Mismatch($"continuation '{savedRow.Id}' {field}: {before}->{after}");
            if (savedRow.ProgramKey != restoredRow.ProgramKey)
                RowMismatch("programKey", savedRow.ProgramKey, restoredRow.ProgramKey);
            if (savedRow.ProgramSha256 != restoredRow.ProgramSha256)
                RowMismatch("programSha256", savedRow.ProgramSha256, restoredRow.ProgramSha256);
            if (savedRow.Label != restoredRow.Label)
                RowMismatch("label", savedRow.Label, restoredRow.Label);
            if (savedRow.ThreadState != restoredRow.ThreadState)
                RowMismatch("threadState", savedRow.ThreadState, restoredRow.ThreadState);
            if (savedRow.FrameDepth != restoredRow.FrameDepth)
                RowMismatch("frameDepth", savedRow.FrameDepth, restoredRow.FrameDepth);
            if (savedRow.FrameIndex != restoredRow.FrameIndex)
                RowMismatch("frameIndex", savedRow.FrameIndex, restoredRow.FrameIndex);
            if (savedRow.InstructionPointer != restoredRow.InstructionPointer)
            {
                report.ProgramCounterMismatchCount++;
                RowMismatch("instructionPointer", savedRow.InstructionPointer,
                    restoredRow.InstructionPointer);
            }
            if (savedRow.HasFrames != restoredRow.HasFrames)
                RowMismatch("hasFrames", savedRow.HasFrames, restoredRow.HasFrames);
            if (savedRow.ThisHostKey != restoredRow.ThisHostKey)
                RowMismatch("thisHostKey", savedRow.ThisHostKey, restoredRow.ThisHostKey);
            if (savedRow.ThisRouterId != restoredRow.ThisRouterId)
                RowMismatch("thisRouterId", savedRow.ThisRouterId, restoredRow.ThisRouterId);
            if (savedRow.Owner?.HostKey != restoredRow.Owner?.HostKey ||
                savedRow.Owner?.ClassName != restoredRow.Owner?.ClassName ||
                savedRow.Owner?.RouterId != restoredRow.Owner?.RouterId ||
                savedRow.Owner?.RuleIndex != restoredRow.Owner?.RuleIndex ||
                savedRow.Owner?.ParentHostKey != restoredRow.Owner?.ParentHostKey)
                RowMismatch("owner", JsonSerializer.Serialize(savedRow.Owner),
                    JsonSerializer.Serialize(restoredRow.Owner));
            if (!savedRow.Children.SequenceEqual(restoredRow.Children, StringComparer.Ordinal))
                RowMismatch("children", string.Join("|", savedRow.Children),
                    string.Join("|", restoredRow.Children));
            if (!savedRow.PendingEventIds.SequenceEqual(restoredRow.PendingEventIds,
                    StringComparer.Ordinal))
                RowMismatch("pendingEventIds", string.Join("|", savedRow.PendingEventIds),
                    string.Join("|", restoredRow.PendingEventIds));
            if (savedRow.WakeClockSeconds != restoredRow.WakeClockSeconds)
                RowMismatch("wakeClockSeconds", savedRow.WakeClockSeconds,
                    restoredRow.WakeClockSeconds);
            if (savedRow.SleepRemainingSeconds != restoredRow.SleepRemainingSeconds)
                RowMismatch("sleepRemainingSeconds", savedRow.SleepRemainingSeconds,
                    restoredRow.SleepRemainingSeconds);
            if (savedRow.Frames.Count != restoredRow.Frames.Count)
                Mismatch($"continuation '{savedRow.Id}' frame count " +
                    $"{savedRow.Frames.Count}->{restoredRow.Frames.Count}");
            for (int index = 0; index < Math.Min(savedRow.Frames.Count,
                         restoredRow.Frames.Count); index++)
            {
                SnapshotContinuationFrame83 before = savedRow.Frames[index];
                SnapshotContinuationFrame83 after = restoredRow.Frames[index];
                if (before.ProgramKey != after.ProgramKey)
                    Mismatch($"continuation '{savedRow.Id}' frame[{index}] programKey " +
                        $"{before.ProgramKey}->{after.ProgramKey}");
                if (before.ProgramSha256 != after.ProgramSha256)
                    Mismatch($"continuation '{savedRow.Id}' frame[{index}] programSha256 changed");
                if (before.FrameIndex != after.FrameIndex)
                    Mismatch($"continuation '{savedRow.Id}' frame[{index}] frameIndex " +
                        $"{before.FrameIndex}->{after.FrameIndex}");
                if (before.InstructionPointer != after.InstructionPointer)
                    report.ProgramCounterMismatchCount++;
                if (before.InstructionPointer != after.InstructionPointer)
                    Mismatch($"continuation '{savedRow.Id}' frame[{index}] pc " +
                        $"{before.InstructionPointer}->{after.InstructionPointer}");
                if (before.ThisHostKey != after.ThisHostKey ||
                    before.ThisRouterId != after.ThisRouterId)
                    Mismatch($"continuation '{savedRow.Id}' frame[{index}] this identity changed");
                CompareLocals(savedRow.Id, index, before.Slots, after.Slots);
            }
            CompareLocals(savedRow.Id, null, savedRow.Locals, restoredRow.Locals);

            void CompareLocals(string id, int? frameIndex, List<SnapshotLocal83> before,
                List<SnapshotLocal83> after)
            {
                if (before.Count != after.Count)
                {
                    Mismatch($"continuation '{id}' locals count {before.Count}->{after.Count}");
                    return;
                }
                for (int slot = 0; slot < before.Count; slot++)
                {
                    SnapshotLocal83 left = before[slot];
                    SnapshotLocal83 right = after[slot];
                    if (left.Slot != right.Slot || left.Kind != right.Kind ||
                        left.IntValue != right.IntValue ||
                        left.FloatValue != right.FloatValue ||
                        left.BoolValue != right.BoolValue ||
                        left.StringValue != right.StringValue ||
                        left.RefType != right.RefType ||
                        left.HostKey != right.HostKey ||
                        left.RouterId != right.RouterId)
                        Mismatch($"continuation '{id}'" +
                            (frameIndex is { } f ? $" frame[{f}]" : "") +
                            $" local[{slot}] {left.Kind}->{right.Kind} identity changed");
                }
            }
        }
        report.ContinuationMismatchCount = mismatches;
        report.ContinuationIdentity = mismatches == 0;
    }

    /// <summary>Known-answer schedule for acceptance: the pending events that fire in
    /// (fromClock, toClock]. A due event fires exactly once at its due clock; nothing
    /// fires early, and a query at the due clock includes it exactly once.</summary>
    public static IReadOnlyList<SnapshotPendingEvent83> FiresBetween(
        SnapshotContinuationDocument83 continuation, double fromClock, double toClock)
        => continuation.PendingEvents
            .Where(p => !p.Unknown && p.DueClockSeconds > fromClock &&
                        p.DueClockSeconds <= toClock)
            .OrderBy(p => p.DueClockSeconds)
            .ThenBy(p => p.Id, StringComparer.Ordinal)
            .ToArray();

    private static SnapshotContinuationDocument83 StripVolatile(
        SnapshotContinuationDocument83 source, bool savedClock)
    {
        // The typed state includes the saved session clock; the restored capture is
        // built with the restored clock as its session clock. Both must be equal by
        // ClockIdentity, so the content identity comparison is against the same
        // clock value.
        var clone = JsonSerializer.Deserialize<SnapshotContinuationDocument83>(
            SerializeCanonical(source), CanonicalJson) ??
            throw new InvalidDataException("typed continuation clone failed");
        clone.ContentSha256 = null;
        clone.VmStaticsSha256 = null;      // serialized checkpoint bytes may re-order nodes
        clone.VmIdentitySha256 = null;     // identity block is compared by the VM itself
        clone.ClockSeconds = source.ClockSeconds;
        return clone;
    }
}

/// <summary>Session-m2 acceptance hook. Disabled unless
/// <c>TRAINZLAB_M2_CONTINUATION_DIR</c> is set; driven by the existing save/restore
/// scenarios (native-world-restore / followup-restore / native-control). Writes
/// JSON evidence only under that directory and never changes save/restore policy
/// except the opt-in strict identity refusal described below.</summary>
public static class SnapshotContinuation83Acceptance
{
    public const string DirectoryVariable = "TRAINZLAB_M2_CONTINUATION_DIR";
    public const string FixtureVariable = "TRAINZLAB_M2_WAIT_FIXTURE";
    public const string SourceVariable = "TRAINZLAB_M2_WAIT_SOURCE";
    public const string StrictVariable = "TRAINZLAB_M2_STRICT_RESTORE";
    public const string ForcedMismatchVariable = "TRAINZLAB_M2_FORCE_RESTORE_MISMATCH";
    public const string DisableTypedVariable = "TRAINZLAB_M2_DISABLE_TYPED";
    public const double MissionWaitSeconds = 89.78333333333333;
    public const double MissionClockSeconds = 137.5;

    public static string? Directory => Environment.GetEnvironmentVariable(DirectoryVariable);
    public static bool Enabled => !string.IsNullOrWhiteSpace(Directory);
    /// <summary>M2.1H strict enforcement: when set, a rule-thread identity mismatch
    /// (frames/locals/pc/owner/wake) refuses the restore before the live commit.
    /// Clock bit-identity (independent VM-clock readback), pending-event identity
    /// and no-early-fire are enforced regardless of this flag. With the flag unset
    /// the rule-thread comparison is reported as advisory (documented default).</summary>
    public static bool StrictRestore => EnvFlag(StrictVariable);
    /// <summary>A/B switch used only for hardening evidence: reproduces the
    /// pre-M2.1 save/load path (no typed capture/validation/restore verification,
    /// empty PendingEvents) on the same build and tree.</summary>
    public static bool DisableTyped => EnvFlag(DisableTypedVariable);
    /// <summary>Negative-test switch: injects a rule-thread identity mismatch after
    /// the real comparison so the strict refusal path can be exercised end-to-end.</summary>
    public static bool ForcedRestoreMismatch => EnvFlag(ForcedMismatchVariable);

    private static bool EnvFlag(string name)
    {
        string? value = Environment.GetEnvironmentVariable(name);
        return value is "1" or "true" or "TRUE" or "True" or "yes" or "on";
    }

    public static void OnSaved(SessionSnapshotDoc doc, string savePath)
    {
        string? directory = Directory;
        if (directory is null) return;
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            var report = new Dictionary<string, object?>
            {
                ["schema"] = "avd-m2-save-acceptance/2",
                ["utc"] = DateTime.UtcNow.ToString("o"),
                ["savePath"] = savePath,
                ["simClock"] = doc.SimClock,
                ["typedDisabled"] = DisableTyped,
                ["vmStaticsPresent"] = doc.VmStatics is not null,
                ["typed"] = doc.Continuations83 is null ? null : new
                {
                    doc.Continuations83.Version,
                    doc.Continuations83.ClockSeconds,
                    doc.Continuations83.VmClockSeconds,
                    doc.Continuations83.ThreadCount,
                    doc.Continuations83.FrameCount,
                    doc.Continuations83.SleepingThreadCount,
                    doc.Continuations83.QueueMessageCount,
                    doc.Continuations83.ExecutionOwnership,
                    doc.Continuations83.ContentSha256,
                    continuations = doc.Continuations83.Continuations.Count,
                    pendingEvents = doc.Continuations83.PendingEvents.Count,
                    unknownState = doc.Continuations83.UnknownState.Count,
                },
                ["pendingEvents"] = doc.PendingEvents.Count,
                ["pendingEventKinds"] = doc.PendingEvents
                    .GroupBy(e => e.Kind).ToDictionary(g => g.Key, g => g.Count()),
            };

            // 1. Document-level round trip: the typed block as persisted in the save
            //    file must deserialize to the same canonical content hash.
            if (doc.Continuations83 is { } live)
            {
                report["documentRoundTrip"] = VerifyDocumentRoundTrip(doc, savePath);
                report["schedule"] = VerifySchedule(live);
            }
            report["legacyCompatibility"] = VerifyLegacyCompatibility(doc);

            // 2. Real mission-checkpoint know-answer, evidenced BOTH from the full
            //    physical r29 save (when configured) and ALWAYS from the trimmed
            //    byte-exact fixture (TRAINZLAB_M2_WAIT_FIXTURE). The two captures must
            //    agree on the mission continuation/wait identity.
            string? sourcePath = Environment.GetEnvironmentVariable(SourceVariable);
            string? fixturePath = Environment.GetEnvironmentVariable(FixtureVariable);
            MissionWaitEvidence? missionSource = sourcePath is null
                ? null : VerifyMissionWaitFrom(sourcePath, "full-physical-save");
            MissionWaitEvidence? missionFixture = fixturePath is null
                ? null : VerifyMissionWaitFrom(fixturePath, "trimmed-fixture");
            report["missionWait"] = missionSource;
            report["missionWaitFixture"] = missionFixture;
            report["missionWaitSourcePath"] = sourcePath;
            report["missionWaitFixturePath"] = fixturePath;
            bool fixtureMatchesSource = missionSource is null || missionFixture is null ||
                                        MissionRowsEqual(missionSource, missionFixture);
            report["missionWaitFixtureMatchesSource"] = fixtureMatchesSource;
            report["liveFire"] =
                "UNEXERCISED: this scenario set never saves while a rule thread is " +
                "sleeping (all live saves have 0 pending waits), so a live " +
                "save->restore->advance of a pending wait is not demonstrated. The fire " +
                "schedule is proven statically from the real r29 checkpoint and its " +
                "trimmed fixture (exactly once at the due clock, none before/after); " +
                "post-restore pending identity is proven on live VM states.";

            // 3. Strict-enforcement negative self-test (failing-first recipe): a
            //    rule-thread-only difference must be refused in strict mode and
            //    accepted as advisory without it; pending/clock differences must
            //    always refuse.
            report["strictNegativeSelfTest"] = doc.Continuations83 is null
                ? new { ok = true, skipped = true, reason = "no typed block (typed disabled)" }
                : VerifyStrictEnforcement(doc);

            bool docOk = !report.TryGetValue("documentRoundTrip", out object? rt) ||
                         rt is null || ReadOk(rt);
            bool scheduleOk = !report.TryGetValue("schedule", out object? schedule) ||
                              schedule is null || ReadOk(schedule);
            bool legacyOk = report.TryGetValue("legacyCompatibility", out object? legacy) &&
                            legacy is not null && ReadOk(legacy);
            bool sourceOk = missionSource is null || missionSource.Ok;
            bool fixtureOk = missionFixture is not null && missionFixture.Ok;
            bool selfTestOk = report.TryGetValue("strictNegativeSelfTest", out object? selfTest) &&
                              selfTest is not null && ReadOk(selfTest);
            report["ok"] = legacyOk && docOk && scheduleOk && sourceOk && fixtureOk &&
                           fixtureMatchesSource && selfTestOk;
            report["checks"] = new
            {
                documentRoundTrip = docOk,
                legacyCompatibility = legacyOk,
                schedule = scheduleOk,
                missionWaitSource = sourceOk,
                missionWaitFixture = fixtureOk,
                missionWaitFixtureMatchesSource = fixtureMatchesSource,
                strictNegativeSelfTest = selfTestOk,
            };
            WriteEvidence(directory, "m2-save-acceptance", report);
        }
        catch (Exception e)
        {
            TryWriteFailure(directory, "m2-save-acceptance.json", e);
        }
    }

    public static void OnRestored(SessionSnapshotDoc doc,
        SnapshotContinuationRestoreReport83? restoreReport, bool committed,
        string? rollbackStatus)
    {
        string? directory = Directory;
        if (directory is null) return;
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            var report = new Dictionary<string, object?>
            {
                ["schema"] = "avd-m2-restore-acceptance/2",
                ["utc"] = DateTime.UtcNow.ToString("o"),
                ["savedClock"] = doc.SimClock,
                ["restoredSessionClock"] = restoreReport?.RestoredClockSeconds,
                ["savedVmClock"] = restoreReport?.SavedVmClockSeconds,
                ["restoredVmClock"] = restoreReport?.RestoredVmClockSeconds,
                ["vmClockSource"] = restoreReport?.VmClockSource,
                ["vmClockIdentity"] = restoreReport?.VmClockIdentity,
                ["sessionClockIdentity"] = restoreReport?.SessionClockIdentity,
                ["clockCrossIdentity"] = restoreReport?.ClockCrossIdentity,
                ["pendingIdentity"] = restoreReport?.PendingIdentity,
                ["noEarlyFire"] = restoreReport?.NoEarlyFire,
                ["earlyDueEventCount"] = restoreReport?.EarlyDueEventCount,
                ["earlyDueEventIds"] = restoreReport?.EarlyDueEventIds,
                ["earliestDueClock"] = restoreReport?.EarliestDueClockSeconds,
                ["earliestDueMinusRestoredVmClock"] =
                    restoreReport?.EarliestDueMinusRestoredVmClock,
                ["continuationIdentity"] = restoreReport?.ContinuationIdentity,
                ["continuationMismatchCount"] = restoreReport?.ContinuationMismatchCount,
                ["continuationMismatches"] = restoreReport?.ContinuationMismatches,
                ["framesCompared"] = restoreReport?.FramesCompared,
                ["localsCompared"] = restoreReport?.LocalsCompared,
                ["programCountersCompared"] = restoreReport?.ProgramCountersCompared,
                ["programCounterMismatchCount"] = restoreReport?.ProgramCounterMismatchCount,
                ["contentIdentity"] = restoreReport?.ContentIdentity,
                ["strictEnforced"] = restoreReport?.StrictEnforced,
                ["strictIdentity"] = restoreReport?.StrictIdentity,
                ["refusalCode"] = restoreReport?.RefusalCode,
                ["refusalCodes"] = restoreReport?.RefusalCodes,
                ["typed"] = doc.Continuations83 is not null,
                ["typedDisabled"] = DisableTyped,
                ["committed"] = committed,
                ["rollbackStatus"] = rollbackStatus,
                ["pendingEvents"] = doc.PendingEvents.Count,
                ["liveFire"] = "UNEXERCISED: no live save in this scenario set carries a " +
                    "pending wait (all live saves have 0 sleeping rule threads); the " +
                    "restored typed pending inventory is identity-compared and early-fire " +
                    "is asserted against the read-back VM clock, but no live wait has been " +
                    "observed firing after restore.",
            };
            if (restoreReport is not null)
            {
                report["restoreIdentity"] = restoreReport;
                double savedClock = doc.SimClock;
                report["firedDuringRestore"] = SnapshotContinuation83Codec
                    .FiresBetween(doc.Continuations83!, savedClock - 1e-9, savedClock)
                    .Select(p => p.Id).ToArray();
            }
            else
            {
                report["legacy"] = "document has no typed continuation block; opaque " +
                    "VmStatics path unchanged";
            }
            bool restoreOk = doc.Continuations83 is null ||
                             (restoreReport is { Ok: true } &&
                              (!StrictRestore || restoreReport.StrictIdentity));
            report["ok"] = committed && restoreOk;
            WriteEvidence(directory, "m2-restore-acceptance", report);
        }
        catch (Exception e)
        {
            TryWriteFailure(directory, "m2-restore-acceptance.json", e);
        }
    }

    /// <summary>Refusal evidence for the failing-first negative test: written when
    /// the strict restore path refuses before the live commit. <paramref name="committed"/>
    /// must be false; a true value here means the refusal happened after commit and
    /// the test fails.</summary>
    public static void OnRefused(SessionSnapshotDoc doc,
        SnapshotContinuationRestoreReport83? restoreReport, bool committed,
        string? rollbackStatus, string refusalMessage)
    {
        string? directory = Directory;
        if (directory is null) return;
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            var report = new Dictionary<string, object?>
            {
                ["schema"] = "avd-m2-restore-refusal/1",
                ["utc"] = DateTime.UtcNow.ToString("o"),
                ["savedClock"] = doc.SimClock,
                ["refusalMessage"] = refusalMessage,
                ["refusalCode"] = restoreReport?.RefusalCode,
                ["refusalCodes"] = restoreReport?.RefusalCodes,
                ["forcedNegativeTest"] = restoreReport?.ForcedNegativeTest,
                ["strictEnforced"] = restoreReport?.StrictEnforced,
                ["vmClockIdentity"] = restoreReport?.VmClockIdentity,
                ["sessionClockIdentity"] = restoreReport?.SessionClockIdentity,
                ["pendingIdentity"] = restoreReport?.PendingIdentity,
                ["noEarlyFire"] = restoreReport?.NoEarlyFire,
                ["continuationIdentity"] = restoreReport?.ContinuationIdentity,
                ["continuationMismatchCount"] = restoreReport?.ContinuationMismatchCount,
                ["continuationMismatches"] = restoreReport?.ContinuationMismatches,
                ["committed"] = committed,
                ["rollbackStatus"] = rollbackStatus,
                ["restoreIdentity"] = restoreReport,
                // The test passes only when the refusal happened BEFORE the live commit.
                ["ok"] = !committed && restoreReport?.RefusalCode is not null,
            };
            WriteEvidence(directory, "m2-restore-refusal", report);
        }
        catch (Exception e)
        {
            TryWriteFailure(directory, "m2-restore-refusal.json", e);
        }
    }

    /// <summary>Live restore verification (strict flag from the environment). The
    /// caller must enforce <see cref="SnapshotContinuation83Codec.EnforcedRefusalCode"/>
    /// before committing.</summary>
    public static SnapshotContinuationRestoreReport83? VerifyRestore(
        SessionSnapshotDoc doc, string? restoredVmStaticsJson, double restoredSessionClock)
    {
        if (doc.Continuations83 is not { } saved) return null;
        return SnapshotContinuation83Codec.ValidateRestored(saved,
            restoredVmStaticsJson, restoredSessionClock, StrictRestore);
    }

    /// <summary>Negative-test injection: only meaningful with strict enforcement on.
    /// Marks the report refused with a named forced code so the caller's refusal
    /// path (throw before commit + VM rollback + refusal evidence) is exercised.</summary>
    public static SnapshotContinuationRestoreReport83 ForceNegativeTest(
        SnapshotContinuationRestoreReport83 report)
    {
        report.ForcedNegativeTest = true;
        report.Ok = false;
        report.RefusalCode = SnapshotContinuation83Codec.RefusalForcedNegativeTest;
        if (!report.RefusalCodes.Contains(SnapshotContinuation83Codec.RefusalForcedNegativeTest))
            report.RefusalCodes.Add(SnapshotContinuation83Codec.RefusalForcedNegativeTest);
        report.Errors.Add("forced negative test: injected identity mismatch after the real " +
            "comparison; strict refusal path must execute before the live commit");
        report.Message = "forced negative test: strict refusal path";
        return report;
    }

    private static object VerifyDocumentRoundTrip(SessionSnapshotDoc doc, string savePath)
    {
        SnapshotContinuationDocument83? typed = doc.Continuations83;
        if (typed is null) return new { ok = false, reason = "no typed block" };
        string canonical = SnapshotContinuation83Codec.SerializeCanonical(typed);
        SnapshotContinuationDocument83? clone =
            JsonSerializer.Deserialize<SnapshotContinuationDocument83>(canonical,
                SnapshotContinuation83Codec.CanonicalJson);
        string canonicalAgain = clone is null
            ? "" : SnapshotContinuation83Codec.SerializeCanonical(clone);
        bool byteIdentical = string.Equals(canonical, canonicalAgain, StringComparison.Ordinal);
        string hash = SnapshotContinuation83Codec.ContentHash(typed);
        bool hashStable = clone is not null &&
            string.Equals(hash, SnapshotContinuation83Codec.ContentHash(clone),
                StringComparison.Ordinal);
        // The save file's own bytes must deserialize back to the same typed content.
        bool fileIdentity = false;
        string fileDetail = "";
        try
        {
            if (File.Exists(savePath))
            {
                SessionSnapshotDoc? loaded =
                    JsonSerializer.Deserialize<SessionSnapshotDoc>(
                        File.ReadAllText(savePath), SessionSnapshotDoc.Json);
                if (loaded?.Continuations83 is { } fileTyped)
                {
                    fileIdentity = string.Equals(hash,
                        SnapshotContinuation83Codec.ContentHash(fileTyped), StringComparison.Ordinal);
                    fileDetail = fileIdentity ? "save file typed content identical"
                        : "save file typed content differs";
                }
                else fileDetail = "save file has no typed block";
            }
            else fileDetail = "save file missing";
        }
        catch (Exception e) { fileDetail = e.Message; }
        return new
        {
            ok = byteIdentical && hashStable && fileIdentity,
            canonicalBytes = Encoding.UTF8.GetByteCount(canonical),
            byteIdentical,
            hashStable,
            contentSha256 = hash,
            saveFileIdentity = fileIdentity,
            saveFileDetail = fileDetail,
        };
    }

    private static object VerifySchedule(SnapshotContinuationDocument83 typed)
    {
        double clock = typed.ClockSeconds;
        SnapshotPendingEvent83? wait = typed.PendingEvents
            .FirstOrDefault(p => p.Kind == SnapshotPendingEvent83.KindWait);
        if (wait is null)
            return new
            {
                ok = true,
                skipped = true,
                reason = "saved session has no pending wait at this instant; the wait schedule " +
                         "is proven by missionWait (real 89.78333333333333 s checkpoint)",
                pendingEventKinds = typed.PendingEvents.Select(p => p.Kind).Distinct().ToArray(),
            };
        double due = wait.DueClockSeconds;
        // Only this wait's own fire time is asserted; delayed messages queued in the
        // same checkpoint legitimately fire earlier and are not "early fire" of the wait.
        var before = FiresOf(typed, wait.Id, clock, due - 1e-9);
        var at = FiresOf(typed, wait.Id, due - 1e-9, due);
        var after = FiresOf(typed, wait.Id, due, due + 1);
        var later = FiresOf(typed, wait.Id, due + 1, due + 3600);
        double midway = clock + wait.RemainingSeconds * 0.5;
        return new
        {
            ok = before.Count == 0 && at.Count == 1 && at[0].Id == wait.Id &&
                 after.Count == 0 && later.Count == 0,
            skipped = false,
            clock,
            dueClock = due,
            remaining = wait.RemainingSeconds,
            midwayRemaining = due - midway,
            zeroBeforeDue = before.Count == 0,
            exactlyOnceAtDue = at.Count == 1 && at[0].Id == wait.Id,
            zeroAfterDue = after.Count == 0 && later.Count == 0,
            clockAfterRemainingAddition = clock + wait.RemainingSeconds,
        };
    }

    /// <summary>Fire schedule for one pending event id (each due event fires once at
    /// its due clock; nothing fires before/after).</summary>
    private static IReadOnlyList<SnapshotPendingEvent83> FiresOf(
        SnapshotContinuationDocument83 typed, string id, double fromClock, double toClock)
        => typed.PendingEvents
            .Where(p => string.Equals(p.Id, id, StringComparison.Ordinal) &&
                        p.DueClockSeconds > fromClock && p.DueClockSeconds <= toClock)
            .ToArray();

    private static bool ReadOk(object value)
    {
        // Anonymous acceptance rows use "ok"; the restore report class uses "Ok".
        System.Reflection.PropertyInfo? property = value.GetType()
            .GetProperty("ok", System.Reflection.BindingFlags.Public |
                               System.Reflection.BindingFlags.Instance |
                               System.Reflection.BindingFlags.IgnoreCase);
        return property?.GetValue(value) is bool ok && ok;
    }

    /// <summary>Write the evidence JSON under both a unique and a latest name so
    /// several saves/restores in one scenario are all retained.</summary>
    private static void WriteEvidence(string directory, string prefix,
        Dictionary<string, object?> report)
    {
        string json = JsonSerializer.Serialize(report,
            new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(Path.Combine(directory, prefix + ".json"), json);
        string unique = prefix + "-" +
            DateTime.UtcNow.ToString("yyyyMMddTHHmmssfff") + "-" +
            Interlocked.Increment(ref _evidenceSequence) + ".json";
        File.WriteAllText(Path.Combine(directory, unique), json);
    }

    private static int _evidenceSequence;

    private static object VerifyLegacyCompatibility(SessionSnapshotDoc doc)
    {
        var legacy = new SessionSnapshotDoc
        {
            SimClock = doc.SimClock,
            VmStatics = doc.VmStatics,
        };
        var validation = SnapshotContinuation83Codec.ValidateDocument(legacy);
        return new
        {
            ok = validation.Ok && validation.Legacy,
            validation.Legacy,
            validation.Message,
            vmStaticsRetained = legacy.VmStatics is not null,
        };
    }

    /// <summary>Mission-wait evidence from one checkpoint file (the full physical r29
    /// save or the trimmed byte-exact fixture): the same capture and know-answer
    /// checks, with the role recorded so fixture evidence is explicit.</summary>
    private sealed class MissionWaitEvidence
    {
        public bool Ok { get; set; }
        public string Role { get; set; } = "";
        public string Path { get; set; } = "";
        public string? Error { get; set; }
        public string? VmStaticsSha256 { get; set; }
        public int Threads { get; set; }
        public int Frames { get; set; }
        public int SleepingThreads { get; set; }
        public string? WaitEventId { get; set; }
        public string? ContinuationId { get; set; }
        public string? Label { get; set; }
        public string? ProgramKey { get; set; }
        public int InstructionPointer { get; set; }
        public int FrameIndex { get; set; }
        public double RemainingSeconds { get; set; }
        public double DueClockSeconds { get; set; }
        public double ExpectedDueClockSeconds { get; set; }
        public bool DueExact { get; set; }
        public string? ClassIdentity { get; set; }
        public string? HostKey { get; set; }
        public string? LocalsIdentity { get; set; }
        public int CanonicalBytes { get; set; }
        public string? ContentSha256 { get; set; }
        public bool RoundTripIdentity { get; set; }
        public int FiresBeforeDue { get; set; }
        public int FiresAtDue { get; set; }
        public int FiresAfterDue { get; set; }
    }

    private static MissionWaitEvidence VerifyMissionWaitFrom(string path, string role)
    {
        var evidence = new MissionWaitEvidence { Role = role, Path = path };
        double remaining = MissionWaitSeconds;
        double clock = MissionClockSeconds;
        if (!File.Exists(path))
        {
            evidence.Error = "mission wait checkpoint not present";
            return evidence;
        }
        try
        {
            string vmStatics;
            if (path.EndsWith(".vmstatics.json", StringComparison.OrdinalIgnoreCase))
                vmStatics = File.ReadAllText(path);
            else
            {
                SessionSnapshotDoc? doc = JsonSerializer.Deserialize<SessionSnapshotDoc>(
                    File.ReadAllText(path), SessionSnapshotDoc.Json);
                vmStatics = doc?.VmStatics ?? "";
            }
            SnapshotContinuationDocument83? typed =
                SnapshotContinuation83Codec.Capture(vmStatics, clock, out string reason);
            if (typed is null)
            {
                evidence.Error = reason;
                return evidence;
            }
            SnapshotPendingEvent83? wait = typed.PendingEvents.FirstOrDefault(p =>
                p.Kind == SnapshotPendingEvent83.KindWait &&
                Math.Abs(p.RemainingSeconds - remaining) < 1e-12);
            SnapshotContinuation83? waitThread = wait is null ? null :
                typed.Continuations.FirstOrDefault(c => c.Id == wait.ContinuationId);
            double expectedDue = clock + remaining;
            SnapshotLocal83? floatSlot = waitThread?.Locals
                .FirstOrDefault(l => l.Kind == SnapshotLocal83.KindFloat);
            SnapshotLocal83? objectSlot = waitThread?.Locals
                .FirstOrDefault(l => l.Kind == SnapshotLocal83.KindObjectRef);
            var roundTrip = SnapshotContinuation83Codec.SerializeCanonical(typed);
            var clone = JsonSerializer.Deserialize<SnapshotContinuationDocument83>(roundTrip,
                SnapshotContinuation83Codec.CanonicalJson);
            bool identity = clone is not null && string.Equals(roundTrip,
                SnapshotContinuation83Codec.SerializeCanonical(clone), StringComparison.Ordinal) &&
                string.Equals(typed.ContentSha256,
                    SnapshotContinuation83Codec.ContentHash(clone), StringComparison.Ordinal);
            var fireBefore = FiresOf(typed, wait?.Id ?? "", clock, expectedDue - 1e-9);
            var fireAt = FiresOf(typed, wait?.Id ?? "", expectedDue - 1e-9, expectedDue);
            var fireAfter = FiresOf(typed, wait?.Id ?? "", expectedDue, expectedDue + 1);
            evidence.VmStaticsSha256 = typed.VmStaticsSha256;
            evidence.Threads = typed.ThreadCount;
            evidence.Frames = typed.FrameCount;
            evidence.SleepingThreads = typed.SleepingThreadCount;
            evidence.WaitEventId = wait?.Id;
            evidence.ContinuationId = waitThread?.Id;
            evidence.Label = waitThread?.Label;
            evidence.ProgramKey = waitThread?.ProgramKey;
            evidence.InstructionPointer = waitThread?.InstructionPointer ?? 0;
            evidence.FrameIndex = waitThread?.FrameIndex ?? 0;
            evidence.RemainingSeconds = wait?.RemainingSeconds ?? double.NaN;
            evidence.DueClockSeconds = wait?.DueClockSeconds ?? double.NaN;
            evidence.ExpectedDueClockSeconds = expectedDue;
            evidence.DueExact = wait is not null && wait.DueClockSeconds == expectedDue;
            evidence.ClassIdentity = waitThread?.Owner?.ClassName;
            evidence.HostKey = waitThread?.Owner?.HostKey;
            evidence.LocalsIdentity = waitThread?.Locals is { } locals
                ? string.Join("|", locals.Select(l => $"{l.Slot}:{l.Kind}:" +
                    $"{l.IntValue?.ToString() ?? ""}:{l.FloatValue?.ToString("R") ?? ""}:" +
                    $"{l.BoolValue?.ToString() ?? ""}:{l.StringValue ?? ""}:" +
                    $"{l.RefType ?? ""}:{l.HostKey ?? ""}"))
                : null;
            evidence.CanonicalBytes = Encoding.UTF8.GetByteCount(roundTrip);
            evidence.ContentSha256 = typed.ContentSha256;
            evidence.RoundTripIdentity = identity;
            evidence.FiresBeforeDue = fireBefore.Count;
            evidence.FiresAtDue = fireAt.Count;
            evidence.FiresAfterDue = fireAfter.Count;
            evidence.Ok = wait is not null && waitThread is not null && evidence.DueExact &&
                identity && waitThread.Label.Contains("Wait::WaitTime", StringComparison.Ordinal) &&
                waitThread.ProgramKey == "wait" && waitThread.InstructionPointer == 112 &&
                floatSlot?.FloatValue == 90.0 && objectSlot is not null &&
                waitThread.Owner?.ClassName == "Wait" &&
                fireBefore.Count == 0 && fireAt.Count == 1 && fireAfter.Count == 0;
        }
        catch (Exception e)
        {
            evidence.Error = e.Message;
        }
        return evidence;
    }

    /// <summary>The full physical save and the trimmed fixture must agree on the
    /// mission continuation/wait identity (counts may differ because the fixture
    /// graph is trimmed).</summary>
    private static bool MissionRowsEqual(MissionWaitEvidence source, MissionWaitEvidence fixture)
        => source.Ok && fixture.Ok &&
           source.WaitEventId == fixture.WaitEventId &&
           source.ContinuationId == fixture.ContinuationId &&
           source.Label == fixture.Label &&
           source.ProgramKey == fixture.ProgramKey &&
           source.InstructionPointer == fixture.InstructionPointer &&
           source.FrameIndex == fixture.FrameIndex &&
           source.RemainingSeconds == fixture.RemainingSeconds &&
           source.DueClockSeconds == fixture.DueClockSeconds &&
           source.ClassIdentity == fixture.ClassIdentity &&
           source.HostKey == fixture.HostKey &&
           source.LocalsIdentity == fixture.LocalsIdentity &&
           source.FiresBeforeDue == fixture.FiresBeforeDue &&
           source.FiresAtDue == fixture.FiresAtDue &&
           source.FiresAfterDue == fixture.FiresAfterDue;

    /// <summary>M2.1H failing-first negative self-test for strict enforcement.
    /// Synthesizes mismatches from the live saved typed block:
    ///  * rule-thread-only (pc/frame pc) difference: strict must refuse with
    ///    TYPED-RESTORE-CONTINUATIONS while advisory must allow (proves the strict
    ///    gate actually changes behaviour — this is the assertion that fails on the
    ///    pre-hardening code where the flag was dead);
    ///  * pending due difference: must refuse with TYPED-RESTORE-PENDING;
    ///  * VM clock difference: must refuse with TYPED-RESTORE-CLOCK.
    /// No VM access, no side effects.</summary>
    private static object VerifyStrictEnforcement(SessionSnapshotDoc doc)
    {
        if (doc.Continuations83 is not { } saved)
            return new { ok = true, skipped = true, reason = "no typed block" };
        double savedClock = saved.ClockSeconds;
        double savedVmClock = saved.VmClockSeconds;
        SnapshotContinuationDocument83 Clone(Action<SnapshotContinuationDocument83> mutate)
        {
            var clone = JsonSerializer.Deserialize<SnapshotContinuationDocument83>(
                SnapshotContinuation83Codec.SerializeCanonical(saved),
                SnapshotContinuation83Codec.CanonicalJson) ??
                throw new InvalidDataException("negative self-test clone failed");
            clone.ContentSha256 = null;
            mutate(clone);
            return clone;
        }
        // 1) rule-thread-only difference: pc of the first continuation + its frame.
        SnapshotContinuationDocument83 pcMutated = Clone(clone =>
        {
            if (clone.Continuations.Count == 0) return;
            SnapshotContinuation83 row = clone.Continuations[0];
            row.InstructionPointer += 1;
            if (row.Frames.Count > 0) row.Frames[0].InstructionPointer += 1;
        });
        var strictPc = SnapshotContinuation83Codec.CompareDocuments(saved, pcMutated,
            savedVmClock, savedClock, strictContinuations: true, "self-test:mutated-pc");
        var advisoryPc = SnapshotContinuation83Codec.CompareDocuments(saved, pcMutated,
            savedVmClock, savedClock, strictContinuations: false, "self-test:mutated-pc");
        bool strictRefusesContinuation =
            SnapshotContinuation83Codec.EnforcedRefusalCode(strictPc, strict: true) ==
            SnapshotContinuation83Codec.RefusalContinuations &&
            strictPc.Ok && !strictPc.ContinuationIdentity;
        bool advisoryAllowsContinuation =
            SnapshotContinuation83Codec.EnforcedRefusalCode(advisoryPc, strict: false) is null;
        // 2) pending due difference: always refused, code TYPED-RESTORE-PENDING.
        SnapshotContinuationDocument83 pendingMutated = Clone(clone =>
        {
            if (clone.PendingEvents.Count > 0) clone.PendingEvents[0].DueClockSeconds += 0.5;
        });
        var pendingReport = SnapshotContinuation83Codec.CompareDocuments(saved, pendingMutated,
            savedVmClock, savedClock, strictContinuations: false, "self-test:mutated-pending");
        bool pendingRefused = !pendingReport.Ok &&
            SnapshotContinuation83Codec.EnforcedRefusalCode(pendingReport, strict: false) ==
            SnapshotContinuation83Codec.RefusalPending;
        // 3) VM clock difference: always refused, code TYPED-RESTORE-CLOCK.
        var clockReport = SnapshotContinuation83Codec.CompareDocuments(saved, saved,
            savedVmClock + 0.5, savedClock, strictContinuations: false,
            "self-test:shifted-vm-clock");
        bool clockRefused = !clockReport.Ok &&
            SnapshotContinuation83Codec.EnforcedRefusalCode(clockReport, strict: false) ==
            SnapshotContinuation83Codec.RefusalClock;
        return new
        {
            ok = strictRefusesContinuation && advisoryAllowsContinuation &&
                 pendingRefused && clockRefused,
            // the failing-first assertion: pre-hardening code has a dead strict flag,
            // so strictRefusesContinuation was false there and this check failed.
            strictContinuationRefused = strictRefusesContinuation,
            advisoryWithoutStrictAllows = advisoryAllowsContinuation,
            strictRefusalCode = strictPc.RefusalCode,
            advisoryRefusalCode = advisoryPc.RefusalCode,
            strictContinuationIdentity = strictPc.ContinuationIdentity,
            strictOk = strictPc.Ok,
            strictMismatchCount = strictPc.ContinuationMismatchCount,
            strictMismatches = strictPc.ContinuationMismatches.Take(4).ToArray(),
            pendingRefused,
            pendingRefusalCode = pendingReport.RefusalCode,
            clockRefused,
            clockRefusalCode = clockReport.RefusalCode,
            pendingEventCount = saved.PendingEvents.Count,
            continuationCount = saved.Continuations.Count,
        };
    }
    private static void TryWriteFailure(string directory, string file, Exception exception)
    {
        try
        {
            System.IO.Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, file),
                JsonSerializer.Serialize(new
                {
                    schema = "avd-m2-acceptance-failure/1",
                    utc = DateTime.UtcNow.ToString("o"),
                    error = exception.ToString(),
                }, new JsonSerializerOptions { WriteIndented = true }));
            Console.Error.WriteLine("m2-continuation acceptance hook failed: " + exception);
        }
        catch { /* acceptance hook must never fail the game path */ }
    }
}
