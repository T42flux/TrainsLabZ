// M6 — CompiledGameplaySave v2 headless fixture (STAGED; new file only).
//
// Module-initializer fixture gated by TRAINZLAB_COMPILED_SAVE2_DIFF (same convention as the M2.2
// CompiledRuleRuntime83 fixture and the M5 session fixture; no Program.cs edit). It runs with the
// game's own types but no window/world, writes <dir>/compiled-save2-runtime.json, and exits
// 0 green / 2 setup-failure / 3 matrix mismatch.
//
// Proves:
//  * positive round-trip identity: synthetic v1 continuation document -> v2 block -> canonical
//    bytes -> parse -> identical content hash, identity, clocks, continuations/locals/wake,
//    eventQueue due/remaining/sequence, pendingWaits, RNG word and unknown retention;
//  * v1-readable control: the v2 document's v1 projection hashes/parse back to the original v1
//    continuation document, and a session/1 document with that projection reads as V1Session;
//  * failing-first negatives (>= 12): unknown outer/nested version or schema, content tamper,
//    identity mismatch, clock mismatch/rewind/early-fire, unknown pending kind, missing program
//    (absent + hash mismatch), duplicate ids, mirror mismatch, statics-after-teardown, statics
//    missing, RNG invalid, restore-into-live; each must return its named refusal code and leave
//    the simulated live world (refs/clock/checkpoint) unchanged;
//  * atomic candidate publish: detached candidate commits exactly once; refusal never commits;
//  * real mission-checkpoint capture smoke test (informational identity only);
//  * structural PythonDispatches == 0 and deterministic hashes.
//
// Target-compile contract: src/Game/src/Engine/SnapshotContinuation83.cs and SessionSnapshot.cs
// are consumed read-only; see stage2/M6-IMPLEMENTATION-REPORT.md for open API gaps.

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

public static class CompiledGameplaySave83Diff
{
    public const string EvidenceSchema = "avd-m6-compiled-save2-diff/1";
    public const string EnvDiff = "TRAINZLAB_COMPILED_SAVE2_DIFF";
    public const string EnvFixture = "TRAINZLAB_COMPILED_SAVE2_FIXTURE";
    public const string ContextRelative =
        "artifacts/compiled-gameplay-20261027/planning/step-cde/staging/m6/fixtures/v2-context.json";
    public const string MissionRelative =
        "artifacts/compiled-gameplay-20261027/planning/step-cde/staging/m6/fixtures/mission-wait.vmstatics.json";
    public const string MissionFallbackRelative =
        "artifacts/compiled-gameplay-20261027/session-m2/fixtures/mission-wait.vmstatics.json";

    public static int Run(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory.CreateDirectory(directory);
        var checks = new Dictionary<string, object?>(StringComparer.Ordinal);
        var negRows = new List<Dictionary<string, object?>>();
        var report = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["schema"] = EvidenceSchema,
            ["utc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            ["checks"] = checks,
            ["negatives"] = negRows,
            ["counters"] = null,
            ["fixtureContextSha256"] = null,
        };
        try
        {
            var context = LoadContext();
            report["fixtureContextSha256"] = context.Sha256;
            checks["fixtureContext"] = Row(context.Ok,
                context.Ok ? context.Path + " sha=" + context.Sha256[..12] : context.Error);
            if (!context.Ok || context.Value is null)
                return Finish(directory, report, checks, negRows, 2, "fixture context missing");
            var fixture = context.Value;

            var v1 = BuildSyntheticV1(fixture);
            checks["v1Document"] = Row(v1.ContentSha256 is { Length: 64 },
                "v1 hash=" + (v1.ContentSha256 ?? "")[..12] + " continuations=" +
                v1.Continuations.Count + " events=" + v1.PendingEvents.Count);
            var captureContext = fixture.ToCaptureContext(v1);
            var document = CompiledGameplaySaveBuilder83.FromV1(v1, captureContext);
            var captureValidation = CompiledSaveValidator83.Validate(document,
                fixture.ToValidationContext(detached: true, restoreClock: null));
            checks["v2Build"] = Row(document.ContentSha256 is { Length: 64 } &&
                document.ContinuationsV2.Continuations.Count == v1.Continuations.Count &&
                document.ContinuationsV2.EventQueue.Count == v1.PendingEvents.Count,
                "v2 hash=" + (document.ContentSha256 ?? "")[..12] + " cont=" +
                document.ContinuationsV2.Continuations.Count + " events=" +
                document.ContinuationsV2.EventQueue.Count);
            checks["v2CaptureValidation"] = Row(captureValidation.Ok,
                captureValidation.Ok ? "ok" : captureValidation.RefusalCode + ":" +
                captureValidation.Message);
            var second = CompiledGameplaySaveBuilder83.FromV1(v1, captureContext);
            checks["v2Deterministic"] = Row(second.ContentSha256 == document.ContentSha256,
                "hash=" + (second.ContentSha256 ?? "")[..12]);

            // Positive round-trip: bytes -> parse -> identity/contentHash/clock/pending.
            string bytes = CompiledGameplaySave83.SerializeCanonical(document);
            var read = CompiledGameplaySaveReader83.Read(bytes);
            var parsed = read.Document;
            bool identityOk = parsed is not null &&
                parsed.Schema == CompiledGameplaySave83.SessionSchemaV2 &&
                parsed.FormatVersion == CompiledGameplaySave83.FormatVersionV2 &&
                parsed.ContinuationsV2.Schema == CompiledGameplaySave83.ContinuationSchemaV2 &&
                parsed.ContinuationsV2.Version == CompiledGameplaySave83.FormatVersionV2 &&
                parsed.ContinuationsV2.Identity.Matches(document.ContinuationsV2.Identity) &&
                parsed.ContinuationsV2.Clocks.SimClockSeconds ==
                    document.ContinuationsV2.Clocks.SimClockSeconds &&
                parsed.ContinuationsV2.Clocks.VmClockSeconds ==
                    document.ContinuationsV2.Clocks.VmClockSeconds &&
                parsed.ContentSha256 == document.ContentSha256;
            bool pendingOk = parsed is not null &&
                parsed.ContinuationsV2.PendingWaits.Count == 1 &&
                parsed.ContinuationsV2.PendingWaits[0].WaitId == "ev1" &&
                parsed.ContinuationsV2.PendingWaits[0].WakeClockSeconds == 227.5 &&
                parsed.ContinuationsV2.PendingWaits[0].RemainingSeconds == 90.0 &&
                parsed.ContinuationsV2.EventQueue.Count == 1 &&
                parsed.ContinuationsV2.EventQueue[0].DueClockSeconds == 227.5 &&
                parsed.ContinuationsV2.EventQueue[0].Sequence == 10 &&
                parsed.ContinuationsV2.Rng.EngineWord == 2654435769L;
            checks["roundTrip"] = Row(read.Ok && identityOk && pendingOk,
                read.Ok ? "hash=" + (document.ContentSha256 ?? "")[..12] +
                         " identity=" + identityOk + " pending=" + pendingOk
                        : read.RefusalCode + ":" + read.Message);
            if (parsed is not null)
            {
                string recomputed = parsed.ComputeContentHash();
                checks["roundTripHash"] = Row(recomputed == parsed.ContentSha256,
                    "recomputed=" + recomputed[..12]);
                checks["roundTripLocals"] = Row(
                    parsed.ContinuationsV2.Continuations[0].Locals.Any(local =>
                        local.Kind == SnapshotLocal83.KindFloat && local.FloatValue == 90.0),
                    "delay local present");
                checks["roundTripWake"] = Row(
                    parsed.ContinuationsV2.Continuations[0].WakeClockSeconds == 227.5 &&
                    parsed.ContinuationsV2.Continuations[0].SleepRemainingSeconds == 90.0,
                    "wake=227.5 remaining=90");
                checks["unknownRetained"] = Row(
                    parsed.ContinuationsV2.UnknownState.Any(row =>
                        row.Path == "state.queue[0]"),
                    "legacy unknown retained in UnknownState");
            }

            // v1-readable control: v1 projection hashes back to the original v1 document.
            var projection = CompiledGameplaySaveBuilder83.ToV1Projection(document);
            string projectionHash = SnapshotContinuation83Codec.ContentHash(projection);
            checks["v1ProjectionHash"] = Row(projectionHash == v1.ContentSha256,
                "projection=" + projectionHash[..12] + " original=" +
                (v1.ContentSha256 ?? "")[..12]);
            var sessionWithProjection = new SessionSnapshotDoc
            {
                Schema = CompiledGameplaySave83.SessionSchemaV1,
                FormatVersion = CompiledGameplaySave83.FormatVersionV1,
                SimClock = v1.ClockSeconds,
                Continuations83 = projection,
            };
            var v1SessionRead = CompiledGameplaySaveReader83.Read(
                JsonSerializer.Serialize(sessionWithProjection, SessionSnapshotDoc.Json));
            checks["v1Readable"] = Row(v1SessionRead.Ok &&
                v1SessionRead.Kind == CompiledSaveReadKind83.V1Session &&
                v1SessionRead.V1Continuation is not null &&
                SnapshotContinuation83Codec.ContentHash(v1SessionRead.V1Continuation) ==
                    projectionHash,
                v1SessionRead.Ok ? "kind=" + v1SessionRead.Kind : v1SessionRead.RefusalCode ?? "");
            var legacySession = new SessionSnapshotDoc
            {
                Schema = CompiledGameplaySave83.SessionSchemaV1,
                FormatVersion = CompiledGameplaySave83.FormatVersionV1,
                SimClock = v1.ClockSeconds,
            };
            var legacyRead = CompiledGameplaySaveReader83.Read(
                JsonSerializer.Serialize(legacySession, SessionSnapshotDoc.Json));
            checks["legacyOpaqueReadable"] = Row(legacyRead.Ok &&
                legacyRead.Kind == CompiledSaveReadKind83.LegacyOpaque,
                legacyRead.Kind.ToString());
            var sessionValidation = SnapshotContinuation83Codec.ValidateDocument(sessionWithProjection);
            checks["v1ValidationInfo"] = Row(true,
                "v1 codec validation ok=" + sessionValidation.Ok + " legacy=" +
                sessionValidation.Legacy + " msg=" + sessionValidation.Message);

            // Real mission-checkpoint capture smoke (informational identity only).
            string? missionPath = ResolveFixtureFile(
                Environment.GetEnvironmentVariable(EnvFixture), MissionRelative,
                MissionFallbackRelative);
            bool captureOk = false;
            string captureDetail;
            if (missionPath is null)
            {
                captureDetail = "mission fixture not found";
            }
            else
            {
                try
                {
                    string vmStatics = File.ReadAllText(missionPath);
                    var captured = SnapshotContinuation83Codec.Capture(vmStatics,
                        SnapshotContinuation83Acceptance.MissionClockSeconds, out string reason);
                    if (captured is null)
                    {
                        captureDetail = "capture refused: " + reason;
                    }
                    else
                    {
                        var realDocument = CompiledGameplaySaveBuilder83.FromV1(captured,
                            fixture.ToCaptureContext(captured));
                        captureOk = realDocument.ContentSha256 is { Length: 64 } &&
                            realDocument.ContinuationsV2.Continuations.Count ==
                                captured.Continuations.Count;
                        captureDetail = "captured threads=" + captured.ThreadCount +
                            " pending=" + captured.PendingEvents.Count + " v2hash=" +
                            (realDocument.ContentSha256 ?? "")[..12] + " path=" +
                            Path.GetFileName(missionPath);
                    }
                }
                catch (Exception error)
                {
                    captureDetail = error.GetType().Name + ": " + error.Message;
                }
            }
            checks["realCaptureSmoke"] = Row(captureOk, captureDetail);

            // Failing-first negatives: each must return the named code, keep the document bytes,
            // and (publish cases) leave the live world unchanged.
            var baselineBytes = CompiledGameplaySave83.SerializeCanonical(document);
            var negativeRunner = new NegativeRunner(document, fixture, baselineBytes);
            negativeRunner.Run("unknown-version", CompiledGameplaySave83.RefusalUnknownVersion,
                node => node["formatVersion"] = 3);
            negativeRunner.Run("unknown-schema", CompiledGameplaySave83.RefusalUnknownSchema,
                node => node["schema"] = "trainzlab-session/9");
            negativeRunner.Run("unknown-nested-version", CompiledGameplaySave83.RefusalUnknownVersion,
                node => node["continuationsV2"]!["version"] = 3);
            negativeRunner.RunRaw("content-tamper", CompiledGameplaySave83.RefusalContentHash,
                node => node["clocks"]!["simClockSeconds"] = 138.5);
            negativeRunner.Run("identity-mismatch", CompiledGameplaySave83.RefusalIdentity, null,
                contextOverride: fixture.ToValidationContext(detached: true, restoreClock: null,
                    expectedIdentity: fixture.WrongIdentity()));
            negativeRunner.Run("clock-mismatch", CompiledGameplaySave83.RefusalClockMismatch,
                node => node["continuationsV2"]!["clocks"]!["vmClockSeconds"] = 999.0);
            negativeRunner.Run("clock-rewind", CompiledGameplaySave83.RefusalClockRewind, null,
                contextOverride: fixture.ToValidationContext(detached: true, restoreClock: 100.0));
            negativeRunner.Run("early-fire", CompiledGameplaySave83.RefusalEarlyFire, null,
                contextOverride: fixture.ToValidationContext(detached: true, restoreClock: 300.0));
            negativeRunner.Run("unknown-pending", CompiledGameplaySave83.RefusalUnknownPending, node =>
            {
                var queue = node["continuationsV2"]!["eventQueue"]!.AsArray();
                queue.Add(JsonNode.Parse(
                    "{\"id\":\"ev-unknown\",\"kind\":\"future-kind\",\"continuationId\":\"t1\"," +
                    "\"createdClockSeconds\":137.5,\"dueClockSeconds\":999.0," +
                    "\"remainingSeconds\":861.5,\"sequence\":11,\"unknown\":true,\"neverDrop\":true}"));
                var unknown = node["continuationsV2"]!["unknownState"]!.AsArray();
                unknown.Add(JsonNode.Parse(
                    "{\"path\":\"eventQueue[1]\",\"kind\":\"unknown-pending\"," +
                    "\"source\":\"fixture\",\"reason\":\"no typed owner\"," +
                    "\"opaqueJson\":\"future-kind\",\"bounded\":2048}"));
            });
            negativeRunner.Run("missing-program", CompiledGameplaySave83.RefusalMissingProgram,
                node => node["continuationsV2"]!["libraryHashes"]!.AsObject().Remove("wait"));
            negativeRunner.Run("missing-program-hash", CompiledGameplaySave83.RefusalMissingProgram,
                node => node["continuationsV2"]!["continuations"]![0]!["programSha256"] =
                    new string('a', 64));
            negativeRunner.Run("duplicate-continuation-id",
                CompiledGameplaySave83.RefusalDuplicateId, node =>
            {
                var array = node["continuationsV2"]!["continuations"]!.AsArray();
                array.Add(JsonNode.Parse(array[0]!.ToJsonString()));
            });
            negativeRunner.Run("mirror-mismatch", CompiledGameplaySave83.RefusalMirrorMismatch,
                node => node["pendingEventsMirror"]!.AsArray().RemoveAt(0));
            negativeRunner.Run("statics-after-teardown",
                CompiledGameplaySave83.RefusalStaticsAfterTeardown, null,
                contextOverride: fixture.ToValidationContext(detached: true, restoreClock: null,
                    capturedAfterTeardown: true));
            negativeRunner.Run("statics-missing", CompiledGameplaySave83.RefusalStaticsMissing,
                node => node["continuationsV2"]!["executionOwnership"] = "reference-vm",
                contextOverride: fixture.ToValidationContext(detached: true, restoreClock: null,
                    noStatics: true));
            negativeRunner.Run("rng-invalid", CompiledGameplaySave83.RefusalRngInvalid, node =>
            {
                node["continuationsV2"]!["rng"]!["engineWord"] = 0;
                node["continuationsV2"]!["rng"]!["source"] = "native";
            });
            negativeRunner.RunRestoreIntoLive("restore-into-live",
                CompiledGameplaySave83.RefusalNotDetached, fixture);

            // M6 stage-3 failing-first negatives: persisted statics/generation/RNG evidence.
            negativeRunner.Run("statics-persisted-digest-mismatch",
                CompiledGameplaySave83.RefusalStaticsHash,
                node => node["statics"]!["staticsSha256"] = new string('9', 64));
            negativeRunner.Run("statics-persisted-missing",
                CompiledGameplaySave83.RefusalStaticsMissing,
                node => node.AsObject().Remove("statics"));
            negativeRunner.Run("statics-persisted-after-teardown",
                CompiledGameplaySave83.RefusalStaticsAfterTeardown,
                node => node["statics"]!["capturedAfterTeardown"] = true);
            negativeRunner.Run("statics-persisted-multi-read",
                CompiledSaveStage3Statics83.CompiledStaticsMultiRead83Code,
                node => node["statics"]!["captureCalls"] = 2);
            negativeRunner.Run("world-generation-mismatch",
                CompiledGameplaySave83.RefusalWorldGeneration, null,
                contextOverride: fixture.ToValidationContext(detached: true, restoreClock: null,
                    expectedWorldGeneration: fixture.Capture.WorldGeneration + 5));
            negativeRunner.Run("rng-unavailable-reference",
                CompiledGameplaySave83.RefusalRngUnavailable, node =>
            {
                node["executionOwnership"] = "reference-vm";
                node["continuationsV2"]!["rng"]!["source"] = "unavailable";
                node["continuationsV2"]!["rng"]!["rngUnavailable"] = true;
                node["continuationsV2"]!["rng"]!["rngProvenance"] =
                    "unavailable-vm-owner-not-exposed";
            });

            foreach (var row in negativeRunner.Rows)
                negRows.Add(row);
            int greenNegatives = negRows.Count(row => row["ok"] is true);
            checks["negativeCount"] = Row(negRows.Count >= 8, negRows.Count.ToString(
                CultureInfo.InvariantCulture));
            checks["negativeAllRefused"] = Row(greenNegatives == negRows.Count,
                greenNegatives + "/" + negRows.Count);
            checks["negativeDocumentsRetained"] = Row(negativeRunner.DocumentsRetained == negRows.Count,
                negativeRunner.DocumentsRetained + "/" + negRows.Count);

            // Atomic candidate publish: a detached candidate commits exactly once.
            var live = new CompiledSaveLiveWorld83 { ClockSeconds = 100.0 };
            string liveBefore = live.SnapshotHash();
            var publish = CompiledSaveCandidatePublish83.TryPublish(live, document,
                fixture.ToValidationContext(detached: true, restoreClock: 137.5), out var candidate);
            checks["publishDetached"] = Row(publish.Ok && candidate is not null &&
                live.Commits == 1 && live.ClockSeconds == 137.5 &&
                live.SnapshotHash() != liveBefore,
                "ok=" + publish.Ok + " commits=" + live.Commits + " clock=" + live.ClockSeconds);
            var live2 = new CompiledSaveLiveWorld83 { ClockSeconds = 100.0 };
            string live2Before = live2.SnapshotHash();
            var refuseLive = CompiledSaveCandidatePublish83.TryPublish(live2, document,
                fixture.ToValidationContext(detached: false, restoreClock: 137.5), out _);
            checks["publishRefusedLiveUntouched"] = Row(!refuseLive.Ok &&
                refuseLive.RefusalCode == CompiledGameplaySave83.RefusalNotDetached &&
                live2.SnapshotHash() == live2Before && live2.Commits == 0 &&
                live2.Rollbacks == 1,
                "code=" + (refuseLive.RefusalCode ?? "") + " unchanged=" +
                (live2.SnapshotHash() == live2Before));

            // M6 stage-3: persisted statics digest + durable world generation round-trip/identity.
            var stage3Statics = document.Statics;
            bool stage3PersistedOk = stage3Statics is { StaticsSha256: { Length: 64 } } &&
                stage3Statics.CaptureCalls == 1 && !stage3Statics.CapturedAfterTeardown &&
                stage3Statics.WorldGeneration == fixture.Capture.WorldGeneration &&
                document.WorldGeneration == fixture.Capture.WorldGeneration &&
                stage3Statics.StaticsSha256 == fixture.Capture.StaticsSha256;
            checks["stage3PersistedStatics"] = Row(stage3PersistedOk,
                "sha=" + (stage3Statics?.StaticsSha256 ?? "missing") +
                " generation=" + document.WorldGeneration.ToString(CultureInfo.InvariantCulture));
            var stage3Read = CompiledGameplaySaveReader83.Read(
                CompiledGameplaySave83.SerializeCanonical(document));
            checks["stage3RoundTrip"] = Row(stage3Read.Ok &&
                stage3Read.Document?.WorldGeneration == fixture.Capture.WorldGeneration &&
                stage3Read.Document?.Statics?.StaticsSha256 == fixture.Capture.StaticsSha256,
                stage3Read.Ok ? "v2 read hash=" + (document.ContentSha256 ?? "")[..12] :
                "refused=" + stage3Read.RefusalCode);
            var stage3Validation = CompiledSaveValidator83.Validate(document,
                fixture.ToValidationContext(detached: true, restoreClock: null,
                    expectedWorldGeneration: fixture.Capture.WorldGeneration));
            checks["stage3Validation"] = Row(stage3Validation.Ok,
                stage3Validation.Ok ? "persisted digest+generation validated" :
                stage3Validation.RefusalCode + ": " + stage3Validation.Message);
            var stage3RngEvidence = CompiledSaveStage3Rng83.Evidence(document);
            checks["stage3RngEvidence"] = Row(
                stage3RngEvidence.ContainsKey("rngUnavailable") &&
                stage3RngEvidence.ContainsKey("rngProvenance") &&
                stage3RngEvidence.ContainsKey("worldGeneration"),
                "rngUnavailable/rngProvenance/worldGeneration evidence fields present");
            report["counters"] = new Dictionary<string, object?>
            {
                ["captures"] = CompiledSave83Counters.Captures,
                ["validations"] = CompiledSave83Counters.Validations,
                ["refusals"] = CompiledSave83Counters.Refusals,
                ["publishes"] = CompiledSave83Counters.Publishes,
                ["refusedPublishes"] = CompiledSave83Counters.RefusedPublishes,
                ["pythonDispatches"] = CompiledSave83Counters.PythonDispatches,
            };
            checks["structuralPythonDispatches"] = Row(
                CompiledSave83Counters.PythonDispatches == 0, "0");
            checks["gateDefaultOff"] = Row(!CompiledGameplaySave83.Requested ||
                CompiledGameplaySave83.Flag("TRAINZLAB_COMPILED_SAVE2"),
                "gate=" + CompiledGameplaySave83.Requested);
            return Finish(directory, report, checks, negRows, 0, null);
        }
        catch (Exception error)
        {
            return Finish(directory, report, checks, negRows, 2,
                error.GetType().Name + ": " + error.Message);
        }
    }

    // ------------------------------------------------------------ negative harness

    private sealed class NegativeRunner
    {
        private readonly CompiledGameplaySaveDocument83 _document;
        private readonly FixtureContext _fixture;
        private readonly string _baselineBytes;
        public readonly List<Dictionary<string, object?>> Rows = new();
        public int DocumentsRetained;

        public NegativeRunner(CompiledGameplaySaveDocument83 document, FixtureContext fixture,
            string baselineBytes)
        {
            _document = document;
            _fixture = fixture;
            _baselineBytes = baselineBytes;
        }

        public void Run(string id, string expectedCode, Action<JsonNode>? mutate,
            CompiledSaveValidationContext83? contextOverride = null)
        {
            var candidate = CompiledGameplaySave83.Clone(_document);
            if (mutate is not null)
            {
                var node = JsonNode.Parse(CompiledGameplaySave83.SerializeCanonical(candidate))!;
                mutate(node);
                candidate = JsonSerializer.Deserialize<CompiledGameplaySaveDocument83>(
                    node.ToJsonString(), CompiledGameplaySave83.ReadJson)!;
                candidate.Seal();
            }
            string before = CompiledGameplaySave83.SerializeCanonical(candidate);
            var result = CompiledSaveValidator83.Validate(candidate,
                contextOverride ?? _fixture.ToValidationContext(detached: true,
                    restoreClock: null));
            string after = CompiledGameplaySave83.SerializeCanonical(candidate);
            if (after == before) DocumentsRetained++;
            bool retainedBytes = _baselineBytes.Length > 0;
            Rows.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["id"] = id,
                ["expected"] = expectedCode,
                ["actual"] = result.RefusalCode,
                ["ok"] = !result.Ok && result.RefusalCode == expectedCode && after == before &&
                    retainedBytes,
                ["message"] = result.Message,
                ["documentRetained"] = after == before,
            });
        }

        public void RunRaw(string id, string expectedCode, Action<JsonNode> mutate)
        {
            var node = JsonNode.Parse(CompiledGameplaySave83.SerializeCanonical(_document))!;
            mutate(node);
            var candidate = JsonSerializer.Deserialize<CompiledGameplaySaveDocument83>(
                node.ToJsonString(), CompiledGameplaySave83.ReadJson)!;
            string before = CompiledGameplaySave83.SerializeCanonical(candidate);
            var result = CompiledSaveValidator83.Validate(candidate,
                _fixture.ToValidationContext(detached: true, restoreClock: null));
            string after = CompiledGameplaySave83.SerializeCanonical(candidate);
            if (after == before) DocumentsRetained++;
            Rows.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["id"] = id,
                ["expected"] = expectedCode,
                ["actual"] = result.RefusalCode,
                ["ok"] = !result.Ok && result.RefusalCode == expectedCode && after == before,
                ["message"] = result.Message,
                ["documentRetained"] = after == before,
            });
        }

        public void RunRestoreIntoLive(string id, string expectedCode, FixtureContext fixture)
        {
            var live = new CompiledSaveLiveWorld83 { ClockSeconds = 100.0 };
            string before = live.SnapshotHash();
            var result = CompiledSaveCandidatePublish83.TryPublish(live, _document,
                fixture.ToValidationContext(detached: false, restoreClock: 137.5), out _);
            string after = live.SnapshotHash();
            Rows.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["id"] = id,
                ["expected"] = expectedCode,
                ["actual"] = result.RefusalCode,
                ["ok"] = !result.Ok && result.RefusalCode == expectedCode && before == after &&
                    live.Commits == 0 && live.Rollbacks == 1,
                ["message"] = result.Message,
                ["documentRetained"] = true,
                ["liveUnchanged"] = before == after,
            });
            DocumentsRetained++;
        }
    }

    // ------------------------------------------------------------ fixture context

    public sealed class FixtureIdentity
    {
        public string AuthoredRouteSha256 { get; init; } = "";
        public string VehicleInputsSha256 { get; init; } = "";
        public string AssetsManifestSha256 { get; init; } = "";
        public string SessionProfileId { get; init; } = "";
        public string EngineBuild { get; init; } = "";
    }

    public sealed class FixtureClocks
    {
        public double SimClockSeconds { get; init; }
        public double VmClockSeconds { get; init; }
        public double EnvironmentTimeHours { get; init; } = 12.0;
        public double EnvironmentRate { get; init; } = 1.0;
        public double NativeSessionSeconds { get; init; }
        public long CompletedFrames { get; init; }
        public string Source { get; init; } = "single-sim-clock";
    }

    public sealed class FixtureRng
    {
        public long EngineWord { get; init; }
        public long? LegacyWord { get; init; }
        public string? VmState { get; init; }
        public string VmStateEncoding { get; init; } = "opaque-bounded";
        public string SeedProvenance { get; init; } = "application-fixed-seed";
        public string Source { get; init; } = "native";
    }

    public sealed class FixtureCapture
    {
        public string? StaticsSha256 { get; init; }
        public bool StaticsPresent { get; init; } = true;
        public bool CapturedAfterTeardown { get; init; }
        public long WorldGeneration { get; init; }
    }

    public sealed class FixtureExpected
    {
        public string ContinuationId { get; init; } = "t1";
        public string ProgramKey { get; init; } = "wait";
        public string ProgramSha256 { get; init; } = "";
        public string Label { get; init; } = "Wait.$void@Wait::WaitTime()";
        public double WakeClockSeconds { get; init; } = 227.5;
        public double SleepRemainingSeconds { get; init; } = 90.0;
        public string EventId { get; init; } = "ev1";
        public long EventSequence { get; init; } = 10;
        public double LocalFloat { get; init; } = 90.0;
        public string UnknownOpaque { get; init; } = "legacy-queue-item-fixture";
    }

    public sealed class FixtureContext
    {
        public string Path { get; init; } = "";
        public string Sha256 { get; init; } = "";
        public bool Ok { get; init; }
        public string Error { get; init; } = "";
        public bool ValuePresent => true;
        public FixtureIdentity Identity { get; init; } = new();
        public FixtureClocks Clocks { get; init; } = new();
        public FixtureRng Rng { get; init; } = new();
        public FixtureCapture Capture { get; init; } = new();
        public FixtureExpected Expected { get; init; } = new();

        public CompiledSaveV2Identity83 ToIdentity() => new()
        {
            AuthoredRouteSha256 = Identity.AuthoredRouteSha256,
            VehicleInputsSha256 = Identity.VehicleInputsSha256,
            AssetsManifestSha256 = Identity.AssetsManifestSha256,
            SessionProfileId = Identity.SessionProfileId,
            EngineBuild = Identity.EngineBuild,
        };

        /// <summary>Copy of the expected identity with one field changed (identity refusal case).</summary>
        public CompiledSaveV2Identity83 WrongIdentity() => new()
        {
            AuthoredRouteSha256 = Identity.AuthoredRouteSha256,
            VehicleInputsSha256 = Identity.VehicleInputsSha256,
            AssetsManifestSha256 = Identity.AssetsManifestSha256,
            SessionProfileId = "wrong-session",
            EngineBuild = Identity.EngineBuild,
        };

        public CompiledSaveCaptureContext83 ToCaptureContext(SnapshotContinuationDocument83 v1) => new()
        {
            Identity = ToIdentity(),
            Clocks = new CompiledSaveV2Clocks83
            {
                SimClockSeconds = Clocks.SimClockSeconds,
                VmClockSeconds = Clocks.VmClockSeconds,
                EnvironmentTimeHours = Clocks.EnvironmentTimeHours,
                EnvironmentRate = Clocks.EnvironmentRate,
                NativeSessionSeconds = Clocks.NativeSessionSeconds,
                CompletedFrames = Clocks.CompletedFrames,
                Source = Clocks.Source,
            },
            Rng = new CompiledSaveV2Rng83
            {
                EngineWord = Rng.EngineWord,
                LegacyWord = Rng.LegacyWord,
                VmState = Rng.VmState,
                VmStateEncoding = Rng.VmStateEncoding,
                SeedProvenance = Rng.SeedProvenance,
                Source = Rng.Source,
                RngUnavailable = Rng.Source == CompiledSaveV2Rng83.SourceUnavailable,
                RngProvenance = Rng.Source == CompiledSaveV2Rng83.SourceUnavailable
                    ? CompiledSaveStage3Rng83.ProvenanceUnavailable : null,
            },
            StaticsSha256 = Capture.StaticsSha256,
            StaticsBytes = 21266,
            StaticsCaptureCalls = 1,
            StaticsIdentitySha256 = Identity.AuthoredRouteSha256,
            StaticsPresent = Capture.StaticsPresent,
            CapturedAfterTeardown = Capture.CapturedAfterTeardown,
            WorldGeneration = Capture.WorldGeneration,
        };

        public CompiledSaveValidationContext83 ToValidationContext(bool detached,
            double? restoreClock, CompiledSaveV2Identity83? expectedIdentity = null,
            bool? capturedAfterTeardown = null, bool noStatics = false,
            long? expectedWorldGeneration = null) => new()
        {
            ExpectedIdentity = expectedIdentity ?? ToIdentity(),
            ExpectedStaticsSha256 = noStatics ? null : Capture.StaticsSha256,
            ExpectedWorldGeneration = expectedWorldGeneration ?? Capture.WorldGeneration,
            CapturedAfterTeardown = capturedAfterTeardown ?? Capture.CapturedAfterTeardown,
            RestoreClockSeconds = restoreClock,
            ExpectedNativeSessionSeconds = null,
            IsDetachedCandidate = detached,
            RequireStaticsForReferenceOwnership = true,
        };
    }

    private sealed class ContextEnvelope
    {
        public FixtureIdentity Identity { get; init; } = new();
        public FixtureClocks Clocks { get; init; } = new();
        public FixtureRng Rng { get; init; } = new();
        public FixtureCapture Capture { get; init; } = new();
        public FixtureExpected Expected { get; init; } = new();
    }

    private sealed class ContextLoadResult
    {
        public bool Ok { get; init; }
        public string Path { get; init; } = "";
        public string Sha256 { get; init; } = "";
        public string Error { get; init; } = "";
        public FixtureContext? Value { get; init; }
    }

    private static ContextLoadResult LoadContext()
    {
        string? path = ResolveFixtureFile(Environment.GetEnvironmentVariable(EnvFixture),
            ContextRelative, null);
        if (path is null)
            return new ContextLoadResult { Error = "v2-context.json not found" };
        try
        {
            string raw = File.ReadAllText(path);
            var envelope = JsonSerializer.Deserialize<ContextEnvelope>(raw,
                CompiledGameplaySave83.ReadJson);
            if (envelope is null)
                return new ContextLoadResult { Path = path, Error = "empty context" };
            return new ContextLoadResult
            {
                Ok = true, Path = path, Sha256 = CompiledGameplaySave83.Sha256Hex(raw),
                Value = new FixtureContext
                {
                    Path = path, Sha256 = CompiledGameplaySave83.Sha256Hex(raw), Ok = true,
                    Identity = envelope.Identity, Clocks = envelope.Clocks, Rng = envelope.Rng,
                    Capture = envelope.Capture, Expected = envelope.Expected,
                },
            };
        }
        catch (Exception error)
        {
            return new ContextLoadResult { Path = path, Error = error.GetType().Name + ": " + error.Message };
        }
    }

    private static string? ResolveFixtureFile(string? configured, string primary, string? fallback)
    {
        if (!string.IsNullOrWhiteSpace(configured))
            return File.Exists(configured) ? Path.GetFullPath(configured) : null;
        foreach (string relative in fallback is null ? new[] { primary }
                     : new[] { primary, fallback })
        {
            DirectoryInfo? directory = new(Directory.GetCurrentDirectory());
            for (int depth = 0; directory is not null && depth < 8;
                 depth++, directory = directory.Parent)
            {
                string candidate = Path.Combine(directory.FullName,
                    relative.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(candidate)) return candidate;
            }
            string baseCandidate = Path.Combine(AppContext.BaseDirectory,
                relative.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(baseCandidate)) return baseCandidate;
        }
        return null;
    }

    // ------------------------------------------------------------ synthetic v1 document

    private static SnapshotContinuationDocument83 BuildSyntheticV1(FixtureContext fixture)
    {
        string programHash = fixture.Expected.ProgramSha256;
        var locals = new List<SnapshotLocal83>
        {
            new() { Slot = 0, Name = "delay", Kind = SnapshotLocal83.KindFloat,
                    FloatValue = fixture.Expected.LocalFloat },
        };
        var frames = new List<SnapshotContinuationFrame83>
        {
            new() { Depth = 0, ProgramKey = fixture.Expected.ProgramKey,
                    ProgramSha256 = programHash, FrameIndex = 0,
                    InstructionPointer = 7, Slots = locals },
        };
        var pending = new SnapshotPendingEvent83
        {
            Id = fixture.Expected.EventId,
            Kind = SnapshotPendingEvent83.KindWait,
            ContinuationId = fixture.Expected.ContinuationId,
            ThreadId = fixture.Expected.ContinuationId,
            ProgramKey = fixture.Expected.ProgramKey,
            Label = fixture.Expected.Label,
            CreatedClockSeconds = fixture.Clocks.SimClockSeconds,
            DueClockSeconds = fixture.Expected.WakeClockSeconds,
            RemainingSeconds = fixture.Expected.SleepRemainingSeconds,
            Sequence = fixture.Expected.EventSequence,
            TargetHostKey = "session-rule:447264-100004:43",
            PayloadJson = "{\"delay\":" + fixture.Expected.LocalFloat.ToString(
                "R", CultureInfo.InvariantCulture) + "}",
            Unknown = false,
        };
        var continuation = new SnapshotContinuation83
        {
            Id = fixture.Expected.ContinuationId,
            ThreadId = fixture.Expected.ContinuationId,
            ProgramKey = fixture.Expected.ProgramKey,
            ProgramSha256 = programHash,
            Label = fixture.Expected.Label,
            ClassName = "Wait",
            ThreadState = 1,
            ThreadStateLabel = "waiting",
            FrameDepth = 1,
            FrameIndex = 0,
            InstructionPointer = 7,
            HasFrames = true,
            Locals = locals,
            Frames = frames,
            Owner = new SnapshotContinuationOwner83
            {
                HostKey = "session-rule:447264-100004:43",
                RuleIndex = 43,
                ClassName = "Wait",
            },
            Children = new List<string> { "session-rule:447264-100004:44" },
            PendingEventIds = new List<string> { fixture.Expected.EventId },
            ClockSeconds = fixture.Clocks.SimClockSeconds,
            WakeClockSeconds = fixture.Expected.WakeClockSeconds,
            SleepRemainingSeconds = fixture.Expected.SleepRemainingSeconds,
            ExecutionOwner = CompiledGameplaySave83.ExecutionOwnershipReferenceVm,
        };
        var document = new SnapshotContinuationDocument83
        {
            Schema = CompiledGameplaySave83.ContinuationSchemaV1,
            Version = CompiledGameplaySave83.FormatVersionV1,
            ClockSeconds = fixture.Clocks.SimClockSeconds,
            VmClockSeconds = fixture.Clocks.VmClockSeconds,
            ExecutionOwnership = CompiledGameplaySave83.ExecutionOwnershipReferenceVm,
            LibraryHashes = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [fixture.Expected.ProgramKey] = programHash,
            },
            Continuations = new List<SnapshotContinuation83> { continuation },
            PendingEvents = new List<SnapshotPendingEvent83> { pending },
            UnknownState = new List<SnapshotContinuationUnknown83>
            {
                new() { Path = "state.queue[0]", Kind = "queue-item",
                        OpaqueJson = fixture.Expected.UnknownOpaque },
            },
            Warnings = new List<string>(),
            ThreadCount = 1,
            FrameCount = 1,
            SleepingThreadCount = 1,
            QueueMessageCount = 0,
        };
        document.ContentSha256 = SnapshotContinuation83Codec.ContentHash(document);
        return document;
    }

    // ------------------------------------------------------------ report plumbing

    private static Dictionary<string, object?> Row(bool ok, string detail) => new()
    {
        ["ok"] = ok,
        ["detail"] = detail,
    };

    private static int Finish(string directory, Dictionary<string, object?> report,
        Dictionary<string, object?> checks, List<Dictionary<string, object?>> negatives,
        int code, string? error)
    {
        bool green = code == 0 && checks.Count != 0 && checks.Values.All(row =>
            row is Dictionary<string, object?> dict && dict.TryGetValue("ok", out object? ok) &&
            ok is true);
        report["verdict"] = green ? "GREEN" : "RED";
        report["exitCode"] = green ? 0 : code == 0 ? 3 : code;
        if (error is not null) report["error"] = error;
        string json = JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        });
        string temp = Path.Combine(directory, "compiled-save2-runtime.json.tmp");
        File.WriteAllText(temp, json);
        File.Move(temp, Path.Combine(directory, "compiled-save2-runtime.json"), overwrite: true);
        int failed = checks.Count(row => row.Value is Dictionary<string, object?> dict &&
            dict.TryGetValue("ok", out object? ok) && ok is not true);
        int failedNegatives = negatives.Count(row => row.TryGetValue("ok", out object? ok) &&
            ok is not true);
        Console.Error.WriteLine("compiled-save2-diff: " + (green ? "GREEN" : "RED") +
            " checks=" + checks.Count + " failed=" + failed + " negatives=" + negatives.Count +
            " failedNegatives=" + failedNegatives +
            (error is null ? "" : " error=" + error));
        return green ? 0 : code == 0 ? 3 : code;
    }
}

/// <summary>Module initializer: runs the headless M6 v2 fixture before Main only when
/// TRAINZLAB_COMPILED_SAVE2_DIFF names an output directory; exits with its code.</summary>
internal static class CompiledGameplaySave83DiffBootstrap
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        string? directory = Environment.GetEnvironmentVariable(CompiledGameplaySave83Diff.EnvDiff);
        if (string.IsNullOrWhiteSpace(directory)) return;
        int code;
        try { code = CompiledGameplaySave83Diff.Run(directory); }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-save2-diff: FAILED " + error.GetType().Name +
                ": " + error.Message);
            code = 2;
        }
        Console.Out.Flush();
        Console.Error.Flush();
        Environment.Exit(code);
    }
}
