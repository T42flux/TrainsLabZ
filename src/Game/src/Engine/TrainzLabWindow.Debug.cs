#if TRAINZLAB_ANDROID
using HostGl = TrainzLab.Engine.Android.GlesGateway;
#else
using HostGl = OpenTK.Graphics.OpenGL4.GL;
#endif
using System.Diagnostics;
using System.Text.Json;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private DebugOverlay? _debug;
    private string _debugRoute="";
    private readonly List<string> _debugImport=new();
    private readonly HashSet<string> _debugOnce=new();
    private double _debugPollNext;
    private string? _debugCapture;
    private ulong _debugTotalFrames;
    private double _physicsDiagNext;
    private bool DebugTyping => _debug is { Visible:true, Searching:true };

    private void InitDebug()
    {
        if (_scene is not null) DebugLog.Map=_scene.Assets.MapId;
        _debug=new DebugOverlay { Visible=Environment.GetEnvironmentVariable("TRAINZLAB_DEBUG_OPEN")=="1" };
        if(int.TryParse(Environment.GetEnvironmentVariable("TRAINZLAB_DEBUG_TAB"),out int tab)) _debug.Tab=Math.Clamp(tab,0,5);
        Console.WriteLine("debug-window: Shift+C opens; F1-F6 tabs, F7 severity, F8 freeze log, F9 export, F10 route filter, Ctrl+F search");
        RefreshDebugRoute();
    }
    private void RefreshDebugRoute()
    {
        if(_scene is null) return;
        DebugLog.Map=_scene.Assets.MapId;
        if(_debugRoute==DebugLog.Map) return;
        _debugRoute=DebugLog.Map;_debugImport.Clear();
        var stats=_scene.SplineStats;
        foreach(string warning in stats.RailCoverageWarnings) DebugLog.Add(DebugSeverity.Warning,"rail-coverage",warning);
        string path=Path.Combine(_options.AssetsDir,"maps",_debugRoute,"import_coverage.json");
        if(!File.Exists(path)) { _debugImport.Add("No saved import audit for this route.");return; }
        _debugImport.Add($"Saved import audit snapshot ({File.GetLastWriteTime(path):yyyy-MM-dd HH:mm:ss}); not a fresh runtime test:");
        try
        {
            using var doc=JsonDocument.Parse(File.ReadAllText(path));
            foreach(var field in doc.RootElement.EnumerateObject())
            {
                if(field.Value.ValueKind==JsonValueKind.Array)
                {
                    _debugImport.Add($"{field.Name}: {field.Value.GetArrayLength()} records");
                    if(field.Name.Contains("unsupported",StringComparison.OrdinalIgnoreCase) || field.Name.Contains("missing",StringComparison.OrdinalIgnoreCase))
                        foreach(var row in field.Value.EnumerateArray()) _debugImport.Add(row.GetRawText());
                }
                else if(field.Name!="maps") _debugImport.Add($"{field.Name}: {field.Value.GetRawText()}");
            }
        }
        catch(Exception e) { DebugLog.Add(DebugSeverity.Error,"import-audit",e.Message); }
    }

    private void DebugInput()
    {
        if(SettingsEditorOwnsInput||SourceHelpOwnsInput78)return;
        if(_debug is null) return;
        bool shift=KeyboardState.IsKeyDown(Keys.LeftShift)||KeyboardState.IsKeyDown(Keys.RightShift);
        bool ctrl=KeyboardState.IsKeyDown(Keys.LeftControl)||KeyboardState.IsKeyDown(Keys.RightControl);
        if(shift && KeyboardState.IsKeyPressed(Keys.C))
        { _debug.Toggle();if(_debug.Visible) CursorState=CursorState.Normal; }
        if(KeyboardState.IsKeyPressed(Keys.F9)) ExportDebug();
        if(!_debug.Visible) return;
        if(ctrl && KeyboardState.IsKeyPressed(Keys.F)) { _debug.Searching=true;_debug.Scroll=0; }
        if(KeyboardState.IsKeyPressed(Keys.Escape)||KeyboardState.IsKeyPressed(Keys.Enter)) _debug.Searching=false;
        if(_debug.Searching && KeyboardState.IsKeyPressed(Keys.Backspace) && _debug.Search.Length>0)
        { _debug.Search=ctrl?"":_debug.Search[..^1];_debug.Scroll=0; }
        for(int i=0;i<6;i++) if(KeyboardState.IsKeyPressed((Keys)((int)Keys.F1+i))) { _debug.Tab=i;_debug.Scroll=0; }
        if(KeyboardState.IsKeyPressed(Keys.F7)) { _debug.MinimumSeverity=(_debug.MinimumSeverity+1)%3;_debug.Scroll=0; }
        if(KeyboardState.IsKeyPressed(Keys.F8)) _debug.Paused=!_debug.Paused;
        if(KeyboardState.IsKeyPressed(Keys.F10)) { _debug.CurrentMapOnly=!_debug.CurrentMapOnly;_debug.Scroll=0; }
        if(KeyboardState.IsKeyPressed(Keys.PageUp)) _debug.Scroll=Math.Max(0,_debug.Scroll+(_debug.Tab==1?15:-15));
        if(KeyboardState.IsKeyPressed(Keys.PageDown)) _debug.Scroll=Math.Max(0,_debug.Scroll+(_debug.Tab==1?-15:15));
        if(KeyboardState.IsKeyPressed(Keys.Home)) _debug.Scroll=_debug.Tab==1?int.MaxValue:0;
        if(KeyboardState.IsKeyPressed(Keys.End)) _debug.Scroll=_debug.Tab==1?0:int.MaxValue;
        if(MouseState.ScrollDelta.Y!=0) _debug.Scroll=Math.Max(0,_debug.Scroll+(int)(MouseState.ScrollDelta.Y*3)*(_debug.Tab==1?1:-1));
        // Mouse tabs mirror the keyboard controls; clicking the panel never grabs the camera.
        if(MouseState.IsButtonPressed(MouseButton.Left) && MousePosition.Y>=88 && MousePosition.Y<114)
        {
            float w=MathF.Min(ClientSize.X-40,1540)-32;
            int tab=(int)((MousePosition.X-36)/(w/6));
            if(tab>=0 && tab<6) { _debug.Tab=tab;_debug.Scroll=0; }
        }
    }
    protected override void OnTextInput(TextInputEventArgs args)
    {
        base.OnTextInput(args);
#if TRAINZLAB_SURVEYOR_90S1
        if(HandleSurveyorText90(args.AsString))return;
#endif
        if(HandleSourceHelpText78(args.AsString))return;
        if (HandleImportedContentText98(args.AsString)) return;
        if(HandleGlobalConsistText89(args.AsString))return;
        if(HandleUserConsistText89(args.AsString))return;
        if(HandleSettingsEditorText(args.AsString))return;
        if(HandleQuickDriveDateText98(args.AsString))return;
        if(_driverFindOpen)AppendFindText(args.AsString);
        if (_driverSaveNameOpen && args.Unicode >= 32)
            AppendDriverSaveName(args.AsString);
        if(DebugTyping && args.Unicode>=32 && _debug!.Search.Length<160)
        { _debug.Search+=args.AsString;_debug.Scroll=0; }
    }
    private void PollDebugRuntime()
    {
        if(_clock<_debugPollNext) return;
        _debugPollNext=_clock+.5;
        var glError=HostGl.GetError();
        if(glError!=OpenTK.Graphics.OpenGL4.ErrorCode.NoError && _debugOnce.Add(DebugLog.Map+"/GL/"+glError))
            DebugLog.Add(DebugSeverity.Error,"OpenGL",glError.ToString());
        PollPhysicsDiagnostics();
    }

    /// <summary>D01: rate-limited physics/audio summary into the persistent log
    /// (never per-frame). The interactive panel is <see cref="PhysicsDiagLines"/>.</summary>
    private void PollPhysicsDiagnostics()
    {
        if(_sim is null || _clock<_physicsDiagNext) return;
        _physicsDiagNext=_clock+5;
        Train? active=ActiveDiagnosticTrain();
        if(active is null) return;
        DebugLog.Add(DebugSeverity.Info,"physics-diag",
            active.PhysicsReadback()+"; owner "+active.ControlOwner+
            "; source "+TrainPhysicsCatalog.SourceDescription+
            "; audio "+AudioVoiceSummary());
    }

    private Train? ActiveDiagnosticTrain()
    {
        if(_sim is null||_sim.Trains.Count==0) return null;
        if(_consistIndex>=0&&_consistIndex<_sim.Trains.Count)
            return _sim.Trains[_consistIndex];
        return _sim.Trains[0];
    }

    private string AudioVoiceSummary()
    {
        if(_audio is null) return "off";
        return $"{(_audio.Enabled?"on":"silent")} D{_audio.CountVoices(AudioEngine.VoiceClass.Driving)} " +
               $"E{_audio.CountVoices(AudioEngine.VoiceClass.Event)} " +
               $"M{_audio.CountVoices(AudioEngine.VoiceClass.Engine)} " +
               $"C{_audio.CountVoices(AudioEngine.VoiceClass.Critical)}/16 " +
               $"playing {_audio.Played} failed {_audio.PlayFailed}";
    }

    /// <summary>D01 physics/audio readback with units, shown in Shift+C tab 0.</summary>
    private List<string> PhysicsDiagLines()
    {
        var lines=new List<string>();
        if(_sim is null)
        {
            lines.Add("Physics: sim off (viewer). "+TrainPhysicsCatalog.SourceDescription);
            return lines;
        }
        Train? active=ActiveDiagnosticTrain();
        int shown=0;
        foreach(Train train in _sim.Trains)
        {
            bool full=ReferenceEquals(train,active);
            if(!full&&shown>=4) continue;
            TrainPhysicsState p=train.Physics;
            VehiclePhysicsSpec? spec=train.Vehicles.Count>0?train.Vehicles[0].Spec:null;
            string owner=ReferenceEquals(train,active)?train.ControlOwner.ToString()+" ("+train.ControlOwnerReason+")":train.ControlOwner.ToString();
            lines.Add($"{train.Name} | {train.Vehicles.Count} vehicles | owner {owner} | {(train.Consumed?"consumed":"live")}");
            lines.Add($"  mass {p.MassKg:N0} kg | demand {p.TargetSpeed:F2} m/s | traction {p.LastTractionN/1000:F1} kN (limit {p.TractiveLimitN/1000:F1} kN) | speed {train.Speed:F2} m/s ({train.SpeedKmh:F1} km/h)");
            lines.Add($"  brake {p.TrainBrake} pipe {p.Pipe:F3} | brake force applied {p.LastBrakeN/1000:F1} kN (full {p.BrakeForceFullN/1000:F1} kN) | independent {p.IndependentBrake:F2} handbrake {p.Handbrake} | dynamic mode {p.DynamicBrakeMode} {p.DynamicBrakeLevel:F2}");
            lines.Add($"  gradient {p.LastGradientPermille:+0.00;-0.00} permille | grade force {p.LastGradeN/1000:F1} kN | resistance {p.LastResistanceN/1000:F1} kN | rolling {p.LastAccel:F3} m/s2 | coupler {p.Vehicles.FirstOrDefault()?.CouplerStressN/1000:F1} kN");
            lines.Add($"  timestep {p.LastIntegratorDt*1000:F2} ms x{p.SubSteps} substeps | maxspeed limit {p.MaxSpeedMps:F2} m/s | powered {p.PoweredCount}");
            lines.Add($"  source {(spec?.Source??"unknown")} | traincar {spec?.Traincar??"?"} | engine {spec?.EngineKuid??"?"} | {TrainPhysicsCatalog.SourceDescription}");
            if(full&&_trainAudio is not null)
            {
                TrainAudioSystem.VoiceTrace? trace=_trainAudio.Trace(_sim.Trains.IndexOf(train));
                string clips=trace is { } v
                    ? $"step {v.Step} live {v.LiveClip??"(none)"} {v.LiveGain:F2}"+(v.FadeClip is null?"":$" fade {v.FadeClip} {v.FadeGain:F2}")+
                      $" | roll {v.Rolling} {v.RollingGain:F2} | brake-loop {v.BrakeLoop} | slip {v.Slip}"
                    : "(no trace)";
                lines.Add($"  sound: {clips} | voices {AudioVoiceSummary()}");
            }
            shown++;
        }
        return lines;
    }
    private List<string> DebugLines(int tab)
    {
        var lines=new List<string>();
        if(_scene is null || _camera is null || _renderer is null)
        {
            // LOADING-MSG-1: the loading surface is the original plate; its real
            // stage/snapshot/upload counters are diagnostics and live here (Shift+C)
            // and in DebugLog, never in the player band.
            if(_shellState==ShellStateKind.Loading && _shellLoad is {} loading)
            {
                lines.Add($"Loading {loading.MapId} | {loading.Session?.Name ?? "(session)"} " +
                    $"({loading.Session?.SourceIdentity ?? "?"})");
                lines.Add($"stage: {loading.Stage}; snapshots {loading.SnapshotCount}; " +
                    $"uploads {loading.Uploads.Completed}/{loading.Uploads.Total}; " +
                    $"elapsed {_shellWall.Elapsed.TotalMilliseconds-loading.StartMs:F0} ms");
                lines.Add($"cancelled {loading.Cancel.IsCancellationRequested}; " +
                    $"error {loading.Error ?? "none"}; return-to-menu {loading.ReturnToMenu}");
                lines.Add("Player band: \"Loading Driver...\" (original convention; no " +
                    "percentage producer exists on this path).");
            }
            return lines;
        }
        var a=_scene.Assets;var s=_scene.SplineStats;
        switch(tab)
        {
            case 0:
                lines.Add($"Route: {a.MapName} ({a.MapId})   PID {Environment.ProcessId}   {( _sim is null?"VIEWER":"DRIVING")}");
                lines.Add($"Frame {_debugTotalFrames}, {_fps:F1} fps, draw calls {_renderer.DrawCalls:N0}, {(_renderer.VisibilityCountsExact?"":"CPU-known ")}triangles {_renderer.TrianglesDrawn:N0}, instances {_renderer.InstancesDrawn:N0}"+
                    (_renderer.VisibilityCountsExact?"":"; GPU visibility totals unknown (no readback)"));
                lines.Add(_performanceSummary);
                // D01: actionable per-train physics + audio readback (units).
                lines.AddRange(PhysicsDiagLines());
                lines.Add($"Camera {_camera.Position.X:F2}, {_camera.Position.Y:F2}, {_camera.Position.Z:F2}  yaw {_camera.Yaw:F4} pitch {_camera.Pitch:F4} FOV {_camera.FovDegrees:F1} near {_camera.Near:F3}");
                lines.Add($"VM: {_gslHost?.Status??"off"}; frames {_gslHost?.FramesSent??0}, replies {_gslHost?.Replies??0}, stalls {_gslHost?.Stalls??0}, script errors {_gslHost?.VmErrors.Count??0}");
                lines.Add($"Environment: {EnvironmentHudLine()} | night factor {_environmentState.NightFactor:F2}");
                lines.Add($"Environment source: {_environment.Source}; authored rate index {(_environment.AuthoredRateIndex?.ToString("0")??"none")}; night meshes {_scene.NightSceneryPlacementCount} placements / {_scene.NightSceneryBatches.Count} batches; drawn {_renderer.NightVisible} ({_renderer.NightInstancesDrawn} instances)");
                lines.Add($"Audio: {_audio?.Status??"off"}; failures {_audio?.PlayFailed??0}, missing/stub requests {_audio?.StubsLogged??0}");
                lines.Add($"Rail surface coverage: {s.RailCoverageEdges:N0} edges; maximum uncovered {s.RailCoverageMaxGap:F4} m; {s.RailCoverageWarnings.Count} warnings");
                lines.Add("Coverage checks surface intervals; it does not prove every curve matches the original game.");
                lines.Add($"Native Rails guides: {a.RailGuideSpanStarts.Count}; road-bridge parts {s.RoadBridgeModules}; other spline parts {s.OtherPieces}");
                lines.Add($"Crossings {_scene.CrossingVisuals.Count}, turntables {_scene.Turntables.Tables.Count}, consists {a.Consists.Count}, catalog meshes {a.Meshes.Count}");
                lines.Add($"Active consist: {CurrentConsist}{SimHud()}{TurntableHud()}");
                lines.Add("Recent warnings / errors (full history and filters in F2):");
                foreach(var entry in DebugLog.Snapshot().Where(e=>e.Severity!=DebugSeverity.Info && (e.Map==a.MapId||e.Map=="startup")).TakeLast(15))
                    lines.Add($"{entry.Time:HH:mm:ss} {entry.Severity} [{entry.Source}] {entry.Message}");
                break;
            case 1:
                lines.Add("Both console streams, loaders, rendering, scripts, audio and persistence. Timestamp + route + severity + source.");
                lines.Add($"Full log: {DebugLog.FilePath??"UNAVAILABLE"}");
                break;
            case 2:
                lines.Add($"{a.MapName} | {a.MapId} | assets {a.AssetsDir}");
                lines.Add($"Identity: {(a.NativeSplineIdentities?"native record-prefix":"legacy")}; authored track {a.Track.VertexCount:N0} vertices / {a.Track.EdgeCount:N0} edges");
                lines.Add($"Water: {a.Water?.Cells.Length ?? 0:N0} source cells; {_scene.WaterMeshes.Count} board/height batches; native animation parity unproved");
                foreach(var group in a.LinkHandles.GroupBy(h=>(h.Class,h.Kind))) lines.Add($"Source {group.Key.Class}/{group.Key.Kind}: {group.Count()} links");
                lines.Add($"Scenery {_scene.SceneryPlacementCount}, consists {a.Consists.Count}, parts {_scene.ConsistPartCount}, materials {a.Materials.Count}, textures {a.Textures.Count}");
                foreach(var consist in a.Consists) lines.Add($"Consist {consist.Name}: {consist.Vehicles.Count} vehicles");
                lines.AddRange(_debugImport);
                break;
            case 3:
                lines.Add($"VM enabled {_options.Vm}; available {_gslHost?.Available??false}; status {_gslHost?.Status??"not running"}");
                if(_gslHost is not null)
                {
                    lines.Add($"Feed {_options.VmFrameRate} Hz, frames {_gslHost.FramesSent}, replies {_gslHost.Replies}, stalls {_gslHost.Stalls}");
                    lines.Add($"Signals {_gslHost.Signals.Count}, aspects {_gslHost.States.Count}, lamp draws {_lampDraws.Count}, objects {_gslHost.RouteObjects.Count}");
                    lines.Add($"Levers {_gslHost.Levers.Count}, crossings {_gslHost.Crossings.Count}, train commands {_gslHost.Controls.Count}");
                    foreach(var error in _gslHost.VmErrors) lines.Add($"ERROR {error.Obj}/{error.Entry}: {error.Error}");
                    lines.Add(_gslHost.DescribeObjects());
                }
                lines.Add(SimHud());
                if(_sim is not null) foreach(var train in _sim.Trains)
                    lines.Add($"{train.Name}: {train.SpeedKmh:F2} km/h, distance {train.Distance:F2} m, vehicles {train.Vehicles.Count}, gate {(train.NextEdgeHeld(_sim)?"HOLD":"clear")}");
                foreach(var table in _scene.Turntables.Tables)
                {
                    lines.Add($"Turntable {table.Record.Pivot}: yaw {table.YawDeg:F3}, target {table.Record.SavedYawDeg+table.TargetDeltaDeg:F3}, velocity {table.SignedVelocityDegPerSec:F3} deg/s, moving {table.Moving}, locked {table.Locked}");
                    lines.Add($"  Last command: {table.LastReason}");
                }
                lines.Add("Turntable controls: U selects; [ or comma anticlockwise; ] or period clockwise; K locks/unlocks");
                foreach(var crossing in _scene.CrossingVisuals) lines.Add($"Crossing {crossing.Kuid} {crossing.Position}: closed {crossing.Closed}, phase {crossing.Phase:F2}/{crossing.FrameCount}, updates {crossing.Updates}");
                break;
            case 4:
                lines.Add($"Rail coverage {s.RailCoverageEdges:N0} edges, max uncovered {s.RailCoverageMaxGap:F4} m, warnings {s.RailCoverageWarnings.Count}");
                lines.Add($"Track {s.TrackPieces:N0} ({s.BentTrackPieces:N0} bent), road {s.RoadPieces:N0} ({s.RoadConformedPieces:N0} conformed), other {s.OtherPieces:N0}");
                lines.Add($"Bridge spans {s.BridgeSpans}, modules {s.BridgeModules}, road bridge modules {s.RoadBridgeModules}, portal triangles {s.PortalTriangles}");
                lines.Add($"Corridor kept {s.CorridorLegit}, clipped {s.CorridorClipped}, dropped {s.CorridorDropped}, axis fixes {s.AxisFixes}");
                lines.AddRange(s.RailCoverageWarnings);lines.AddRange(s.Notes);lines.AddRange(s.SpanLog);
                foreach(var row in s.CorridorRows.Where(r=>r.Verdict=="defect")) lines.Add($"WARN corridor: {row.Kuid} {row.Mesh} {row.Note}");
                break;
            case 5:
                lines.Add($"Audio enabled {_audio?.Enabled??false}, status {_audio?.Status??"not running"}");
                lines.Add($"Sounds loaded {_audio?.SoundsLoaded??0}/{_audio?.ManifestSounds??0}, played {_audio?.Played??0}, failed {_audio?.PlayFailed??0}, stubs {_audio?.StubsLogged??0}");
                lines.Add($"Crossing loops {_crossingLoops.Count}, bell requests {_crossingBells.Count}");
                lines.Add($"Working set {Environment.WorkingSet/1048576:N0} MB; managed {GC.GetTotalMemory(false)/1048576:N0} MB; uptime {_clock:F1} s");
                lines.Add($"OS {Environment.OSVersion}; .NET {Environment.Version}; PID {Environment.ProcessId}");
                lines.Add($"GL {HostGl.GetString(OpenTK.Graphics.OpenGL4.StringName.Version)}; {HostGl.GetString(OpenTK.Graphics.OpenGL4.StringName.Renderer)}");
                lines.Add($"Client {ClientSize.X}x{ClientSize.Y}; wireframe {_wireframe}; texture debug {_debugFlat}");
                lines.Add($"VM statics: {_vmStaticsPath??"not configured"}");lines.Add($"Turntable state: {_turntableStateFile??"not configured"}");
                lines.Add($"Persistent complete log: {DebugLog.FilePath??"UNAVAILABLE"}");
                lines.Add("F9 exports all six panels and the retained structured log to ja-lab/out/debug.");
                lines.Add("Log freeze affects browsing only; the game and disk logging continue.");
                break;
        }
        return lines;
    }
    private void ExportDebug()
    {
        try
        {
            string directory=Path.Combine(Program.ResolveJaLabDir(_options.AssetsDir),"out","debug");Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,$"snapshot-{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}.json");
            File.WriteAllText(path,JsonSerializer.Serialize(new { version="v35",route=DebugLog.Map,time=DateTime.Now,counts=DebugLog.Counts(),ui=new { visible=_debug?.Visible, tab=_debug?.Tab, severity=_debug?.MinimumSeverity, paused=_debug?.Paused, search=_debug?.Search, currentMapOnly=_debug?.CurrentMapOnly, scroll=_debug?.Scroll },panels=Enumerable.Range(0,6).Select(DebugLines).ToArray(),entries=DebugLog.Snapshot(),fullLog=DebugLog.FilePath },new JsonSerializerOptions { WriteIndented=true }));
            _debugCapture=Path.ChangeExtension(path,".png");
            Console.WriteLine("debug-export: "+path);
        }
        catch(Exception e) { DebugLog.Add(DebugSeverity.Error,"debug-export",e.ToString()); }
    }
}
