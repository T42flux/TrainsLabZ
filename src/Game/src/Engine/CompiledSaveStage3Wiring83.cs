// M6 stage-3 — persisted statics/generation/RNG wiring helpers (STAGED new file; not built yet).
//
// Task-72 offline increment. Consumes the integrated M6 types read-only:
//   src/Game/src/Engine/CompiledGameplaySave83.cs   (document/contexts/validator/result/RNG)
//   src/Game/src/Engine/CompiledSaveStaticsCapture83.cs (stage-2 token)
// The stage-3 patches add the persisted `Statics` block, `WorldGeneration` and RNG evidence fields
// to the document and call these helpers from the integrated validator. No src edit here; the
// window copies this file and applies the stage-3 patch series.
//
// Rules implemented:
//  * persisted statics block is consumed FIRST (before the context/token statics law):
//      - present: single-read required, pre-teardown required, digest must be present and (when the
//        caller supplies an expected digest) must match; otherwise named refusal;
//      - absent: an old v2 document stays readable with a warning, UNLESS a reference-owned
//        document or an expected digest requires statics -> SAVE-V2-STATICS-MISSING;
//  * durable WorldGeneration: persisted on the document and compared with the caller's expected
//    generation; zero/negative generations are refused by SAVE-V2-WORLD-GENERATION (stage-3 code);
//  * RNG honesty: reference-owned saves (outer execution ownership `reference-vm`) with unavailable
//    RNG evidence refuse SAVE-V2-RNG-UNAVAILABLE; compiled-owned saves may carry RngUnavailable as
//    named evidence (never an invented seed); Python/gsl_snapshot are untouched.
//
// Default OFF: the helpers are pure functions; the gate stays TRAINZLAB_COMPILED_SAVE2 and no
// caller invokes them unless the integrated validator is reached by gated code.

using System;
using System.Collections.Generic;
using System.Globalization;

namespace TrainzLab.Engine;

/// <summary>Durable world/sim generation helpers. Until a dedicated engine counter exists, the
/// persisted identity-pool ceiling is the durable monotonic proxy (it survives save/restore and is
/// already written by SessionSnapshotDoc.IdentityCeiling).</summary>
public static class CompiledSaveWorldGeneration83
{
    /// <summary>Persisted durable generation for the document being captured.</summary>
    public static long FromDocument(SessionSnapshotDoc document)
    {
        ArgumentNullException.ThrowIfNull(document);
        long generation = document.IdentityCeiling ?? 0;
        return generation < 0 ? 0 : generation;
    }

    /// <summary>Explicit identity binding: the generation captured in the token must equal the
    /// generation persisted in the document (and the expected live generation when supplied).</summary>
    public static CompiledSaveValidationResult83? ValidateDocument(
        CompiledGameplaySaveDocument83 document, CompiledSaveValidationContext83? context,
        CompiledSaveStaticsToken83? token)
    {
        long persisted = document.WorldGeneration;
        if (persisted < 0)
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalWorldGeneration,
                "persisted world generation is negative: " +
                persisted.ToString(CultureInfo.InvariantCulture));
        if (persisted == 0 && document.Statics is not null)
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalWorldGeneration,
                "persisted world generation is zero but a statics block is present");
        long? expected = context?.ExpectedWorldGeneration;
        if (expected is { } wanted)
        {
            if (wanted <= 0)
                return CompiledSaveValidationResult83.Refuse(
                    CompiledGameplaySave83.RefusalWorldGeneration,
                    "expected world generation is not durable: " +
                    wanted.ToString(CultureInfo.InvariantCulture));
            if (persisted != wanted)
                return CompiledSaveValidationResult83.Refuse(
                    CompiledGameplaySave83.RefusalWorldGeneration,
                    "world generation differs: document=" +
                    persisted.ToString(CultureInfo.InvariantCulture) + " expected=" +
                    wanted.ToString(CultureInfo.InvariantCulture));
        }
        if (document.Statics is { } statics && statics.WorldGeneration != persisted)
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalWorldGeneration,
                "statics block generation " +
                statics.WorldGeneration.ToString(CultureInfo.InvariantCulture) +
                " differs from document generation " + persisted.ToString(CultureInfo.InvariantCulture));
        if (token is { WorldGeneration: > 0 } && token.WorldGeneration != persisted)
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalWorldGeneration,
                "statics token generation " +
                token.WorldGeneration.ToString(CultureInfo.InvariantCulture) +
                " differs from document generation " + persisted.ToString(CultureInfo.InvariantCulture));
        return null;
    }
}

/// <summary>Persisted-statics laws, consumed before the history/token statics law.</summary>
public static class CompiledSaveStage3Statics83
{
    public static CompiledSaveValidationResult83? Validate(
        CompiledGameplaySaveDocument83 document, CompiledSaveValidationContext83? context,
        CompiledSaveStaticsToken83? token)
    {
        ArgumentNullException.ThrowIfNull(document);
        var statics = document.Statics;
        bool claimsReference = document.ContinuationsV2.ExecutionOwnership ==
            CompiledGameplaySave83.ExecutionOwnershipReferenceVm;
        bool requireStatics = context?.RequireStaticsForReferenceOwnership == true ||
            !string.IsNullOrEmpty(context?.ExpectedStaticsSha256);
        if (statics is null)
        {
            // Optional block: old v2 documents remain readable unless statics are required.
            if (claimsReference && requireStatics)
                return CompiledSaveValidationResult83.Refuse(
                    CompiledGameplaySave83.RefusalStaticsMissing,
                    "reference-owned v2 document has no persisted statics block");
            if (requireStatics)
                return CompiledSaveValidationResult83.Refuse(
                    CompiledGameplaySave83.RefusalStaticsMissing,
                    "v2 document has no persisted statics block but statics are required");
            return null; // readable + warned (caller logs the absence as evidence)
        }
        if (statics.CaptureCalls != 1)
            return CompiledSaveValidationResult83.Refuse(
                CompiledStaticsMultiRead83Code,
                "persisted statics record " +
                statics.CaptureCalls.ToString(CultureInfo.InvariantCulture) +
                " capture calls; exactly one is required");
        if (statics.CapturedAfterTeardown)
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalStaticsAfterTeardown,
                "persisted statics were captured after native teardown");
        if (string.IsNullOrEmpty(statics.StaticsSha256))
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalStaticsMissing,
                "persisted statics block has no digest");
        if (statics.StaticsBytes < 0)
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalStaticsHash,
                "persisted statics byte count is negative");
        if (context?.ExpectedStaticsSha256 is { Length: > 0 } expected &&
            !string.Equals(expected, statics.StaticsSha256, StringComparison.Ordinal))
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalStaticsHash,
                "persisted statics digest differs: expected=" + expected[..12] +
                " document=" + statics.StaticsSha256[..12]);
        if (token is { StaticsSha256: { Length: > 0 } tokenDigest } &&
            !string.Equals(tokenDigest, statics.StaticsSha256, StringComparison.Ordinal))
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalStaticsHash,
                "token statics digest differs from the persisted block");
        return null;
    }

    /// <summary>Stage-2 extension code, kept in one place for the registry/plan.</summary>
    public const string CompiledStaticsMultiRead83Code = "SAVE-V2-STATICS-MULTI-READ";
}

/// <summary>RNG honesty: named evidence only; no seed invention, no Python/gsl_snapshot changes.</summary>
public static class CompiledSaveStage3Rng83
{
    public const string EvidenceUnavailable = "RngUnavailable";
    public const string ProvenanceUnavailable = "unavailable-vm-owner-not-exposed";

    public static CompiledSaveValidationResult83? Validate(
        CompiledGameplaySaveDocument83 document, CompiledSaveValidationContext83? context)
    {
        ArgumentNullException.ThrowIfNull(document);
        var rng = document.ContinuationsV2.Rng;
        bool unavailable = rng.RngUnavailable || rng.Source == CompiledSaveV2Rng83.SourceUnavailable ||
            (rng.EngineWord == 0 && rng.LegacyWord is null);
        if (!unavailable)
            return null;
        // Reference-owned saves must carry RNG evidence before they may restore: refuse rather than
        // resume with an invented/unknown seed. Compiled-owned saves keep the named evidence and are
        // allowed to load (the caller surfaces RngUnavailable/RngProvenance in its evidence file).
        if (document.ExecutionOwnership == CompiledGameplaySave83.ExecutionOwnershipReferenceVm)
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalRngUnavailable,
                "reference-owned v2 save has no RNG evidence (source=" + rng.Source +
                " provenance=" + (rng.RngProvenance ?? ProvenanceUnavailable) +
                "); no seed is invented");
        return null;
    }

    /// <summary>Named evidence row for counters/evidence files (never a silent drop).</summary>
    public static Dictionary<string, object?> Evidence(CompiledGameplaySaveDocument83 document) => new()
    {
        ["rngSource"] = document.ContinuationsV2.Rng.Source,
        ["rngProvenance"] = document.ContinuationsV2.Rng.RngProvenance,
        ["rngUnavailable"] = document.ContinuationsV2.Rng.RngUnavailable,
        ["engineWord"] = document.ContinuationsV2.Rng.EngineWord,
        ["legacyWord"] = document.ContinuationsV2.Rng.LegacyWord,
        ["staticsPersisted"] = document.Statics is not null,
        ["staticsSha256"] = document.Statics?.StaticsSha256,
        ["worldGeneration"] = document.WorldGeneration,
    };
}
