using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>
/// The `IGslHost` surface from `ja-lab/vm/engine_bridge/host_contract.md`.
/// The executable implementation lives in the Python sidecar
/// (`ja-lab/vm/gsl_host.py`, class `EngineHost`), which owns the VM, the
/// message router, the statics/soup stores and the scheduler; per contract
/// §5 the C# side must not duplicate scheduling, slot resolution, storage or
/// aspect policy. This interface is kept as the typed mirror of that surface
/// so the contract stays checkable from the engine tree.
/// </summary>
public interface IGslHost
{
    int CreateObject(string className, string assetKuid, double x, double y, double z);
    void DestroyObject(int objId);
    int ObjectForAsset(int objId);
    bool AssetIsLocallyModified(int assetId);
    string AssetCreatorName(int assetId);
    string AssetLocalisedDescription(int assetId);
    void PostMessage(int dstObj, string major, string minor, int srcObj, double delay);
    void SendMessage(int dstObj, string major, string minor, int srcObj);
    void AddHandler(int objId, string major, string minor, string method);
    void Sniff(int objId, string major, string minor, bool on);
    int BeginTrackSearch(int objId, bool reverse);
    int BeginTrackSearchDir(int junctionId, int dir);
    bool SearchNext(int searchId);
    int SearchObject(int searchId);
    int SearchMapObject(int searchId);
    double SearchDistance(int searchId);
    bool SearchFacing(int searchId);
    int SearchClone(int searchId);
    void SearchReverse(int searchId);
    int GetTrackOf(int objId);
    int GetAttachedTrackOf(int objId, string name);
    int[] GetAttachedJunctions(int objId);
    int JunctionDirection(int junctionId);
    bool SetJunctionDirection(int junctionId, int dir);
    int JunctionDirectionToTrack(int junctionId, int trackId);
    int JunctionTrackInDirection(int junctionId, int dir);
    int RequestPermit(int ownerId, int junctionOrTrackId, int dir);
    bool PermitGranted(int permitId);
    int PermitState(int permitId);
    void PermitRelease(int permitId);
    int GetSignalState(int objId);
    void SetSignalState(int objId, int state, string reason);
    bool SignalLit(int objId);
    void LightSignal(int objId, bool lit);
    bool SignalIsHome(int objId);
    bool SignalIsDistant(int objId);
    bool SignalIsRepeater(int objId);
    void SignalForceUpdate(int objId);
    double VehicleVelocity(int objId);
    int VehicleTrain(int objId);
    double TrainVelocity(int trainId);
    int TrainFrontmostLocomotive(int trainId);
    int[] TrainVehicles(int trainId);
    int NewSoup();
    void MeshInit(int objId);
    void SetFXTextureReplacement(int objId, string mesh, int assetId, int slot);
    void Log(string text);
    void ScriptError(int objId, string error, int entry, int offset, int line);
}

/// <summary>One vehicle of one engine train, in the sidecar's feed units.</summary>
public readonly record struct GslVehicleFeed(int Index, int Edge, float T,
    sbyte Dir, float Length, string? Key = null, string? Name = null, string? Kuid = null,
    float PipeIntegrity = 1, int CouplerCapabilities = 3,
    bool PermissionActive = false, bool AuthorisedClient = false, float CabinSwayAmount = 1,
    bool CouplerBreakageEnabled = false, bool? Highbeam = null, bool? DitchFlashing = null,
    bool? HeadlightPower = null, bool? IsLocomotive = null, byte? OriginalRealEngineByte = null,
    bool RailAvailable = true);

/// <summary>One engine train; <paramref name="Speed"/> is m/s along the
/// direction of travel (the sidecar signs it per search).
/// <paramref name="Horn"/> is the report-72 A01 mapped horn sound id for this
/// consist (null = wagon-only rake; the VM must not substitute a generic
/// horn).</summary>
public readonly record struct GslTrainFeed(int Id, string Name, float Speed,
    IReadOnlyList<GslVehicleFeed> Vehicles, string? Horn = null, DriverAssignment? Driver = null,
    bool? Highbeam = null, bool? DitchFlashing = null,bool? Headlight = null,
    float? NativeLimit = null,float? NativeAdvisory = null,uint? NativeIdentity = null,bool? NativeLive = null);

/// <summary>Junction node (TLTR junction id) and its live switch direction.</summary>
public readonly record struct GslJunctionFeed(int Node, int Direction);

/// <summary>The engine-side data surface the sidecar frame feed needs.</summary>
public interface IGslStateSource
{
    TrackNetwork? Network { get; }
    IReadOnlyList<GslTrainFeed> GslTrains { get; }
    IReadOnlyList<GslJunctionFeed> GslJunctions { get; }
}

/// <summary>Signals the sidecar reported at init (world anchor for lamps).</summary>
public sealed class GslSignalInfo
{
    public required int Index { get; init; }
    public required string Kuid { get; init; }
    public required string Name { get; init; }
    /// <summary>Placed instance name, including explicit empty. Null retains
    /// legacy wire compatibility and asks the source name ledger.</summary>
    public string? MapName { get; set; }
    public required Vector3 Position { get; init; }
    public required int Edge { get; init; }
    public required float T { get; init; }
    public required int Facing { get; init; }
    /// <summary>The authored route-object ids this physical signal stands for
    /// (`signal:scenery:37`). The route export groups 2-3 mesh records per physical
    /// signal and the sidecar reports the group; the native world keys its own
    /// objects by these same ids, so this is the join the aspect feed uses.</summary>
    public IReadOnlyList<string> RecordIds { get; init; } = Array.Empty<string>();
}

/// <summary>Latest script decision for one signal (aspect store + lamp).</summary>
public sealed class GslSignalState
{
    public int Index { get; init; }
    public int State { get; init; }
    public bool Decided { get; init; }
    public bool Lit { get; init; }
    public string? Reason { get; init; }
    /// <summary>Lamp RGB resolved from the asset's own lights block; only
    /// present when the script decided an aspect.</summary>
    public Vector3 Color { get; init; }
    public bool HasLamp => Decided;
    /// <summary>Actual native+454 for the two admitted mode0 owners only.</summary>
    public bool? NativeLampEnabled83 {get;init;}
}

/// <summary>One registered non-signal route object from the init reply's
/// `route_objects` (contract §6 addendum): trackmark / crossing /
/// junction_lever / trackside rail end.</summary>
public sealed class GslRouteObject
{
    public required int Index { get; init; }
    public required string Kind { get; init; }
    public string Kuid { get; init; } = "";
    public string Name { get; init; } = "";
    public string? MapName { get; set; }
    public string VmKey { get; init; } = "";
    public Vector3 Position { get; init; }
    public int Edge { get; init; }
    public float T { get; init; }
    public int Node { get; init; } = -1;
    public int Entry { get; init; } = -1;
}

/// <summary>Frame crossing view: s = 0 open / 1 closed, near = train in the
/// 60 m approach walk (decided in the VM, never in the engine).</summary>
public sealed class GslCrossingState
{
    public int Index { get; init; }
    public bool Closed { get; init; }
    public bool Near { get; init; }
}

/// <summary>Frame lever view: the direction of the knot the lever throws.</summary>
public sealed class GslLeverState
{
    public int Index { get; init; }
    public int Node { get; init; } = -1;
    public int Direction { get; init; }
}

/// <summary>Resolved autopilot target from the VM's frame `controls`.</summary>
public sealed class GslTrainTarget
{
    public int Edge { get; init; } = -1;
    public float T { get; init; }
    public float Distance { get; init; } = float.NaN;
    public bool Ok { get; init; }
    public bool Reached { get; init; }
    public string? Error { get; init; }
    public string? Label { get; init; }
    /// <summary>The script target class name ("Track" selects the native area-bounds
    /// branch); empty for targets without a class.</summary>
    public string? Kind { get; init; }
    /// <summary>Stable authored route id of the actual MapObject argument.
    /// This binds the native scene ledger; a fitted position is not identity.</summary>
    public string? ObjectId { get; init; }
    public float? MinimumSpeed {get;init;}
    public float? MinimumDistance {get;init;}
}

/// <summary>Round 55: one train's script-issued control state, adopted by the
/// engine's real train each frame (never decided engine-side).</summary>
public sealed class GslTrainControl
{
    public int Index { get; init; }
    /// <summary>Canonical engine identity at the producing request. Wire
    /// indices may change when a placement precedes active split managers.</summary>
    public uint? NativeIdentity {get;init;}
    public float? Dcc { get; init; }
    public float? Velocity { get; init; }
    public int? AutopilotMode { get; init; }
    public bool? Headlight { get; init; }
    public bool? Highbeam { get; init; }
    public bool? DitchFlashing { get; init; }
    public bool? Handbrake { get; init; }
    public int? StopTrain { get; init; }
    public GslTrainTarget? Target { get; init; }
}

/// <summary>One host sound request drained from a frame reply.</summary>
public readonly record struct GslSoundEvent(string Name, float Gain,
    bool Loop, bool Stop, string? Source, Vector3? Position,
    string EventKind="raw",string? AssetKuid=null,string? SourceKey=null);

/// <summary>One frame `errors` entry (script error caught per object).</summary>
public readonly record struct GslVmError(string Obj, string Entry,
    string Error);

/// <summary>
/// Engine-side client of the GSL VM sidecar (`ja-lab/vm/gsl_host.py`).
///
/// Line-JSON over stdin/stdout; a background reader thread parses replies so
/// the render loop never blocks on the VM. Frame snapshots are sent at a
/// fixed rate (default 15 Hz) and at most one request is in flight: a slow,
/// crashed or missing sidecar can therefore never stall the app - the last
/// states stay on screen and after a timeout the host disables itself,
/// restoring the exact v13 behaviour (no VM, no lamps). Script errors are
/// reported through the log ring; scheduling stays in the VM.
/// </summary>
public sealed partial class GslHost : IDisposable
{
    public readonly record struct VehicleCommand(string Key, string Method, float Value, bool Front,int? IntegerValue=null);
    private readonly ConcurrentQueue<VehicleCommand> _vehicleCommands = new();
    public IEnumerable<VehicleCommand> DrainVehicleCommands()
    { while (_vehicleCommands.TryDequeue(out var command)) yield return command; }
    public TurntableNetwork? Turntables { get; set; }
    public readonly record struct TurntableCommand(int Offset, string Method, int Stop);
    private readonly ConcurrentQueue<TurntableCommand> _turntableCommands = new();
    public IEnumerable<TurntableCommand> DrainTurntableCommands()
    { while (_turntableCommands.TryDequeue(out var command)) yield return command; }
    public const float DefaultFrameRate = 15f;
    private const double ReplyTimeoutSeconds = 2.0;
    private const int StallLimit = 3;

    private readonly object _lock = new();
    private readonly ConcurrentDictionary<int, TaskCompletionSource<string>> _pending = new();
    private readonly ConcurrentQueue<string> _inbox = new();
    private readonly List<string> _stderrLog = new();
    private Process? _proc;
    private NativeIpcCost83? ipcCost83;
    private StreamWriter? _stdin;
    private Thread? _reader;
    private Thread? _stderrReader;
    private readonly GslOrderedOutbox83 _outbox = new(64);
    private readonly bool _inlineNativeDriverReplies83 = Environment.GetEnvironmentVariable("TRAINZLAB_INLINE_DRIVER_REPLY83") != "0";
    public long InlineNativeDriverReplyWrites83 => _outbox.InlineWrites;
    public long QueuedVmWrites83 => _outbox.QueuedWrites;
    private Thread? _writer;
    private int _frameRequestId;
    private int _framesAcknowledged;
    public int FramesAcknowledged=>_framesAcknowledged;
    public int PendingWrites=>_outbox.Count;
    public double LastPipeWriteMs {get;private set;}
    private int _nextId = 1;
    private int _framesSent;
    private int _replies;
    private int _stalls;
    private int _stderrDropped;
    private double _lastReplySeconds;
    private double _lastSendSeconds = -1e9;
    private double _lastFrameSeconds = -1e9;
    private double _lastAuthoritativeFrameSeconds;
    public double LastAuthoritativeSubmittedClock=>_lastAuthoritativeFrameSeconds;
    public double LastAcknowledgedVmClock{get;private set;}
    private volatile bool _available;
    private volatile bool _frameInFlight;
    private volatile GslSignalState[] _states = Array.Empty<GslSignalState>();
    private static int startedHosts83;
    internal int HostSerial83 {get;init;}
    internal static int StartedHostsInProcess83
        =>Volatile.Read(ref startedHosts83);
    private GslRouteObject[] _routeObjects = Array.Empty<GslRouteObject>();
    private IReadOnlyDictionary<int, GslRouteObject>? _routeObjectsByIndex98;
    private GslCrossingState[] _crossingStates = Array.Empty<GslCrossingState>();
    private GslLeverState[] _leverStates = Array.Empty<GslLeverState>();
    private GslTrainControl[] _controls = Array.Empty<GslTrainControl>();
    // FIFO request IDs let us reject control snapshots from before a newer
    // manual command. Never replay cached controls while its reply is pending.
    private readonly Dictionary<int,int> _lastControlRequest = new();
    private readonly ConcurrentQueue<GslSoundEvent> _soundQueue = new();
    private readonly List<GslSoundEvent> _recentSounds = new();
    private readonly List<GslVmError> _vmErrors = new();
    private readonly HashSet<string> _loggedErrors = new(StringComparer.Ordinal);
    private volatile int _crossingsGeneration;
    private volatile int _leversGeneration;
    private string _logPath = "";
    private DriverCommandAssetAvailability? _driverCommandAssetOwner;
    public void BindDriverCommandAssetOwner(DriverCommandAssetAvailability owner)
        =>_driverCommandAssetOwner=owner??throw new ArgumentNullException(nameof(owner));

    public bool Available => _available;
    public string Status { get; private set; } = "not started";
    public IReadOnlyList<GslSignalInfo> Signals { get; private set; } =
        Array.Empty<GslSignalInfo>();
    public IReadOnlyList<GslSignalState> States => _states;
    /// <summary>Init-reply registries (marks/crossings/rail ends/levers).</summary>
    public IReadOnlyList<GslRouteObject> RouteObjects => _routeObjects;
    internal IReadOnlyDictionary<int, GslRouteObject> RouteObjectsByIndex98 =>
        _routeObjectsByIndex98 ??= _routeObjects.ToDictionary(o => o.Index);
    public IReadOnlyList<GslCrossingState> Crossings => _crossingStates;
    public IReadOnlyList<GslLeverState> Levers => _leverStates;
    /// <summary>Round 55: script-issued train control state, latest frame.</summary>
    public IReadOnlyList<GslTrainControl> Controls => _controls;
    /// <summary>Frame `errors` seen this session, newest last (cap 64).</summary>
    public IReadOnlyList<GslVmError> VmErrors => _vmErrors;
    public int FramesSent => _framesSent;
    public int Replies => _replies;
    public int Stalls => _stalls;
    public int SoundEvents { get; private set; }
    /// <summary>Incremented when a frame reply carried changed crossing/lever
    /// state, so the renderer syncs only on actual changes.</summary>
    public int CrossingsGeneration => _crossingsGeneration;
    public int LeversGeneration => _leversGeneration;
    public float FrameRate { get; init; } = DefaultFrameRate;

    /// <summary>Start the sidecar; returns null (and logs) on any failure -
    /// the engine then behaves exactly like v13.</summary>
    public static GslHost? TryStart(string sidecarPath, string mapDir,
        string bridgeDir, string? staticsPath, float frameRate, string logPath,string? achievementStore83=null,
        SourceDriverUiContext83? driverUi83=null)
    {
#if TRAINZLAB_PLAYER
        throw new NotSupportedException("This player contains no Python sidecar startup. Use the separate research executable.");
#else
        CompiledGameplayBackend83.RequireLegacyPythonResearch119("The legacy gameplay sidecar");
        var host = new GslHost {
            FrameRate = frameRate,
            achievementStorePath83=achievementStore83 is null?null:Path.GetFullPath(achievementStore83),
            HostSerial83=Interlocked.Increment(ref startedHosts83),
        };
        try
        {
            if(driverUi83 is{}ui)
            {
                host.SetDriverTickerSelection83(null,ui.Width,ui.Height,ui.Metric,ui.InterfaceVisible);
                if(ui.Window is{}window)host.SetDriverWindowContext83(window.Visible,window.Height);
                if(ui.MiscTools is{}misc)host.SetMiscTools83UiContext(misc);
            }
            host.Start(sidecarPath, mapDir, bridgeDir, staticsPath, logPath);
            host.Log(logPath,$"gsl-vm: host #{host.HostSerial83} started (process hosts={StartedHostsInProcess83}) map={mapDir}");
            return host;
        }
        catch (Exception e)
        {
            host.Log(logPath, $"gsl-vm: sidecar start failed: {e.Message}");
            host.Dispose();
            return null;
        }
#endif
    }

#if !TRAINZLAB_PLAYER
    private void Start(string sidecarPath, string mapDir, string bridgeDir,
        string? staticsPath, string logPath)
    {
        signalQueryGraphTransport83.Reset();
        sidecarPath = Path.GetFullPath(sidecarPath);
        mapDir = Path.GetFullPath(mapDir);
        _defaultSignalBindings83=NativeDefaultSignalBindings83.Load(mapDir);
        _driverLifecycleCatalog=Path.GetFullPath(Path.Combine(mapDir,"..","..","catalog","quickdrive_driver_assets.json"));
        bridgeDir = Path.GetFullPath(bridgeDir);
        // The compiled signal owners read the same pinned config sources this host
        // was started from (scripted rawConfig + the default admission manifest).
        BindCompiledSignalSourceDirs83(bridgeDir,mapDir);
        if (!File.Exists(sidecarPath))
            throw new FileNotFoundException("sidecar not found", sidecarPath);
        string sidecarDir = Path.GetDirectoryName(sidecarPath)!;
        // The pinned VM lives in an immutable release. Never create import
        // bytecode there, including direct EXE launches without launcher env.
        var args = new List<string> { "-B", "-X", "utf8", sidecarPath, "--serve",
            "--map", mapDir, "--bridge", bridgeDir,
            "--budget-ms", "25" };
        ProcessStartInfo? psi = null;
        string? configuredPython=RuntimePaths.PythonExecutable(sidecarDir);
        var candidates=configuredPython is not null
            ? new[]{(configuredPython,Array.Empty<string>())}
            : new[]
                 {
                     ("python", Array.Empty<string>()),
                     ("py", new[] { "-3" }),
                     ("python3", Array.Empty<string>()),
                 };
        foreach ((string file, string[] prefix) in candidates)
        {
            var candidate = new ProcessStartInfo
            {
                FileName = file,
                WorkingDirectory = sidecarDir,
                UseShellExecute = false,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardInputEncoding = new UTF8Encoding(false),
                CreateNoWindow = true,
            };
            candidate.Environment["TRAINZLAB_CHECKPOINT_ROOT"]=_checkpointInputDirectory;
            foreach (string p in prefix)
                candidate.ArgumentList.Add(p);
            foreach (string a in args)
                candidate.ArgumentList.Add(a);
            try
            {
                _proc = Process.Start(candidate);
                if (_proc is not null)
                {
                    CompiledGameplayBackend83.RecordInterpreterProcessStarted119();
                    psi = candidate;
                    break;
                }
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception)
            {
                // interpreter not on PATH: try the next spelling
            }
        }
        if (_proc is null || psi is null)
            throw new InvalidOperationException(
                configuredPython is not null?"Configured Python interpreter could not start":
                "no python interpreter found (tried python, py -3, python3)");
        _stdin = _proc.StandardInput;
        ipcCost83=NativeIpcCost83.Create(_proc.Id);
        _stdin.NewLine = "\n";
        var writerStream=_proc.StandardInput;
        _writer=new Thread(() => WriteLoop(writerStream)) {IsBackground=true,Name="gsl-host-writer"};
        _writer.Start();
        _reader = new Thread(() => ReadLoop(_proc.StandardOutput.BaseStream))
        {
            IsBackground = true,
            Name = "gsl-host-reader",
        };
        _reader.Start();
        _stderrReader = new Thread(() =>
        {
            try
            {
                string? line;
                while ((line = _proc.StandardError.ReadLine()) is not null)
                    lock (_lock)
                    {
                        if (_stderrLog.Count < 200)
                            _stderrLog.Add(line);
                        else
                            _stderrDropped++;
                    }
            }
            catch { /* process gone */ }
        })
        {
            IsBackground = true,
            Name = "gsl-host-stderr",
        };
        _stderrReader.Start();
        _proc.EnableRaisingEvents = true;
        _proc.Exited += (_, _) =>
        {
            signalQueryGraphTransport83.Reset();
            if (_available)
                Log(logPath, "gsl-vm: sidecar exited; falling back to v13 " +
                             "signal behaviour");
            _available = false;
            Status = "sidecar exited";
        };

        // init: load libraries + route objects + optional statics
        _logPath = logPath;
        using var initialCheckpoint=PrepareInitialCheckpoint(staticsPath);
        string init = BuildInit(initialCheckpoint);
        double started = Now();
        string reply = RequestSync(init, "init", 60.0);
        ParseInit(reply);
        _available = true;
        _lastReplySeconds = Now();
        Status = $"ready ({Signals.Count} signals, " +
                 $"{_routeObjects.Length} route objects)";
        Log(logPath, $"gsl-vm: sidecar ready in {Now() - started:F2}s - " +
                     $"{Signals.Count} signals, {_routeObjects.Length} route " +
                     $"objects, {_libraries} libraries, statics {_restoreStatus}");
    }

#endif
    private int _libraries;
    private string _restoreStatus = "fresh";

    private static double Now() => Environment.TickCount64 / 1000.0;

    private GslCheckpointInput? PrepareInitialCheckpoint(string? staticsPath)
    {
        if(staticsPath is null||!File.Exists(staticsPath))return null;
        if(new FileInfo(staticsPath).Length>GslCheckpointInput.MaximumBytes)
            throw new InvalidDataException("VM checkpoint exceeds its256MiB transport limit.");
        string text=File.ReadAllText(staticsPath);
        return string.IsNullOrWhiteSpace(text)?null:GslCheckpointInput.Prepare(text,_checkpointInputDirectory);
    }

    private string BuildInit(GslCheckpointInput? checkpoint)
    {
        var sb = new StringBuilder(256);
        sb.Append("{\"id\":").Append(NextId())
          .Append(",\"cmd\":\"init\",\"warmup\":false");
        // Game route scripts are initialized here before their authoritative
        // native world is bound. PerformLogic, object logic and Tick(0) belong
        // to the normal world/scheduler consumers after that binding. The
        // explicit standalone server warmup remains available to its callers.
        AppendAchievementInit83(sb);
        sb.Append(",\"driver_ticker83\":").Append(JsonSerializer.Serialize(DriverTicker83Input));
        sb.Append(",\"driver_window83\":").Append(JsonSerializer.Serialize(DriverWindow83Input));
        sb.Append(",\"misc_tools83\":").Append(JsonSerializer.Serialize(MiscTools83Input));
        sb.Append(",\"misc_tools_ack83\":").Append(JsonSerializer.Serialize(MiscTools83Ack));
        sb.Append(",\"misc_tools_context83\":").Append(JsonSerializer.Serialize(MiscTools83Context));
        if(checkpoint is not null)sb.Append(',').Append(checkpoint.PropertyJson);
        sb.Append('}');
        return sb.ToString();
    }

    private int NextId() => Interlocked.Increment(ref _nextId);

    // ------------------------------------------------------------- transport

    private bool Send(string line, bool nativeResult83 = false)
    {
        if(IsInProcess83)return SendInProcess83(line);
        var writer83 = _stdin;
        if (writer83 is null)
        {signalQueryGraphTransport83.Reset();return false;}
        try
        {
            line=WithNativeSignalPermissionForSend83(WithScenarioLifecycle83ForSend(line));
            var ipc83Send=ipcCost83?.Output(line);
            ipc83Send?.Mark("output_enqueue_begin");
            if(!_outbox.TryAdd(line, nativeResult83 && _inlineNativeDriverReplies83 && ipcCost83 is null,
                value => WritePipeLine83(writer83, value)))
            {Disable("command queue full; VM input refused");return false;}
            ipc83Send?.Mark("output_enqueue_accepted_observed");
            return true;
        }
        catch (Exception e)
        {
            Disable($"write failed: {e.Message}");return false;
        }
    }

    private void WriteLoop(StreamWriter stdin)
    {
        try
        {
            _outbox.Consume(line => WritePipeLine83(stdin, line));
        }
        catch(Exception ex) { Disable($"write failed: {ex.Message}"); }
    }

    private void WritePipeLine83(StreamWriter stdin, string line)
    {
        // The outbox owns all stream access. Direct native replies are admitted
        // only with no earlier queued/in-flight write; later writes wait.
        // Detailed IPC diagnostics keep the original writer-thread path.
        var ipc83Write=ipcCost83?.WriterDequeue(line);
        long stamp=Stopwatch.GetTimestamp();
        stdin.WriteLine(line);
        ipc83Write?.Mark("write_done");
        stdin.Flush();
        ipc83Write?.Mark("flush_done");
        LastPipeWriteMs=Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
    }

    private void ReadLoop(Stream stream)
    {
        try
        {
            using var reader = new StreamReader(stream, Encoding.UTF8);
            string? line;
            while ((line = reader.ReadLine()) is not null)
            {
                var ipc83Read=ipcCost83?.ReadPoint();
                if(IsNativeDriverCall(line)){ipcCost83?.Read(line,ipc83Read);EnqueueNativeDriverCall(line);continue;}
                if (_pending.TryRemove(TryGetId(line), out var tcs))
                    tcs.TrySetResult(line);
                else
                    _inbox.Enqueue(line);
                _nativeDriverTraffic.Set();
            }
        }
        catch
        {
            // process gone; the Exited handler flips availability
        }
        finally{_nativeDriverTraffic.Set();}
    }

    private static int TryGetId(string line)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            return doc.RootElement.TryGetProperty("id", out var id)
                ? id.GetInt32() : -1;
        }
        catch
        {
            return -1;
        }
    }

    private string RequestSync(string line, string what, double timeoutSeconds)
    {
        if(IsInProcess83)return RequestInProcess83(line,what);
        if(_servicingNativeDriverCall)
            throw new InvalidOperationException("A native driver callback cannot enter another blocking VM request.");
        int id = -1;
        try
        {
            using var doc = JsonDocument.Parse(line);
            id = doc.RootElement.GetProperty("id").GetInt32();
        }
        catch { /* caller always builds with id */ }
        var tcs = new TaskCompletionSource<string>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = tcs;
        Send(line);
        double deadline = Now() + timeoutSeconds;
        while (!tcs.Task.IsCompleted)
        {
            ServiceNativeDriverCalls();
            if(tcs.Task.IsCompleted)break;
            if (_proc is null || _proc.HasExited)
            {
                _pending.TryRemove(id, out _);
                string stderr;
                lock (_lock) stderr = string.Join(" | ", _stderrLog.TakeLast(3));
                throw new InvalidOperationException($"gsl sidecar exited during {what}: {stderr}");
            }
            if (Now() >= deadline)
            {
                _pending.TryRemove(id, out _);
                Disable($"{what} timeout ({timeoutSeconds:F0}s)");
                throw new TimeoutException($"gsl sidecar {what} timed out");
            }
            // A synchronous original script may make many native callbacks.
            // Wake on each actual packet/reply instead of imposing100ms per call.
            // The fallback only notices an exited process with no more stdout.
            _nativeDriverTraffic.WaitOne(TimeSpan.FromSeconds(Math.Min(.1,Math.Max(0,deadline-Now()))));
        }
        string response=tcs.Task.Result;ObserveAchievementReply83(response);ObserveSystemMenuReply83(response);ObserveScenarioLifecycle83Reply(response);return response;
    }

    private void Disable(string reason)
    {
        signalQueryGraphTransport83.Reset();
        if (_available)
            Status = "disabled: " + reason;
        _available = false;
    }

    // ------------------------------------------------------------ frame feed

    /// <summary>Enqueue a world snapshot if no frame is in flight and the
    /// rate limit has elapsed. Never blocks.</summary>
    public void Frame(double now, IGslStateSource source)
    {
        if(IsInProcess83){FrameInProcess83(now,source);return;}
        if (!_available || _frameInFlight)
            return;
        if (now - _lastFrameSeconds < 1.0 / Math.Max(1f, FrameRate))
            return;
        if(!double.IsFinite(now)||now<_lastAuthoritativeFrameSeconds)
            throw new ArgumentOutOfRangeException(nameof(now),"Authoritative script frame time must be finite and monotone.");
        double elapsed=now-_lastAuthoritativeFrameSeconds;
        long feedStamp=Stopwatch.GetTimestamp();
        string json = BuildFrame(now, source,elapsed);
        LastFeedBuildMs=Stopwatch.GetElapsedTime(feedStamp).TotalMilliseconds;
        _frameInFlight = true;
        _lastSendSeconds = Now();
        long sendStamp=Stopwatch.GetTimestamp();
        if(Send(json))
        {
            _lastAuthoritativeFrameSeconds=now;_lastFrameSeconds=now;
            Interlocked.Increment(ref _framesSent);
        }
        else _frameInFlight=false;
        LastFeedSendMs=Stopwatch.GetElapsedTime(sendStamp).TotalMilliseconds;
    }
    public double LastFeedBuildMs {get;private set;}
    public double LastFeedSendMs {get;private set;}

    private readonly Dictionary<int,Dictionary<int,uint?>> _controlIdentityRequests=new();
    private readonly Dictionary<uint,int> _lastNativeControlRequest=new();
    public long NativeControlIdentityRefusals {get;private set;}
    private void RememberControlIdentities(int request,IEnumerable<(int Index,uint? Identity)> rows)
    {
        _controlIdentityRequests[request]=rows.ToDictionary(row=>row.Index,row=>row.Identity);
        foreach(int old in _controlIdentityRequests.Keys.Where(id=>id<request-256).ToArray())_controlIdentityRequests.Remove(old);
    }
    private void RememberCurrentNativeControlIdentities(int request)
    {
        if(NativeServiceWorld is not{} world)return;
        var rows=world.Trains.Select((train,index)=>(index,(uint?)(train.NativeIdentity==0?null:train.NativeIdentity))).ToList();
        foreach(var clone in world.ActiveCloneManagers.Where(world.IsSplitCloneActive))rows.Add((rows.Count,clone.ManagerIdentity));
        RememberControlIdentities(request,rows);
    }

    /// <summary>Desktop transport for a paused membership publication. Drain
    /// the existing frame boundary, then reconcile exact canonical train
    /// observations without another VM tick or lifecycle notification.</summary>
    public bool SynchronizeTrainObservations(double now,IGslStateSource source,out string? error)
    {
        if(!SynchronizeFrame(now,source,out error))return false;
        try
        {
            BindNativeDriverOwner(source);
            int request=NextId();var feeds=source.GslTrains.ToArray();
            RememberControlIdentities(request,feeds.Select(train=>(train.Id,train.NativeIdentity)));
            var output=new StringBuilder();
            output.Append("{\"id\":").Append(request).Append(",\"cmd\":\"sync-train-observations\",\"trains\":[");
            AppendTrainObservations(output,feeds);output.Append("]}");
            string reply=RequestSync(output.ToString(),"canonical train observation publication",30);
            using var document=JsonDocument.Parse(reply);
            if(!document.RootElement.GetProperty("ok").GetBoolean())
                throw new InvalidDataException(document.RootElement.GetProperty("error").GetString());
            return true;
        }
        catch(Exception failure)when(failure is IOException or InvalidOperationException or JsonException or TimeoutException)
        {error=failure.Message;return false;}
    }

    private static void AppendTrainObservations(StringBuilder sb,IReadOnlyList<GslTrainFeed> trainFeeds)
    {
        bool firstTrain = true;
        foreach (GslTrainFeed train in trainFeeds)
        {
            if (!firstTrain)
                sb.Append(',');
            firstTrain = false;
            sb.Append("{\"id\":").Append(train.Id)
              .Append(",\"name\":\"").Append(Escape(train.Name))
              .Append("\",\"horn\":\"").Append(Escape(train.Horn ?? ""))
              .Append("\",\"speed\":")
              .Append(train.Speed.ToString("F4", CultureInfo.InvariantCulture));
            if(train.NativeIdentity is uint nativeIdentity)
                sb.Append(",\"nativeIdentity\":").Append(nativeIdentity);
            if(train.NativeLive is bool live)sb.Append(",\"nativeLive\":").Append(live?"true":"false");
            if(train.NativeLimit is float nativeLimit)
            {
                if(!float.IsFinite(nativeLimit))throw new InvalidOperationException("Native manager speed limit is not finite");
                sb.Append(",\"nativeLimit\":").Append(nativeLimit.ToString("R",CultureInfo.InvariantCulture));
            }
            if(train.NativeAdvisory is float nativeAdvisory)
            {
                if(!float.IsFinite(nativeAdvisory))throw new InvalidOperationException("Native manager advisory limit is not finite");
                sb.Append(",\"nativeAdvisory\":").Append(nativeAdvisory.ToString("R",CultureInfo.InvariantCulture));
            }
            if(train.Highbeam is bool high)
                sb.Append(",\"high\":").Append(high?"true":"false");
            if(train.DitchFlashing is bool ditch)
                sb.Append(",\"ditch\":").Append(ditch?"true":"false");
            if(train.Headlight is bool head)
                sb.Append(",\"head\":").Append(head?"true":"false");
            sb.Append(",\"vehicles\":[");
            for (int v = 0; v < train.Vehicles.Count; v++)
            {
                GslVehicleFeed f = train.Vehicles[v];
                if (v > 0)
                    sb.Append(',');
                sb.Append("{\"i\":").Append(f.Index)
                  .Append(",\"key\":\"").Append(Escape(f.Key??$"legacy:{train.Id}:{v}")).Append('"')
                  .Append(",\"name\":\"").Append(Escape(f.Name??"")).Append('"')
                  .Append(",\"kuid\":\"").Append(Escape(f.Kuid??"")).Append('"')
                  .Append(",\"e\":").Append(f.Edge)
                  .Append(",\"t\":")
                  .Append(f.T.ToString("F4", CultureInfo.InvariantCulture))
                  .Append(",\"dir\":").Append(f.Dir)
                  .Append(",\"len\":")
                  .Append(f.Length.ToString("F2", CultureInfo.InvariantCulture))
                  .Append(",\"pipeIntegrity\":").Append(f.PipeIntegrity.ToString("R", CultureInfo.InvariantCulture))
                  .Append(",\"couplerCapabilities\":").Append(f.CouplerCapabilities)
          .Append(",\"couplerBreakageEnabled\":")
          .Append(f.CouplerBreakageEnabled ? "true" : "false")
                  .Append(",\"cabinSwayAmount\":").Append(f.CabinSwayAmount.ToString("R", CultureInfo.InvariantCulture))
                  .Append(",\"permissionActive\":").Append(f.PermissionActive?"true":"false")
                  .Append(",\"authorisedClient\":").Append(f.AuthorisedClient?"true":"false");
                if(f.Highbeam is bool vehicleHigh)
                    sb.Append(",\"high\":").Append(vehicleHigh?"true":"false");
                if(f.DitchFlashing is bool vehicleDitch)
                    sb.Append(",\"ditch\":").Append(vehicleDitch?"true":"false");
                if(f.HeadlightPower is bool vehicleHead)
                    sb.Append(",\"head\":").Append(vehicleHead?"true":"false");
                if(f.IsLocomotive is bool engine)
                    sb.Append(",\"engine\":").Append(engine?"true":"false");
                if(f.OriginalRealEngineByte is byte realEngine)
                    sb.Append(",\"realEngineByte\":").Append(realEngine);
                if(!f.RailAvailable)sb.Append(",\"railAvailable\":false");
                sb.Append('}');
            }
            sb.Append("],\"driver\":").Append(System.Text.Json.JsonSerializer.Serialize(train.Driver)).Append('}');
        }
    }

    private string BuildFrame(double now, IGslStateSource source,double elapsed=0)
    {
        BindNativeDriverOwner(source);
        if(source is IGslDriverCommandAssetSource { GslDriverCommandAssets: { } owner })
            BindDriverCommandAssetOwner(owner);
        var sb = new StringBuilder(512);
        int id = NextId();
        long motionFence50=(source as SimGslState)?.Sim?.SignalMotionCaptureFence50()??-1;
        var trainFeeds=source.GslTrains.ToArray();
        if(NativeServiceWorld is not null||trainFeeds.Any(t=>t.NativeIdentity is not null))
            RememberControlIdentities(id,trainFeeds.Select(t=>(t.Id,t.NativeIdentity)));
        _frameRequestId=id;
        sb.Append("{\"id\":").Append(id)
          .Append(",\"cmd\":\"frame\",\"now\":")
          .Append(now.ToString("R", CultureInfo.InvariantCulture))
          .Append(",\"authoritative_clock\":true,\"dt\":")
          .Append(elapsed.ToString("R", CultureInfo.InvariantCulture))
          .Append(",\"trains\":[");
        AppendTrainObservations(sb,trainFeeds);
        sb.Append("],\"junctions\":[");
        for (int j = 0; j < source.GslJunctions.Count; j++)
        {
            if (j > 0)
                sb.Append(',');
            GslJunctionFeed f = source.GslJunctions[j];
            sb.Append("{\"node\":").Append(f.Node)
              .Append(",\"dir\":").Append(f.Direction).Append('}');
        }
        sb.Append("],\"junction_ack\":").Append(_junctionCommandAcknowledged);
        if (Turntables is { } tables)
            sb.Append(",\"turntables\":").Append(JsonSerializer.Serialize(tables.Tables.Select(t=>new {
                offset=t.Record.RecordOffset, moving=t.Moving, locked=t.Locked,
                stop=tables.GetAuthoredStop98(t), yaw=t.YawDeg,
                canMove=!t.Locked, reason=t.LastReason
            })));
        AppendDriverCommandAssets(sb,source);
        AppendNativeTrackGraph(sb,source);
        AppendNativeTriggerEvents(sb);
        AppendNativePostedEvents(sb);
        AppendSignalQueryPublications83(sb,id);
        sb.Append(",\"driver_ticker83\":").Append(JsonSerializer.Serialize(DriverTicker83Input));
        sb.Append(",\"driver_window83\":").Append(JsonSerializer.Serialize(DriverWindow83Input));
        sb.Append(",\"misc_tools83\":").Append(JsonSerializer.Serialize(MiscTools83Input));
        sb.Append(",\"misc_tools_ack83\":").Append(JsonSerializer.Serialize(MiscTools83Ack));
        sb.Append(",\"misc_tools_context83\":").Append(JsonSerializer.Serialize(MiscTools83Context));
        sb.Append("}");
        return WithSignalMotionCoverage50(sb.ToString(),id,source,trainFeeds,motionFence50);
    }

    private static string Escape(string s) =>
        s.Replace("\\", "\\\\").Replace("\"", "\\\"");

    // ---------------------------------------------------------------- poll

    /// <summary>Drain replies on the main thread; safe every frame.</summary>
    public void Poll()
    {
        ServiceNativeDriverCalls();
        while (_inbox.TryDequeue(out string? line))
        {
            Interlocked.Increment(ref _replies);
            _lastReplySeconds = Now();
            // consecutive-stall semantics: a healthy reply clears the count,
            // so slow frames spread over a session cannot accumulate into a
            // disable (round 50 watchdog fix)
            _stalls = 0;
            ParseFrame(line);
        }
        if (_available && _frameInFlight &&
            Now() - Math.Max(_lastReplySeconds, _lastSendSeconds) >
            ReplyTimeoutSeconds)
        {
            _stalls++;
            if (_stalls >= StallLimit)
            {
                Disable($"no reply for {ReplyTimeoutSeconds:F0}s");
                _frameInFlight = false;
            }
            else
            {
                // The sidecar may still be awaiting an engine callback for
                // this exact request. Keep its identity/backpressure until
                // its reply arrives; resubmitting cannot cancel that work.
                // Count another stall only after a full watchdog interval.
                _lastSendSeconds = Now();
            }
        }
    }

    private void ParseInit(string line)
    {
        using var doc = JsonDocument.Parse(line);
        JsonElement root = doc.RootElement;
        ParseSessionBrowser83(root);ParseDriverTicker83(root);ParseMiscTools83(root);
        if (!root.TryGetProperty("ok", out var ok) || !ok.GetBoolean())
            throw new InvalidDataException("sidecar init failed: " + line);
        if(root.TryGetProperty("clock",out var initialClock))
            _lastAuthoritativeFrameSeconds=LastAcknowledgedVmClock=initialClock.GetDouble();
        _libraries = root.TryGetProperty("libraries", out var libs)
            ? libs.GetInt32() : 0;
        if (root.TryGetProperty("restored", out var restored))
        {
            if (restored.TryGetProperty("rejected", out var rejection))
                _restoreStatus = "rejected: " + rejection.GetString();
            else if (restored.TryGetProperty("statics", out var statics) && statics.GetInt32() > 0)
                _restoreStatus = "restored";
        }
        if (root.TryGetProperty("signals", out var sigs) &&
            sigs.ValueKind == JsonValueKind.Array)
            ParseInitSignals(sigs);
        if (root.TryGetProperty("route_objects", out var objs) &&
            objs.ValueKind == JsonValueKind.Array)
            ParseRouteObjects(objs);
        if (root.TryGetProperty("sound_stubs", out var stubs) &&
            stubs.ValueKind == JsonValueKind.Array)
            foreach (JsonElement st in stubs.EnumerateArray())
            {
                string key = st.TryGetProperty("key", out var k)
                    ? k.GetString() ?? "?" : "?";
                string reason = st.TryGetProperty("reason", out var r)
                    ? r.GetString() ?? "" : "";
                LogVmError(new GslVmError(key, "sound",
                    "stub: " + reason));
            }
    }

    private void ParseInitSignals(JsonElement sigs)
    {
        var infos = new List<GslSignalInfo>();
        var states = new List<GslSignalState>();
        foreach (JsonElement s in sigs.EnumerateArray())
        {
            JsonElement pos = s.GetProperty("pos");
            infos.Add(new GslSignalInfo
            {
                Index = s.GetProperty("i").GetInt32(),
                Kuid = s.GetProperty("kuid").GetString() ?? "",
                Name = s.TryGetProperty("name", out var n)
                    ? n.GetString() ?? "" : "",
                  MapName = ReadMapInstanceName(s),
                Position = new Vector3(pos[0].GetSingle(), pos[1].GetSingle(),
                    pos[2].GetSingle()),
                Edge = s.GetProperty("edge").GetInt32(),
                T = s.GetProperty("t").GetSingle(),
                Facing = s.GetProperty("face").GetInt32(),
                RecordIds = s.TryGetProperty("records", out var rec) &&
                            rec.ValueKind == JsonValueKind.Array
                    ? rec.EnumerateArray()
                        .Select(r => r.GetString() ?? "")
                        .Where(r => r.Length > 0)
                        .ToArray()
                    : Array.Empty<string>(),
            });
            states.Add(new GslSignalState { Index = infos[^1].Index });
        }
        _defaultSignalBindings83?.Bind(infos, inProcessRegistry83?.EffectiveTrackInput53?.Assets93.NativeRemainingPlan93?.Scenery);
        Signals = infos;
        _states = states.ToArray();
    }

    private void ParseRouteObjects(JsonElement objs)
    {
        var list = new List<GslRouteObject>();
        foreach (JsonElement o in objs.EnumerateArray())
        {
            Vector3 pos = Vector3.Zero;
            if (o.TryGetProperty("pos", out var p) &&
                p.ValueKind == JsonValueKind.Array && p.GetArrayLength() >= 3)
                pos = new Vector3(p[0].GetSingle(), p[1].GetSingle(),
                    p[2].GetSingle());
            list.Add(new GslRouteObject
            {
                Index = o.TryGetProperty("i", out var i) ? i.GetInt32() : -1,
                Kind = o.TryGetProperty("kind", out var k)
                    ? k.GetString() ?? "" : "",
                Kuid = o.TryGetProperty("kuid", out var ku)
                    ? ku.GetString() ?? "" : "",
                Name = o.TryGetProperty("name", out var n)
                    ? n.GetString() ?? "" : "",
                  MapName = ReadMapInstanceName(o),
                VmKey = o.TryGetProperty("vm_key", out var v)
                    ? v.GetString() ?? "" : "",
                Position = pos,
                Edge = o.TryGetProperty("edge", out var e)
                    ? (e.ValueKind == JsonValueKind.Number ? e.GetInt32() : -1)
                    : -1,
                T = o.TryGetProperty("t", out var t)
                    ? (t.ValueKind == JsonValueKind.Number ? t.GetSingle() : 0f)
                    : 0f,
                Node = o.TryGetProperty("node", out var nd) &&
                       nd.ValueKind == JsonValueKind.Number
                    ? nd.GetInt32() : -1,
                Entry = o.TryGetProperty("entry", out var en) &&
                        en.ValueKind == JsonValueKind.Number
                    ? en.GetInt32() : -1,
            });
        }
        _routeObjects = list.ToArray();
        _routeObjectsByIndex98 = null;
        _crossingStates = _routeObjects
            .Where(o => o.Kind == "crossing")
            .Select(o => new GslCrossingState { Index = o.Index }).ToArray();
        _leverStates = _routeObjects
            .Where(o => o.Kind == "junction_lever")
            .Select(o => new GslLeverState
            {
                Index = o.Index,
                Node = o.Node,
            }).ToArray();
    }

    private void ParseFrame(string line)
    {
        ObserveAchievementReply83(line);
        ObserveSystemMenuReply83(line);
        try
        {
            using var doc = JsonDocument.Parse(line);
            JsonElement root = doc.RootElement;
            // A refused source frame publishes no authoritative acknowledgements.
            // Keep its real error before trying to consume successful-frame owners.
            if(root.TryGetProperty("ok",out var frameOk)&&frameOk.ValueKind==JsonValueKind.False)
            {
                string failure=root.TryGetProperty("error",out var sourceError)?sourceError.ToString():"Source frame refused without an error message.";
                LogVmError(new("source-frame","refused",failure));
                Disable("source frame refused: "+failure);
                return;
            }
            ParseScenarioLifecycle83(root);
            ParseSessionBrowser83(root);ParseDriverTicker83(root);ParseMiscTools83(root);
            try
            {
                // Direct UI replies publish presentation only. Their genuine
                // native queues/journals are acknowledged by the typed context
                // and signal owners, never by the reference VM wire protocol.
                if(!IsInProcess83)
                {ParseNativeTriggerAcknowledgement(root);ParseNativePostedAcknowledgement(root);ParseSignalQueryAcknowledgement83(root);}
            }
            catch(Exception failure)when(failure is InvalidDataException or IOException or InvalidOperationException or JsonException or FormatException)
            {
                LogVmError(new("native-trigger-events","acknowledge",failure.Message));
                Disable("source trigger delivery refused: "+failure.Message);
                return;
            }
            if(root.TryGetProperty("id",out var replyId) && replyId.GetInt32()==_frameRequestId)
            {
                _frameInFlight=false;_framesAcknowledged++;
                if(root.TryGetProperty("clock",out var vmClock))LastAcknowledgedVmClock=vmClock.GetDouble();
            }
            if(root.TryGetProperty("junction_commands",out var junctionCommands))
                ParseJunctionCommands(junctionCommands,root.TryGetProperty("id",out var junctionReplyId)?junctionReplyId.GetInt32():-1);
            if(root.TryGetProperty("driver_command_asset_commands",out var commandAssets))
                ParseDriverCommandAssetRequests(commandAssets,root.TryGetProperty("id",out var assetReplyId)?assetReplyId.GetInt32():-1);
            if (root.TryGetProperty("turntable_commands", out var commands))
                foreach (var command in commands.EnumerateArray())
                    _turntableCommands.Enqueue(new(command.GetProperty("offset").GetInt32(),
                        command.GetProperty("method").GetString()!,
                        command.TryGetProperty("stop",out var stop)?stop.GetInt32():0));
            if (root.TryGetProperty("vehicle_commands", out var vehicleCommands))
                foreach (var command in vehicleCommands.EnumerateArray())
                    _vehicleCommands.Enqueue(ReadOriginalVehicleCommand119(command));
            if (root.TryGetProperty("signals", out var sigs) &&
                sigs.ValueKind == JsonValueKind.Array)
                ParseSignalFrame(sigs);
            if(root.TryGetProperty("map_names",out var names)&&names.ValueKind==JsonValueKind.Array)
            {
                var updates=names.EnumerateArray().Select(n=>(Index:n.GetProperty("i").GetInt32(),Name:ReadMapInstanceName(n))).ToArray();
                foreach(var update in updates)
                    if(_routeObjects.FirstOrDefault(o=>o.Index==update.Index)is{} obj)obj.MapName=update.Name;
            }
            if (root.TryGetProperty("crossings", out var crossings) &&
                crossings.ValueKind == JsonValueKind.Array)
                ParseCrossings(crossings);
            if (root.TryGetProperty("levers", out var levers) &&
                levers.ValueKind == JsonValueKind.Array)
                ParseLevers(levers);
            if (root.TryGetProperty("controls", out var controls) &&
                controls.ValueKind == JsonValueKind.Array)
                ParseControls(controls,root.TryGetProperty("id",out var controlReplyId)?controlReplyId.GetInt32():-1);
            if (root.TryGetProperty("errors", out var errors) &&
                errors.ValueKind == JsonValueKind.Array)
                foreach (JsonElement e in errors.EnumerateArray())
                    LogVmError(new GslVmError(
                        e.TryGetProperty("obj", out var o)
                            ? o.ValueKind == JsonValueKind.String
                                ? o.GetString() ?? "?" : o.ToString()
                            : "?",
                        e.TryGetProperty("entry", out var en)
                            ? en.ToString() : "",
                        e.TryGetProperty("error", out var er)
                            ? er.ToString() : ""));
            if (root.TryGetProperty("sounds", out var sounds) &&
                sounds.ValueKind == JsonValueKind.Array)
                ParseSounds(sounds);
        }
        catch
        {
            // a malformed reply must never take the engine down
        }
    }

    private void ParseSignalFrame(JsonElement sigs)
    {
        if(compiledSignalRuntime83 is{} ownRuntime&&ownRuntime.Mode==CompiledSignalMode83.Own)
        {
            // Own mode: the compiled runtime is the signal owner. The sidecar's rows are
            // its own (unrefreshed) view and must never overwrite the compiled publication.
            ownRuntime.NoteStaleSidecarSignalFrame83();
            foreach(JsonElement stale in sigs.EnumerateArray())
                if(stale.TryGetProperty("map_name",out _)&&
                    stale.TryGetProperty("i",out var staleIndex)&&
                    Signals.FirstOrDefault(v=>v.Index==staleIndex.GetInt32())is{} signal)
                    signal.MapName=ReadMapInstanceName(stale);
            return;
        }
        var map = new Dictionary<int, GslSignalState>();
        foreach (JsonElement s in sigs.EnumerateArray())
        {
            int index = s.GetProperty("i").GetInt32();
            if(s.TryGetProperty("map_name",out _)&&Signals.FirstOrDefault(v=>v.Index==index)is{} signal)
                signal.MapName=ReadMapInstanceName(s);
            Vector3 colour = Vector3.Zero;
            if (s.TryGetProperty("l", out var l) &&
                l.ValueKind == JsonValueKind.Array)
                colour = new Vector3(l[0].GetSingle(), l[1].GetSingle(),
                    l[2].GetSingle());
            map[index] = new GslSignalState
            {
                Index = index,
                State = s.GetProperty("s").GetInt32(),
                Decided = s.GetProperty("d").GetInt32() == 1,
                Lit = s.GetProperty("lit").GetInt32() == 1,
                Reason = s.TryGetProperty("r", out var r) &&
                         r.ValueKind == JsonValueKind.String
                    ? r.GetString() : null,
                Color = colour,
                NativeLampEnabled83=ReadNativeLampEnabled83(s,Signals.FirstOrDefault(v=>v.Index==index)),
            };
        }
        if (map.Count == 0)
            return;
        var next = new GslSignalState[Signals.Count];
        for (int i = 0; i < next.Length; i++)
        {
            // Key the published frame by each signal's own Index, not by array
            // position: the transport reply carries i, and a registration order that
            // ever differs from index order must not splice states across signals.
            int index = i < Signals.Count ? Signals[i].Index : i;
            next[i] = map.TryGetValue(index, out GslSignalState? st)
                ? st
                : (i < _states.Length ? _states[i]
                   : new GslSignalState { Index = index });
        }
        _states = next;
    }

    private static string? ReadMapInstanceName(JsonElement row)
    {
        if(!row.TryGetProperty("map_name",out var name)||name.ValueKind==JsonValueKind.Null)return null;
        if(name.ValueKind!=JsonValueKind.String)throw new InvalidDataException("Map instance name is not a string.");
        return name.GetString();
    }

    private void ParseCrossings(JsonElement arr)
    {
        bool changed = false;
        foreach (JsonElement c in arr.EnumerateArray())
        {
            int index = c.GetProperty("i").GetInt32();
            bool closed = c.GetProperty("s").GetInt32() == 1;
            bool near = c.TryGetProperty("near", out var n) &&
                        n.GetInt32() == 1;
            changed |= UpdateCrossing(index, closed, near);
        }
        if (changed)
            Interlocked.Increment(ref _crossingsGeneration);
    }

    private bool UpdateCrossing(int index, bool closed, bool near)
    {
        for (int i = 0; i < _crossingStates.Length; i++)
        {
            if (_crossingStates[i].Index != index)
                continue;
            if (_crossingStates[i].Closed == closed &&
                _crossingStates[i].Near == near)
                return false;
            _crossingStates[i] = new GslCrossingState
            {
                Index = index, Closed = closed, Near = near,
            };
            return true;
        }
        return false;
    }

    private void ParseLevers(JsonElement arr)
    {
        bool changed = false;
        foreach (JsonElement l in arr.EnumerateArray())
        {
            int index = l.GetProperty("i").GetInt32();
            int node = l.TryGetProperty("node", out var n) &&
                       n.ValueKind == JsonValueKind.Number
                ? n.GetInt32() : -1;
            int dir = l.TryGetProperty("dir", out var d) &&
                      d.ValueKind == JsonValueKind.Number
                ? d.GetInt32() : 0;
            changed |= UpdateLever(index, node, dir);
        }
        if (changed)
            Interlocked.Increment(ref _leversGeneration);
    }

    public string LastControlParseDiagnostic78 {get;private set;}="";
    public string LastSkippedControlDiagnostic78 {get;private set;}="";
    private void ParseControls(JsonElement arr,int responseId)
    {
        LastControlParseDiagnostic78=responseId+":"+arr.GetRawText();
        var list = new List<GslTrainControl>();
        foreach (JsonElement c in arr.EnumerateArray())
        {
            int index=c.GetProperty("i").GetInt32();
            uint? nativeIdentity=null;
            if(_controlIdentityRequests.TryGetValue(responseId,out var identities))
            {
                if(!identities.TryGetValue(index,out nativeIdentity)||nativeIdentity is null or 0)
                {NativeControlIdentityRefusals++;continue;}
            }
            else if(NativeServiceWorld is not null)
            {NativeControlIdentityRefusals++;continue;}
            if(nativeIdentity is uint canonical&&_lastNativeControlRequest.TryGetValue(canonical,out int nativeLatest)&&responseId<nativeLatest)
            {LastSkippedControlDiagnostic78=$"reply={responseId}, latest={nativeLatest}, identity={canonical}, row={c.GetRawText()}";continue;}
            if(nativeIdentity is null&&_lastControlRequest.TryGetValue(index,out int latest) && responseId<latest)
            {LastSkippedControlDiagnostic78=$"reply={responseId}, latest={latest}, index={index}, row={c.GetRawText()}";continue;}
            GslTrainTarget? target = null;
            if (c.TryGetProperty("tgt", out var tgt) &&
                tgt.ValueKind == JsonValueKind.Object)
            {
                target = new GslTrainTarget
                {
                    Edge = tgt.TryGetProperty("e", out var e) &&
                           e.ValueKind == JsonValueKind.Number
                        ? e.GetInt32() : -1,
                    T = tgt.TryGetProperty("t", out var t) &&
                        t.ValueKind == JsonValueKind.Number
                        ? t.GetSingle() : 0.5f,
                    Distance = tgt.TryGetProperty("dist", out var d) &&
                               d.ValueKind == JsonValueKind.Number
                        ? d.GetSingle() : float.NaN,
                    Ok = tgt.TryGetProperty("ok", out var ok) &&
                         ok.GetInt32() == 1,
                    Reached = tgt.TryGetProperty("reached", out var r) &&
                              r.GetInt32() == 1,
                    Error = tgt.TryGetProperty("err", out var er) &&
                            er.ValueKind == JsonValueKind.String
                        ? er.GetString() : null,
                    Label = tgt.TryGetProperty("label", out var lb) &&
                            lb.ValueKind == JsonValueKind.String
                        ? lb.GetString() : null,
                    Kind = tgt.TryGetProperty("kind", out var kindProp) &&
                           kindProp.ValueKind == JsonValueKind.String
                        ? kindProp.GetString() : null,
                    ObjectId = tgt.TryGetProperty("objectId", out var objectProp) &&
                               objectProp.ValueKind == JsonValueKind.String
                        ? objectProp.GetString() : null,
                    MinimumSpeed=tgt.TryGetProperty("minimumSpeed",out var minSpeed)&&minSpeed.ValueKind==JsonValueKind.Number?minSpeed.GetSingle():null,
                    MinimumDistance=tgt.TryGetProperty("minimumDistance",out var minDistance)&&minDistance.ValueKind==JsonValueKind.Number?minDistance.GetSingle():null,
                };
            }
            list.Add(new GslTrainControl
            {
                Index = index,
                NativeIdentity=nativeIdentity,
                Dcc = c.TryGetProperty("dcc", out var dcc) &&
                      dcc.ValueKind == JsonValueKind.Number
                    ? dcc.GetSingle() : null,
                Velocity = c.TryGetProperty("vel", out var vel) &&
                           vel.ValueKind == JsonValueKind.Number
                    ? vel.GetSingle() : null,
                AutopilotMode = c.TryGetProperty("ap", out var ap) &&
                                ap.ValueKind == JsonValueKind.Number
                    ? ap.GetInt32() : null,
                Headlight = c.TryGetProperty("head", out var h) &&
                            h.ValueKind == JsonValueKind.Number
                    ? h.GetInt32() == 1 : null,
                Highbeam = c.TryGetProperty("high", out var high) &&
                           high.ValueKind == JsonValueKind.Number
                    ? high.GetInt32() == 1 : null,
                DitchFlashing = c.TryGetProperty("ditch", out var ditch) &&
                           ditch.ValueKind == JsonValueKind.Number
                    ? ditch.GetInt32() == 1 : null,
                Handbrake = c.TryGetProperty("brake", out var b) &&
                            b.ValueKind == JsonValueKind.Number
                    ? b.GetInt32() == 1 : null,
                StopTrain = c.TryGetProperty("stop", out var s) &&
                            s.ValueKind == JsonValueKind.Number
                    ? s.GetInt32() : null,
                Target = target,
            });
        }
        _controls = list.ToArray();
    }

    private bool UpdateLever(int index, int node, int dir)
    {
        for (int i = 0; i < _leverStates.Length; i++)
        {
            if (_leverStates[i].Index != index)
                continue;
            if (_leverStates[i].Direction == dir &&
                _leverStates[i].Node == node)
                return false;
            _leverStates[i] = new GslLeverState
            {
                Index = index, Node = node, Direction = dir,
            };
            return true;
        }
        return false;
    }

    private void ParseSounds(JsonElement arr)
    {
        foreach (JsonElement s in arr.EnumerateArray())
        {
            string name = s.TryGetProperty("n", out var n)
                ? n.GetString() ?? "" : "";
            if (name.Length == 0)
                continue;
            float gain = s.TryGetProperty("g", out var g) ? g.GetSingle() : 0.8f;
            bool loop = s.TryGetProperty("loop", out var l) &&
                        l.GetInt32() == 1;
            bool stop = s.TryGetProperty("op", out var op) &&
                        op.ValueKind == JsonValueKind.String &&
                        op.GetString() == "stop";
            string? src = s.TryGetProperty("src", out var sr) &&
                          sr.ValueKind == JsonValueKind.String
                ? sr.GetString() : null;
            string kind=s.TryGetProperty("eventKind",out var ek)&&ek.ValueKind==JsonValueKind.String?ek.GetString()??"raw":"raw";
            string? assetKuid=s.TryGetProperty("assetKuid",out var ak)&&ak.ValueKind==JsonValueKind.String?ak.GetString():null;
            string? sourceKey=s.TryGetProperty("sourceKey",out var sk)&&sk.ValueKind==JsonValueKind.String?sk.GetString():src;
            Vector3? pos = null;
            if (s.TryGetProperty("p", out var p) &&
                p.ValueKind == JsonValueKind.Array && p.GetArrayLength() >= 3)
                pos = new Vector3(p[0].GetSingle(), p[1].GetSingle(),
                    p[2].GetSingle());
            _soundQueue.Enqueue(new GslSoundEvent(name, gain, loop, stop, src,
                pos,kind,assetKuid,sourceKey));
            SoundEvents++;
            _recentSounds.Add(new GslSoundEvent(name, gain, loop, stop, src,
                pos,kind,assetKuid,sourceKey));
            if (_recentSounds.Count > 32)
                _recentSounds.RemoveAt(0);
        }
    }

    private void LogVmError(GslVmError error)
    {
        // once per object per change: a repeat of the same (obj, error) pair
        // is not re-logged, a changed error text for the same object is
        string key = (error.Obj ?? "") + "|" + (error.Error ?? "");
        if (!_loggedErrors.Add(key))
            return;
        DebugLog.Add(DebugSeverity.Error,"script",$"{error.Obj}/{error.Entry}: {error.Error}");
        _vmErrors.Add(error);
        if (_vmErrors.Count > 64)
            _vmErrors.RemoveAt(0);
        string text = $"gsl-vm: {error.Entry}: obj={error.Obj}: " +
                      $"{error.Error}";
        if (_logPath.Length > 0)
            Log(_logPath, text);
    }

    /// <summary>All host sound requests since the last drain.</summary>
    public IReadOnlyList<GslSoundEvent> DrainSounds()
    {
        var list = new List<GslSoundEvent>();
        while (_soundQueue.TryDequeue(out GslSoundEvent ev))
            list.Add(ev);
        return list;
    }

    // ------------------------------------------------------------- commands

    public void PostMessage(int dstObj, string major, string minor)
    {
        if (!_available)
            return;
        int id = NextId();
        Send($"{{\"id\":{id},\"cmd\":\"post\",\"dst\":{dstObj}," +
             $"\"major\":\"{Escape(major)}\",\"minor\":\"{Escape(minor)}\"}}");
    }

    /// <summary>Native scripted invocations carry a Soup, not an encoded
    /// message string. Keep its integer fields typed across the sidecar seam.</summary>
    public void PostMessage(int dstObj,string major,string minor,
        IReadOnlyDictionary<string,int> soup)
    {
        ArgumentNullException.ThrowIfNull(soup);
        if(!_available)return;
        Send(JsonSerializer.Serialize(new{id=NextId(),cmd="post",dst=dstObj,major,minor,
            soup=soup.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal)}));
    }

    /// <summary>H key: run Train::SoundHorn for one engine train id.</summary>
    public void Horn(int train, string? sound = null)
    {
        if (!_available)
            return;
        // M3.2 compiled dispatch: OFF -> NotRequested and the existing Send below runs;
        // verify mode falls back on refusal; own mode answers with a named refusal.
        if (DispatchCompiledHorn(train, sound) is not CompiledCommandOutcome.NotRequested)
            return;
        string horn = string.IsNullOrWhiteSpace(sound) ? ""
            : ",\"sound\":\"" + Escape(sound) + "\"";
        Send($"{{\"id\":{NextId()},\"cmd\":\"horn\",\"train\":{train}{horn}}}");
    }

    /// <summary>Bell toggle: Train::SetBellState(bool) for one engine train.</summary>
    public void Bell(int train, bool on)
    {
        if (!_available)
            return;
        if (DispatchCompiledBell(train, on) is not CompiledCommandOutcome.NotRequested)
            return;
        Send($"{{\"id\":{NextId()},\"cmd\":\"bell\",\"train\":{train}," +
             $"\"on\":{(on ? "true" : "false")}}}");
    }

    /// <summary>Round 55: apply the train control natives on one engine train
    /// (SetDCCThrottle / SetHeadlightState / SetAutopilotMode / target).</summary>
    public void SendControl(int train, float? dcc = null, bool? head = null,
        int? autopilotMode = null, (int Edge, float T)? target = null,
        string? label = null, bool clearTarget = false, bool? highbeam = null,
        bool? ditchFlashing = null)
    {
        if (!_available)
            return;
        if (!IsInProcess83 && (dcc is not null || head is not null || highbeam is not null ||
             ditchFlashing is not null || autopilotMode is not null ||
             target is not null || clearTarget) &&
            DispatchCompiledControl(train, dcc, head, highbeam, ditchFlashing,
                autopilotMode, target, clearTarget)
                is not CompiledCommandOutcome.NotRequested)
            return;
        var sb = new StringBuilder(160);
        int requestId=NextId();
        RememberCurrentNativeControlIdentities(requestId);
        _lastControlRequest[train]=requestId;
        uint? receiverIdentity=_controlIdentityRequests.TryGetValue(requestId,out var receivers)?receivers.GetValueOrDefault(train):null;
        if(receiverIdentity is uint nativeReceiver)_lastNativeControlRequest[nativeReceiver]=requestId;
        _controls=_controls.Where(c=>receiverIdentity is uint identity?c.NativeIdentity!=identity:c.Index!=train).ToArray();
        sb.Append("{\"id\":").Append(requestId)
          .Append(",\"cmd\":\"control\",\"train\":").Append(train);
        if (dcc is float d)
            sb.Append(",\"dcc\":").Append(d.ToString("F4",
                CultureInfo.InvariantCulture));
        if (head is bool h)
            sb.Append(",\"head\":").Append(h ? "true" : "false");
        if (highbeam is bool high)
            sb.Append(",\"high\":").Append(high ? "true" : "false");
        if (ditchFlashing is bool ditch)
            sb.Append(",\"ditch\":").Append(ditch ? "true" : "false");
        if (autopilotMode is int ap)
            sb.Append(",\"ap\":").Append(ap);
        if (target is { } tgt)
        {
            sb.Append(",\"target\":{\"edge\":").Append(tgt.Edge)
              .Append(",\"t\":").Append(tgt.T.ToString("F5",
                  CultureInfo.InvariantCulture));
            if (!string.IsNullOrEmpty(label))
                sb.Append(",\"label\":\"").Append(Escape(label)).Append('"');
            sb.Append('}');
        }
        if (clearTarget)
            sb.Append(",\"clear_target\":true");
        sb.Append('}');
        Send(sb.ToString());
    }

    /// <summary>Call the original script entry on a stable, feed-bound receiver.
    /// Queued effects are consumed once on the main thread, after permission recheck.</summary>
    public void SendVehicleControl(string key, string method, float value = 0, bool front = false)
    {
        if (!_available || !float.IsFinite(value)) return;
        if (method is not ("SetBrakePipeEfficiency" or "RepairCoupler" or "SetPitchBasedOnTrack" or "SetPitchBasedOnSpeed" or "SetRollBasedOnTrack" or "SetCabinSwayAmount" or "SetHighBeams" or "SetIsDitchFlashing"))
            throw new ArgumentException("Unsupported vehicle method", nameof(method));
        Send(JsonSerializer.Serialize(new {id=NextId(), cmd="vehicle-control", key, method, value, front}));
    }

    /// <summary>Round 55: run the route's own portal entry path (script-issued
    /// throttle evidence): posts Object/InnerEnter from a live vehicle.</summary>
    public void PortalEnter(int train, int vehicle = 0)
    {
        if (!_available)
            return;
        Send($"{{\"id\":{NextId()},\"cmd\":\"portal-enter\",\"train\":{train}," +
             $"\"vehicle\":{vehicle}}}");
    }

    /// <summary>--vm-objects: one text line per registered object with the
    /// latest crossing/lever state and the error/stub counts.</summary>
    public string DescribeObjects()
    {
        var sb = new StringBuilder();
        var kinds = new Dictionary<string, int>();
        foreach (GslRouteObject o in _routeObjects)
            kinds[o.Kind] = kinds.GetValueOrDefault(o.Kind) + 1;
        sb.Append($"gsl-vm objects: {_routeObjects.Length} registered");
        if (kinds.Count > 0)
            sb.Append(" (").Append(string.Join(", ",
                kinds.OrderBy(kv => kv.Key).Select(kv =>
                    $"{kv.Key} {kv.Value}"))).Append(')');
        sb.Append($"; {VmErrors.Count} errors, {SoundEvents} sound events");
        foreach (GslRouteObject o in _routeObjects.OrderBy(o => o.Index))
        {
            string state = o.Kind switch
            {
                "crossing" => CrossingStateText(o.Index),
                "junction_lever" => LeverStateText(o.Index),
                _ => "static",
            };
            sb.AppendLine();
            sb.Append($"  [{o.Index,3}] {o.Kind,-14} {o.Kuid,-14} " +
                      $"{o.Name,-22} edge {o.Edge,5} t {o.T:F3} " +
                      $"node {o.Node,5} {state}");
        }
        return sb.ToString();
    }

    private string CrossingStateText(int index)
    {
        foreach (GslCrossingState c in _crossingStates)
            if (c.Index == index)
                return c.Closed ? "closed (train near)" : "open";
        return "unknown";
    }

    private string LeverStateText(int index)
    {
        foreach (GslLeverState l in _leverStates)
            if (l.Index == index)
                return $"dir {l.Direction}";
        return "unknown";
    }

    /// <summary>--vm-objects artifact: the registries + latest states as JSON.</summary>
    public void DumpObjects(string path)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            using var stream = File.Create(path);
            using var w = new Utf8JsonWriter(stream,
                new JsonWriterOptions { Indented = true });
            w.WriteStartObject();
            w.WriteString("schema", "trainzlab-vm-objects/1");
            w.WriteString("status", Status);
            w.WriteBoolean("available", _available);
            w.WriteNumber("signals", Signals.Count);
            w.WriteStartArray("route_objects");
            foreach (GslRouteObject o in _routeObjects)
            {
                w.WriteStartObject();
                w.WriteNumber("i", o.Index);
                w.WriteString("kind", o.Kind);
                w.WriteString("kuid", o.Kuid);
                w.WriteString("name", o.Name);
                w.WriteString("vm_key", o.VmKey);
                w.WriteNumber("edge", o.Edge);
                w.WriteNumber("t", o.T);
                w.WriteNumber("node", o.Node);
                w.WriteNumber("entry", o.Entry);
                w.WriteStartArray("pos");
                w.WriteNumberValue(o.Position.X);
                w.WriteNumberValue(o.Position.Y);
                w.WriteNumberValue(o.Position.Z);
                w.WriteEndArray();
                if (o.Kind == "crossing")
                {
                    w.WriteStartObject("state");
                    foreach (GslCrossingState c in _crossingStates)
                        if (c.Index == o.Index)
                        {
                            w.WriteBoolean("closed", c.Closed);
                            w.WriteBoolean("near", c.Near);
                        }
                    w.WriteEndObject();
                }
                else if (o.Kind == "junction_lever")
                {
                    w.WriteStartObject("state");
                    foreach (GslLeverState l in _leverStates)
                        if (l.Index == o.Index)
                            w.WriteNumber("dir", l.Direction);
                    w.WriteEndObject();
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("vm_errors");
            foreach (GslVmError e in _vmErrors)
            {
                w.WriteStartObject();
                w.WriteString("obj", e.Obj);
                w.WriteString("entry", e.Entry);
                w.WriteString("error", e.Error);
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteStartArray("recent_sounds");
            foreach (GslSoundEvent s in _recentSounds)
            {
                w.WriteStartObject();
                w.WriteString("n", s.Name);
                w.WriteNumber("g", s.Gain);
                w.WriteBoolean("loop", s.Loop);
                w.WriteBoolean("stop", s.Stop);
                if (s.Source is not null)
                    w.WriteString("src", s.Source);
                if (s.Position is Vector3 p)
                {
                    w.WriteStartArray("p");
                    w.WriteNumberValue(p.X);
                    w.WriteNumberValue(p.Y);
                    w.WriteNumberValue(p.Z);
                    w.WriteEndArray();
                }
                w.WriteEndObject();
            }
            w.WriteEndArray();
            w.WriteEndObject();
        }
        catch (Exception e)
        {
            Console.Error.WriteLine($"vm-objects dump failed: {e.Message}");
        }
    }

    /// <summary>Synchronous statics save (exit/tests only), with timeout.</summary>
    public string? SaveStatics()
    {
        if(IsInProcess83)
        {
            if(TryCaptureInProcessCheckpoint83(out var captured,out var captureError))return captured;
            Status="C# save failed: "+captureError;
            Log(_logPath,Status);
            throw new InvalidOperationException(Status);
        }
        if(!SynchronizeNativeTriggerEvents(out string? triggerError))
        {Status="save refused: "+triggerError;return null;}
        if(!SynchronizeNativePostedEvents(out string? postedError))
        {Status="save refused: "+postedError;return null;}
        if(!SynchronizeSignalQueryPublications83(out string? queryError))
        {Status="save refused: "+queryError;return null;}
        if(PendingJunctionCommands!=0 || PendingDriverCommandAssetRequests!=0)
        {Status="save refused: pending junction write commands need application or named refusal";return null;}
        if (!_available)
            return null;
        int id = NextId();
        try
        {
            string assets=JsonSerializer.Serialize(DriverCommandAssetPayload(_driverCommandAssetOwner));
            string reply = RequestSync($"{{\"id\":{id},\"cmd\":\"save\",\"junction_ack\":{_junctionCommandAcknowledged},\"driver_command_ack\":{_driverCommandAssetAcknowledged},\"driver_command_assets\":{assets}}}",
                "save", 10.0);
            using var doc = JsonDocument.Parse(reply);
            if (doc.RootElement.TryGetProperty("statics", out var st))
                return st.GetRawText();
            if(doc.RootElement.TryGetProperty("error",out var refusal))
                Status="save refused: "+refusal.GetString();
        }
        catch (Exception e)
        {
            Status = "save failed: " + e.Message;
        }
        return null;
    }

    public bool RestoreCheckpoint(string checkpoint, double clock, out string error,
        DriverCommandAssetAvailability? restoredCommandAssets=null,
        NativeDriverAssignmentOwner? restoredDriverOwner=null)
        =>RestoreCheckpoint(checkpoint,clock,out error,restoredCommandAssets,restoredDriverOwner,null,null);

    public bool RestoreCheckpoint(string checkpoint, double clock, out string error,
        DriverCommandAssetAvailability? restoredCommandAssets,
        NativeDriverAssignmentOwner? restoredDriverOwner,
        SessionSnapshotDoc? restoredSignalQueryDoc83,
        TrainzLab.Assets.SceneAssets? restoredSignalQueryAssets83,
        TrainSim? restoredWorld83=null)
        =>RestoreCheckpointWithSceneryProof98(checkpoint,clock,out error,restoredCommandAssets,restoredDriverOwner,
            restoredSignalQueryDoc83,restoredSignalQueryAssets83,restoredWorld83,null);

    internal bool RestoreCheckpointWithSceneryProof98(string checkpoint,double clock,out string error,
        DriverCommandAssetAvailability? restoredCommandAssets,NativeDriverAssignmentOwner? restoredDriverOwner,
        SessionSnapshotDoc? restoredSignalQueryDoc83,TrainzLab.Assets.SceneAssets? restoredSignalQueryAssets83,
        TrainSim? restoredWorld83,ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend)
    {
        error="";
        if(IsInProcess83)
        {
            if(ActiveInProcessRestoreContext83 is not null||ActiveSignalQueryRestoreContext83 is not null)
            {error="A direct candidate restore is already active.";return false;}
            try
            {
                if((restoredSignalQueryDoc83 is null)!=(restoredSignalQueryAssets83 is null))
                    throw new InvalidDataException("Direct restore requires both the actual saved document and source assets.");
                if(restoredSignalQueryDoc83 is{}saved)
                {
                    if(saved.VmStatics!=checkpoint||saved.SimClock!=clock)
                        throw new InvalidDataException("Direct restore context differs from the actual checkpoint.");
                    if(restoredWorld83 is{}candidate&&restoredDriverOwner is not null&&!ReferenceEquals(candidate.NativeDrivers,restoredDriverOwner))
                        throw new InvalidDataException("Direct restore candidate differs from the actual driver owner.");
                    ActiveInProcessRestoreContext83=new(saved,restoredSignalQueryAssets83!,restoredWorld83)
                        {SceneryAppend98=sceneryAppend};
                    ActiveSignalQueryRestoreContext83=new(saved,restoredSignalQueryAssets83!);
                    NativeSignalQueryTransportValidation83.Validate(saved,restoredSignalQueryAssets83!);
                }
                bool restored=TryRestoreInProcessCheckpoint83(checkpoint,clock,out error,restoredDriverOwner);
                if(restored&&restoredCommandAssets is not null)BindDriverCommandAssetOwner(restoredCommandAssets);
                return restored;
            }
            catch(Exception failure){error=failure.Message;return false;}
            finally{ActiveInProcessRestoreContext83=null;ActiveSignalQueryRestoreContext83=null;}
        }
        if(PendingJunctionCommands!=0 || PendingDriverCommandAssetRequests!=0)
        {error="Pending junction write commands need application or named refusal before restore";return false;}
        if (!_available) { error="VM is unavailable"; return false; }
        if(_restoringPlayerDriverOwner78 is not null||ActiveSignalQueryRestoreContext83 is not null){error="A candidate restore is already active";return false;}
        try
        {
            if((restoredSignalQueryDoc83 is null)!=(restoredSignalQueryAssets83 is null))
                throw new InvalidDataException("Source query restore requires both candidate document and source assets.");
            if(restoredSignalQueryDoc83 is{}queryDoc)
            {
                if(queryDoc.VmStatics!=checkpoint||queryDoc.SimClock!=clock)
                    throw new InvalidDataException("Source query restore context differs from the actual checkpoint.");
                NativeSignalQueryTransportValidation83.Validate(queryDoc,restoredSignalQueryAssets83!);
                ActiveSignalQueryRestoreContext83=new(queryDoc,restoredSignalQueryAssets83!);
            }
            using var transport=GslCheckpointInput.Prepare(checkpoint,_checkpointInputDirectory);
            using var payload=JsonDocument.Parse(checkpoint);
            if(payload.RootElement.GetProperty("schema").GetString()!="gsl-vm-statics/v2")
                throw new InvalidDataException("A full v2 interpreter checkpoint is required");
            string assets=JsonSerializer.Serialize(DriverCommandAssetPayload(restoredCommandAssets??_driverCommandAssetOwner));
            // Source player validation is an engine callback during the VM's
            // precommit phase. Its receiver must be the detached, validated
            // saved-world candidate, never the still-live world's old driver.
            _restoringPlayerDriverOwner78=restoredDriverOwner;
            string reply=RequestSync($"{{\"id\":{NextId()},\"cmd\":\"restore\",\"junction_ack\":{_junctionCommandAcknowledged},\"driver_command_ack\":{_driverCommandAssetAcknowledged},\"driver_command_assets\":{assets},{transport.PropertyJson}}}","restore",60);
            using var doc=JsonDocument.Parse(reply);
            if(!doc.RootElement.GetProperty("ok").GetBoolean())
            { error=doc.RootElement.GetProperty("error").GetString()??"VM restore rejected"; return false; }
            ParseSessionBrowser83(doc.RootElement);ParseDriverTicker83(doc.RootElement);ParseMiscTools83(doc.RootElement);
            if(doc.RootElement.TryGetProperty("profileContext",out var context)&&context.GetString()=="legacy-route-export")
            {
                CurrentSession=null;
                ParseInit(reply);
            }
            else if(context.ValueKind==JsonValueKind.String&&context.GetString()=="selected-source-reuse")
            {
                CurrentSession=JsonSerializer.Deserialize<GslProfileResult>(doc.RootElement.GetProperty("profile").GetRawText(),
                    new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Selected source checkpoint omitted its profile identity.");
                if(!CurrentSession.Bound||CurrentSession.SourceSha256.Length!=64||CurrentSession.DataSha256.Length!=64)
                    throw new InvalidDataException("Selected source checkpoint returned an inconsistent profile identity.");
                ParseInit(reply);
            }
            while(_inbox.TryDequeue(out _)) { }
            // Commands from the replaced interpreter timeline must not be
            // replayed onto the restored engine before its first new frame.
            // That frame republishes the checkpoint's current script controls.
            _controls=Array.Empty<GslTrainControl>();
            if(restoredCommandAssets is not null)BindDriverCommandAssetOwner(restoredCommandAssets);
            LastAcknowledgedVmClock=payload.RootElement.GetProperty("clock").GetDouble();
            _frameInFlight=false; _lastFrameSeconds=clock; _lastAuthoritativeFrameSeconds=clock; _stalls=0;
            ResetSignalMotionFrames50("interpreter checkpoint restored");
            return true;
        }
        catch(Exception e) { error=e.Message; return false; }
        finally{_restoringPlayerDriverOwner78=null;ActiveSignalQueryRestoreContext83=null;}
    }

    public void Log(string logPath, string text)
    {
        try
        {
            string? dir = Path.GetDirectoryName(logPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            File.AppendAllText(logPath, text + Environment.NewLine);
        }
        catch { /* logging must never fail the app */ }
    }

    public IReadOnlyList<string> DrainStderr()
    {
        lock (_lock)
        {
            var copy = new List<string>(_stderrLog);
            _stderrLog.Clear();
            return copy;
        }
    }

    public void Dispose()
    {
        // Leave the compiled-path counters on disk even for a refused/partial run.
        lock(_lock)
            compiledSignalRuntime83?.RecordSidecarStderr83(_stderrLog);
        compiledSignalRuntime83?.RecordFinalStates83(_states);
        compiledSignalRuntime83?.WriteSummary();
        ResetSignalMotionFrames50("host disposed");
        signalQueryGraphTransport83.Reset();
        _available = false;
        DisposeCompiledTriggers(); // The host owns this runtime on every unload/retirement path.
        try
        {
            if (_proc is { HasExited: false })
            {
                try
                {
                    _outbox.TryAdd($"{{\"id\":{NextId()},\"cmd\":\"shutdown\"}}");
                    _outbox.CompleteAdding();
                }
                catch { }
                if (!_proc.WaitForExit(800))
                {
                    try
                    {
                        _proc.Kill(entireProcessTree: true);
                    }
                    catch { }
                }
            }
        }
        catch { }
        if(!_outbox.IsAddingCompleted)_outbox.CompleteAdding();
        _proc?.Dispose();
        _proc = null;
        _stdin = null;
        _writer?.Join(100);
        ipcCost83?.Flush();
        directAchievements83?.Store.Flush();
    }
    // Explicit user-only overload. The original six-argument stock/bootstrap API
    // remains unchanged, including its source hash checks and progress isolation.
    public static GslHost StartInProcess83(string mapDir,string bridgeDir,float frameRate,string logPath,string? achievementStore83,SourceDriverUiContext83? driverUi83,UserTrackRegistrationInput53 current)
    {
        if(LegacyUpgradeBootstrap83.Current is not null)throw new InvalidOperationException("Current user crossing graph cannot be mixed with historical route bootstrap authority.");
        current.RequireForCrossings53(mapDir);
        var host=StartInProcess83(mapDir,bridgeDir,frameRate,logPath,achievementStore83,driverUi83);
        try
        {
            // The existing bootstrap creates declarative registrations and a
            // deferred achievements owner only. Refuse if any gameplay/crossing
            // owner was unexpectedly constructed before current-graph injection.
            if(host.inProcessCrossings83 is not null||host.compiledSessionsInit83||host.CurrentSession is{Bound:true})throw new InvalidOperationException("Current registration graph must be installed before any crossing/session owner construction.");
            var original=host.inProcessRegistry83??throw new InvalidOperationException("No original declarative registry provenance.");
            var effective=InProcessRouteRegistry83.Load(mapDir,current);
            if(original.SourceHashes.Count!=effective.SourceHashes.Count||original.SourceHashes.Any(p=>!effective.SourceHashes.TryGetValue(p.Key,out var hash)||hash!=p.Value))throw new InvalidDataException("Current graph injection changed original registration provenance.");
            var names=NativeMapNameSource.Load(current.Assets93);if(current.Assets93.NativeRemainingPlan93 is null&&current.NativeCompletion93 is{}native93)names=names.WithNativeCompletion93(native93.Junctions);string? SourceName53(string key)=>names.TryActor(key,out var record)?record.AuthoredName:null;
            host.inProcessRegistry83=effective;host.ParseInit(effective.ToInitJson(SourceName53));
            if(host.inProcessCrossings83 is not null)throw new InvalidOperationException("Crossing owner was constructed reentrantly during current declarative registry injection.");
            return host;
        }
        catch{host.Dispose();throw;}
    }

}

/// <summary>
/// <see cref="IGslStateSource"/> over the native <see cref="TrainSim"/>: the
/// per-frame occupancy the signals ask about (vehicle edge/t, travel
/// direction, speed) plus the live junction switch directions. Used by the
/// viewer and by the headless `--vm-tests` driver.
/// </summary>
public sealed class SimGslState : IGslStateSource, IGslDriverCommandAssetSource
{
    public DriverCommandAssetAvailability? GslDriverCommandAssets => Sim?.DriverCommandAssets;
    public TrainSim? Sim { get; set; }
    public TrackNetwork? Network => Sim?.Network;
    public float SpeedSign { get; set; } = 1f;
    /// <summary>Report 72 A01: per-consist horn sound ids, indexed like
    /// <see cref="Sim.Trains"/> (null = wagon-only rake).</summary>
    public IReadOnlyList<string?> TrainHorns { get; set; } =
        Array.Empty<string?>();

    private string? HornFor(int consistIndex) =>
        consistIndex >= 0 && consistIndex < TrainHorns.Count
            ? TrainHorns[consistIndex] : null;

    public IReadOnlyList<GslTrainFeed> GslTrains
    {
        get
        {
            if (Sim is null)
                return Array.Empty<GslTrainFeed>();
            var trains = new List<GslTrainFeed>(Sim.Trains.Count);
            for (int t = 0; t < Sim.Trains.Count; t++)
            {
                Train train = Sim.Trains[t];
                if (train.Consumed)
                {
                    trains.Add(new GslTrainFeed(t, train.Name, 0f,
                        Array.Empty<GslVehicleFeed>(),
                        HornFor(train.ConsistIndex),NativeIdentity:train.NativeIdentity==0?null:train.NativeIdentity,NativeLive:false));
                    continue;
                }
                var vehicles = new List<GslVehicleFeed>(train.Vehicles.Count);
                for (int v = 0; v < train.Vehicles.Count; v++)
                {
                    TrainVehicle vehicle = train.Vehicles[v];
                    int edge = vehicle.Pose.Edge;
                    if (edge >= Sim.Network.EdgeCount)
                        continue;
                    bool railAvailable = !Sim.TryGetNativeOffTrack(vehicle,out _);
                    if(!railAvailable&&!Sim.NativeDetachedRestoreAdmitted(vehicle))
                        throw new InvalidDataException("Application observation has no admitted detached actor owner.");
                    float length = railAvailable ? Sim.Network.Edge(edge).Length : 0;
                    float s = railAvailable ? Math.Clamp(vehicle.Pose.S, 0f, length) : 0;
                    var permission = Sim.VehiclePermission(vehicle);
                    vehicles.Add(new GslVehicleFeed(v, railAvailable ? edge : -1,
                        length > 1e-3f ? s / length : 0f,
                        railAvailable ? (sbyte)(vehicle.Pose.Dir *
                                (train.Direction >= 0 ? 1 : -1)) : (sbyte)0,
                        vehicle.Length,vehicle.SourceKey,vehicle.Name,vehicle.Spec?.Traincar,
                        vehicle.Dynamics?.Air?.PipeIntegrity??1,
                        vehicle.Dynamics?.CouplerCapabilities??3,
                        permission.Active,permission.Authorised,vehicle.BodyInputs.CabinSwayAmount,
   vehicle.ModeGate.Value!=0,vehicle.Highbeam,vehicle.DitchFlashing,vehicle.HeadlightPower,
                        vehicle.Spec?.OriginalDccDisabledByte is not null?vehicle.Spec.Powered:null,
                        vehicle.Spec?.OriginalRealEngineByte,railAvailable));
                }
                trains.Add(new GslTrainFeed(t, train.Name,
                    train.Speed * SpeedSign, vehicles,
                    HornFor(train.ConsistIndex),train.Driver,train.Highbeam,train.DitchFlashing,train.Headlight,
                    train.NativeManager?.State.Limit,train.NativeManager?.State.Advisory,
                    train.NativeIdentity==0?null:train.NativeIdentity,
                    NativeSignalMotionCoverage50.Enabled?Sim.SignalMotionNativeLive50(train,train.Vehicles):null));
            }
            // The native deferred-split flush promotes clones into the same
            // live manager order without creating an application Train. Their
            // own identities and members must reach the VM on the next feed;
            // Source is provenance and is never their current control owner.
            foreach (var clone in Sim.ActiveCloneManagers.Where(Sim.IsSplitCloneActive))
            {
                if (clone.ManagerIdentity == 0 || !float.IsFinite(clone.State.SignedSpeed))
                    throw new InvalidDataException("Live clone has no valid native manager observation.");
                var vehicles = new List<GslVehicleFeed>(clone.Members.Count);
                for (int v = 0; v < clone.Members.Count; v++)
                {
                    var vehicle = clone.Members[v];
                    int edge = vehicle.Pose.Edge;
                    var geometry = vehicle.SourceGeometry ?? throw new InvalidDataException("Live clone member has no source geometry.");
                    bool railAvailable = !Sim.TryGetNativeOffTrack(vehicle,out _) && geometry.Coordinate.Edge >= 0 &&
                        edge >= 0 && edge < Sim.Network.EdgeCount;
                    float length = railAvailable ? Sim.Network.Edge(edge).Length : 0;
                    var route = Sim.AuthoredGeometry?.Route.Route ?? throw new InvalidDataException("Live clone has no source route.");
                    var physical = Sim.PhysicalMembership ?? throw new InvalidDataException("Live clone has no physical orientation owner.");
                    // Convert this member's actual physical front axis to the
                    // drawn rail axis. This read-only sampling does not acquire
                    // the geometry's lazy point cache or borrow Source.Direction.
                    int travel = 0;
                    if(railAvailable)
                    {
                        var front = route.SamplePoint(NativeTrackTraversal.Advance(route, geometry.Coordinate, geometry.Offsets.FrontCoupler).Coordinate).Coordinates;
                        var rear = route.SamplePoint(NativeTrackTraversal.Advance(route, geometry.Coordinate, -geometry.Offsets.RearCoupler).Coordinate).Coordinates;
                        var axis = NativeVehicleRenderPlacement.ToRender(NativePortDirection.Difference(front, rear));
                        float alignment = Vector3.Dot(axis, Sim.Network.DirectionAt(vehicle.Pose));
                        if (!float.IsFinite(alignment) || alignment == 0)
                            throw new InvalidDataException("Live clone member has no directed rail observation.");
                        travel = (alignment > 0 ? 1 : -1) * (physical.ControlOrientation(vehicle) == 0 ? 1 : -1) *
                            (clone.State.SignedSpeed >= 0 ? 1 : -1);
                    }
                    var permission = Sim.VehiclePermission(vehicle);
                    vehicles.Add(new GslVehicleFeed(v, railAvailable ? edge : -1,
                        length > 1e-3f ? Math.Clamp(vehicle.Pose.S, 0f, length) / length : 0f,
                        (sbyte)travel, vehicle.Length, vehicle.SourceKey, vehicle.Name, vehicle.Spec?.Traincar,
                        vehicle.Dynamics?.Air?.PipeIntegrity ?? 1, vehicle.Dynamics?.CouplerCapabilities ?? 3,
                        permission.Active, permission.Authorised, vehicle.BodyInputs.CabinSwayAmount,
                        vehicle.ModeGate.Value != 0, vehicle.Highbeam, vehicle.DitchFlashing, vehicle.HeadlightPower,
                        vehicle.Spec?.OriginalDccDisabledByte is not null ? vehicle.Spec.Powered : null,
                        vehicle.Spec?.OriginalRealEngineByte,railAvailable));
                }
                var locomotive = clone.Members.FirstOrDefault(c => c.Spec?.Powered == true);
                var driver = Sim.NativeDrivers.Drivers.FirstOrDefault(d => d.VehicleKey is {} key &&
                    clone.Members.Any(c => c.SourceKey == key && c.Spec?.Powered == true));
                // Id is only the current wire slot after the application slots;
                // nativeIdentity supplies the persistent canonical VM identity.
                trains.Add(new GslTrainFeed(trains.Count, clone.Name,
                    MathF.Abs(clone.State.SignedSpeed) * SpeedSign, vehicles,
                    locomotive is null ? null : HornFor(locomotive.SourceConsistIndex), driver,
                    clone.State.Highbeam != 0, clone.State.DitchFlag != 0, clone.State.MemberFlag != 0,
                    clone.State.Limit, clone.State.Advisory, clone.ManagerIdentity,
                    NativeSignalMotionCoverage50.Enabled?Sim.SignalMotionNativeLive50(clone,clone.Members):null));
            }
            return trains;
        }
    }

    public IReadOnlyList<GslJunctionFeed> GslJunctions
    {
        get
        {
            if (Sim is null)
                return Array.Empty<GslJunctionFeed>();
            TrackNetwork network = Sim.Network;
            ReadOnlySpan<uint> junctions = network.Track.Junctions;
            var list = new List<GslJunctionFeed>(junctions.Length);
            if (network.JunctionController is { } owner)
            {
                // Script levers read one global point byte, never a fitted approach rank.
                foreach (int node in owner.MappedVertices)
                    if (owner.TryGetPointControl(node, out var point, out _))
                        list.Add(new GslJunctionFeed(node, owner.Branch(point.Knot)));
                return list;
            }
            foreach (uint node in junctions)
            {
                ReadOnlySpan<int> incident = network.IncidentEdges((int)node);
                if (incident.Length == 0)
                    continue;
                list.Add(new GslJunctionFeed((int)node,
                    network.GetSwitchDirection((int)node, incident[0])));
            }
            return list;
        }
    }
}
