// M6 stage-2 — GslHost candidate-bound compiled-save seam (STAGED new partial file; not built yet).
//
// Task-68 offline increment. GslHost is already `public sealed partial class GslHost`
// (GslHost.cs:231), so this file needs no base-file edit to compile: it adds the typed API the
// save/load patches call. Copy to src/Game/src/Engine/GslHost.CompiledSave83.cs in the window.
//
// Contract:
//  * default OFF: every method short-circuits on CompiledGameplaySave83.Requested (one env read,
//    no allocation, no file I/O, no SaveStatics call) unless the gate is ON;
//  * ValidateCompiledSave83(document, token, context): candidate-bound validation; it never mutates
//    the live world/clock/checkpoint, never calls RestoreCheckpoint, and returns the integrated
//    validator's named refusal code;
//  * RestoreCompiledSaveCandidate83(candidate, context, token, commit): the atomic publish step.
//    It first reads the old live checkpoint (one SaveStatics call, for rollback), validates the
//    detached candidate, then invokes the caller's commit delegate (the existing production
//    GslHost.RestoreCheckpoint via a lambda in Save.cs) exactly once. Any failure rolls the live VM
//    back to the old checkpoint before returning false; the caller throws before sceneRoster.Commit.
//    A refusal before commit leaves the live world/clock/checkpoint untouched.
//  * counters/evidence: captures, validations, refusals, publishes, rollbacks, last code; optional
//    evidence file under TRAINZLAB_COMPILED_SAVE2_DIR; structural PythonDispatches == 0.
//
// Mirrors GslCheckpointInput (bounded transport; no format change), NativeSaveContinuationCheck
// (headless checks) and NormalSessionCandidateService (detached candidate validation). The staged
// patches wire Save.cs capture/load, NormalSessionCandidateService and NativeSaveContinuationCheck.

using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public const string CompiledSaveDirectoryVariable = "TRAINZLAB_COMPILED_SAVE2_DIR";

    private CompiledSaveHostState83? compiledSave83;
    private bool compiledSaveInit83;

    public static bool CompiledSaveRequested => CompiledGameplaySave83.Requested;
    public bool CompiledSaveAttached => compiledSave83 is not null;
    public long CompiledSaveCaptures => compiledSave83?.Captures ?? 0;
    public long CompiledSaveValidations => compiledSave83?.Validations ?? 0;
    public long CompiledSaveRefusals => compiledSave83?.Refusals ?? 0;
    public long CompiledSavePublishes => compiledSave83?.Publishes ?? 0;
    public long CompiledSaveRollbacks => compiledSave83?.Rollbacks ?? 0;
    public string? CompiledSaveLastRefusal => compiledSave83?.LastRefusalCode;
    /// <summary>Structural: this seam never dispatches to Python.</summary>
    public long CompiledSavePythonDispatches => 0;

    /// <summary>Lazy attach. Returns null with no side effects when the gate is OFF.</summary>
    public CompiledSaveHostState83? EnsureCompiledSave83()
    {
        if (!CompiledGameplaySave83.Requested) return null;
        if (compiledSaveInit83) return compiledSave83;
        compiledSaveInit83 = true;
        compiledSave83 = new CompiledSaveHostState83();
        return compiledSave83;
    }

    /// <summary>Capture exactly one live statics checkpoint through the ordinary SaveStatics path
    /// and wrap it in the typed token (digest, bytes, clock, generation, pre/post teardown). The
    /// token is the only statics reader the v2 validator accepts for this save.</summary>
    public CompiledSaveStaticsCaptureResult83 CaptureCompiledSaveStatics83(double clock,
        long worldGeneration, bool capturedAfterTeardown = false,
        CompiledSaveV2Identity83? identity = null)
    {
        if (!CompiledGameplaySave83.Requested)
            return CompiledSaveStaticsCaptureResult83.Refuse(
                "SAVE-V2-GATE-OFF", "TRAINZLAB_COMPILED_SAVE2 is not enabled");
        var state = EnsureCompiledSave83();
        if (state is null)
            return CompiledSaveStaticsCaptureResult83.Refuse(
                "SAVE-V2-GATE-OFF", "compiled-save seam did not attach");
        state.Captures++;
        var captured = CompiledSaveStaticsCapture83.CaptureOnce(() => SaveStatics(), clock,
            worldGeneration, capturedAfterTeardown, identity ?? new CompiledSaveV2Identity83());
        if (!captured.Ok)
        {
            state.Refusals++;
            state.LastRefusalCode = captured.RefusalCode;
        }
        return captured;
    }

    /// <summary>Candidate-bound validation: pure wrt the live world. Returns the integrated named
    /// refusal code on failure; callers must not publish before this returns Ok.</summary>
    public CompiledSaveValidationResult83 ValidateCompiledSave83(
        CompiledGameplaySaveDocument83 document, CompiledSaveStaticsToken83? token,
        CompiledSaveValidationContext83? context = null,
        CompiledSaveV2Identity83? expectedIdentity = null, bool requireStatics = true,
        bool detached = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        var state = EnsureCompiledSave83();
        if (state is null)
            return CompiledSaveValidationResult83.Refuse("SAVE-V2-GATE-OFF",
                "TRAINZLAB_COMPILED_SAVE2 is not enabled");
        state.Validations++;
        var result = CompiledSaveStage2Validator83.Validate(document, token, context,
            requireStatics, expectedIdentity, detached);
        if (!result.Ok)
        {
            state.Refusals++;
            state.LastRefusalCode = result.RefusalCode;
        }
        return result;
    }

    /// <summary>Atomic candidate publish. Reads the old checkpoint for rollback (one SaveStatics
    /// call), validates the detached candidate, then invokes <paramref name="commit"/> once. A failed
    /// or throwing commit rolls the live VM back to the old checkpoint; the live world/clock are
    /// never mutated by this method itself (only the caller's commit delegate mutates the VM).</summary>
    public bool RestoreCompiledSaveCandidate83(CompiledSavePublishCandidate83 candidate,
        CompiledSaveValidationContext83 context, CompiledSaveStaticsToken83? token,
        Func<(bool Ok, string? Error)> commit, out string error)
    {
        error = "";
        var state = EnsureCompiledSave83();
        if (state is null)
        {
            error = "TRAINZLAB_COMPILED_SAVE2 is not enabled";
            return false;
        }
        if (candidate.Document is not { } document)
        {
            error = CompiledGameplaySave83.RefusalUnknownSchema + ": candidate has no document";
            state.Refusals++;
            state.LastRefusalCode = CompiledGameplaySave83.RefusalUnknownSchema;
            return false;
        }
        if (!context.IsDetachedCandidate)
        {
            error = CompiledGameplaySave83.RefusalNotDetached +
                    ": compiled-save restore requires a detached candidate";
            state.Refusals++;
            state.LastRefusalCode = CompiledGameplaySave83.RefusalNotDetached;
            return false;
        }
        string? previousCheckpoint;
        double previousClock;
        try
        {
            previousClock = LastAuthoritativeSubmittedClock;
            previousCheckpoint = SaveStatics();
        }
        catch (Exception readError)
        {
            error = CompiledGameplaySave83.RefusalStaticsMissing +
                    ": could not read the pre-restore checkpoint for rollback: " +
                    readError.Message;
            state.Refusals++;
            state.LastRefusalCode = CompiledGameplaySave83.RefusalStaticsMissing;
            return false;
        }
        if (string.IsNullOrEmpty(previousCheckpoint))
        {
            error = CompiledGameplaySave83.RefusalStaticsMissing +
                    ": pre-restore checkpoint is unavailable (rollback would be impossible)";
            state.Refusals++;
            state.LastRefusalCode = CompiledGameplaySave83.RefusalStaticsMissing;
            return false;
        }
        var validation = ValidateCompiledSave83(document, token, context,
            requireStatics: token is not null);
        if (!validation.Ok)
        {
            error = validation.RefusalCode + ": " + validation.Message;
            return false;
        }
        bool committed;
        string? commitError = null;
        try
        {
            var outcome = commit();
            committed = outcome.Ok;
            commitError = outcome.Error;
        }
        catch (Exception commitException)
        {
            committed = false;
            commitError = commitException.GetType().Name + ": " + commitException.Message;
        }
        if (committed)
        {
            state.Publishes++;
            state.LastRefusalCode = null;
            return true;
        }
        // Roll back the live VM to the old checkpoint; the world commit never ran because the
        // caller throws immediately when this returns false.
        string rollbackDetail;
        try
        {
            rollbackDetail = RestoreCheckpoint(previousCheckpoint, previousClock,
                out string rollbackError)
                ? "vm-restored-to-pre-load-checkpoint"
                : "rollback-failed: " + rollbackError;
        }
        catch (Exception rollbackException)
        {
            rollbackDetail = "rollback-exception: " + rollbackException.Message;
        }
        state.Rollbacks++;
        state.Refusals++;
        state.LastRefusalCode = CompiledGameplaySave83.RefusalCommitRefused;
        error = CompiledGameplaySave83.RefusalCommitRefused + ": " +
                (commitError ?? "commit refused") + " [" + rollbackDetail + "]";
        return false;
    }

    /// <summary>Optional evidence hook (TRAINZLAB_COMPILED_SAVE2_DIR): counters only, no state and
    /// no file I/O when the variable is unset.</summary>
    public void FlushCompiledSaveEvidence83()
    {
        string? directory = Environment.GetEnvironmentVariable(CompiledSaveDirectoryVariable);
        if (string.IsNullOrWhiteSpace(directory)) return;
        try
        {
            Directory.CreateDirectory(directory);
            var report = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["schema"] = "avd-m6-compiled-save2-host/1",
                ["utc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
                ["requested"] = CompiledGameplaySave83.Requested,
                ["attached"] = CompiledSaveAttached,
                ["captures"] = CompiledSaveCaptures,
                ["validations"] = CompiledSaveValidations,
                ["refusals"] = CompiledSaveRefusals,
                ["publishes"] = CompiledSavePublishes,
                ["rollbacks"] = CompiledSaveRollbacks,
                ["lastRefusalCode"] = CompiledSaveLastRefusal,
                ["pythonDispatches"] = 0L,
            };
            string json = JsonSerializer.Serialize(report,
                new JsonSerializerOptions { WriteIndented = true });
            string temp = Path.Combine(directory, "compiled-save2-host.json.tmp");
            File.WriteAllText(temp, json);
            File.Move(temp, Path.Combine(directory, "compiled-save2-host.json"), overwrite: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-save2: evidence flush failed: " + error.Message);
        }
    }

    public void DisposeCompiledSave83()
    {
        FlushCompiledSaveEvidence83();
        compiledSave83 = null;
        compiledSaveInit83 = false;
    }
}

/// <summary>Lazy-attached state bucket; allocated only when the gate is ON.</summary>
public sealed class CompiledSaveHostState83
{
    public long Captures { get; set; }
    public long Validations { get; set; }
    public long Refusals { get; set; }
    public long Publishes { get; set; }
    public long Rollbacks { get; set; }
    public string? LastRefusalCode { get; set; }
}
