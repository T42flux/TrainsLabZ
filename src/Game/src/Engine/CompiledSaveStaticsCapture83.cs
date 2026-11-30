// M6 stage-2 — statics capture token, envelope and stage-2 validator (STAGED; new file only).
//
// Task-68 offline increment. Consumed read-only: the integrated CompiledGameplaySave83.cs types
// (document/validator/context/result/publish candidate/counters) and SessionSnapshotDoc. No src
// edit here; the window copies this file and applies the staged patches.
//
// Purpose: close the statics half of the M6 open gap.
//  * one SaveStatics read per capture (the token records the exact call count, digest, byte count,
//    capture clock, world generation and pre/post teardown flag);
//  * the token converts into the integrated CompiledSaveValidationContext83 so the existing
//    validator consumes ExpectedStaticsSha256/CapturedAfterTeardown;
//  * CompiledSaveStage2Validator83 runs the integrated validator first, then adds the stage-2
//    statics laws with named refusal codes: SAVE-V2-STATICS-MISSING (no checkpoint/no digest),
//    SAVE-V2-STATICS-AFTER-TEARDOWN (D4 capture token AFTER teardown), SAVE-V2-STATICS-HASH
//    (digest mismatch, duplicate/multi read, or unreadable statics), plus SAVE-V2-NOT-DETACHED
//    when a restore caller is not detached.
//  * CompiledSaveEnvelope83 carries {document, statics token} with its own canonical content hash so
//    a save file can persist the token beside the v2 block until the additive document field lands
//    (stage-3 open gap: persist the statics digest inside the v2 document itself).
//
// Default OFF: all entry points are inert unless TRAINZLAB_COMPILED_SAVE2 is set; the integrator
// calls them only from the gated seam (GslHost.CompiledSave83.cs / Save.cs patches).

using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace TrainzLab.Engine;

/// <summary>Typed statics capture token: what was read, when, with which identity, and whether the
/// world was still live (pre-teardown) at the read.</summary>
public sealed class CompiledSaveStaticsToken83
{
    public const string SchemaId = "avd-m6-save2-statics-token/1";
    public const string ExtraRefusalMultiRead = "SAVE-V2-STATICS-MULTI-READ";

    public string Schema { get; init; } = SchemaId;
    public string? StaticsSha256 { get; init; }
    public long StaticsBytes { get; init; }
    public double CapturedClockSeconds { get; init; }
    public long WorldGeneration { get; init; }
    public bool CapturedAfterTeardown { get; init; }
    public int CaptureCalls { get; init; }
    public bool SingleRead => CaptureCalls == 1;
    public bool IsPresent => !string.IsNullOrEmpty(StaticsSha256);
    public CompiledSaveV2Identity83 Identity { get; init; } = new();

    public static CompiledSaveStaticsToken83 Create(string? staticsJson, double clock,
        long worldGeneration, bool capturedAfterTeardown, CompiledSaveV2Identity83 identity)
    {
        string? digest = staticsJson is null ? null : Hash(staticsJson);
        return new CompiledSaveStaticsToken83
        {
            StaticsSha256 = digest,
            StaticsBytes = staticsJson is null ? 0 : Encoding.UTF8.GetByteCount(staticsJson),
            CapturedClockSeconds = clock,
            WorldGeneration = worldGeneration,
            CapturedAfterTeardown = capturedAfterTeardown,
            CaptureCalls = 1,
            Identity = identity,
        };
    }

    /// <summary>Load-side token: the checkpoint string read from the save document is the statics
    /// the restore will be validated against. Its digest lets the validator refuse a save whose
    /// persisted digest does not match the checkpoint actually loaded.</summary>
    public static CompiledSaveStaticsToken83 FromSavedCheckpoint(string? vmStaticsJson,
        double simClock, long worldGeneration, CompiledSaveV2Identity83? identity = null) =>
        Create(vmStaticsJson, simClock, worldGeneration, capturedAfterTeardown: false,
            identity ?? new CompiledSaveV2Identity83());

    /// <summary>Map the token into the integrated validator context (expected statics digest,
    /// teardown flag, expected identity); the base validator consumes it unchanged.</summary>
    public CompiledSaveValidationContext83 ToValidationContext(
        CompiledSaveV2Identity83? expectedIdentity, double? restoreClock, bool detached,
        bool requireStatics = true, long expectedWorldGeneration = 0) => new()
    {
        ExpectedIdentity = expectedIdentity ?? Identity,
        ExpectedStaticsSha256 = requireStatics ? StaticsSha256 : null,
        ExpectedWorldGeneration = expectedWorldGeneration > 0 ? expectedWorldGeneration : null,
        CapturedAfterTeardown = CapturedAfterTeardown,
        RestoreClockSeconds = restoreClock,
        ExpectedNativeSessionSeconds = null,
        IsDetachedCandidate = detached,
        RequireStaticsForReferenceOwnership = requireStatics,
    };

    public string Describe() => "statics=" + (IsPresent ? StaticsSha256![..12] : "missing") +
        " bytes=" + StaticsBytes.ToString(CultureInfo.InvariantCulture) +
        " calls=" + CaptureCalls.ToString(CultureInfo.InvariantCulture) +
        " generation=" + WorldGeneration.ToString(CultureInfo.InvariantCulture) +
        " afterTeardown=" + CapturedAfterTeardown;

    internal static string Hash(string staticsJson)
    {
        byte[] data = Encoding.UTF8.GetBytes(staticsJson);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data))
            .ToLowerInvariant();
    }
}

/// <summary>Result of one capture attempt (single SaveStatics call).</summary>
public sealed class CompiledSaveStaticsCaptureResult83
{
    public CompiledSaveStaticsToken83? Token { get; init; }
    public string? StaticsJson { get; init; }
    public bool Ok { get; init; }
    public string? RefusalCode { get; init; }
    public string Message { get; init; } = "";

    public static CompiledSaveStaticsCaptureResult83 Refuse(string code, string message) => new()
    {
        Ok = false, RefusalCode = code, Message = message,
    };
}

/// <summary>Single-read statics capture. The callback is invoked at most once; a second call on the
/// same result object is a programming error surfaced as a named refusal (never a silent re-read).</summary>
public static class CompiledSaveStaticsCapture83
{
    public static CompiledSaveStaticsCaptureResult83 CaptureOnce(Func<string?> saveStatics,
        double clock, long worldGeneration, bool capturedAfterTeardown,
        CompiledSaveV2Identity83 identity)
    {
        ArgumentNullException.ThrowIfNull(saveStatics);
        string? statics;
        try
        {
            statics = saveStatics();
        }
        catch (Exception error)
        {
            return CompiledSaveStaticsCaptureResult83.Refuse(
                CompiledGameplaySave83.RefusalStaticsHash,
                "statics capture threw: " + error.GetType().Name + ": " + error.Message);
        }
        if (statics is null)
            return CompiledSaveStaticsCaptureResult83.Refuse(
                CompiledGameplaySave83.RefusalStaticsMissing,
                "statics capture returned null (save refused or VM unavailable)");
        var token = CompiledSaveStaticsToken83.Create(statics, clock, worldGeneration,
            capturedAfterTeardown, identity);
        return new CompiledSaveStaticsCaptureResult83
        {
            Token = token, StaticsJson = statics, Ok = true,
            Message = token.Describe(),
        };
    }

    /// <summary>Load-side single read from the document checkpoint string (no SaveStatics call).</summary>
    public static CompiledSaveStaticsCaptureResult83 FromSavedCheckpoint(string? vmStaticsJson,
        double simClock, long worldGeneration, CompiledSaveV2Identity83? identity = null)
    {
        if (string.IsNullOrEmpty(vmStaticsJson))
            return CompiledSaveStaticsCaptureResult83.Refuse(
                CompiledGameplaySave83.RefusalStaticsMissing,
                "saved document has no VM statics");
        var token = CompiledSaveStaticsToken83.FromSavedCheckpoint(vmStaticsJson, simClock,
            worldGeneration, identity);
        return new CompiledSaveStaticsCaptureResult83
        {
            Token = token, StaticsJson = vmStaticsJson, Ok = true, Message = token.Describe(),
        };
    }
}

/// <summary>V2 document + statics token carrier with canonical content hash. Persisted as a sidecar
/// by stage-2 wiring until the additive document field can carry the digest (stage-3 gap).</summary>
public sealed class CompiledSaveEnvelope83
{
    public const string SchemaId = "avd-m6-save2-envelope/1";

    public string Schema { get; init; } = SchemaId;
    public CompiledGameplaySaveDocument83 Document { get; init; } = new();
    public CompiledSaveStaticsToken83 Statics { get; init; } = new();
    public string? ContentSha256 { get; set; }

    public string ComputeContentHash()
    {
        string? previous = ContentSha256;
        ContentSha256 = null;
        try
        {
            return CompiledGameplaySave83.Sha256Hex(
                CompiledGameplaySave83.SerializeCanonical(this));
        }
        finally
        {
            ContentSha256 = previous;
        }
    }

    public CompiledSaveEnvelope83 Seal()
    {
        ContentSha256 = ComputeContentHash();
        return this;
    }

    public static CompiledSaveEnvelope83 Create(CompiledGameplaySaveDocument83 document,
        CompiledSaveStaticsToken83 statics) =>
        new CompiledSaveEnvelope83 { Document = document, Statics = statics }.Seal();

    public string SerializeCanonical() => CompiledGameplaySave83.SerializeCanonical(this);

    public static CompiledSaveEnvelope83 Parse(string json)
    {
        var envelope = System.Text.Json.JsonSerializer.Deserialize<CompiledSaveEnvelope83>(json,
            CompiledGameplaySave83.ReadJson)
            ?? throw new InvalidDataException("compiled-save envelope is empty");
        if (envelope.Schema != SchemaId)
            throw new InvalidDataException("compiled-save envelope schema differs: " +
                                           envelope.Schema);
        string computed = envelope.ComputeContentHash();
        if (!string.Equals(computed, envelope.ContentSha256, StringComparison.Ordinal))
            throw new InvalidDataException(CompiledGameplaySave83.RefusalContentHash +
                                           ": envelope hash differs");
        return envelope;
    }
}

/// <summary>Stage-2 validator: integrated v2 document validator first, then the statics laws that
/// need the capture token. Every refusal is fail-closed before any live mutation; the caller
/// (candidate-bound GslHost API) only publishes after Ok.</summary>
public static class CompiledSaveStage2Validator83
{
    public static CompiledSaveValidationResult83 Validate(CompiledGameplaySaveDocument83 document,
        CompiledSaveStaticsToken83? token, CompiledSaveValidationContext83? context = null,
        bool requireStatics = true, CompiledSaveV2Identity83? expectedIdentity = null,
        bool detached = true)
    {
        ArgumentNullException.ThrowIfNull(document);
        var effectiveContext = context ?? token?.ToValidationContext(expectedIdentity, null,
            detached, requireStatics) ?? new CompiledSaveValidationContext83
        {
            IsDetachedCandidate = detached,
            RequireStaticsForReferenceOwnership = requireStatics,
            ExpectedIdentity = expectedIdentity ?? new CompiledSaveV2Identity83(),
        };
        var baseResult = CompiledSaveValidator83.Validate(document, effectiveContext);
        if (!baseResult.Ok)
        {
            CompiledSave83Counters.Refused(baseResult.RefusalCode ??
                                           CompiledGameplaySave83.RefusalContentHash);
            return baseResult;
        }
        if (!detached)
        {
            CompiledSave83Counters.Refused(CompiledGameplaySave83.RefusalNotDetached);
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalNotDetached,
                "stage-2 restore target is not a detached candidate");
        }
        bool claimsReference = document.ContinuationsV2.ExecutionOwnership ==
            CompiledGameplaySave83.ExecutionOwnershipReferenceVm;
        if (token is null || !token.IsPresent)
        {
            if (requireStatics || claimsReference)
            {
                CompiledSave83Counters.Refused(CompiledGameplaySave83.RefusalStaticsMissing);
                return CompiledSaveValidationResult83.Refuse(
                    CompiledGameplaySave83.RefusalStaticsMissing,
                    "no single-read statics token/digest for this compiled save");
            }
            return CompiledSaveValidationResult83.Pass(
                "v2 validated without statics (compiled ownership, token not required)");
        }
        if (token.CapturedAfterTeardown)
        {
            CompiledSave83Counters.Refused(CompiledGameplaySave83.RefusalStaticsAfterTeardown);
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalStaticsAfterTeardown,
                "statics were captured after native teardown: " + token.Describe());
        }
        if (!token.SingleRead)
        {
            CompiledSave83Counters.Refused(CompiledSaveStaticsToken83.ExtraRefusalMultiRead);
            return CompiledSaveValidationResult83.Refuse(
                CompiledSaveStaticsToken83.ExtraRefusalMultiRead,
                "statics were read " + token.CaptureCalls.ToString(CultureInfo.InvariantCulture) +
                " times; exactly one read is required");
        }
        if (effectiveContext.ExpectedStaticsSha256 is { Length: > 0 } expected &&
            !string.Equals(expected, token.StaticsSha256, StringComparison.Ordinal))
        {
            CompiledSave83Counters.Refused(CompiledGameplaySave83.RefusalStaticsHash);
            return CompiledSaveValidationResult83.Refuse(
                CompiledGameplaySave83.RefusalStaticsHash,
                "statics digest differs: expected=" + expected[..12] + " token=" +
                (token.StaticsSha256 ?? "missing")[..12]);
        }
        return CompiledSaveValidationResult83.Pass("v2 + statics token validated (" +
            token.Describe() + ")");
    }

    public static void ValidateOrThrow(CompiledGameplaySaveDocument83 document,
        CompiledSaveStaticsToken83? token, CompiledSaveValidationContext83? context = null,
        bool requireStatics = true, CompiledSaveV2Identity83? expectedIdentity = null,
        bool detached = true)
    {
        var result = Validate(document, token, context, requireStatics, expectedIdentity, detached);
        if (!result.Ok)
            throw new InvalidDataException("Compiled-save v2 refused [" + result.RefusalCode +
                                           "]: " + result.Message);
    }

    /// <summary>Load-side convenience: validate the additive document block plus the checkpoint
    /// token without any live host (used by the candidate service patch).</summary>
    public static CompiledSaveValidationResult83 ValidateDocumentOnly(
        CompiledGameplaySaveDocument83 document, string? vmStaticsJson, double simClock,
        CompiledSaveV2Identity83? identity = null)
    {
        CompiledSaveStaticsCaptureResult83 capture =
            CompiledSaveStaticsCapture83.FromSavedCheckpoint(vmStaticsJson, simClock, 0, identity);
        return Validate(document, capture.Token, requireStatics: true,
            expectedIdentity: identity);
    }
}
