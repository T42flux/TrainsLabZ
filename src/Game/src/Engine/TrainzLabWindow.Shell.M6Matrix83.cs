// M6 in-world save/restore matrix scenario (STAGED new partial file for the window).
//
// Card task-80. Copied into src/Game/src/Engine/ at the window and combined with the staged
// TrainzLabWindow.Shell.cs switch patch (cases m6-save2-matrix / m6-save2-load). Default OFF: these
// scenarios only run when TRAINZLAB_M6_MATRIX=1. The save scenario additionally requires
// TRAINZLAB_COMPILED_SAVE2=1 (data owner gate); the load scenario requires the same env so the
// owner reattaches on the fresh process.
//
// m6-save2-matrix: load <TRAINZLAB_M6_MATRIX_MAP> authored session, advance real frames, capture
// the pre-save state (clock, counts, driver identities, native frame word, v2 host counters), save
// through the production SaveShellSession path, parse the v2 sidecar from the saved document
// (schema/formatVersion/statics sha/bytes/captureCalls/capturedAfterTeardown/worldGeneration/RNG
// evidence) and write <state-dir>/m6-matrix-save.json.
// m6-save2-load: fresh process; LoadShellSession on the same state dir, capture the restored state,
// compare it with the save evidence (clock/counts/driver identities/frame word), re-parse the loaded
// v2 document, record host counters and write <state-dir>/m6-matrix-load.json.
//
// Nothing is fabricated: missing v2 blocks/counters are recorded as named failures; gate-off runs
// never enter these scenarios. Integration anchors: Shell.cs BuildShellScenario switch, _shellMenu,
// BeginShellLoad, ShellStateKind, ShellFocusChanged, SaveShellSession, LoadShellSession,
// ShellSavePath, _sim/_clock, _gslHost.CompiledSave* counters, CompiledGameplaySave83.Requested.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const string M6MatrixGateVariable = "TRAINZLAB_M6_MATRIX";
    private const string M6MatrixMapVariable = "TRAINZLAB_M6_MATRIX_MAP";
    private const string M6MatrixSaveSchema = "avd-m6-inworld-save-matrix/1";
    private const string M6MatrixLoadSchema = "avd-m6-inworld-load-matrix/1";
    private string? _m6MatrixMap;
    private Dictionary<string, object?>? _m6MatrixPreState;

    private void BuildM6MatrixScenario(bool load)
    {
        if (Environment.GetEnvironmentVariable(M6MatrixGateVariable) != "1")
        {
            _shellSteps.Enqueue(new ShellStep
            {
                Name = "M6 matrix gate OFF",
                Run = () => RecordShellCheck(
                    "M6 matrix scenario skipped: TRAINZLAB_M6_MATRIX!=1", true, "gate=off"),
                MaxFrames = 2,
            });
            return;
        }
        _m6MatrixMap = Environment.GetEnvironmentVariable(M6MatrixMapVariable);
        if (string.IsNullOrWhiteSpace(_m6MatrixMap))
            _m6MatrixMap = "outback-australia";
        if (load)
            BuildM6MatrixLoad();
        else
            BuildM6MatrixSave();
    }

    private void BuildM6MatrixSave()
    {
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M6 matrix load " + _m6MatrixMap,
            Run = () =>
            {
                var session = _shellMenu!.Sessions(_m6MatrixMap!).FirstOrDefault();
                if (session is null)
                    throw new ShellPrerequisiteException(
                        "M6 matrix: no authored session on " + _m6MatrixMap);
                BeginShellLoad(session);
            },
            MaxFrames = 8,
        });
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M6 matrix wait driver",
            Done = () => _shellState == ShellStateKind.Driver ||
                        _shellState == ShellStateKind.Error,
            MaxFrames = 4800,
        });
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M6 matrix focus",
            Run = () => ShellFocusChanged(true),
            MaxFrames = 4,
        });
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M6 matrix advance before save",
            Run = () => { _shellInjectThrottle = true; },
            Done = () => _clock >= 5d || _shellState == ShellStateKind.Error,
            MaxFrames = 2400,
        });
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M6 matrix save and evidence",
            Run = () =>
            {
                _shellInjectThrottle = false;
                _m6MatrixPreState = CaptureM6State("pre-save");
                RecordShellCheck("M6 matrix save boundary reached",
                    _sim is not null && _clock > 0, "clock=" + _clock.ToString("R"));
                RecordShellCheck("M6 matrix compiled save owner requested",
                    CompiledGameplaySave83.Requested,
                    "TRAINZLAB_COMPILED_SAVE2=" +
                    Environment.GetEnvironmentVariable("TRAINZLAB_COMPILED_SAVE2"));
                RecordShellCheck("M6 matrix compiled save owner attached",
                    _gslHost?.CompiledSaveAttached == true,
                    "attached=" + (_gslHost?.CompiledSaveAttached ?? false) +
                    " error=" + (_gslHost?.CompiledSaveLastRefusal ?? ""));
                bool saved = SaveShellSession();
                RecordShellCheck("M6 matrix save commits", saved, _shellMessage);
                var evidence = new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["schema"] = M6MatrixSaveSchema,
                    ["utc"] = DateTime.UtcNow.ToString("O"),
                    ["map"] = _m6MatrixMap,
                    ["savePath"] = ShellSavePath,
                    ["saveBytes"] = File.Exists(ShellSavePath)
                        ? new FileInfo(ShellSavePath).Length : 0,
                    ["saved"] = saved,
                    ["shellMessage"] = _shellMessage,
                    ["state"] = _m6MatrixPreState,
                    ["v2"] = ParseM6V2Evidence(ShellSavePath),
                    ["host"] = CaptureM6HostCounters(),
                    ["requested"] = CompiledGameplaySave83.Requested,
                    ["pythonDispatches"] = _gslHost?.CompiledSavePythonDispatches ?? 0L,
                };
                WriteM6MatrixJson("m6-matrix-save.json", evidence);
            },
            MaxFrames = 16,
        });
    }

    private void BuildM6MatrixLoad()
    {
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M6 matrix load saved session",
            Run = () =>
            {
                if (!File.Exists(ShellSavePath))
                    throw new ShellPrerequisiteException(
                        "M6 matrix load: no saved session at " + ShellSavePath +
                        " (run m6-save2-matrix first with the same --state-dir)");
                LoadShellSession();
            },
            MaxFrames = 4800,
        });
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M6 matrix wait restored",
            Done = () => _shellState is ShellStateKind.Driver or ShellStateKind.Paused ||
                        _shellState == ShellStateKind.Error,
            MaxFrames = 4800,
        });
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M6 matrix load evidence",
            Run = () =>
            {
                var restored = CaptureM6State("post-load");
                var saveEvidence = ReadM6MatrixJson("m6-matrix-save.json");
                _m6MatrixPreState = saveEvidence.TryGetValue("state",
                    out object? state) && state is JsonElement element
                    ? JsonSerializer.Deserialize<Dictionary<string, object?>>(element.GetRawText())
                    : null;
                bool compared = CompareM6States(_m6MatrixPreState, restored, out string compareDetail);
                RecordShellCheck("M6 matrix fresh-process state matches the save", compared,
                    compareDetail);
                bool attached = _gslHost?.CompiledSaveAttached == true;
                RecordShellCheck("M6 matrix load reattached the compiled save owner", attached,
                    "attached=" + attached + " error=" +
                    (_gslHost?.CompiledSaveLastRefusal ?? ""));
                var evidence = new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["schema"] = M6MatrixLoadSchema,
                    ["utc"] = DateTime.UtcNow.ToString("O"),
                    ["map"] = _m6MatrixMap,
                    ["state"] = restored,
                    ["preSaveState"] = _m6MatrixPreState,
                    ["stateMatches"] = compared,
                    ["stateDetail"] = compareDetail,
                    ["v2"] = ParseM6V2Evidence(ShellSavePath),
                    ["host"] = CaptureM6HostCounters(),
                    ["requested"] = CompiledGameplaySave83.Requested,
                    ["attached"] = attached,
                    ["pythonDispatches"] = _gslHost?.CompiledSavePythonDispatches ?? 0L,
                };
                WriteM6MatrixJson("m6-matrix-load.json", evidence);
            },
            MaxFrames = 16,
        });
    }

    private Dictionary<string, object?> CaptureM6State(string phase) => new(StringComparer.Ordinal)
    {
        ["phase"] = phase,
        ["clock"] = _clock,
        ["shellSimClock"] = _shellSimClock,
        ["trainCount"] = _sim?.Trains.Count ?? 0,
        ["vehicleCount"] = _sim?.Trains.Sum(train => train.Vehicles.Count) ?? 0,
        ["driverKeys"] = _sim?.Trains.Where(train => train.Driver is not null)
            .Select(train => train.Driver!.IdentityKey).OrderBy(key => key,
                StringComparer.Ordinal).ToList() ?? new List<string>(),
        ["nativeFrame"] = _sim?.FrameCountOwner?.Value ?? 0,
        ["map"] = _m6MatrixMap,
    };

    private Dictionary<string, object?> CaptureM6HostCounters() => new(StringComparer.Ordinal)
    {
        ["captures"] = _gslHost?.CompiledSaveCaptures ?? 0L,
        ["validations"] = _gslHost?.CompiledSaveValidations ?? 0L,
        ["refusals"] = _gslHost?.CompiledSaveRefusals ?? 0L,
        ["publishes"] = _gslHost?.CompiledSavePublishes ?? 0L,
        ["rollbacks"] = _gslHost?.CompiledSaveRollbacks ?? 0L,
        ["lastRefusalCode"] = _gslHost?.CompiledSaveLastRefusal,
        ["pythonDispatches"] = _gslHost?.CompiledSavePythonDispatches ?? 0L,
    };

    /// <summary>Read the v2 sidecar from the saved quick.json. Missing/blocks are reported by name,
    /// never replaced with expected values.</summary>
    private static Dictionary<string, object?> ParseM6V2Evidence(string path)
    {
        var evidence = new Dictionary<string, object?>(StringComparer.Ordinal);
        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            evidence["rootSchema"] = root.TryGetProperty("schema", out var schema)
                ? schema.GetString() : null;
            if (!root.TryGetProperty("continuationsV2", out var v2) ||
                v2.ValueKind != JsonValueKind.Object)
            {
                evidence["present"] = false;
                evidence["reason"] = "continuationsV2 block absent from saved document";
                return evidence;
            }
            evidence["present"] = true;
            evidence["schema"] = v2.TryGetProperty("schema", out var v2Schema)
                ? v2Schema.GetString() : null;
            evidence["formatVersion"] = v2.TryGetProperty("formatVersion", out var version) &&
                version.ValueKind == JsonValueKind.Number ? version.GetInt32() : (int?)null;
            evidence["executionOwnership"] = v2.TryGetProperty("executionOwnership",
                out var ownership) ? ownership.GetString() : null;
            evidence["contentSha256"] = v2.TryGetProperty("contentSha256", out var contentHash)
                ? contentHash.GetString() : null;
            evidence["worldGeneration"] = v2.TryGetProperty("worldGeneration", out var generation) &&
                generation.ValueKind == JsonValueKind.Number ? generation.GetInt64() : (long?)null;
            if (v2.TryGetProperty("statics", out var statics) &&
                statics.ValueKind == JsonValueKind.Object)
            {
                evidence["staticsPresent"] = true;
                evidence["staticsSha256"] = statics.TryGetProperty("staticsSha256", out var sha)
                    ? sha.GetString() : null;
                evidence["staticsBytes"] = statics.TryGetProperty("staticsBytes", out var bytes) &&
                    bytes.ValueKind == JsonValueKind.Number ? bytes.GetInt64() : (long?)null;
                evidence["captureCalls"] = statics.TryGetProperty("captureCalls",
                    out var calls) && calls.ValueKind == JsonValueKind.Number
                    ? calls.GetInt32() : (int?)null;
                evidence["capturedAfterTeardown"] = statics.TryGetProperty(
                    "capturedAfterTeardown", out var after) &&
                    after.ValueKind == JsonValueKind.True;
            }
            else
            {
                evidence["staticsPresent"] = false;
            }
            if (v2.TryGetProperty("continuationsV2", out var block) &&
                block.ValueKind == JsonValueKind.Object)
            {
                evidence["nestedSchema"] = block.TryGetProperty("schema", out var nestedSchema)
                    ? nestedSchema.GetString() : null;
                evidence["nestedVersion"] = block.TryGetProperty("version", out var nestedVersion) &&
                    nestedVersion.ValueKind == JsonValueKind.Number
                    ? nestedVersion.GetInt32() : (int?)null;
                if (block.TryGetProperty("rng", out var rng) &&
                    rng.ValueKind == JsonValueKind.Object)
                {
                    evidence["rngSource"] = rng.TryGetProperty("source", out var source)
                        ? source.GetString() : null;
                    evidence["rngEngineWord"] = rng.TryGetProperty("engineWord",
                        out var engineWord) && engineWord.ValueKind == JsonValueKind.Number
                        ? engineWord.GetInt64() : (long?)null;
                    evidence["rngLegacyWord"] = rng.TryGetProperty("legacyWord",
                        out var legacyWord) && legacyWord.ValueKind == JsonValueKind.Number
                        ? legacyWord.GetInt64() : (long?)null;
                    evidence["rngUnavailable"] = rng.TryGetProperty("rngUnavailable",
                        out var unavailable) && unavailable.ValueKind == JsonValueKind.True;
                    evidence["rngProvenance"] = rng.TryGetProperty("rngProvenance",
                        out var provenance) ? provenance.GetString() : null;
                }
            }
        }
        catch (Exception error)
        {
            evidence["present"] = false;
            evidence["reason"] = error.GetType().Name + ": " + error.Message;
        }
        return evidence;
    }

    private static bool CompareM6States(Dictionary<string, object?>? expected,
        Dictionary<string, object?> actual, out string detail)
    {
        if (expected is null)
        {
            detail = "save evidence state missing";
            return false;
        }
        static double Number(Dictionary<string, object?>? row, string key)
        {
            if (row is null || !row.TryGetValue(key, out object? value) || value is null)
                return 0d;
            return value switch
            {
                JsonElement element when element.ValueKind == JsonValueKind.Number =>
                    element.GetDouble(),
                double number => number,
                float number => number,
                long number => number,
                int number => number,
                _ => 0d,
            };
        }
        static long Long(Dictionary<string, object?>? row, string key)
        {
            if (row is null || !row.TryGetValue(key, out object? value) || value is null)
                return 0L;
            return value switch
            {
                JsonElement element when element.ValueKind == JsonValueKind.Number =>
                    element.GetInt64(),
                long number => number,
                int number => number,
                double number => (long)number,
                _ => 0L,
            };
        }
        static List<string> Keys(Dictionary<string, object?>? row, string key)
        {
            if (row is null || !row.TryGetValue(key, out object? value) || value is null)
                return new List<string>();
            if (value is JsonElement element && element.ValueKind == JsonValueKind.Array)
                return element.EnumerateArray().Select(item => item.GetString() ?? "")
                    .ToList();
            if (value is IEnumerable<object?> rows)
                return rows.Select(item => item?.ToString() ?? "").ToList();
            return new List<string>();
        }
        bool clock = Math.Abs(Number(expected, "clock") - Number(actual, "clock")) < 1e-6;
        bool trains = Long(expected, "trainCount") == Long(actual, "trainCount");
        bool vehicles = Long(expected, "vehicleCount") == Long(actual, "vehicleCount");
        bool frame = Long(expected, "nativeFrame") == Long(actual, "nativeFrame");
        bool drivers = Keys(expected, "driverKeys").SequenceEqual(Keys(actual, "driverKeys"),
            StringComparer.Ordinal);
        detail = $"clock={clock} {Number(expected, "clock"):R}/{Number(actual, "clock"):R} " +
                 $"trains={trains} vehicles={vehicles} frame={frame} drivers={drivers}";
        return clock && trains && vehicles && frame && drivers;
    }

    private Dictionary<string, object?> ReadM6MatrixJson(string fileName)
    {
        try
        {
            string path = Path.Combine(_options.StateDir ?? ".", fileName);
            if (!File.Exists(path)) return new Dictionary<string, object?>();
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return new Dictionary<string, object?>();
            return JsonSerializer.Deserialize<Dictionary<string, object?>>(
                document.RootElement.GetRawText()) ?? new Dictionary<string, object?>();
        }
        catch
        {
            return new Dictionary<string, object?>();
        }
    }

    private void WriteM6MatrixJson(string fileName, object evidence)
    {
        try
        {
            string directory = _options.StateDir ?? ".";
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, fileName);
            File.WriteAllText(path, JsonSerializer.Serialize(evidence,
                new JsonSerializerOptions { WriteIndented = true }));
            RecordShellCheck("M6 matrix evidence written " + fileName, true, path);
        }
        catch (Exception error)
        {
            _shellFailures.Add("M6 matrix evidence write failed: " + error.Message);
        }
    }
}

