// M5 stage-3 — typed ordered multi-case msg_dispatch waits (STAGED new file; not built yet).
//
// Task-76 offline increment. The integrated CompiledSessionRuntime83 currently installs only the
// FIRST decoded msg_dispatch case as the wait. This file supplies the ordered multi-case plan the
// staged runtime patch consumes:
//  * every decoded case is installed in one wait, in decoded order, with its major/minor key and
//    a stable label (`Major/Minor`);
//  * match law: first exact (ordinal) major/minor case wins; no case => no-match fallthrough to
//    the instruction after msg_dispatch (pc preserved by the plan);
//  * single-clock ordering: the runtime patch accepts only non-decreasing M1.1 delivery sequences
//    (`CompiledRuleEvent83`), never reorders and never uses a second queue;
//  * retirement: a wait is retired once matched or fallen through (the runtime clears the plan);
//  * deterministic tie-break: multiple rules waiting on the same delivery are woken in
//    (delivery sequence, native manager index, rule id) order by the runtime patch;
//  * failing-first validation at install: empty/absent case keys -> M5-WAIT-UNKNOWN-CASE,
//    duplicate (major,minor) keys -> M5-WAIT-AMBIGUOUS-KEYS, duplicate case targets ->
//    M5-WAIT-DUPLICATE-TARGET; refusals fault the rule by name (no silent first-case fallback);
//  * export/restore: the plan serializes onto the existing SnapshotPendingEvent83 payload and the
//    restore path rebuilds it; legacy payloads without a plan stay readable (single-case fields).
//
// Reuses the M2.2 event shape CompiledRuleEvent83 and the M1.1 router deliveries; this file adds no
// queue, timer or Python path. Default OFF: the runtime only reaches these types when the session
// runtime is attached (TRAINZLAB_COMPILED_SESSIONS).

using System.Collections.Generic;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>One decoded msg_dispatch case: ordered index, interned key/label and wake target pc.</summary>
public sealed class CompiledSessionWaitCase83
{
    public int Index { get; init; }
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public string Major { get; init; } = "";
    public string Minor { get; init; } = "";
    public int MajorIndex { get; init; }
    public int MinorIndex { get; init; }
    public int Target { get; init; }
}

/// <summary>Ordered immutable multi-case wait plan installed by one msg_dispatch.</summary>
public sealed class CompiledSessionWaitPlan83
{
    public string WaitId { get; init; } = "";
    public List<CompiledSessionWaitCase83> Cases { get; init; } = new();
    public int NoMatchPc { get; init; } = -1;
    public int CaseCount => Cases.Count;
    public bool HasCases => Cases.Count != 0;

    /// <summary>First case in decoded order matching (major, minor) exactly; null when no match.</summary>
    public CompiledSessionWaitCase83? Match(string? major, string? minor)
    {
        if (major is null || minor is null) return null;
        for (int index = 0; index < Cases.Count; index++)
        {
            var waitCase = Cases[index];
            if (string.Equals(waitCase.Major, major, StringComparison.Ordinal) &&
                string.Equals(waitCase.Minor, minor, StringComparison.Ordinal))
                return waitCase;
        }
        return null;
    }
}

public sealed class CompiledSessionWaitPlanValidation83
{
    public bool Ok { get; init; }
    public string? RefusalCode { get; init; }
    public string Message { get; init; } = "";
    public CompiledSessionWaitPlan83? Plan { get; init; }
}

/// <summary>Install/parse laws for the ordered multi-case wait.</summary>
public static class CompiledSessionMultiCaseWait83
{
    public const string RefusalUnknownCase = "M5-WAIT-UNKNOWN-CASE";
    public const string RefusalAmbiguousKeys = "M5-WAIT-AMBIGUOUS-KEYS";
    public const string RefusalDuplicateTarget = "M5-WAIT-DUPLICATE-TARGET";

    /// <summary>Build one plan from the decoded instruction cases. Empty cases are a legal
    /// no-match-only wait (any delivery falls through); malformed/ambiguous cases refuse.</summary>
    public static CompiledSessionWaitPlanValidation83 Build(
        IReadOnlyList<CompiledSessionCase83>? decodedCases, int fallthroughPc, string waitId)
    {
        var cases = new List<CompiledSessionWaitCase83>();
        if (decodedCases is not null)
        {
            var keys = new HashSet<string>(StringComparer.Ordinal);
            var targets = new Dictionary<int, string>();
            for (int index = 0; index < decodedCases.Count; index++)
            {
                var decoded = decodedCases[index];
                string major = decoded.Major ?? "";
                string minor = decoded.Minor ?? "";
                if (major.Length == 0 || minor.Length == 0)
                    return Invalid(RefusalUnknownCase,
                        "case " + index + " has an empty major/minor key");
                if (decoded.Target is not { } target || target < 0)
                    return Invalid(RefusalUnknownCase,
                        "case " + index + " has no wake target");
                string key = major + "/" + minor;
                if (!keys.Add(key))
                    return Invalid(RefusalAmbiguousKeys,
                        "duplicate case key '" + key + "' at case " + index);
                if (targets.TryGetValue(target, out string? previousKey))
                {
                    if (!string.Equals(previousKey, key, StringComparison.Ordinal))
                        return Invalid(RefusalDuplicateTarget,
                            "cases '" + previousKey + "' and '" + key +
                            "' share wake target " + target);
                }
                else
                {
                    targets[target] = key;
                }
                cases.Add(new CompiledSessionWaitCase83
                {
                    Index = index,
                    Key = key,
                    Label = key,
                    Major = major,
                    Minor = minor,
                    MajorIndex = decoded.MajorIndex,
                    MinorIndex = decoded.MinorIndex,
                    Target = target,
                });
            }
        }
        if (fallthroughPc < 0)
            return Invalid(RefusalUnknownCase, "no-match fallthrough pc is missing");
        return new CompiledSessionWaitPlanValidation83
        {
            Ok = true,
            Plan = new CompiledSessionWaitPlan83
            {
                WaitId = waitId,
                Cases = cases,
                NoMatchPc = fallthroughPc,
            },
            Message = "multi-case wait plan: cases=" + cases.Count +
                      " fallthroughPc=" + fallthroughPc,
        };
    }

    private static CompiledSessionWaitPlanValidation83 Invalid(string code, string message) =>
        new() { Ok = false, RefusalCode = code, Message = message };

    /// <summary>Export the plan into the existing SnapshotPendingEvent83 payload (the runtime patch
    /// writes {"kind":"...,"plan":{...}}); legacy single-case fields remain beside it.</summary>
    public static string SerializePayload(CompiledSessionWait83 wait) =>
        JsonSerializer.Serialize(new
        {
            wait.Kind,
            wait.Major,
            wait.Minor,
            wait.CaseTarget,
            wait.CheckpointId,
            wait.Sequence,
            Plan = wait.Plan,
        }, CompiledSessionCatalog83.JsonOptions);

    public sealed class ParsedWaitPayload83
    {
        public string? LegacyMajor { get; init; }
        public string? LegacyMinor { get; init; }
        public int? LegacyTarget { get; init; }
        public CompiledSessionWaitPlan83? Plan { get; init; }
    }

    /// <summary>Restore-side parser: missing/old payloads return plan null (legacy single case);
    /// a malformed plan refuses the restore callback through the returned error string.</summary>
    public static ParsedWaitPayload83 ParsePayload(string? payloadJson, out string? error)
    {
        error = null;
        if (string.IsNullOrWhiteSpace(payloadJson))
            return new ParsedWaitPayload83();
        try
        {
            using var document = JsonDocument.Parse(payloadJson);
            var root = document.RootElement;
            var parsed = new ParsedWaitPayload83
            {
                LegacyMajor = root.TryGetProperty("major", out var major) &&
                              major.ValueKind == JsonValueKind.String ? major.GetString() : null,
                LegacyMinor = root.TryGetProperty("minor", out var minor) &&
                              minor.ValueKind == JsonValueKind.String ? minor.GetString() : null,
                LegacyTarget = root.TryGetProperty("caseTarget", out var target) &&
                               target.ValueKind == JsonValueKind.Number ? target.GetInt32() : null,
            };
            if (root.TryGetProperty("plan", out var planElement) &&
                planElement.ValueKind == JsonValueKind.Object)
            {
                var plan = planElement.Deserialize<CompiledSessionWaitPlan83>(
                    CompiledSessionCatalog83.JsonOptions);
                if (plan is null || plan.Cases.Count == 0 && plan.NoMatchPc < 0)
                {
                    error = RefusalUnknownCase + ": restored wait plan is empty";
                    return parsed;
                }
                parsed = new ParsedWaitPayload83
                {
                    LegacyMajor = parsed.LegacyMajor,
                    LegacyMinor = parsed.LegacyMinor,
                    LegacyTarget = parsed.LegacyTarget,
                    Plan = plan,
                };
            }
            return parsed;
        }
        catch (JsonException exception)
        {
            error = RefusalUnknownCase + ": unreadable wait payload: " + exception.Message;
            return new ParsedWaitPayload83();
        }
    }
}
