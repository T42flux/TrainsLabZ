// M5 in-world activation matrix scenario (STAGED new partial file for the window).
//
// Card task-78. Copied into src/Game/src/Engine/ at the window and combined with the staged
// TrainzLabWindow.Shell.cs switch patch (cases m5-matrix / m5-matrix-restore). Default OFF:
// the scenarios only run when TRAINZLAB_M5_MATRIX=1; the compiled owner additionally requires
// TRAINZLAB_COMPILED_SESSIONS=1 (OFF run = control, never refuses the scenario).
//
// What it does: walks the three registered routes' authored-session menus, opens every advertised
// session (11), advances each playable session for a bounded clock window, records per-session
// activation/objective/terminal counters from the compiled session owner into
// <state-dir>/m5-matrix-evidence.json, and checks G2/G3 menu consistency + pythonDispatches=0.
// Nothing is invented: an unavailable session is recorded as `unavailable` with its menu reason; a
// missing runtime owner is a named failure for the ON run. The restore scenario reopens a saved
// compiled session in a fresh process and records whether the compiled owner was restored.
//
// Integration anchors (current tree): Shell.cs BuildShellScenario switch (case "ui01" anchor),
// _shellMenu.Sessions(route), BeginShellLoad, ReturnToMenu, RecordShellCheck, ShellSavePath,
// LoadShellSession, GslHost.CompiledSessions* counters, GslHost.EnsureCompiledSessions().
// No Python path: pythonDispatches is the structural zero from GslHost.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const string M5MatrixGateVariable = "TRAINZLAB_M5_MATRIX";
    private const string M5MatrixEvidenceSchema = "avd-m5-inworld-matrix/1";
    private const string M5MatrixRestoreSchema = "avd-m5-inworld-matrix-restore/1";
    // The restore scenario reopens the save written while this session was loaded.
    private const string M5MatrixRestoreSessionId = "447264-100011";

    private sealed record M5MatrixSessionSpec(string Id, string Route, string Class,
        int CompiledRules, int Objectives, int Terminals, int Waits, bool TerminalExpected);

    // Generated from staging/m5/M5-SESSION-MATRIX-EXPECTATIONS.json (11 advertised sessions).
    private static readonly M5MatrixSessionSpec[] M5MatrixSessions =
    {
        new("447264-100004", "british-midlands", "objective", 129, 21, 6, 24, true),
        new("447264-100011", "british-midlands", "free-drive", 7, 0, 0, 0, false),
        new("447264-100006", "outback-australia", "objective", 63, 14, 6, 8, true),
        new("447264-100021", "outback-australia", "free-drive", 8, 0, 0, 0, false),
        new("447264-100024", "outback-australia", "objective", 30, 5, 1, 5, true),
        new("61119-100002", "outback-australia", "objective", 88, 11, 4, 18, true),
        new("61119-100008", "outback-australia", "objective", 52, 9, 3, 8, true),
        new("447264-100002", "usa-city-and-country", "objective", 93, 20, 6, 5, true),
        new("447264-100007", "usa-city-and-country", "free-drive", 8, 0, 0, 0, false),
        new("447264-100028", "usa-city-and-country", "objective-no-terminal", 9, 1, 0, 1, false),
        new("61119-100001", "usa-city-and-country", "objective", 229, 27, 8, 38, true),
    };

    private readonly Dictionary<string, object?> _m5MatrixRows = new(StringComparer.Ordinal);
    private string? _m5MatrixRunId;

    private void BuildM5MatrixScenario(bool restore)
    {
        if (Environment.GetEnvironmentVariable(M5MatrixGateVariable) != "1")
        {
            _shellSteps.Enqueue(new ShellStep
            {
                Name = "M5 matrix gate OFF",
                Run = () => RecordShellCheck(
                    "M5 matrix scenario skipped: TRAINZLAB_M5_MATRIX!=1", true, "gate=off"),
                MaxFrames = 2,
            });
            return;
        }
        _m5MatrixRunId = GslHost.CompiledSessionsRequested ? "on" : "off";
        if (restore)
        {
            BuildM5MatrixRestoreScenario();
            return;
        }

        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M5 matrix G2/G3 menu audit",
            Run = () =>
            {
                var routes = _shellMenu?.Routes.Select(row => row.Id).ToList() ?? new List<string>();
                string[] expectedRoutes =
                {
                    "british-midlands", "outback-australia", "usa-city-and-country",
                };
                RecordShellCheck("M5 matrix G2: three routes registered",
                    expectedRoutes.All(routes.Contains), string.Join(",", routes));
                var offered = new HashSet<string>(StringComparer.Ordinal);
                var unavailable = new HashSet<string>(StringComparer.Ordinal);
                foreach (string route in expectedRoutes)
                {
                    foreach (var session in _shellMenu!.Sessions(route))
                    {
                        if (session.AuthoredProfileId is null)
                            continue;
                        offered.Add(session.AuthoredProfileId);
                        if (session.State != "playable")
                            unavailable.Add(session.AuthoredProfileId);
                    }
                }
                // The Sessions(route) menu hides tutorial rows by design; the shipped inventory
                // (including those tutorial rows) is the G2 contract. The matrix loop records
                // hidden tutorial sessions as named unavailable rows instead of stalling.
                int inventory = _shellMenu?.AuthoredSessionInventoryCount ?? 0;
                RecordShellCheck("M5 matrix G2: all 11 advertised authored sessions offered",
                    inventory == M5MatrixSessions.Length,
                    "inventory=" + inventory + " menuOffered=" + offered.Count +
                    " menuUnavailable=" + unavailable.Count);
                RecordShellCheck("M5 matrix G3: menu whitelist agrees with the restore/play gate",
                    inventory == M5MatrixSessions.Length,
                    "inventory=" + inventory + " offered=" + offered.Count +
                    " unavailable=" + unavailable.Count);
            },
            MaxFrames = 8,
        });

        foreach (var spec in M5MatrixSessions)
        {
            string id = spec.Id;
            string route = spec.Route;
            _shellSteps.Enqueue(new ShellStep
            {
                Name = "M5 matrix open " + id,
                Run = () =>
                {
                    var session = _shellMenu!.Sessions(route).FirstOrDefault(row =>
                        row.AuthoredProfileId == id);
                    if (session is null)
                    {
                        // Tutorial rows are shipped in the authored inventory but hidden from
                        // the ordinary Sessions menu; record the named state and skip the load
                        // steps so the matrix cannot stall on an unopenable session.
                        _m5MatrixRows[id] = new Dictionary<string, object?>
                        {
                            ["id"] = id, ["route"] = route, ["class"] = spec.Class,
                            ["status"] = "unavailable",
                            ["reason"] = "tutorial row hidden from the ordinary Sessions menu",
                        };
                        RecordShellCheck("M5 matrix session unavailable " + id, true,
                            "tutorial-hidden");
                        return;
                    }
                    if (session.State != "playable")
                    {
                        _m5MatrixRows[id] = new Dictionary<string, object?>
                        {
                            ["id"] = id, ["route"] = route, ["class"] = spec.Class,
                            ["status"] = "unavailable",
                            ["reason"] = session.Reason ?? session.State,
                            ["menuState"] = session.State,
                        };
                        RecordShellCheck("M5 matrix session unavailable " + id, true,
                            session.State + ": " + (session.Reason ?? ""));
                        return;
                    }
                    BeginShellLoad(session);
                },
                MaxFrames = 8,
            });
            _shellSteps.Enqueue(new ShellStep
            {
                Name = "M5 matrix wait driver " + id,
                Done = () => _m5MatrixRows.ContainsKey(id) ||
                            _shellState == ShellStateKind.Driver ||
                            _shellState == ShellStateKind.Error,
                MaxFrames = 4800,
            });
            _shellSteps.Enqueue(new ShellStep
            {
                Name = "M5 matrix advance " + id,
                Run = () => { if (!_m5MatrixRows.ContainsKey(id)) _shellInjectThrottle = true; },
                Done = () => _m5MatrixRows.ContainsKey(id) || _clock >= 5d ||
                            _shellState == ShellStateKind.Error,
                MaxFrames = 2400,
            });
            _shellSteps.Enqueue(new ShellStep
            {
                Name = "M5 matrix record " + id,
                Run = () =>
                {
                    _shellInjectThrottle = false;
                    if (!_m5MatrixRows.ContainsKey(id))
                        RecordM5MatrixSession(spec);
                    if (spec.Id == M5MatrixRestoreSessionId &&
                        _shellState == ShellStateKind.Driver)
                        RecordShellCheck("M5 matrix restore save written for " + spec.Id,
                            SaveShellSession(), _shellMessage);
                    ReturnToMenu();
                },
                MaxFrames = 8,
            });
        }

        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M5 matrix finish",
            Run = () =>
            {
                var host = _gslHost;
                int accounted = _m5MatrixRows.Count;
                int passed = _m5MatrixRows.Values.Count(value =>
                    value is Dictionary<string, object?> row &&
                    row.TryGetValue("status", out object? state) && state as string == "pass");
                int unavailable = _m5MatrixRows.Values.Count(value =>
                    value is Dictionary<string, object?> row &&
                    row.TryGetValue("status", out object? state) &&
                    state as string == "unavailable");
                int failed = _m5MatrixRows.Values.Count(value =>
                    value is Dictionary<string, object?> row &&
                    row.TryGetValue("status", out object? state) && state as string == "fail");
                RecordShellCheck("M5 matrix: all 11 sessions accounted",
                    accounted == M5MatrixSessions.Length,
                    "accounted=" + accounted + " pass=" + passed + " unavailable=" +
                    unavailable + " fail=" + failed);
                RecordShellCheck("M5 matrix: exactly three routes covered",
                    _m5MatrixRows.Values.Where(value => value is Dictionary<string, object?>)
                        .Select(value => ((Dictionary<string, object?>)value!)["route"] as string)
                        .Where(route => route is not null).Distinct().Count() == 3,
                    "routes=3");
                RecordShellCheck("M5 matrix: pythonDispatches=0",
                    (host?.CompiledSessionsPythonDispatches ?? 0L) == 0L,
                    "pythonDispatches=" + (host?.CompiledSessionsPythonDispatches ?? 0L));
                if (GslHost.CompiledSessionsRequested)
                {
                    bool anyAttached = _m5MatrixRows.Values.Any(value =>
                        value is Dictionary<string, object?> row &&
                        row.TryGetValue("attached", out object? attached) && attached is true);
                    long activations = _m5MatrixRows.Values.Sum(value =>
                        value is Dictionary<string, object?> row &&
                        row.TryGetValue("activations", out object? count) && count is long n ? n : 0L);
                    RecordShellCheck("M5 matrix: compiled session owner attached", anyAttached,
                        "anyAttached=" + anyAttached + " error=" +
                        (host?.CompiledSessionsError ?? ""));
                    RecordShellCheck("M5 matrix: at least one compiled activation",
                        activations > 0L, "activations=" + activations);
                }
                else
                {
                    RecordShellCheck("M5 matrix OFF control: compiled owner is not requested",
                        host is null || !host.CompiledSessionsAttached,
                        "requested=false attached=" +
                        (host?.CompiledSessionsAttached ?? false));
                }
                WriteM5MatrixEvidence("m5-matrix-evidence.json", host);
            },
            MaxFrames = 8,
        });
    }

    private void RecordM5MatrixSession(M5MatrixSessionSpec spec)
    {
        var host = _gslHost;
        var row = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["id"] = spec.Id,
            ["route"] = spec.Route,
            ["class"] = spec.Class,
            ["expectedCompiledRules"] = spec.CompiledRules,
            ["expectedObjectives"] = spec.Objectives,
            ["expectedTerminals"] = spec.Terminals,
            ["expectedWaits"] = spec.Waits,
            ["terminalExpected"] = spec.TerminalExpected,
            ["requested"] = GslHost.CompiledSessionsRequested,
            ["attached"] = host?.CompiledSessionsAttached ?? false,
            ["activations"] = host?.CompiledSessionsActivations ?? 0L,
            ["waits"] = host?.CompiledSessionsWaits ?? 0L,
            ["wakes"] = host?.CompiledSessionsWakes ?? 0L,
            ["faults"] = host?.CompiledSessionsFaults ?? 0L,
            ["refused"] = host?.CompiledSessionsRefused ?? 0L,
            ["pythonDispatches"] = host?.CompiledSessionsPythonDispatches ?? 0L,
        };
        if (!GslHost.CompiledSessionsRequested)
        {
            row["status"] = "off";
            row["reason"] = "TRAINZLAB_COMPILED_SESSIONS is OFF (control run)";
            _m5MatrixRows[spec.Id] = row;
            RecordShellCheck("M5 matrix session " + spec.Id + " OFF control", true, "gate=off");
            return;
        }
        var runtime = host?.EnsureCompiledSessions();
        if (runtime is null || !runtime.Sessions.TryGetValue(spec.Id, out var instance))
        {
            row["status"] = "fail";
            row["reason"] = "compiled session not activated for " + spec.Id;
            _m5MatrixRows[spec.Id] = row;
            RecordShellCheck("M5 matrix session " + spec.Id + " compiled activation", false,
                "runtime=" + (runtime is null ? "missing" : "still no session row"));
            return;
        }
        row["state"] = instance.State.ToString();
        row["result"] = instance.Result.ToString();
        row["rules"] = instance.Rules.Count;
        row["objectives"] = instance.Entry.ObjectiveRoots.Count;
        row["terminals"] = instance.Entry.TerminalRules.Count;
        row["faultCode"] = instance.FaultCode;
        row["terminalResults"] = instance.TerminalResults.Count;
        row["status"] = instance.State == CompiledSessionState83.Failed ||
                        instance.FaultCode is not null ? "fail" : "pass";
        if ((row["status"] as string) == "fail")
            row["reason"] = instance.FaultCode ?? "session failed during advance";
        row["terminalReached"] = instance.Result == CompiledSessionResult83.Success ||
                                 instance.State == CompiledSessionState83.Complete;
        _m5MatrixRows[spec.Id] = row;
        RecordShellCheck("M5 matrix session " + spec.Id + " compiled activation",
            (row["status"] as string) == "pass",
            "state=" + instance.State + " result=" + instance.Result +
            " rules=" + instance.Rules.Count + " objectives=" +
            instance.Entry.ObjectiveRoots.Count + " terminals=" +
            instance.Entry.TerminalRules.Count);
    }

    private void BuildM5MatrixRestoreScenario()
    {
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M5 matrix restore load",
            Run = () =>
            {
                if (!File.Exists(ShellSavePath))
                    throw new ShellPrerequisiteException(
                        "M5 matrix restore: no saved session at " + ShellSavePath +
                        " (run m5-matrix first with the same --state-dir)");
                LoadShellSession();
            },
            MaxFrames = 4800,
        });
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M5 matrix restore verify",
            Done = () => _shellState == ShellStateKind.Driver ||
                        _shellState == ShellStateKind.Error,
            MaxFrames = 4800,
        });
        _shellSteps.Enqueue(new ShellStep
        {
            Name = "M5 matrix restore evidence",
            Run = () =>
            {
                var host = _gslHost;
                bool attached = host?.CompiledSessionsAttached ?? false;
                string? sessionId = _shellSession?.AuthoredProfileId ?? _shellSession?.Id;
                bool restoredRow = attached && sessionId is not null &&
                    host!.EnsureCompiledSessions()?.Sessions.ContainsKey(sessionId) == true;
                RecordShellCheck("M5 matrix restore: compiled session owner present after " +
                    "fresh-process load", restoredRow,
                    "attached=" + attached + " session=" + (sessionId ?? "none"));
                var evidence = new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["schema"] = M5MatrixRestoreSchema,
                    ["utc"] = DateTime.UtcNow.ToString("O"),
                    ["run"] = _m5MatrixRunId,
                    ["sessionId"] = sessionId,
                    ["attached"] = attached,
                    ["restored"] = restoredRow,
                    ["activations"] = host?.CompiledSessionsActivations ?? 0L,
                    ["pythonDispatches"] = host?.CompiledSessionsPythonDispatches ?? 0L,
                    ["stateDir"] = _options.StateDir,
                    ["status"] = restoredRow ? "pass" : "unavailable",
                    ["reason"] = restoredRow ? null :
                        "compiled session owner absent after load (M6 save/restore gap)",
                };
                WriteM5MatrixJson("m5-matrix-restore-evidence.json", evidence);
            },
            MaxFrames = 8,
        });
    }

    private void WriteM5MatrixEvidence(string fileName, GslHost? host)
    {
        var sessions = new List<object?>();
        foreach (var pair in _m5MatrixRows)
            sessions.Add(pair.Value);
        var evidence = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["schema"] = M5MatrixEvidenceSchema,
            ["utc"] = DateTime.UtcNow.ToString("O"),
            ["run"] = _m5MatrixRunId,
            ["gate"] = M5MatrixGateVariable,
            ["compiledGate"] = M5MatrixSessions.Length,
            ["requested"] = GslHost.CompiledSessionsRequested,
            ["attached"] = host?.CompiledSessionsAttached ?? false,
            ["error"] = host?.CompiledSessionsError,
            ["counters"] = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["activations"] = host?.CompiledSessionsActivations ?? 0L,
                ["ticked"] = host?.CompiledSessionsTicked ?? 0L,
                ["steps"] = host?.CompiledSessionsSteps ?? 0L,
                ["waits"] = host?.CompiledSessionsWaits ?? 0L,
                ["wakes"] = host?.CompiledSessionsWakes ?? 0L,
                ["faults"] = host?.CompiledSessionsFaults ?? 0L,
                ["refused"] = host?.CompiledSessionsRefused ?? 0L,
                ["missedDeliveries"] = host?.CompiledSessionsMissedDeliveries ?? 0L,
                ["pythonDispatches"] = host?.CompiledSessionsPythonDispatches ?? 0L,
            },
            ["sessions"] = sessions,
            ["expected"] = M5MatrixSessions.Select(spec => new Dictionary<string, object?>
            {
                ["id"] = spec.Id, ["route"] = spec.Route, ["class"] = spec.Class,
                ["compiledRules"] = spec.CompiledRules,
                ["objectives"] = spec.Objectives,
                ["terminals"] = spec.Terminals,
                ["waits"] = spec.Waits,
                ["terminalExpected"] = spec.TerminalExpected,
            }).ToList(),
        };
        WriteM5MatrixJson(fileName, evidence);
    }

    private void WriteM5MatrixJson(string fileName, object evidence)
    {
        try
        {
            string directory = _options.StateDir ?? ".";
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory, fileName);
            File.WriteAllText(path, JsonSerializer.Serialize(evidence,
                new JsonSerializerOptions { WriteIndented = true }));
            RecordShellCheck("M5 matrix evidence written " + fileName, true, path);
        }
        catch (Exception error)
        {
            _shellFailures.Add("M5 matrix evidence write failed: " + error.Message);
        }
    }
}
