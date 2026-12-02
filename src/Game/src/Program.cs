using TrainzLab.Engine;
using TrainzLab.Backend;

namespace TrainzLab;

public static class Program
{
    private const string DefaultAssets = "assets";

    private static string ResolveAssetsDir(string? overridePath)
    {
        return AppLinkPolicy95.FromOwnerRoot(RuntimePaths.Assets(overridePath));
    }

    /// <summary>repo/ja-lab resolved from the assets dir (report 33).</summary>
    internal static string ResolveJaLabDir(string assetsDir)
    {
        for (DirectoryInfo? dir = new(Path.GetFullPath(assetsDir)); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName,"vm","gsl_host.py")))return dir.FullName;
            string candidate=Path.Combine(dir.FullName,"ja-lab");
            if (File.Exists(Path.Combine(candidate,"vm","gsl_host.py")))return candidate;
        }
        string repo = Path.GetFullPath(Path.Combine(assetsDir, "..", ".."));
        return Path.Combine(repo, "ja-lab");
    }

    public static int Main(string[] args)
    {
        int result;
        try { result=RunWithLogs108(args); }
        catch(Exception error) { DebugLog.ReportFatal108(error);result=1; }
        // RunWithLogs disposes the window and its producers before the ordered
        // disk queue drains. Every return/exception follows this same boundary.
        try { DebugLog.Shutdown(); }
        catch(Exception error) { DebugLog.ReportFatal108(error);result=1; }
        return result;
    }
    private static int RunWithLogs108(string[] args)
    {
        CompiledGameplayBackend83.ConfigureForLaunch119(args);
        DebugLog.Install();
        try
        {
            string? assetsOverride = null;
            string? mapOverride = null;
            string? mapSwitch = null;
            string? shotPath = null;
            string pose = "top";
            bool selftest = false;
            bool hidden = false;
            int smokeFrames = 0;
            int consist = 0;
            bool structuresOnly = false;
            bool legacyBridges = false;
            bool jaCheck = false;
            bool passageTest = false;
            uint[]? passageHandles = null;
            string? junctionTestDir = null;
            string? gameplayCheckDir = null;
            string? linkAuditPath = null;
            bool scanDb = false;
            bool simOnStart = false;
            bool simDrive = false;
            bool fix22 = true;
            bool fix23 = true;
            bool fix24 = true;
            bool vm = true;
            bool vmTests = false;
            bool vmObjects = false;
            float vmRate = 15f;
            string? vmSidecar = null;
            string? vmStatics = null;
            string? vmLog = null;
            string? jaRoot = null;
            bool switchesOnly = false;
            string? dumpPlacements = null;
            string? camSpec = null;
            string? viewCameraSpec = null;
            string? shotsPath = null;
            string? styleGalleryDir = null;
            string? crossingTestDir = null;
            int crossingTrain = -1;
            int crossingIndex = -1;
            float simRunSeconds = 0f;
            int simTrain = -1;
            string? physicsCheckDir = null;
            string? vehicleIntegrityDir = null;
            bool vehicleIntegrityRestore = false;
            string? parkedStockCheckDir = null;
            string? vehicleDataCheckDir = null;
            string? vehicleSupportCheckDir = null;
            string? vehicleGeometryCheckDir = null;
            string? nativeContinuationDir = null;
            string? saveContinuationWrite = null;
            string? saveContinuationCheck = null;
            string? nativeSaveWriteDir = null;
            string? nativeSaveCheckDir = null;
    string? normalRestoreCheck = null;
            string? gameplayRegressionDir = null;
            string? nativeSaveInspect = null, nativeSaveJson = null;
            string? compiledSignalSchedulerCheckDir = null;
            string? couplerScaffoldCheckDir = null;
            string? nativeDifferentialCheckDir = null;
            string? steppedImplCheckDir = null;            string? turntableTest = null, turntableFixture = null, turntableDemo = null;
            string? hornAuditDir = null;
            string? trainAudioDir = null;
            string? r10AudioDir = null;
            int turntableDemoIndex = 0;
            string? trainTestDir = null;
            float cameraNear = 0.5f;
            float cameraFar = 8000f;
            bool shellMode = true;
            bool? explicitShellMode = null;
            string? shellScenario = null, shellCaptureDir = null, stateDir = null,
                logDir = null;
            int shellWidth = 1600, shellHeight = 900;
            double? timeOfDay = null, timeRate = null;

            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--vehicle-integrity-check": vehicleIntegrityDir=args[++i];break;
                    case "--vehicle-integrity-restore": vehicleIntegrityDir=args[++i];vehicleIntegrityRestore=true;break;
                    case "--vehicle-geometry-check": vehicleGeometryCheckDir=args[++i];break;
                    case "--native-continuation-check": nativeContinuationDir=args[++i];break;
                    case "--native-save-inspect": nativeSaveInspect=args[++i];break;
                    case "--compiled-signal-scheduler-check": compiledSignalSchedulerCheckDir=args[++i];break;
                    case "--native-save-json": nativeSaveJson=args[++i];break;
                    case "--vehicle-support-check": vehicleSupportCheckDir=args[++i];break;
                    case "--horn-audit":
                        // report 72 A01: per-consist horn ledger + behaviour run.
                        if (++i < args.Length && !args[i].StartsWith("--"))
                            hornAuditDir = args[i];
                        else
                            hornAuditDir = Path.Combine(Path.GetTempPath(),
                                "trainzlab-horn-audit");
                        break;
                    case "--train-audio":
                        // report 76 S02: driving-audio acceptance run.
                        trainAudioDir = args[++i];
                        break;
                    case "--r10-audio-check":
                        // R10-AUDIO-1: positive audio-oracle acceptance (junction bump,
                        // horn distance, joint cadence, authored track sound, crossing
                        // report, points owner gap, engine-set loudness).
                        r10AudioDir = args[++i];
                        break;
                    case "--vehicle-data-check":
                        // report 76 P01: ledger load/summary (no runtime physics).
                        vehicleDataCheckDir = ++i < args.Length && !args[i].StartsWith("--")
                            ? args[i]
                            : "";
                        break;
                    case "--turntable-test": turntableTest = args[++i]; break;
                    case "--gameplay-check": gameplayCheckDir = args[++i]; break;
                    case "--switch-check": gameplayCheckDir = args[++i]; switchesOnly = true; break;
                    case "--train-test": trainTestDir = args[++i]; break;
                    case "--turntable-fixture": turntableFixture = args[++i]; break;
                    case "--turntable-demo": turntableDemo = args[++i]; hidden = true; break;
                    case "--shell": explicitShellMode = true; break;
                    case "--viewer": explicitShellMode = false; break;
                    case "--shell-scenario":
                        shellScenario = args[++i]; explicitShellMode = true; hidden = true; break;
                    case "--shell-capture-dir": shellCaptureDir = args[++i]; break;
                    case "--state-dir": stateDir = args[++i]; break;
                    case "--log-dir": logDir = args[++i]; break;
                    case "--shell-size":
                    {
                        string[] wh = args[++i].Split('x');
                        shellWidth = int.Parse(wh[0]);
                        shellHeight = int.Parse(wh[1]);
                        break;
                    }
                    case "--turntable-demo-index": turntableDemoIndex = int.Parse(args[++i]); break;
                    case "--near":
                        cameraNear = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
                        if(!float.IsFinite(cameraNear) || cameraNear<0.01f || cameraNear>10f)
                            throw new ArgumentException("--near must be between 0.01 and 10 metres");
                        break;
                    case "--far":
                        cameraFar = float.Parse(args[++i], System.Globalization.CultureInfo.InvariantCulture);
                        if(!float.IsFinite(cameraFar) || cameraFar<=10f || cameraFar>100000f)
                            throw new ArgumentException("--far must be greater than10 and at most100000 metres");
                        break;
                    case "--selftest":
                        selftest = true;
                        break;
                    case "--sim-run":
                        if (++i < args.Length &&
                            float.TryParse(args[i],
                                System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture,
                                out float seconds))
                            simRunSeconds = seconds;
                        break;
                    case "--physics-check":
                        // P03-P06 bounded acceptance trajectories.
                        if (++i < args.Length && !args[i].StartsWith("--"))
                            physicsCheckDir = args[i];
                        else
                            physicsCheckDir = Path.Combine(
                                "ja-lab", "out", "record76", "captures");
                        break;
                    case "--parked-stock-check": parkedStockCheckDir=args[++i];break;
                    case "--save-continuation-write":
                        // report 76 P07: write the versioned save + reference.
                        saveContinuationWrite = args[++i];
                        break;
                    case "--native-differential-check":
                        // Compare this port's own logic against the original ARM
                        // engine, which was executed on this machine rather than
                        // read. Expected values are embedded; no assets required.
                        if (++i < args.Length && !args[i].StartsWith("--"))
                            nativeDifferentialCheckDir = args[i];
                        else
                            nativeDifferentialCheckDir = Path.Combine(
                                Path.GetTempPath(), "trainzlab-native-differential");
                        break;
                    case "--stepped-impl-check":
                        // STEPPED-IMPL: the physical native red stop/release, the AI target
                        // reach, the VM target domain contract and (with --map
                        // usa-city-and-country) the knot-480 branch mapping.
                        if (++i < args.Length && !args[i].StartsWith("--"))
                            steppedImplCheckDir = args[i];
                        else
                            steppedImplCheckDir = Path.Combine(
                                Path.GetTempPath(), "trainzlab-stepped-impl");
                        break;
                    case "--save-continuation-check":
                        // report 76 P07: fresh-process restore + continuation.
                        saveContinuationCheck = args[++i];
                        break;
                    case "--native-save-write":
                        // I4: write the ordinary save with the native continuation block
                        // plus the uninterrupted native reference trajectory.
                        nativeSaveWriteDir = args[++i];
                        break;
                    case "--native-save-check":
                        // I4: fresh-process native continuation check (separate process).
                        nativeSaveCheckDir = args[++i];
                        break;
                    case "--gameplay-regressions": gameplayRegressionDir = args[++i]; break;
                    case "--normal-restore-check":
                // follow-up A3: focused checks of the normal restore shared cores.
                normalRestoreCheck = args[++i];
                break;
            case "--coupler-scaffold-check":
                        // record 83 P1: pure model checks for the per-car graph
                        // state and reciprocal endpoints (default rigid mode).
                        if (++i < args.Length && !args[i].StartsWith("--"))
                            couplerScaffoldCheckDir = args[i];
                        else
                            couplerScaffoldCheckDir = Path.Combine(
                                Path.GetTempPath(), "trainzlab-coupler-scaffold");
                        break;
                    case "--coupler-scaffold":
                        // opt-in only; the rigid placement path stays the
                        // authoritative mover until native force recovery.
                        CouplerScaffoldRuntime.Enabled = true;
                        break;
                    case "--train":
                        if (++i < args.Length && int.TryParse(args[i], out int st))
                            simTrain = st;
                        break;
                    case "--smoke":
                        hidden = true;
                        smokeFrames = 120;
                        if (i + 1 < args.Length && int.TryParse(args[i + 1], out int frames))
                        {
                            smokeFrames = frames;
                            i++;
                        }
                        break;
                    case "--visible":
                        hidden = false;
                        break;
                    case "--hidden":
                        hidden = true;
                        break;
                    case "--shot":
                        if (++i < args.Length)
                            shotPath = args[i];
                        break;
                    case "--screenshot":
                        // Headful single-frame capture (render N frames, save PNG).
                        if (++i < args.Length)
                        {
                            shotPath = args[i];
                            hidden = false;
                            if (smokeFrames == 0)
                                smokeFrames = 30;
                        }
                        break;
                    case "--pose":
                        if (++i < args.Length)
                            pose = args[i];
                        break;
                    case "--consist":
                        if (++i < args.Length && int.TryParse(args[i], out int ci))
                            consist = ci;
                        break;
                    case "--structs":
                        structuresOnly = true;
                        break;
                    case "--legacy-bridges":
                        legacyBridges = true;
                        break;
                    case "--fix22-off":
                        fix22 = false;
                        break;
                    case "--fix23-off":
                        fix23 = false;
                        break;
                    case "--fix24-off":
                        fix24 = false;
                        break;
                    case "--legacy-python-research":
                        // Process-wide selection is applied before cached C# service gates.
                        break;
                    case "--no-vm":
                    case "--vm-off":
                        vm = false;
                        break;
                    case "--vm-tests":
                        vmTests = true;
                        break;
                    case "--vm-objects":
                        vmObjects = true;
                        break;
                    case "--vm-sidecar":
                        if (++i < args.Length)
                            vmSidecar = args[i];
                        break;
                    case "--vm-statics":
                        if (++i < args.Length)
                            vmStatics = args[i];
                        break;
                    case "--vm-log":
                        if (++i < args.Length)
                            vmLog = args[i];
                        break;
                    case "--vm-rate":
                        if (++i < args.Length &&
                            float.TryParse(args[i],
                                System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture,
                                out float hz))
                            vmRate = hz;
                        break;
                    case "--sim":
                        simOnStart = true;
                        break;
                    case "--sim-drive":
                        simOnStart = true;
                        simDrive = true;
                        break;
                    case "--dumpplacements":
                        if (++i < args.Length)
                            dumpPlacements = args[i];
                        break;
                    case "--view-camera":
                        // Initial camera for an interactive viewer; no capture or exit implied.
                        if (++i < args.Length)
                            viewCameraSpec = args[i];
                        break;
                    case "--cam":
                        // TRACKTRUTH2: px,py,pz,tx,ty,tz[,fov] capture camera.
                        if (++i < args.Length)
                        {
                            camSpec = args[i];
                            if (smokeFrames == 0)
                                smokeFrames = 30;
                        }
                        break;
                    case "--shots":
                        // TRACKTRUTH2: batch capture list (name|cam per line).
                        if (++i < args.Length)
                        {
                            shotsPath = args[i];
                            if (smokeFrames == 0)
                                smokeFrames = 30;
                        }
                        break;
                    case "--crossing-test":
                        // round 55: live crossing sequence capture run.
                        if (++i < args.Length)
                            crossingTestDir = args[i];
                        break;
                    case "--crossing-train":
                        if (++i < args.Length &&
                            int.TryParse(args[i], out int ct))
                            crossingTrain = ct;
                        break;
                    case "--crossing-index":
                        if (++i < args.Length && int.TryParse(args[i], out int cx))
                            crossingIndex = cx;
                        break;
                    case "--style-gallery":
                        // TRACKTRUTH2: style gallery tiles -> <dir>/tile_NN.png.
                        if (++i < args.Length)
                        {
                            styleGalleryDir = args[i];
                            if (smokeFrames == 0)
                                smokeFrames = 30;
                        }
                        break;
                    case "--time-of-day":
                    {
                        // Debug/test only: "HH:MM" or decimal hours since midnight.
                        string text = args[++i];
                        if (text.Contains(':'))
                        {
                            string[] hm = text.Split(':');
                            timeOfDay = int.Parse(hm[0]) + int.Parse(hm[1]) / 60.0;
                        }
                        else
                        {
                            timeOfDay = double.Parse(text,
                                System.Globalization.CultureInfo.InvariantCulture);
                        }
                        if (!double.IsFinite(timeOfDay.Value) ||
                            timeOfDay < 0 || timeOfDay >= 24)
                            throw new ArgumentException("--time-of-day must be 0..23:59");
                        break;
                    }
                    case "--time-rate":
                        timeRate = double.Parse(args[++i],
                            System.Globalization.CultureInfo.InvariantCulture);
                        if (!double.IsFinite(timeRate.Value) ||
                            timeRate < 0 || timeRate > 1000)
                            throw new ArgumentException("--time-rate must be 0..1000");
                        break;
                    case "--assets":
                        if (++i < args.Length)
                            assetsOverride = args[i];
                        break;
                    case "--map":
                        if (++i < args.Length)
                            mapOverride = args[i];
                        break;
                    case "--map-switch":
                        // report 58: smoke-only mid-run map switch.
                        if (++i < args.Length)
                            mapSwitch = args[i];
                        break;
                    case "--ja-check":
                        jaCheck = true;
                        break;
                    case "--passage-test":
                        passageTest = true;
                        if (i + 1 < args.Length && !args[i + 1].StartsWith("--"))
                            passageHandles = args[++i].Split(',')
                                .Select(uint.Parse).ToArray();
                        break;
                    case "--junction-test":
                        if (++i < args.Length)
                            junctionTestDir = args[i];
                        break;
                    case "--link-audit":
                        if (++i < args.Length)
                            linkAuditPath = args[i];
                        break;
                    case "--scandb":
                        scanDb = true;
                        break;
                    case "--ja-root":
                        if (++i < args.Length)
                            jaRoot = args[i];
                        break;
                    default:
                        Console.Error.WriteLine($"unknown argument: {args[i]}");
                        return 2;
                }
            }

            // Visible watch mode: scripted shell scenarios normally run hidden, but a
            // user watching the acceptance window can request a real on-screen window.
            if (Environment.GetEnvironmentVariable("TRAINZLAB_VISIBLE") == "1")
                hidden = false;

            // Configuration flags must not bypass the main menu. Preserve the
            // existing direct scene workflow for automated captures and demos.
            shellMode = explicitShellMode ?? !(hidden || smokeFrames > 0 ||
                shotPath is not null || shotsPath is not null ||
                styleGalleryDir is not null || crossingTestDir is not null ||
                turntableDemo is not null || dumpPlacements is not null ||
                camSpec is not null || viewCameraSpec is not null ||
                mapSwitch is not null || simOnStart);

            if (jaCheck)
                return JaScan.RunCheck(jaRoot ?? JaScan.DefaultArchiveRoot);

            // Compiled scheduler differential fixture: no window, no world, no
            // game state. It exists so the C# scheduler law can be re-checked
            // against the reference module on identical input traces.
            if (compiledSignalSchedulerCheckDir is not null)
                return CompiledSignalSchedulerCheck83.Run(compiledSignalSchedulerCheckDir);

            string assetsDir = ResolveAssetsDir(assetsOverride);
            if (gameplayCheckDir is not null)
                return GameplayCheck.Run(assetsDir,gameplayCheckDir,switchesOnly);
            if (nativeSaveInspect is not null)
                return NativeSessionInspect.Run(assetsDir, nativeSaveInspect,
                    nativeSaveJson ?? nativeSaveInspect + ".decoded.json");
            if (nativeSaveJson is not null)
                throw new ArgumentException("--native-save-json requires --native-save-inspect.");
            if (scanDb)
                return JaScan.RunScanDb(jaRoot ?? JaScan.DefaultArchiveRoot,
                    Path.Combine(assetsDir, "backend"));

            if (hornAuditDir is not null)
                return HornCheck.Run(assetsDir, hornAuditDir, mapOverride);
            if (r10AudioDir is not null)
                return R10AudioCheck.Run(assetsDir, r10AudioDir, mapOverride);
            if(vehicleSupportCheckDir is not null)
                return VehicleSupportCheck.Run(assetsDir,mapOverride,vehicleSupportCheckDir);
            if(vehicleGeometryCheckDir is not null)
                return VehicleGeometryCheck.Run(assetsDir,vehicleGeometryCheckDir);
            if(nativeContinuationDir is not null)
                return NativeContinuationCheck.Run(assetsDir,nativeContinuationDir);
            if (trainAudioDir is not null)
                return TrainAudioCheck.Run(assetsDir, trainAudioDir,
                    mapOverride);
            if (vehicleDataCheckDir is not null)
                return VehiclePhysicsLibrary.RunCheck(assetsDir,
                    vehicleDataCheckDir.Length == 0
                        ? Path.Combine(ResolveJaLabDir(assetsDir), "out",
                            "record76", "captures")
                        : vehicleDataCheckDir);
            if (selftest)
                return Selftest.Run(assetsDir, mapOverride);
            if (trainTestDir is not null)
                return TrainCommandCheck.Run(assetsDir, trainTestDir, mapOverride);
            if (turntableTest is not null)
                return TurntableCheck.Run(assetsDir, turntableTest, turntableFixture);

            if (passageTest)
                return PassageCheck.Run(assetsDir, passageHandles, mapOverride);

            if (junctionTestDir is not null)
                return JunctionCheck.Run(assetsDir, mapOverride, junctionTestDir);

            if (linkAuditPath is not null)
                return LinkAudit.Run(assetsDir, linkAuditPath, mapOverride);

            if (vmTests)
                return VmHostTests.Run(assetsDir, ResolveJaLabDir(assetsDir),logDir);

            if (simRunSeconds > 0f)
                return SimCheck.RunCli(assetsDir, simRunSeconds, simTrain, fix22,
                    mapOverride);

            if (physicsCheckDir is not null)
                return PhysicsCheck.RunCli(assetsDir, physicsCheckDir, mapOverride);
            if (vehicleIntegrityDir is not null)
                return VehicleIntegrityCheck.Run(assetsDir,ResolveJaLabDir(assetsDir),vehicleIntegrityDir,vehicleIntegrityRestore);
            if (parkedStockCheckDir is not null)
                return ParkedStockCheck.Run(assetsDir,parkedStockCheckDir,mapOverride);

            if (gameplayRegressionDir is not null)
                return GameplayRegressionCheck.Run(assetsDir, gameplayRegressionDir, mapOverride);
            if (normalRestoreCheck is not null)
        return NormalRestoreCheck.Run(assetsDir, normalRestoreCheck, mapOverride);

    if (saveContinuationWrite is not null)
                return SaveContinuationCheck.RunWrite(assetsDir,
                    saveContinuationWrite, mapOverride);
            if (saveContinuationCheck is not null)
                return SaveContinuationCheck.RunCheck(assetsDir,
                    saveContinuationCheck, mapOverride);
            if (nativeSaveWriteDir is not null)
                return NativeSaveContinuationCheck.RunWrite(assetsDir, nativeSaveWriteDir,
                    mapOverride);
            if (nativeSaveCheckDir is not null)
                return NativeSaveContinuationCheck.RunCheck(assetsDir, nativeSaveCheckDir,
                    mapOverride);

            if (couplerScaffoldCheckDir is not null)
                return CouplerScaffoldCheck.Run(couplerScaffoldCheckDir);

            if (nativeDifferentialCheckDir is not null)
                return NativeDifferentialCheck.Run(nativeDifferentialCheckDir);

            if (steppedImplCheckDir is not null)
                return NativeSteppedImplCheck.Run(assetsDir, steppedImplCheckDir, mapOverride);

            string dbPath = Path.Combine(assetsDir, "backend", "assetdb.bin");
            if (File.Exists(dbPath))
            {
                JaDatabase db = JaDatabase.Load(dbPath);
                Console.WriteLine(
                    $"backend: asset DB loaded â€” {db.Count:N0} entries, " +
                    $"{db.KuidEntryCount:N0} with KUID ({db.DistinctKuidCount:N0} distinct), " +
                    $"{db.ArchiveNames.Count} archives");
            }

            logDir ??= PlayerDataLayout98.Logs(stateDir);
            DebugLog.StartFile(logDir);
            if (shellMode)
            {
                string player = UserSessionSourceCoordinator93.StateRoot(stateDir);
                if (OperatingSystem.IsWindows())
                {
                    try { PlayerDataLayout98.ClassicHashWorkspace98(player); }
                    catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
                    { DebugLog.Add(DebugSeverity.Warning, "local-asset-import", error.Message); }
                    Assets.AssetLoader.PrepareDesktopLocalContentInputs98(assetsDir, player);
                }
                assetsDir = PreparedRuntimeScenes98.Resolve(assetsDir, stateDir);
                if (OperatingSystem.IsWindows())
                    Assets.AssetLoader.ApplyDesktopPublishedLocalContentAtStartup98(assetsDir, player);
                else
                    Assets.AssetLoader.ApplyDesktopLocalContentAtStartup98(assetsDir, stateDir);
            }
            using var window = new TrainzLabWindow(new EngineOptions
            {
                ShellMode = shellMode,
                ShellScenario = shellScenario,
                ShellCaptureDir = shellCaptureDir,
                ShellWidth = shellWidth,
                ShellHeight = shellHeight,
                StateDir = stateDir,
                LogDir = logDir,
                AssetsDir = assetsDir,
                TurntableDemoDir = turntableDemo,
                TurntableDemoIndex = turntableDemoIndex,
                MapId = mapOverride,
                SmokeSwitchMap = mapSwitch,
                Hidden = hidden && Environment.GetEnvironmentVariable("TRAINZLAB_VISIBLE_TESTS") != "1",
                CameraNear = cameraNear,
                CameraFar = cameraFar,
                SmokeFrames = smokeFrames,
                ShotPath = shotPath,
                Pose = pose,
                Consist = consist,
                StructuresOnly = structuresOnly,
                DumpPlacementsPath = dumpPlacements,
                SimOnStart = simOnStart,
                SimAutoDrive = simDrive,
                LegacyBridges = legacyBridges,
                Fix22 = fix22,
                Fix23 = fix23,
                Fix24 = fix24,
                Vm = vm,
                VmSidecarPath = vmSidecar,
                VmStaticsPath = vmStatics,
                VmLogPath = vmLog,
                VmFrameRate = vmRate,
                VmObjects = vmObjects,
                CamSpec = camSpec,
                ViewCameraSpec = viewCameraSpec,
                ShotsPath = shotsPath,
                StyleGalleryDir = styleGalleryDir,
                CrossingTestDir = crossingTestDir,
                CrossingTrain = crossingTrain,
                CrossingIndex = crossingIndex,
                StartTimeOfDay = timeOfDay,
                TimeRate = timeRate,
            });
            window.Run();
            return window.ExitCode;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
