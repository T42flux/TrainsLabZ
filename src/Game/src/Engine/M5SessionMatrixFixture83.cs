// M5 stage-2 — headless 11-session matrix self-check fixture (STAGED; new-file only).
//
// Card: M5 stage-2 (offline prep for one short window). This file is authored under
// artifacts/compiled-gameplay-20261027/planning/step-cde/staging/m5/stage2/src/ and is NOT
// part of the build yet. Integration: copy to src/Game/src/Engine/M5SessionMatrixFixture83.cs
// next to CompiledSessionRuntime83.cs; no csproj edit (default compile glob).
//
// Gating: the module initializer runs before Main only when TRAINZLAB_COMPILED_SESSIONS_DIFF
// names an output directory (same convention as CompiledRuleRuntime83's M2.2 fixture and the
// M1.1 event diff; no Program.cs edit). With the variable unset this is one environment read.
//
// What it proves (no live world needed):
//   * the staged compiled catalogue loads and validates (11 sessions / 3 routes / 721 rules /
//     716 compiled + 5 refused / 46 usable programs + 1 blocked program / 47 classes);
//   * all 11 shipped sessions register and activate under the documented activation law, with
//     the expected objective/terminal/container/wait/refused shape and no menu-only row;
//   * objective sessions carry a decoded EndScenario/TutorialComplete terminal; the
//     objective-no-terminal session (Big Boy) and the three Free Drive sessions correctly have
//     none; the 5 refused SetSignalExtendedRule rules stay visible by name, never substituted;
//   * synthetic known-answer programs prove the runtime mechanics the real matrix window needs:
//     a decoded terminal completes a session, an unsupported op faults/fails explicitly, a
//     program-less rule is refused by name, and a msg_dispatch wait is delivered/woken on the
//     typed event shape;
//   * structural PythonDispatches == 0 and the catalogue content hash match.
//
// It does NOT claim decoded objective completion for the shipped sessions: that needs the
// host seam bindings and is the matrix window's gate (M5-ACCEPTANCE-PLAN §3 step 4).
// Exit codes: 0 green, 2 setup/failure, 3 matrix mismatch (mirrors M2.2).

using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace TrainzLab.Engine;

public static class M5SessionMatrixFixture83
{
    public const string EnvDiff = "TRAINZLAB_COMPILED_SESSIONS_DIFF";
    public const string EnvCatalog = "TRAINZLAB_COMPILED_SESSIONS_CATALOG";
    public const string EvidenceSchema = "avd-m5-compiled-sessions-diff/1";
    public const string CatalogRelative =
        "artifacts/compiled-gameplay-20261027/planning/step-cde/staging/m5/fixtures/m5-compiled-sessions.json";
    public const string RuntimeAssetRelative = "assets/local/catalog/m5/compiled-sessions.json";
    public const string ExpectedCompiledContentSha256 =
        "5d9ec28a165d460076ac7096c2b1f1949e8f1d83d4a6eef858f2f7744ec8e6a9";
    public const int ExpectedSessions = 11;
    public const int ExpectedRules = 721;
    public const int ExpectedCompiled = 716;
    public const int ExpectedRefused = 5;
    public const int ExpectedPrograms = 46;
    public const int ExpectedClasses = 47;
    public const int ExpectedActivatedRules = 518;
    public const int ExpectedRefusedActivated = 5;
    public const int ExpectedObjectives = 108;
    public const int ExpectedContainers = 99;
    public const int ExpectedWaits = 107;
    public const int ExpectedTerminals = 34;
    public const int ExpectedTutorials = 3;
    public const int ExpectedFreeDrive = 3;
    public const string BlockedClassName = "SetSignalExtendedRule";

    public static int Run(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        Directory.CreateDirectory(directory);
        var checks = new Dictionary<string, object?>(StringComparer.Ordinal);
        var report = new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            ["schema"] = EvidenceSchema,
            ["utc"] = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture),
            ["catalogue"] = null,
            ["checks"] = checks,
            ["sessions"] = null,
            ["synthetic"] = null,
        };
        try
        {
            var host = new FixtureHost();
            string? cataloguePath = ResolveCatalogue();
            checks["catalogueFile"] = Row(cataloguePath is not null,
                cataloguePath ?? "catalogue not found (env " + EnvCatalog + " or " + CatalogRelative + ")");
            if (cataloguePath is null)
                return Finish(directory, report, checks, "catalogue file missing", 2);
            var catalog = CompiledSessionCatalog83.Load(cataloguePath);
            report["catalogue"] = new Dictionary<string, object?>
            {
                ["path"] = cataloguePath,
                ["sha256"] = Sha256File(cataloguePath),
                ["contentSha256"] = catalog.ContentSha256,
                ["schema"] = catalog.Schema,
                ["sessions"] = catalog.Sessions.Count,
                ["rules"] = catalog.Coverage.RuleCount,
                ["compiledRules"] = catalog.Coverage.CompiledRules,
                ["refusedRules"] = catalog.Coverage.BlockedRules,
                ["programs"] = catalog.Programs.Count,
                ["blockedPrograms"] = catalog.BlockedPrograms.Count,
                ["classes"] = catalog.Coverage.DistinctRuleClasses,
            };
            checks["catalogueSchema"] = Row(catalog.Schema == CompiledSessionCatalog83.SchemaId,
                catalog.Schema);
            checks["catalogueCoverage"] = Row(catalog.Coverage.Ok &&
                catalog.Sessions.Count == ExpectedSessions &&
                catalog.Coverage.RuleCount == ExpectedRules &&
                catalog.Coverage.CompiledRules == ExpectedCompiled &&
                catalog.Coverage.BlockedRules == ExpectedRefused &&
                catalog.Programs.Count == ExpectedPrograms &&
                catalog.Coverage.DistinctRuleClasses == ExpectedClasses,
                "sessions=" + catalog.Sessions.Count + " rules=" + catalog.Coverage.RuleCount +
                " compiled=" + catalog.Coverage.CompiledRules +
                " refused=" + catalog.Coverage.BlockedRules + " programs=" +
                catalog.Programs.Count + " classes=" + catalog.Coverage.DistinctRuleClasses);
            checks["catalogueContentHash"] = Row(
                catalog.ContentSha256 == ExpectedCompiledContentSha256, catalog.ContentSha256);
            checks["blockedProgram"] = Row(
                catalog.BlockedPrograms.Count == 1 &&
                catalog.BlockedPrograms[0].ScriptClass == BlockedClassName &&
                catalog.BlockedPrograms[0].UnsupportedCodes.Contains("M5-UNRESOLVED-BRANCH"),
                string.Join(",", catalog.BlockedPrograms.Select(p => p.ScriptClass)));

            var runtime = new CompiledSessionRuntime83(host, catalog);
            int registered = runtime.RegisterAll();
            checks["registerAll"] = Row(registered == ExpectedSessions, registered.ToString(
                CultureInfo.InvariantCulture));

            var sessionRows = new List<Dictionary<string, object?>>();
            int objectiveSessions = 0, noTerminalSessions = 0, freeDriveSessions = 0,
                tutorialSessions = 0, objectiveRoots = 0, containers = 0, waits = 0, terminals = 0,
                activatedTotal = 0, refusedActivated = 0;
            bool allActive = true, activationLawOk = true, refusedVisible = true;
            foreach (var entry in catalog.Sessions)
            {
                var expected = ExpectedActivation(entry, catalog);
                var state = runtime.Activate(entry.SessionId);
                runtime.Sessions.TryGetValue(entry.SessionId, out var session);
                int activated = session?.Rules.Count ?? 0;
                int refused = session?.Rules.Values.Count(r =>
                    r.State == CompiledSessionRuleState83.Refused) ?? 0;
                bool active = session?.State == CompiledSessionState83.Active;
                bool lawOk = activated == expected.Count;
                bool refusedOk = refused == expected.Count(i =>
                    entry.Rule(i)?.ProgramKey is null);
                var terminalClasses = entry.TerminalRules
                    .Select(index => entry.Rule(index)?.ScriptClass ?? "")
                    .Where(name => name.Length != 0).Distinct(StringComparer.Ordinal).ToList();
                bool objective = entry.ObjectiveRoots.Count > 0 && entry.TerminalRules.Count > 0;
                bool noTerminal = entry.ObjectiveRoots.Count > 0 && entry.TerminalRules.Count == 0;
                bool freeDrive = entry.ObjectiveRoots.Count == 0 && entry.TerminalRules.Count == 0;
                if (objective) objectiveSessions++;
                if (noTerminal) noTerminalSessions++;
                if (freeDrive) freeDriveSessions++;
                if (entry.Tutorial == true) tutorialSessions++;
                objectiveRoots += entry.ObjectiveRoots.Count;
                containers += entry.ContainerRules.Count;
                waits += entry.WaitRules.Count;
                terminals += entry.TerminalRules.Count;
                activatedTotal += activated;
                refusedActivated += refused;
                allActive &= active;
                activationLawOk &= lawOk;
                refusedVisible &= refusedOk;
                sessionRows.Add(new Dictionary<string, object?>(StringComparer.Ordinal)
                {
                    ["sessionId"] = entry.SessionId,
                    ["name"] = entry.Name,
                    ["route"] = entry.Route,
                    ["kind"] = objective ? "objective" : noTerminal ? "objective-no-terminal"
                        : freeDrive ? "free-drive" : "other",
                    ["rules"] = entry.RuleCount,
                    ["expectedActivated"] = expected.Count,
                    ["activated"] = activated,
                    ["refusedRules"] = entry.BlockedRules,
                    ["refusedVisible"] = refused,
                    ["activatedState"] = state.ToString(),
                    ["runtimeState"] = session?.State.ToString() ?? "missing",
                    ["objectiveRoots"] = entry.ObjectiveRoots.Count,
                    ["terminalRules"] = entry.TerminalRules.Count,
                    ["terminalClasses"] = terminalClasses,
                    ["containerRules"] = entry.ContainerRules.Count,
                    ["waitRules"] = entry.WaitRules.Count,
                });
            }
            report["sessions"] = sessionRows;
            checks["activateAll"] = Row(allActive, "all sessions Active after activation");
            checks["activationLaw"] = Row(activationLawOk,
                "activated=" + activatedTotal + " expected=" + ExpectedActivatedRules);
            checks["activationTotal"] = Row(activatedTotal == ExpectedActivatedRules,
                activatedTotal.ToString(CultureInfo.InvariantCulture));
            checks["refusedVisible"] = Row(refusedVisible && refusedActivated == ExpectedRefusedActivated,
                "refusedVisible=" + refusedActivated + " expected=" + ExpectedRefusedActivated);
            checks["objectiveSessions"] = Row(objectiveSessions == 7,
                objectiveSessions.ToString(CultureInfo.InvariantCulture));
            checks["noTerminalSession"] = Row(noTerminalSessions == 1 &&
                sessionRows.Any(r => (string?)r["sessionId"] == "447264-100028"),
                noTerminalSessions.ToString(CultureInfo.InvariantCulture));
            checks["freeDriveSessions"] = Row(freeDriveSessions == ExpectedFreeDrive,
                freeDriveSessions.ToString(CultureInfo.InvariantCulture));
            checks["tutorials"] = Row(tutorialSessions == ExpectedTutorials,
                tutorialSessions.ToString(CultureInfo.InvariantCulture));
            checks["objectiveRoots"] = Row(objectiveRoots == ExpectedObjectives,
                objectiveRoots.ToString(CultureInfo.InvariantCulture));
            checks["containers"] = Row(containers == ExpectedContainers,
                containers.ToString(CultureInfo.InvariantCulture));
            checks["waits"] = Row(waits == ExpectedWaits, waits.ToString(CultureInfo.InvariantCulture));
            checks["terminals"] = Row(terminals == ExpectedTerminals,
                terminals.ToString(CultureInfo.InvariantCulture));
            checks["terminalClasses"] = Row(
                sessionRows.SelectMany(r => (List<string>)r["terminalClasses"]!)
                    .All(name => name is "EndScenario" or "TutorialComplete"),
                "EndScenario/TutorialComplete");
            checks["refusedClass"] = Row(
                catalog.Sessions.Where(s => s.BlockedRules > 0)
                    .All(s => s.Rules.Any(rule => rule.Refusal is not null &&
                        rule.ScriptClass == BlockedClassName)),
                BlockedClassName);

            // Synthetic known-answer mechanics: terminal / fault / refusal / typed wait.
            var synthetic = BuildSyntheticCatalogue();
            var synthRuntime = new CompiledSessionRuntime83(host, synthetic);
            synthRuntime.RegisterAll();
            uint source = 910, destination = 911;
            synthRuntime.Activate("synthetic-terminal");
            synthRuntime.Activate("synthetic-fault");
            synthRuntime.Activate("synthetic-refused");
            synthRuntime.Activate("synthetic-wait");
            synthRuntime.Step(0.0);
            synthRuntime.Sessions.TryGetValue("synthetic-terminal", out var terminalSession);
            bool terminalOk = terminalSession?.State == CompiledSessionState83.Complete &&
                terminalSession.Result == CompiledSessionResult83.Success;
            synthRuntime.Sessions.TryGetValue("synthetic-fault", out var faultSession);
            bool faultOk = faultSession?.State == CompiledSessionState83.Failed &&
                faultSession.Rules.Values.Any(rule =>
                    rule.State == CompiledSessionRuleState83.Faulted &&
                    (rule.LastError ?? "").StartsWith("M5-OP-UNSUPPORTED", StringComparison.Ordinal));
            synthRuntime.Sessions.TryGetValue("synthetic-refused", out var refusedSession);
            bool refusedSessionOk = refusedSession?.Rules.Values.Any(rule =>
                rule.State == CompiledSessionRuleState83.Refused &&
                rule.LastError == "M5-UNSUPPORTED-CONSTRUCT") == true;
            synthRuntime.Sessions.TryGetValue("synthetic-wait", out var waitSession);
            bool waitArmed = waitSession?.Rules.Values.Any(rule =>
                rule.State == CompiledSessionRuleState83.Waiting &&
                rule.Wait?.Kind == CompiledSessionWaitKind83.Event &&
                rule.Wait.Major == "Stage2" && rule.Wait.Minor == "Ping") == true;
            int woken = synthRuntime.Deliver(new CompiledRuleEvent83(7, source, destination,
                "Stage2", "Ping"));
            synthRuntime.Step(1.0);
            bool waitOk = waitArmed && woken == 1 && waitSession!.Rules.Values.Any(rule =>
                rule.State == CompiledSessionRuleState83.Ended);
            report["synthetic"] = new Dictionary<string, object?>
            {
                ["terminal"] = Row(terminalOk, terminalSession?.State.ToString() ?? "missing"),
                ["fault"] = Row(faultOk, faultSession?.FaultCode ?? "missing"),
                ["refused"] = Row(refusedSessionOk, "M5-UNSUPPORTED-CONSTRUCT"),
                ["wait"] = Row(waitOk, "armed=" + waitArmed + " woken=" + woken),
                ["pythonDispatches"] = 0L,
            };
            checks["syntheticTerminal"] = report["synthetic"] is Dictionary<string, object?> s1
                ? s1["terminal"] : Row(false, "missing");
            checks["syntheticFault"] = report["synthetic"] is Dictionary<string, object?> s2
                ? s2["fault"] : Row(false, "missing");
            checks["syntheticRefused"] = report["synthetic"] is Dictionary<string, object?> s3
                ? s3["refused"] : Row(false, "missing");
            checks["syntheticWait"] = report["synthetic"] is Dictionary<string, object?> s4
                ? s4["wait"] : Row(false, "missing");
            // M5 stage-3 multi-case msg_dispatch waits: each scenario runs in its own runtime so a
            // delivery cannot retire another scenario's wait (one runtime = one session world).
            CompiledSessionRuntime83 NewStage3Runtime(params string[] ids)
            {
                var stage3Runtime = new CompiledSessionRuntime83(host, synthetic);
                stage3Runtime.RegisterAll();
                foreach (string id in ids)
                    stage3Runtime.Activate(id);
                stage3Runtime.Step(0.0);
                return stage3Runtime;
            }

            using (var multiRuntime = NewStage3Runtime("synthetic-multi-wait"))
            {
                multiRuntime.Sessions.TryGetValue("synthetic-multi-wait", out var multiSession);
                var multiRule = multiSession?.Rules.Values.FirstOrDefault();
                bool multiArmed = multiRule?.State == CompiledSessionRuleState83.Waiting &&
                    multiRule.Wait?.Plan is { } armedPlan && armedPlan.Cases.Count == 2 &&
                    armedPlan.Cases[0].Label == "Stage3/A" &&
                    armedPlan.Cases[1].Label == "Stage3/B" &&
                    armedPlan.NoMatchPc == 1;
                int multiWoken = multiRuntime.Deliver(new CompiledRuleEvent83(11, source,
                    destination, "Stage3", "B"));
                bool multiWokeCase = multiWoken == 1 &&
                    multiRule?.State == CompiledSessionRuleState83.Ready && multiRule.Pc == 3;
                multiRuntime.Step(2.0);
                bool multiEnded = multiRule?.State == CompiledSessionRuleState83.Ended;
                checks["multiCaseMatchedSecondCase"] = Row(multiArmed && multiWokeCase && multiEnded,
                    "armed=" + multiArmed + " woken=" + multiWoken + " pc=" +
                    (multiRule?.Pc ?? -1) + " retired=" + multiRuntime.WaitRetirements);
            }

            using (var fallthroughRuntime = NewStage3Runtime("synthetic-fallthrough"))
            {
                fallthroughRuntime.Sessions.TryGetValue("synthetic-fallthrough",
                    out var fallthroughSession);
                var fallthroughRule = fallthroughSession?.Rules.Values.FirstOrDefault();
                bool fallthroughArmed = fallthroughRule?.State ==
                    CompiledSessionRuleState83.Waiting;
                int fallthroughWoken = fallthroughRuntime.Deliver(new CompiledRuleEvent83(12,
                    source, destination, "Stage3", "Unknown"));
                bool fallthroughPc = fallthroughRule?.State ==
                    CompiledSessionRuleState83.Ready && fallthroughRule.Pc == 1;
                fallthroughRuntime.Step(3.0);
                checks["multiCaseNoMatchFallthrough"] = Row(fallthroughArmed &&
                    fallthroughWoken == 0 && fallthroughPc &&
                    fallthroughRuntime.NoMatchFallthroughs >= 1 &&
                    fallthroughRule?.State == CompiledSessionRuleState83.Ended,
                    "armed=" + fallthroughArmed + " woken=" + fallthroughWoken +
                    " pc=" + (fallthroughRule?.Pc ?? -1) + " fallthroughs=" +
                    fallthroughRuntime.NoMatchFallthroughs);
            }

            using (var tieRuntime = NewStage3Runtime("synthetic-tie-a", "synthetic-tie-b"))
            {
                int tieWoken = tieRuntime.Deliver(new CompiledRuleEvent83(13, source,
                    destination, "Stage3", "A"));
                tieRuntime.Sessions.TryGetValue("synthetic-tie-a", out var tieA);
                tieRuntime.Sessions.TryGetValue("synthetic-tie-b", out var tieB);
                var tieRuleA = tieA?.Rules.Values.FirstOrDefault();
                var tieRuleB = tieB?.Rules.Values.FirstOrDefault();
                bool tieOk = tieWoken == 2 && tieRuntime.TieBreaks >= 1 &&
                    tieRuleA?.Pc == 2 && tieRuleB?.Pc == 2 &&
                    tieRuntime.LastWakeOrder.Count == 2 &&
                    tieRuntime.LastWakeOrder[0] == "session:synthetic-tie-a:rule:0";
                tieRuntime.Step(4.0);
                checks["multiCaseTieBreak"] = Row(tieOk,
                    "woken=" + tieWoken + " order=" +
                    string.Join(",", tieRuntime.LastWakeOrder));
            }

            CompiledSessionRuntime83? restoreTarget = null;
            try
            {
                using (var sourceRuntime = NewStage3Runtime("synthetic-restore"))
                {
                    var saveDoc = sourceRuntime.ExportContinuationDocument(5.0);
                    sourceRuntime.Sessions.TryGetValue("synthetic-restore", out var savedSession);
                    bool savedWaiting = savedSession?.Rules.Values.Any(rule =>
                        rule.State == CompiledSessionRuleState83.Waiting) == true;
                    restoreTarget = new CompiledSessionRuntime83(host, synthetic);
                    restoreTarget.RegisterAll();
                    bool restored = restoreTarget.RestoreContinuationDocument(saveDoc,
                        out string? restoreCode);
                    int restoredWoken = restoreTarget.Deliver(new CompiledRuleEvent83(14, source,
                        destination, "Stage3", "A"));
                    bool restoredPc = false;
                    bool restoredEnded = false;
                    if (restoreTarget.Sessions.TryGetValue("synthetic-restore",
                            out var restoredSession))
                    {
                        var restoredRule = restoredSession.Rules.Values.FirstOrDefault();
                        restoredPc = restoredRule?.Pc == 2;
                        restoreTarget.Step(6.0);
                        restoredEnded = restoredRule?.State == CompiledSessionRuleState83.Ended;
                    }
                    checks["multiCaseRestore"] = Row(savedWaiting && restored &&
                        restoredWoken >= 1 && restoredPc && restoredEnded,
                        "savedWaiting=" + savedWaiting + " restored=" + restored +
                        " code=" + (restoreCode ?? "") + " woken=" + restoredWoken);
                }
            }
            finally
            {
                restoreTarget?.Dispose();
            }

            using (var badRuntime = NewStage3Runtime("synthetic-bad-unknown",
                       "synthetic-bad-ambiguous", "synthetic-bad-target"))
            {
                string? FaultCode(string sessionId)
                {
                    badRuntime.Sessions.TryGetValue(sessionId, out var badSession);
                    return badSession?.Rules.Values.FirstOrDefault(rule =>
                        rule.State == CompiledSessionRuleState83.Faulted)?.LastError;
                }
                var unknownCode = FaultCode("synthetic-bad-unknown");
                var ambiguousCode = FaultCode("synthetic-bad-ambiguous");
                var duplicateTargetCode = FaultCode("synthetic-bad-target");
                checks["multiCaseUnknownCaseRefused"] = Row(
                    (unknownCode ?? "").StartsWith(CompiledSessionMultiCaseWait83.RefusalUnknownCase,
                        StringComparison.Ordinal), unknownCode ?? "missing");
                checks["multiCaseAmbiguousKeysRefused"] = Row(
                    (ambiguousCode ?? "").StartsWith(
                        CompiledSessionMultiCaseWait83.RefusalAmbiguousKeys,
                        StringComparison.Ordinal), ambiguousCode ?? "missing");
                checks["multiCaseDuplicateTargetRefused"] = Row(
                    (duplicateTargetCode ?? "").StartsWith(
                        CompiledSessionMultiCaseWait83.RefusalDuplicateTarget,
                        StringComparison.Ordinal), duplicateTargetCode ?? "missing");
                report["multiCase"] = new Dictionary<string, object?>
                {
                    ["unknownCase"] = (unknownCode ?? "").StartsWith(
                        CompiledSessionMultiCaseWait83.RefusalUnknownCase,
                        StringComparison.Ordinal),
                    ["ambiguousKeys"] = (ambiguousCode ?? "").StartsWith(
                        CompiledSessionMultiCaseWait83.RefusalAmbiguousKeys,
                        StringComparison.Ordinal),
                    ["duplicateTarget"] = (duplicateTargetCode ?? "").StartsWith(
                        CompiledSessionMultiCaseWait83.RefusalDuplicateTarget,
                        StringComparison.Ordinal),
                };
            }

            checks["structuralPythonDispatches"] = Row(
                CompiledSessionRuntime83.PythonDispatches == 0L, "0");
            report["counters"] = new Dictionary<string, object?>
            {
                ["sessionsRegistered"] = runtime.SessionsRegistered + synthRuntime.SessionsRegistered,
                ["sessionsActivated"] = runtime.SessionsActivated + synthRuntime.SessionsActivated,
                ["rulesActivated"] = runtime.RulesActivated + synthRuntime.RulesActivated,
                ["rulesRefused"] = runtime.RulesRefused + synthRuntime.RulesRefused,
                ["rulesFaulted"] = runtime.RulesFaulted + synthRuntime.RulesFaulted,
                ["steps"] = synthRuntime.Steps,
                ["waits"] = runtime.Waits + synthRuntime.Waits,
                ["wakes"] = synthRuntime.Wakes,
                ["pythonDispatches"] = 0L,
            };
            runtime.Dispose();
            synthRuntime.Dispose();
            return Finish(directory, report, checks, null,
                checks.Values.All(row => row is Dictionary<string, object?> dict &&
                    dict.TryGetValue("ok", out object? ok) && ok is true) ? 0 : 3);
        }
        catch (Exception error)
        {
            return Finish(directory, report, checks,
                error.GetType().Name + ": " + error.Message, 2);
        }
    }

    private static List<int> ExpectedActivation(CompiledSessionEntry83 entry,
        CompiledSessionCatalog83 catalog)
    {
        var activated = new List<int>();
        var seen = new HashSet<int>();
        void Start(int index)
        {
            if (!seen.Add(index)) return;
            activated.Add(index);
            var descriptor = entry.Rule(index);
            if (descriptor is null || descriptor.ProgramKey is null) return;
            if (!catalog.ProgramMap.TryGetValue(descriptor.ProgramKey, out var program)) return;
            if (descriptor.Children.Count == 0) return;
            if (program.Container == "OrderedListRule")
                Start(descriptor.Children[0]);
            else
                foreach (int child in descriptor.Children)
                    Start(child);
        }
        foreach (int root in entry.Roots)
            Start(root);
        return activated;
    }

    private static CompiledSessionCatalog83 BuildSyntheticCatalogue()
    {
        static CompiledSessionProgram83 Program(string key, string class_,
            params CompiledSessionInstruction83[] instructions)
        {
            string hash = Sha256Text(key);
            return new CompiledSessionProgram83
            {
                ProgramKey = key,
                ScriptClass = class_,
                LibrarySha256 = new string('0', 64),
                LibraryScript = key + ".gs",
                Methods = new List<CompiledSessionMethod83>
                {
                    new("$void@" + class_ + "::Run()", "Run", instructions.Length,
                        instructions.ToList()),
                },
                InstructionCount = instructions.Length,
                ContentSha256 = hash,
                Terminal = class_ is "EndScenario" or "TutorialComplete",
            };
        }
        static CompiledSessionEntry83 Session(string id, string ruleClass, string? programKey,
            string? refusal)
        {
            var descriptor = new CompiledSessionRuleDescriptor83
            {
                RuleIndex = 0,
                NativeManagerIndex = 0,
                RecordId = 0,
                ScriptClass = ruleClass,
                ProgramKey = programKey,
                ProgramSha256 = programKey is null ? null : new string('b', 64),
                Refusal = refusal,
            };
            return new CompiledSessionEntry83
            {
                SessionId = id,
                Kuid = "synthetic:" + id,
                Name = id,
                Route = "synthetic",
                DataPath = "synthetic",
                DataSha256 = new string('0', 64),
                SourceSha256 = new string('0', 64),
                RuleCount = 1,
                CompiledRules = programKey is null ? 0 : 1,
                BlockedRules = programKey is null ? 1 : 0,
                Roots = new List<int> { 0 },
                TerminalRules = ruleClass == "EndScenario" ? new List<int> { 0 } : new List<int>(),
                Rules = new List<CompiledSessionRuleDescriptor83> { descriptor },
                ContentSha256 = Sha256Text(id),
            };
        }
        var terminalProgram = Program("synthetic:end", "EndScenario",
            new CompiledSessionInstruction83("ret_void", 0, 1));
        var faultProgram = Program("synthetic:fault", "Wait",
            new CompiledSessionInstruction83("stage2_unsupported_op", 0, 1));
        var waitProgram = Program("synthetic:wait", "Wait",
            new CompiledSessionInstruction83("msg_dispatch", 0, 3, Cases:
                new List<CompiledSessionCase83> { new("Stage2", "Ping", 0, 0, 1) }),
            new CompiledSessionInstruction83("ret_void", 3, 1));
        // M5 stage-3 multi-case known answers: decoded cases target 2/3, fallthrough pc 1.
        var multiWaitProgram = Program("synthetic:multi-wait", "Wait",
            new CompiledSessionInstruction83("msg_dispatch", 0, 3, Cases:
                new List<CompiledSessionCase83>
                {
                    new("Stage3", "A", 0, 0, 2),
                    new("Stage3", "B", 0, 1, 3),
                }),
            new CompiledSessionInstruction83("ret_void", 1, 1),
            new CompiledSessionInstruction83("ret_void", 2, 1),
            new CompiledSessionInstruction83("ret_void", 3, 1));
        var badUnknownProgram = Program("synthetic:bad-unknown", "Wait",
            new CompiledSessionInstruction83("msg_dispatch", 0, 3, Cases:
                new List<CompiledSessionCase83> { new("", "X", 0, 0, 2) }),
            new CompiledSessionInstruction83("ret_void", 3, 1));
        var badAmbiguousProgram = Program("synthetic:bad-ambiguous", "Wait",
            new CompiledSessionInstruction83("msg_dispatch", 0, 3, Cases:
                new List<CompiledSessionCase83>
                {
                    new("Dup", "K", 0, 0, 2),
                    new("Dup", "K", 0, 0, 3),
                }),
            new CompiledSessionInstruction83("ret_void", 3, 1));
        var badTargetProgram = Program("synthetic:bad-target", "Wait",
            new CompiledSessionInstruction83("msg_dispatch", 0, 3, Cases:
                new List<CompiledSessionCase83>
                {
                    new("Same", "One", 0, 0, 2),
                    new("Same", "Two", 0, 1, 2),
                }),
            new CompiledSessionInstruction83("ret_void", 3, 1));
        var sessions = new List<CompiledSessionEntry83>
        {
            Session("synthetic-terminal", "EndScenario", "synthetic:end", null),
            Session("synthetic-fault", "Wait", "synthetic:fault", null),
            Session("synthetic-refused", "SetSignalExtendedRule", null,
                "M5-UNSUPPORTED-CONSTRUCT"),
            Session("synthetic-wait", "Wait", "synthetic:wait", null),
            Session("synthetic-multi-wait", "Wait", "synthetic:multi-wait", null),
            Session("synthetic-fallthrough", "Wait", "synthetic:multi-wait", null),
            Session("synthetic-tie-a", "Wait", "synthetic:multi-wait", null),
            Session("synthetic-tie-b", "Wait", "synthetic:multi-wait", null),
            Session("synthetic-restore", "Wait", "synthetic:multi-wait", null),
            Session("synthetic-bad-unknown", "Wait", "synthetic:bad-unknown", null),
            Session("synthetic-bad-ambiguous", "Wait", "synthetic:bad-ambiguous", null),
            Session("synthetic-bad-target", "Wait", "synthetic:bad-target", null),
        };
        var coverage = new CompiledSessionCoverage83
        {
            Schema = "avd-m5-compiler-coverage/1",
            CatalogSchema = "original-authored-sessions/1",
            SessionCount = sessions.Count,
            RouteCount = 1,
            DeclaredRuleCount = sessions.Count,
            RuleCount = sessions.Count,
            CompiledRules = sessions.Count - 1,
            BlockedRules = 1,
            DistinctPrograms = 7,
            DistinctRuleClasses = 3,
            Ok = true,
            ContentSha256 = Sha256Text("synthetic-coverage"),
        };
        return new CompiledSessionCatalog83
        {
            Schema = CompiledSessionCatalog83.SchemaId,
            Coverage = coverage,
            ContentSha256 = Sha256Text("synthetic-catalog"),
            Programs = new List<CompiledSessionProgram83>
            {
                terminalProgram, faultProgram, waitProgram, multiWaitProgram,
                badUnknownProgram, badAmbiguousProgram, badTargetProgram,
            },
            Sessions = sessions,
        };
    }

    private static Dictionary<string, object?> Row(bool ok, string detail) => new()
    {
        ["ok"] = ok,
        ["detail"] = detail,
    };

    private static int Finish(string directory, Dictionary<string, object?> report,
        Dictionary<string, object?> checks, string? error, int code)
    {
        bool green = code == 0 && checks.Count != 0 &&
            checks.Values.All(row => row is Dictionary<string, object?> dict &&
                dict.TryGetValue("ok", out object? ok) && ok is true);
        report["verdict"] = green ? "GREEN" : "RED";
        report["exitCode"] = green ? 0 : code == 0 ? 3 : code;
        if (error is not null)
            report["error"] = error;
        string json = JsonSerializer.Serialize(report, new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        });
        string temp = Path.Combine(directory, "compiled-sessions-runtime.json.tmp");
        File.WriteAllText(temp, json);
        File.Move(temp, Path.Combine(directory, "compiled-sessions-runtime.json"), overwrite: true);
        int failed = checks.Count(row => row.Value is Dictionary<string, object?> dict &&
            dict.TryGetValue("ok", out object? ok) && ok is not true);
        Console.Error.WriteLine("compiled-sessions-diff: " +
            (green ? "GREEN" : "RED") + " checks=" + checks.Count + " failed=" + failed +
            (error is null ? "" : " error=" + error));
        return green ? 0 : code == 0 ? 3 : code;
    }

    private static string? ResolveCatalogue()
    {
        string? configured = Environment.GetEnvironmentVariable(EnvCatalog);
        if (!string.IsNullOrWhiteSpace(configured))
            return File.Exists(configured) ? Path.GetFullPath(configured) : null;
        foreach (string relative in new[] { CatalogRelative, RuntimeAssetRelative })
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

    private static string Sha256File(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
    }

    private static string Sha256Text(string text) => Convert.ToHexString(
        System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));

    private sealed class FixtureHost : ICompiledSessionHost83
    {
        public double ClockSeconds => 0d;
        public bool TryInvoke(string targetSymbol, IReadOnlyList<object?> arguments,
            out object? result)
        {
            result = null;
            return false;
        }
        public bool TryPostEvent(uint source, uint destination, string major, string minor,
            uint rawDelay) => true;
        public string? SessionCheckpointState(string checkpointId) => null;
        public void Log(string message) { }
    }
}

/// <summary>Module-initializer bootstrap for the M5 stage-2 matrix fixture. Runs before
/// <c>Main</c> only when TRAINZLAB_COMPILED_SESSIONS_DIFF names an output directory; the
/// process exits with the fixture result (0 green, 2 setup/failure, 3 mismatch). No
/// Program.cs edit is required (same convention as CompiledRuleRuntime83's M2.2 fixture).
/// </summary>
internal static class M5SessionMatrixBootstrap83
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        string? directory = Environment.GetEnvironmentVariable(M5SessionMatrixFixture83.EnvDiff);
        if (string.IsNullOrWhiteSpace(directory)) return;
        int code;
        try
        {
            code = M5SessionMatrixFixture83.Run(directory);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-sessions-diff: FAILED " +
                error.GetType().Name + ": " + error.Message);
            code = 2;
        }
        Console.Out.Flush();
        Console.Error.Flush();
        Environment.Exit(code);
    }
}
