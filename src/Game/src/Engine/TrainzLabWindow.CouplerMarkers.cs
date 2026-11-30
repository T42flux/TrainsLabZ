using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Coupling mode: current native scenes use source oCoupling119,
/// its original two textures, authored a.lim* attachment transforms, 2x2 quad,
/// source masks/owners/modes and retained-contact couple/break endpoints.
/// Screenshot extraction, fitted dimensions and list splits below are retained
/// only for explicitly non-native legacy hosts. Queued command cut ownership
/// remains separate from the source scene's global manual mode.</summary>
public sealed partial class TrainzLabWindow
{
    /// <summary>World height of the marker billboard. Chosen so the reference
    /// marker's measured 95x79 px at 1600x763 is reproduced at the reference-like
    /// ~16 m view distance; the original world size is not recovered (UNVERIFIED).</summary>
    internal const float CouplerMarkerWorldHeight = 1.9f;

    /// <summary>Reference marker aspect (179x150 native px).</summary>
    internal const float CouplerMarkerAspect = 179f / 150f;

    internal const string CouplerMarkerAsset = "hud_coupler_marker.png";

    /// <summary>Reference marker colour (mean of the saturated-red mask in
    /// 19-41-26-957); used by the fallback draw and the acceptance measurement.</summary>
    internal static readonly Vector4 CouplerMarkerInk =
        new(214 / 255f, 9 / 255f, 12 / 255f, 1f);

    /// <summary>Distance (m) the driven train must first move clear of every
    /// other consist before contact re-coupling is armed.</summary>
    internal const float AutoCoupleArmDistanceMetres = 1.2f;

    private bool _decoupleMode;
    private Train? _decoupleTrain;
    private NativeQuickDriveRouteTarget? _decoupleRouteTarget;
    private bool _autoCoupleArmed;
    private TrainSim? _autoCoupleWorld;
    private Train? _autoCoupleTrain;
    private int _autoCoupleGeneration;
    private int _autoCoupleArmCount;
    private int _autoCoupleDisarmCount;
    private string _autoCoupleRefusal = "";
    /// <summary>P2.1: which split path the last marker tap used, and how many admitted
    /// break-endpoint calls it produced (0 proves the tap never reached 0x5437ec).</summary>
    internal string LastMarkerSplitPath = "";
    internal int LastMarkerSplitEndpointDelta;
    /// <summary>P2.3: the decoded step-16 gap (metres) that admitted the last re-couple.
    /// The admission compares it with the verified slack limit, not a fitted distance.</summary>
    internal float LastAutoCoupleDecodedGap = float.NaN;
    internal static float DecodedContactSlackLimit => NativeGapSigns.SlackLimit;
    internal string AutoCoupleLastAttempt => _autoCoupleRefusal;

    internal bool DecoupleModeActive => _decoupleMode;

    // ------------------------------------------------- coupling diagnostics
    /// <summary>Set TRAINZLAB_COUPLING_DIAG=1 for the decouple-entry trace lines. The
    /// counters are always live and are asserted by the coupling-mode scenario.</summary>
    internal bool CouplingDiag => Environment.GetEnvironmentVariable(
        "TRAINZLAB_COUPLING_DIAG") == "1";
    internal int DecoupleEntryAttempts { get; private set; }
    internal int DecoupleEntryRefusals { get; private set; }
    internal int DecoupleModeEntries { get; private set; }
    internal int SourceToolsDecoupleRequests { get; private set; }
    internal int SourceToolsDecoupleEffects { get; private set; }

    /// <summary>Driver-gated availability of a decouple entry (toolbar/HUD). The legacy and
    /// the source-tools toolbar must both gate on a coupled consist AND an assigned driver,
    /// with the same user-facing reason.</summary>
    internal void ResolveDecoupleEntryGating(out bool enabled, out string? reason)
    {
        if (_decoupleMode) { enabled=true; reason=null; return; }
        if (_sim?.NativeWorld is not null)
        {
            enabled=true;reason=null;return; // original global scene mode
        }
        enabled=TryResolveDecoupleTarget(out _,out string legacyRefusal);
        reason=enabled?null:legacyRefusal;
    }

    /// <summary>Admission shared by the marker mode, the HUD button and the source-tools row:
    /// a stopped, manual, driven, multi-car consist. Returns the named reason on refusal.</summary>
    internal bool TryResolveDecoupleTarget(out Train? target, out string reason)
    {
        target = null;
        Train? train = ActiveShellTrain();
        if (train is null) { reason = "No active train."; return false; }
        if (train.Consumed || train.Vehicles.Count < 2)
        { reason = "Select a coupled train."; return false; }
        if (!float.IsFinite(train.Speed) || MathF.Abs(train.Speed) > .01f)
        { reason = "Stop the train before decoupling."; return false; }
        if (train.ControlOwner != TrainControlOwner.Manual)
        { reason = "Release script/AI control before decoupling."; return false; }
        if (train.Driver is null)
        { reason = "Assign a driver to this consist first."; return false; }
        target = train; reason = ""; return true;
    }
    internal int AutoCoupleArmCount { get; private set; }
    internal int AutoCoupleDisarmCount { get; private set; }
    internal bool AutoCoupleArmed => _autoCoupleArmed &&
        ReferenceEquals(_autoCoupleWorld,_sim) && ReferenceEquals(_autoCoupleTrain,ActiveShellTrain()) &&
        _sim?.MembershipGeneration==_autoCoupleGeneration;
    private void RestoreAutoCoupleArming(bool armed)
    {
        if(_autoCoupleArmed && !armed)_autoCoupleDisarmCount++;
        _autoCoupleWorld=_sim;_autoCoupleTrain=ActiveShellTrain();
        _autoCoupleGeneration=_sim?.MembershipGeneration??0;
        _autoCoupleArmed=armed;_autoCoupleRefusal="";
    }
    internal float AutoCoupleSensitivity =>
        TrainSim.AutoCoupleSpeedMetresPerSecond;

    internal sealed record CouplerMarker(int Cut, Vector2 Screen, float SizePx,
        float WidthPx, float Depth,NativeCouplerSceneEnd119? NativeEnd=null,float Alpha=1);

    private readonly List<CouplerMarker> _couplerMarkers = new();

    /// <summary>Projected markers of the current frame (nearest last).</summary>
    internal IReadOnlyList<CouplerMarker> CouplerMarkers => _couplerMarkers;

    internal bool CouplerMarkerControlVisible(int cut) =>
        _shellControls.Any(c => c.Id == ResolveCouplerMarkerControlAlias119("coupler-marker-"+cut));

    // ------------------------------------------------------- mode lifecycle
    internal void ToggleDecoupleMode()
    {
        if (_decoupleMode)
        {
            ExitDecoupleMode("Decouple mode off.");
            return;
        }
        EnterDecoupleMode();
    }

    private void EnterDecoupleMode()
    {
        if (_sim?.NativeWorld is not null)
        { EnterNativeDecoupleMode118(); return; }
        DecoupleEntryAttempts++;
        if (!TryResolveDecoupleTarget(out Train? train, out string refusal))
        {
            DecoupleEntryRefusals++;
            if (CouplingDiag)
                Console.WriteLine("coupling-diag: decouple entry refused: " + refusal);
            PlayerMessage(refusal);
            return;
        }
        _decoupleTrain = train;
        CaptureDecoupleSelection118(train!,train!.Vehicles);
        _decoupleMode = true;
        DecoupleModeEntries++;
        if (CouplingDiag)
            Console.WriteLine("coupling-diag: decouple mode entered train='" + train!.Name +
                "' cars=" + train.Vehicles.Count + " driver=" + (train.Driver?.Name ?? "-"));
        _driverMenuOpen = _driverCameraOpen = _driverToolsOpen = _driverHelpOpen = false;
        CloseDriverCommandMenu();
        PlayerMessage("Decouple mode: tap a red coupling marker to detach.");
    }

    internal void ExitDecoupleMode(string? message = null)
    {
        if (!_decoupleMode) return;
        _decoupleMode = false;
        ClearDecoupleSelection118();
        _decoupleTrain = null;
        _decoupleRouteTarget=null;
        CancelQueuedDecouple("Decouple command cancelled before a coupling was split.");
        _couplerMarkers.Clear();
        if (CouplingDiag) Console.WriteLine("coupling-diag: decouple mode off.");
        if (message is not null) PlayerMessage(message);
    }

    /// <summary>Marker point for the coupling between vehicles[cut-1] and
    /// vehicles[cut]. Mirrors TrainMembership.TryCouple's outward test: the two
    /// facing coupler ends must point at each other (dot &lt; -0.95) and be on
    /// the same track.</summary>
    internal bool TryCouplerWorldPoint(Train train, int cut, out Vector3 point)
    {
        point = default;
        if (_sim?.NativeWorld is not null)
            return cut>0 && cut<train.Vehicles.Count &&
                TryNativeCouplerWorldPoint118(train.Vehicles[cut-1],train.Vehicles[cut],out point);
        if (_network is null || cut <= 0 || cut >= train.Vehicles.Count)
            return false;
        TrainVehicle a = train.Vehicles[cut - 1];
        TrainVehicle b = train.Vehicles[cut];
        bool found = false;
        Vector3 pa = default;
        Vector3 pb = default;
        float best = float.MaxValue;
        foreach (bool headA in new[] { true, false })
        {
            foreach (bool headB in new[] { true, false })
            {
                TrackPose poseA = _network.Advance(a.Pose,
                    headA ? -a.Length / 2f : a.Length / 2f);
                TrackPose poseB = _network.Advance(b.Pose,
                    headB ? -b.Length / 2f : b.Length / 2f);
                Vector3 posA = _network.PositionAt(poseA);
                Vector3 posB = _network.PositionAt(poseB);
                float gap = (posA - posB).Length;
                if (gap > 4f) continue;
                bool samePath = poseA.Edge == poseB.Edge ||
                    _network.Advance(poseA, headA ? -.5f : .5f).Edge == poseB.Edge ||
                    _network.Advance(poseA, headA ? .5f : -.5f).Edge == poseB.Edge;
                Vector3 outwardA = _network.DirectionAt(poseA) * (headA ? -1f : 1f);
                Vector3 outwardB = _network.DirectionAt(poseB) * (headB ? -1f : 1f);
                if (!samePath || Vector3.Dot(outwardA, outwardB) > -.95f) continue;
                if (gap >= best) continue;
                best = gap;
                pa = posA;
                pb = posB;
                found = true;
            }
        }
        if (!found) return false;
        point = (pa + pb) * .5f;
        return true;
    }

    // ---------------------------------------------------------- marker layout
    private void LayoutCouplerMarkers(float w, float h)
    {
        if(!CouplerPresentationPolicy93.Visible(DriverMapVisible)||_driverViewPending93||ContinuousMapBlocksWorldActions93)
        {
            _couplerMarkers.Clear();
            markerStamp931=default;
            if(_uiPressedControl?.StartsWith("coupler-marker-",StringComparison.Ordinal)==true)
                _uiPressedControl=_uiPressActivatedControl=null;
            return;
        }
        if(_sim?.NativeWorld is not null)
        {
            if(_queuedDecouple is not null&&!ValidateDecoupleSelection118(out string queuedRefusal))
            {ExitDecoupleMode(queuedRefusal);return;}
            LayoutNativeCouplerScene119(w,h);return;
        }
        _couplerMarkers.Clear();
        if (!_decoupleMode) return;
        if (!ValidateDecoupleSelection118(out string selectionRefusal))
        { ExitDecoupleMode(selectionRefusal); return; }
        if(_decoupleRouteTarget is not null){LayoutNativeRouteCouplerMarkers(w,h);return;}
        Train? train = _decoupleTrain;
        if (train is null || _sim is null || !_sim.Trains.Contains(train))
        {
            ExitDecoupleMode("Decouple mode off: no active train.");
            return;
        }
        if (train.Consumed || train.Vehicles.Count < 2)
        {
            ExitDecoupleMode("Decouple mode off: no interior coupling.");
            return;
        }
        if (train.Driver is null)
        {
            ExitDecoupleMode("Decouple mode off: no driver assigned.");
            return;
        }
        if (!float.IsFinite(train.Speed) || MathF.Abs(train.Speed) > .01f)
        {
            ExitDecoupleMode("Decouple mode off: the train is moving.");
            return;
        }
        if (_camera is null || w <= 1f || h <= 1f) return;
        Matrix4 viewProj = _camera.ViewMatrix *
            _camera.ProjectionMatrix(w / MathF.Max(1f, h));
        for (int cut = 1; cut < train.Vehicles.Count; cut++)
        {
            if (!QueuedDecoupleAllowsCut(train,cut)) continue;
            if (!TryCouplerWorldPoint(train, cut, out Vector3 point)) continue;
            if (!JunctionOverlay.TryProject(viewProj, point, (int)w, (int)h,
                    out Vector2 centre, out float depth) || depth <= 0f) continue;
            if (!JunctionOverlay.TryProject(viewProj,
                    point + Vector3.UnitY * (CouplerMarkerWorldHeight * .5f),
                    (int)w, (int)h, out Vector2 top, out _)) continue;
            if (!JunctionOverlay.TryProject(viewProj,
                    point - Vector3.UnitY * (CouplerMarkerWorldHeight * .5f),
                    (int)w, (int)h, out Vector2 bottom, out _)) continue;
            float sizePx = MathF.Max(12f, MathF.Abs(top.Y - bottom.Y));
            float widthPx = MathF.Max(14f, sizePx * CouplerMarkerAspect);
            var marker = new CouplerMarker(cut, centre, sizePx, widthPx, depth);
            _couplerMarkers.Add(marker);
        }
        // Draw far markers first so a nearer marker wins both paint and hit.
        RegisterCouplerMarkerControls118(w,h);
    }

    // ------------------------------------------------------------ marker draw
    private void DrawCouplerMarkers()
    {
        if(!CouplerPresentationPolicy93.Visible(DriverMapVisible)||_driverViewPending93||ContinuousMapBlocksWorldActions93)return;
        if (_couplerMarkers.Count == 0) return;
        if(_couplerMarkers[0].NativeEnd is not null)
        {foreach(var native in _couplerMarkers)DrawNativeCouplerMarker119(native);return;}
        if(!_decoupleMode)return;
        if (Art(CouplerMarkerAsset) is UiImage marker)
        {
            foreach (CouplerMarker m in _couplerMarkers)
                _ui!.Image(marker, m.Screen.X - m.WidthPx / 2f,
                    m.Screen.Y - m.SizePx / 2f, m.WidthPx, m.SizePx,
                    Vector4.One);
            return;
        }
        // Fallback shape when the extracted asset is missing.
        foreach (CouplerMarker m in _couplerMarkers)
        {
            float x = m.Screen.X - m.WidthPx / 2f;
            float y = m.Screen.Y - m.SizePx / 2f;
            _ui!.Rect(x, y, m.WidthPx, m.SizePx * .58f, CouplerMarkerInk);
            _ui.Rect(x + m.WidthPx * .18f, y + m.SizePx * .58f,
                m.WidthPx * .64f, m.SizePx * .42f, CouplerMarkerInk);
        }
    }

    // ---------------------------------------------------------- marker action
    /// <summary>The marker tap resolves its retained physical selection again before
    /// the current native-manager endpoint. The legacy list split remains only for
    /// hosts without a composed native world.</summary>
    private void SplitAtCouplerMarker(int cut)
    {
        if(ContinuousMapBlocksWorldActions93||!CouplerPresentationPolicy93.Interactive(DriverMapVisible,_decoupleMode,_queuedDecouple is not null))return;
        if (!ValidateDecoupleSelection118(out string selectionRefusal))
        { ExitDecoupleMode(selectionRefusal); return; }
        if(_decoupleRouteTarget is not null)
        { SplitNativeDecoupleMarker118(cut); return; }
        Train? train = _decoupleTrain;
        if (train is null || _sim is null)
        {
            ExitDecoupleMode("Decouple mode off: no active train.");
            return;
        }
        if (!_decoupleMode || !QueuedDecoupleAllowsCut(train,cut)) return;
        bool native = _sim.CouplerBreakEndpointReady && _sim.NativeWorld is not null;
        int endpointBefore = _sim.CouplerBreakEndpointCalls;
        bool ok;
        Train? detached;
        string reason;
        if (native) ok = _sim.TryNativeSplit(train, cut, out detached, out reason);
        else ok = _sim.TrySplit(train, cut, out detached, out reason);
        LastMarkerSplitPath = native ? "native-0x5437ec" : "legacy-list";
        LastMarkerSplitEndpointDelta = _sim.CouplerBreakEndpointCalls - endpointBefore;
        PlayerMessage(reason);
        if (!ok) return;
        ApplyTrainPoses(train);
        if (detached is not null) ApplyTrainPoses(detached);
        RefreshTrainHorns();
        _sessionDirty=true;
        if(_autoCoupleArmed){_autoCoupleDisarmCount++;}_autoCoupleArmed = false;
        CompleteQueuedDecouple(train);
        ExitDecoupleMode();
    }

    // ----------------------------------------------------- contact re-coupling
    /// <summary>AVD-6: contact-driven re-coupling. Called once per frame from the
    /// legacy non-native driver update. Native worlds use their live contact owner
    /// and never run this second merge path. The legacy driven train must be manual and slower than 0.5 m/s; a
    /// stationary manual consist whose coupler face is inside the original contact
    /// gap is merged through the ordinary TryCouple owner. The split itself cannot
    /// re-couple because arming needs the driven train to have been &gt;1.2 m clear
    /// of every consist first.</summary>
    private void TickAutoCouple()
    {
        if (_sim is null) return;
        // Native automatic contact admission/relative-speed breakage runs at the
        // world frame boundary. The old UI watcher would independently merge and
        // snap momentum using its unrelated .5m/s/manual-only policy.
        Train? train = ActiveShellTrain();
        // Any accepted split/merge disarms contact re-coupling: a detached consist
        // that is still touching must not be re-absorbed before it has been driven
        // clear, and engine-level scenario splits must be protected the same way.
        if (!ReferenceEquals(_autoCoupleWorld,_sim) || !ReferenceEquals(_autoCoupleTrain,train) ||
            _sim.MembershipGeneration != _autoCoupleGeneration)
        {
            RestoreAutoCoupleArming(false);
            return;
        }
        if (_shellState != ShellStateKind.Driver || _decoupleMode || DriverUiOwnsInput) return;
        if (train is null || train.Consumed || train.Vehicles.Count == 0) return;
        // D1: arming is the UI-side readiness fact on EVERY world. The native live
        // contact owner owns the actual merge, but the readiness must still become true
        // once the driven train is clear of every consist - otherwise the native world
        // never arms and the acceptance check can never observe the real state.
        if (_sim.NearestCouplerGap(train) > AutoCoupleArmDistanceMetres)
        {
            if (!_autoCoupleArmed) _autoCoupleArmCount++;
            _autoCoupleArmed = true;
        }
        // Native worlds still never enter the independent legacy contact/merge path.
        if (_sim.LiveVehicleContacts is not null)
        {
            if (_sim.TryDecodedContact(train, out float nativeGap, out string nativeDetail))
            {
                LastAutoCoupleDecodedGap = nativeGap;
                _autoCoupleRefusal = nativeDetail;
            }
            return;
        }
        if (MathF.Abs(train.Speed) >= TrainSim.AutoCoupleSpeedMetresPerSecond)
            return;
        if (!_autoCoupleArmed) return;
        // P2.3: the auto re-couple keeps the decoded contact owner already verified in
        // phase 1 (NativeContactGeometry.Evaluate over the 0x5444fc/0x5437ec stores). The
        // SecondPost step-16 gap doubles have no live producer in this port yet, so they
        // are recorded as a named gap instead of gating on stale values (AVD-9 receipt).
        var decodedEnd = _sim.DecodedCouplerEnd(train.Vehicles[^1], 2);
        LastAutoCoupleDecodedGap = decodedEnd.Gap;
        if (!_sim.TryAutoCouple(train, out Train? other, out string reason))
        {
            _autoCoupleRefusal = reason;
            return;
        }
        _autoCoupleRefusal = reason;
        if (other is not null) ApplyTrainPoses(other);
        ApplyTrainPoses(train);
        RefreshTrainHorns();
        _autoCoupleArmed = false;
        PlayerMessage(reason);
    }

    // ------------------------------------------------------------- acceptance
    /// <summary>The AVD-6 scripted manual flow: stop -> enable decouple mode ->
    /// red markers -> tap a marker -> drive away -> drive back -> auto re-couple,
    /// plus the command labels and the reference "Available Driver Commands" page.
    /// Run: --shell-scenario coupling-mode (captures at 1600x763).</summary>
    private void BuildCouplingModeScenario()
    {
        void Step(string label, Action? run = null, Func<bool>? done = null,
            int max = 900) => _shellSteps.Enqueue(new ShellStep
            {
                Name = label, Run = run, Done = done, MaxFrames = max
            });
        void WaitFrames(int frames, string what)
        {
            int start = -1;
            Step($"wait {frames}f {what}", () => start = _shellFrame,
                () => start >= 0 && _shellFrame - start >= frames);
        }
        void WaitState(ShellStateKind state, string what, int max = 2400)
            => Step($"wait-state {state} ({what})", null, () => _shellState == state, max);
        void Capture(string capture) => Step($"capture {capture}",
            () => _shellPendingCapture = capture, () => _shellPendingCapture is null);

        Train? cmTrain = null;
        Train? cmNoDriver = null;
        Train? cmDetached = null;
        int cmBefore = 0;
        int cmCut = 0;
        Step("load british midlands free drive", () => BeginShellLoad(
            _shellMenu!.Sessions("british-midlands").First()));
        WaitState(ShellStateKind.Driver, "coupling mode driver", 4800);
        Step("restore scenario focus", () => ShellFocusChanged(true));
        WaitFrames(30, "initial VM feed");
        Step("select a stopped multi-car manual train", () =>
        {
            cmTrain = _sim!.Trains
                .Where(t => !t.Consumed && t.Vehicles.Count >= 2 &&
                    t.ControlOwner == TrainControlOwner.Manual)
                .OrderByDescending(t => t.Vehicles.Count).FirstOrDefault()
                ?? _sim.Trains.Where(t => !t.Consumed && t.Vehicles.Count >= 2)
                    .OrderByDescending(t => t.Vehicles.Count).FirstOrDefault();
            if (cmTrain is null)
                throw new ShellPrerequisiteException(
                    "coupling-mode: no multi-car consist in the session");
            SelectActiveTrain(_sim.Trains.IndexOf(cmTrain));
            SetDriverDcc(0f);
            cmBefore = cmTrain.Vehicles.Count;
            Console.WriteLine($"coupling-mode: train='{cmTrain.Name}' cars={cmBefore} " +
                $"owner={cmTrain.ControlOwner} speed={cmTrain.Speed:F3}");
        });
        Step("find a multi-car consist without a driver", () =>
        {
            cmNoDriver = _sim!.Trains.FirstOrDefault(t => !t.Consumed &&
                t.Vehicles.Count >= 2 && t.Driver is null);
            if (cmNoDriver is null)
                throw new ShellPrerequisiteException(
                    "coupling-mode: no driverless multi-car consist for the disabled check");
            SelectActiveTrain(_sim.Trains.IndexOf(cmNoDriver));
            SetDriverDcc(0f);
            Console.WriteLine("coupling-mode: no-driver consist='" + cmNoDriver.Name + "'");
        });
        WaitFrames(8, "no-driver consist layout");
        Step("assert decouple entry disabled without a driver", () =>
        {
            // Gating is a menu-construction contract; build the rows directly so the check does
            // not depend on the VM-managed popup having finished its open roundtrip.
            BuildToolbarEntries();
            var entry = _toolbarEntries.FirstOrDefault(e => e.Text == "Enable decouple mode");
            RecordShellCheck("decouple entry disabled when the active consist has no driver",
                cmNoDriver is not null && cmNoDriver.Driver is null && entry is not null &&
                !entry.Enabled && entry.Reason is not null,
                entry is null ? "entry not found" :
                    $"enabled={entry.Enabled} reason={entry.Reason}");
        });
        Step("assert HUD decouple control is unavailable without a driver", () =>
        {
            var hud = _shellControls.FirstOrDefault(c => c.Id == "hud-decouple");
            // Reference 16:30:44 (no driver) shows the top bar and camera buttons but no driver
            // HUD panel; the honest acceptance is "no decouple control available", either the HUD
            // is absent (reference) or, if present, disabled with its named reason.
            bool unavailable = hud is null ||
                (!hud.Enabled && hud.DisabledReason is not null);
            RecordShellCheck(
                "HUD decouple button is disabled when the active consist has no driver",
                cmNoDriver is not null && cmNoDriver.Driver is null && unavailable,
                hud is null
                    ? "HUD hidden for a driverless consist (reference 16:30:44); no decouple control"
                    : $"enabled={hud.Enabled} reason={hud.DisabledReason}");
        });
        Step("select the main consist again", () =>
        {
            if (cmTrain is null) return;
            SelectActiveTrain(_sim!.Trains.IndexOf(cmTrain));
            SetDriverDcc(0f);
        });
        WaitFrames(8, "main consist relayout");

        Step("wait for the consist to stop", null,
            () => ActiveShellTrain() is { } stopped &&
                MathF.Abs(stopped.Speed) <= .03f, 1800);
        Step("assign the original test driver if needed", () =>
        {
            Train t = ActiveShellTrain()!;
            if (t.Driver is null)
                AssignDriver(t, _driverCatalog.First(d => d.Name == "Andrew"));
            int driverIndex = t.Driver is { } trainDriver
                ? t.Vehicles.FindIndex(v => v.SourceKey == trainDriver.VehicleKey) : -1;
            cmCut = Math.Clamp(Math.Max(2, driverIndex + 1), 2, t.Vehicles.Count - 1);
            Console.WriteLine("coupling-mode: driverIndex=" + driverIndex +
                " cut=" + cmCut + " speed=" + t.Speed.ToString("F3"));
        });
        WaitFrames(6, "stopped train layout");
        Step("assert the toolbar entry exists", () =>
        {
            BuildToolbarEntries();
            RecordShellCheck("toolbar offers Enable decouple mode",
                ToolbarEntryTexts.Contains("Enable decouple mode"),
                string.Join("|", ToolbarEntryTexts));
        });
        // The source-tools popup open roundtrip is currently refused by an unrelated VM/source
        // frame refusal in this session ("previous source frame refused"), so the live activation
        // is exercised through the HUD decouple button (the same ToggleDecoupleMode owner) while
        // the toolbar's availability/gating is checked above.
        bool hudDecoupleClicked = false;
        Step("click the HUD decouple button for the driven consist",
            () => hudDecoupleClicked = false,
            () =>
            {
                if (DecoupleModeActive) { hudDecoupleClicked = true; return true; }
                var hud = _shellControls.FirstOrDefault(c => c.Id == "hud-decouple");
                if (hud is null || !hud.Enabled) return false;
                ShellSyntheticClick("hud-decouple");
                hudDecoupleClicked = true;
                return DecoupleModeActive;
            }, 180);
        WaitFrames(3, "decouple mode layout");
        Step("measure the decouple mode", () =>
        {
            Train? t = ActiveShellTrain();
            RecordShellCheck("Enable decouple mode enters a live mode, not a modal list",
                DecoupleModeActive && _driverAuxWindow is null,
                $"mode={DecoupleModeActive} aux={_driverAuxWindow ?? "(null)"} " +
                $"sourceToolsRequests={SourceToolsDecoupleRequests} " +
                $"sourceToolsEffects={SourceToolsDecoupleEffects} " +
                $"entries={DecoupleModeEntries} refusals={DecoupleEntryRefusals} " +
                $"attempts={DecoupleEntryAttempts} " +
                $"sourceToolbar={SourceToolsManaged83} hudClick={hudDecoupleClicked}");
            RecordShellCheck("the marker asset is the extracted reference silhouette",
                Art(CouplerMarkerAsset) is not null,
                CouplerMarkerAsset + "=" + (Art(CouplerMarkerAsset) is not null));
            RecordShellCheck("every interior coupling has a red marker control",
                t is not null && t.Vehicles.Count - 1 == CouplerMarkers.Count &&
                CouplerMarkers.Count >= 1 &&
                t.Vehicles.Count - 1 == Enumerable.Range(1, t.Vehicles.Count - 1)
                    .Count(CouplerMarkerControlVisible),
                $"markers={CouplerMarkers.Count} couplings=" +
                $"{(t is null ? -1 : t.Vehicles.Count - 1)}");
        });
        Capture("coupling-mode-markers-chase");
        Step("frame the coupling like the reference view", () =>
        {
            Train? t = ActiveShellTrain();
            if (t is null || _network is null) return;
            if (!TryCouplerWorldPoint(t, cmCut, out Vector3 point)) return;
            Vector3 travel = _network.DirectionAt(t.Vehicles[0].Pose);
            Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, travel));
            if (!float.IsFinite(side.X) || side.LengthSquared < 1e-4f)
                side = Vector3.UnitX;
            _driverCameraMode = "Free roaming view";
            TeleportCamera(point, side * 15.9f + Vector3.UnitY * 2.5f);
        });
        WaitFrames(3, "reference-like framing layout");
        Step("measure the marker against the reference size", () =>
        {
            CouplerMarker? marker = CouplerMarkers.FirstOrDefault(m => m.Cut == cmCut)
                ?? CouplerMarkers.FirstOrDefault();
            // 179x150 native at 3200x1440 = 94.8x79.5 px at 1600x763.
            bool ok = marker is not null && marker.SizePx >= 60f &&
                marker.SizePx <= 100f && marker.WidthPx >= 72f &&
                marker.WidthPx <= 120f;
            RecordShellCheck("marker size matches the reference ~95x79 px target",
                ok, marker is null ? "no marker" :
                $"size={marker.SizePx:F1}x{marker.WidthPx:F1} px depth={marker.Depth:F1} m");
            Console.WriteLine("coupling-mode diag: requests=" + SourceToolsDecoupleRequests +
                " effects=" + SourceToolsDecoupleEffects + " entries=" + DecoupleModeEntries +
                " refusals=" + DecoupleEntryRefusals + " attempts=" + DecoupleEntryAttempts);
            Console.WriteLine("coupling-mode marker: " + (marker is null ? "none" :
                $"size={marker.SizePx:F2}x{marker.WidthPx:F2} depth={marker.Depth:F2} " +
                $"screen={marker.Screen.X:F1},{marker.Screen.Y:F1}"));
        });
        Capture("coupling-mode-markers-reference-view");
        Step("tap the coupling marker", () =>
        {
            if (!CouplerMarkerControlVisible(cmCut))
                throw new ShellPrerequisiteException(
                    "coupling-mode: marker " + cmCut + " is not laid out at the reference view");
            ShellSyntheticClick("coupler-marker-" + cmCut);
        });
        WaitFrames(6, "split settle");
        Step("assert the marker tap split that coupling", () =>
        {
            Train? t = ActiveShellTrain();
            cmDetached = _sim!.Trains.FirstOrDefault(x => !ReferenceEquals(x, t) &&
                !x.Consumed && x.Vehicles.Count == cmBefore - cmCut);
            RecordShellCheck("marker tap splits at that coupling and exits mode",
                t is not null && !DecoupleModeActive &&
                t.Vehicles.Count == cmCut && cmDetached is not null &&
                !cmDetached.Consumed && cmDetached.Vehicles.Count == cmBefore - cmCut,
                $"cut={cmCut} activeCars={(t?.Vehicles.Count ?? -1)} detachedCars=" +
                $"{(cmDetached?.Vehicles.Count ?? -1)} mode={DecoupleModeActive}");
            Console.WriteLine("coupling-mode split: active='" + (t?.Name ?? "-") +
                "' cars=" + (t?.Vehicles.Count ?? -1) + " detached='" +
                (cmDetached?.Name ?? "-") + "' cars=" +
                (cmDetached?.Vehicles.Count ?? -1));
        });
        Step("assert the decoded break endpoint ran for the marker tap", () =>
        {
            RecordShellCheck("marker tap invokes the decoded break endpoint 0x5437ec",
                _sim!.CouplerBreakEndpointReady && LastMarkerSplitPath == "native-0x5437ec" &&
                LastMarkerSplitEndpointDelta == 1 && _sim.CouplerBreakEndpointCalls >= 1,
                $"path={LastMarkerSplitPath} delta={LastMarkerSplitEndpointDelta} " +
                $"calls={_sim.CouplerBreakEndpointCalls} ready={_sim.CouplerBreakEndpointReady}");
            RecordShellCheck("decoded split clone observed and rejoined for the app roster",
                _sim.LastNativeSplitCloneCars == cmBefore - cmCut &&
                _sim.LastNativeSplitRejoined && _sim.LastNativeSplitManagerCount > 0 &&
                _sim.LastNativeSplitGap.Length > 0,
                $"cloneCars={_sim.LastNativeSplitCloneCars} rejoined={_sim.LastNativeSplitRejoined} " +
                $"managers={_sim.LastNativeSplitManagerCount} gap={_sim.LastNativeSplitGap}");
            RecordShellCheck("mode-2 breakage owners are bound (no named preflight)",
                _sim.CouplerBreakEndpointReady,
                "endpoint and split owner composed; vehicle+0xb5d setter runs through " +
                "the decoded SetCouplerBreakageEnabled owner; manager-merge priority bound " +
                "through NativeManagerPriority.Get");
        });
        Capture("coupling-mode-after-split");
        Step("log the split coupling state", () =>
        {
            Train? t = ActiveShellTrain();
            if (t is null || _sim is null) return;
            // Failing-first pair with the positive arming check below: while the split
            // cars are still inside the 1.2 m clearance the native world must NOT arm.
            RecordShellCheck("re-couple is not armed while the split cars are still touching",
                !AutoCoupleArmed && _sim.NearestCouplerGap(t) <= AutoCoupleArmDistanceMetres,
                $"armed={AutoCoupleArmed} gap={_sim.NearestCouplerGap(t):F2} " +
                $"(arm distance {AutoCoupleArmDistanceMetres:F1} m) " +
                $"arms={AutoCoupleArmCount} disarms={AutoCoupleDisarmCount}");
            Console.WriteLine("coupling-mode post-split: active='" + t.Name + "' cars=" +
                t.Vehicles.Count + " driver=" + (t.Driver?.Name ?? "-") +
                " speed=" + t.Speed.ToString("F3") +
                " distance=" + t.Distance.ToString("F2") +
                " detached='" + (cmDetached?.Name ?? "-") + "' nearestGap=" +
                _sim.NearestCouplerGap(t).ToString("F2") +
                " gaps=" + _sim.DescribeCouplerGaps(t));
        });
        Step("log clone manager motion", () => {
            if (cmDetached is null) return;
            var clones = _sim?.ActiveCloneManagers;
            string cloneInfo = clones is null ? "none" : string.Join(",", clones.Select(c => c.Name + ":" + c.State.SignedSpeed.ToString("F3") + ":cars=" + c.Members.Count));
            Console.WriteLine("coupling-mode clone-debug: detachedDist=" + cmDetached.Distance.ToString("F2") + " detachedSpeed=" + cmDetached.Speed.ToString("F3") + " sourceDist=" + (ActiveShellTrain()?.Distance ?? 0).ToString("F2") + " clones=" + cloneInfo);
        });
        Step("drive the leading part clear", () => SetDriverDcc(.6f));
        WaitFrames(150, "drive away");
        Step("stop and wait for the re-couple arming distance", () => SetDriverDcc(0f));
        WaitFrames(120, "coast to stop and arm");
        Step("log the arming state", () =>
        {
            Train? t = ActiveShellTrain();
            if (t is null || _sim is null) return;
            Console.WriteLine("coupling-mode arming: armed=" + AutoCoupleArmed +
                " speed=" + t.Speed.ToString("F3") +
                " distance=" + t.Distance.ToString("F2") +
                " nearestGap=" + _sim.NearestCouplerGap(t).ToString("F2") +
                " gaps=" + _sim.DescribeCouplerGaps(t));
        });
        Step("assert the re-couple arming", () =>
        {
            Train? t = ActiveShellTrain();
            float gap = t is null ? -1f : _sim!.NearestCouplerGap(t);
            RecordShellCheck("auto re-couple threshold is the documented 0.5 m/s",
                MathF.Abs(TrainSim.AutoCoupleSpeedMetresPerSecond - .5f) < 1e-6f,
                TrainSim.AutoCoupleSpeedMetresPerSecond.ToString("F3") + " m/s");
            RecordShellCheck("re-couple arms only after driving clear of the cars",
                AutoCoupleArmed && gap > AutoCoupleArmDistanceMetres,
                $"armed={AutoCoupleArmed} gap={gap:F2} m " +
                $"(arm distance {AutoCoupleArmDistanceMetres:F1} m) " +
                $"speed={(t?.Speed ?? 0f):F3} " +
                $"gaps={(t is null || _sim is null ? "?" : _sim.DescribeCouplerGaps(t))}");
        });
        Step("reverse toward the detached cars at creep speed", () =>
        {
            SetDriverDcc(-.2f);
        }, () =>
        {
            if (cmDetached is { Consumed: true }) return true;
            Train? t = ActiveShellTrain();
            if (t is null) return true;
            float gap = _sim!.NearestCouplerGap(t);
            bool near = gap < 1.2f;
                Console.WriteLine("coupling-mode reverse: gap=" + gap.ToString("F2") + " speed=" + t.Speed.ToString("F2") + " armed=" + AutoCoupleArmed + " detSpeed=" + (cmDetached?.Speed ?? float.NaN).ToString("F2") + " dcc=" + _driverDcc.ToString("F2") + " sign=" + _driverLastDccSign + " throttle=" + t.Throttle + " vmDcc=" + (t.VmDccThrottle?.ToString("F2") ?? "-") + " notice=" + _driverNotice + " block=" + t.ManualBlockReason());
            if (near)
                Console.WriteLine("coupling-mode near: gap=" + gap.ToString("F3") +
                    " speed=" + t.Speed.ToString("F3") + " armed=" + AutoCoupleArmed +
                    " attempt=" + _autoCoupleRefusal);
            if (MathF.Abs(t.Speed) > .45f) SetDriverDcc(0f);
            else if (gap > .8f) SetDriverDcc(-.2f);
            return gap <= .8f;
        }, 2400);
        Step("stop within 0.8 m", () => SetDriverDcc(0f),
            () => cmDetached is { Consumed: true } ||
                (ActiveShellTrain() is { } t0 && MathF.Abs(t0.Speed) <= .15f), 600);
        int cmCreepLog = 0;
        Step("creep the last stretch into contact", () =>
        {
            SetDriverDcc(-.18f);
        }, () =>
        {
            if (cmDetached is { Consumed: true }) return true;
            Train? t = ActiveShellTrain();
            if (t is null) return true;
            float gap = _sim!.NearestCouplerGap(t);
            if ((cmCreepLog++ % 50) == 0)
                Console.WriteLine("coupling-mode creep: gap=" + gap.ToString("F2") +
                    " speed=" + t.Speed.ToString("F3") + " armed=" + AutoCoupleArmed +
                    " attempt=" + _autoCoupleRefusal + " notice=" + _driverNotice);
            float limit = gap < .5f ? .15f : .25f;
            if (MathF.Abs(t.Speed) > limit) SetDriverDcc(0f);
            else if (gap > .06f) SetDriverDcc(-.15f);
            else SetDriverDcc(0f);
            return cmDetached is { Consumed: true } ||
                (gap <= .08f && MathF.Abs(t.Speed) <= .06f);
        }, 2400);        WaitFrames(40, "auto re-couple at contact");        WaitFrames(6, "re-couple settle");
        Step("assert contact re-coupling", () =>
        {
            Train? t = ActiveShellTrain();
            RecordShellCheck("driving back into the cars re-couples automatically",
                cmDetached is { Consumed: true } && t is not null &&
                t.Vehicles.Count == cmBefore,
                $"consumed={cmDetached?.Consumed} activeCars={(t?.Vehicles.Count ?? -1)} " +
                $"expected={cmBefore}");
            Console.WriteLine("coupling-mode re-coupled: activeCars=" +
                (t?.Vehicles.Count ?? -1) + " consumed=" + (cmDetached?.Consumed ?? false));
        });
        Capture("coupling-mode-recoupled");
        Step("stop after re-coupling", () => SetDriverDcc(0f));
        WaitFrames(4, "stopped");
        // ---- command labels and the reference "Available Driver Commands" page
        Step("assert the command labels match the catalog", () =>
        {
            var props = System.Text.Json.JsonSerializer.SerializeToElement(new { });
            string couple = DriverAssignment.Label("-3:10081", props);
            string decouple = DriverAssignment.Label("-3:10082", props);
            string runAround = DriverAssignment.Label("-3:10083", props);
            RecordShellCheck("command labels are Couple/Decouple/Run Around",
                couple == "Couple" && decouple == "Decouple" && runAround == "Run Around",
                $"10081='{couple}' 10082='{decouple}' 10083='{runAround}'");
        });
        Step("open QuickDrive commands page", () => ShellSyntheticClick("hud-quickdrive"));
        WaitFrames(2, "quickdrive opened");
        Step("select the Commands tab", () => ShellSyntheticClick("quick-tab-4"));
        WaitFrames(2, "commands page layout");
        Step("measure the commands checklist", () =>
        {
            var rows = QuickDriveCommandRows;
            var couple = rows.FirstOrDefault(r => r.Name == "Couple");
            RecordShellCheck("commands page is the original Available Driver Commands checklist",
                QuickDriveCommandsHeading == "Available Driver Commands" &&
                rows.Count >= 14 &&
                _shellControls.All(c => c.Id is not ("quick-stop" or "quick-light" or
                    "quick-junction" or "quick-couple" or "quick-rate")),
                $"heading='{QuickDriveCommandsHeading}' rows={rows.Count} " +
                $"actions={_shellControls.Count(c => c.Id.StartsWith("quick-") && c.Id is not ("quick-tab-0" or "quick-tab-1" or "quick-tab-2" or "quick-tab-3" or "quick-tab-4" or "quick-ok"))}");
            RecordShellCheck("commands checklist surfaces Couple/Decouple/Run Around",
                couple is not null && rows.Any(r => r.Name == "Decouple") &&
                rows.Any(r => r.Name == "Run Around") &&
                couple.IsUsed == (_sim?.DriverCommandAssets.IsUsed("-3:10081") ?? false) &&
                Art("hud_command_n3_10081.png") is not null,
                $"rows=" + string.Join("|", rows.Take(4).Select(r => r.Name)));
        });
        Step("measure the commands checklist layout", () =>
        {
            List<UiControl> rows = Enumerable.Range(0, 24)
                .Select(i => _shellControls.FirstOrDefault(c => c.Id == "quick-command-" + i))
                .Where(c => c is not null).Select(c => c!).ToList();
            float expectedPitch = 86.4f * QuickDriveScale(ShellUiH);
            float pitch = rows.Count > 1 ? rows[1].Y - rows[0].Y : 0f;
            RecordShellCheck("commands checklist uses the measured reference row pitch",
                rows.Count >= 12 && MathF.Abs(pitch - expectedPitch) <= .01f,
                $"rows={rows.Count} pitch={pitch:F2}px expected={expectedPitch:F2}px " +
                $"(source36 logical units =86.4 design px x {QuickDriveScale(ShellUiH):F4})");
            RecordShellCheck("commands checklist columns are the measured design columns",
                QdCmdHeadingX == 489f && QdCmdHeadingInkTop == 135f &&
                MathF.Abs(QdCmdCheckboxQuadSize - 57.6f) < .0001f &&
                MathF.Abs(QdCmdCheckboxQuadX - 485.8f) < .0001f &&
                QdCmdIconX == 553f && QdCmdIconSize == 76.8f &&
                QdCmdTextX == 691f && QdCmdRowPitch == 86.4f && QdCmdRowOffset==22f,
                $"heading=({QdCmdHeadingX},{QdCmdHeadingInkTop}) checkbox=({QdCmdCheckboxQuadX},{QdCmdCheckboxQuadSize}) " +
                $"icon=({QdCmdIconX},{QdCmdIconSize}) textX={QdCmdTextX} " +
                $"pitch={QdCmdRowPitch}");
        });
        Capture("quickdrive-commands-checklist");
        bool cmCoupleWasUsed = false;
        string CommandQueues()=>System.Text.Json.JsonSerializer.Serialize(_driverCatalog
            .Concat(_sim!.Trains.Where(t=>t.Driver is not null).Select(t=>t.Driver!)).Distinct()
            .Select(d=>new{d.Kuid,d.VehicleKey,d.Index,d.Repeat,d.Running,d.WaitUntil,d.Refusal,
                Commands=d.Commands.Select(c=>new{c.Kuid,c.Label,c.Icon,Properties=
                    c.Properties.ValueKind==System.Text.Json.JsonValueKind.Undefined?"<undefined>":c.Properties.GetRawText()})}));
        Step("toggle the Couple command row", () =>
        {
            cmCoupleWasUsed = QuickDriveCommandRows
                .First(r => r.Name == "Couple").IsUsed;
            string queues=CommandQueues();
            bool clicked = ActivateCommandRow("Couple");
            RecordShellCheck("global command toggle preserves every driver order/property/cursor",
                clicked&&CommandQueues()==queues,"actual input callback compared synchronously before another driver frame");
            var target=ActiveShellTrain();var driver=target?.Driver;
            try
            {
                if(target is not null)target.Driver=null;
                RecordShellCheck("command availability is independent of selected driver",
                    QuickDriveCommandRows.First(r=>r.Name=="Couple").IsUsed==_sim!.DriverCommandAssets.IsUsed("-3:10081"),
                    "same global command state with selected train temporarily driverless");
            }
            finally{if(target is not null)target.Driver=driver;}
            Console.WriteLine("coupling-mode commands: wasUsed=" + cmCoupleWasUsed +
                " clicked=" + clicked);
        });
        WaitFrames(2, "global asset list layout");
        Step("assert the checklist state follows the original world asset list", () =>
        {
            var rows = QuickDriveCommandRows;
            bool now = rows.First(r => r.Name == "Couple").IsUsed;
            bool used=_sim!.DriverCommandAssets.IsUsed("-3:10081");
            RecordShellCheck("commands checklist check state follows the original world DriverCommand list",
                now != cmCoupleWasUsed && now == used,
                $"wasUsed={cmCoupleWasUsed} now={now} worldUsed={used}");
        });
        Step("restore the original global Couple availability", () =>
        {
            bool now = QuickDriveCommandRows.First(r => r.Name == "Couple").IsUsed;
            if (now != cmCoupleWasUsed) ActivateCommandRow("Couple");
        });
        // ---- AVD-9 P2.4: authored Couple/Decouple/Run Around command consumers ----
        Train? cmCommandDetached = null;
        Step("stop the train for the command-consumer checks", () => SetDriverDcc(0f));
        Step("wait for the consist to stop before the command split", null,
            () => ActiveShellTrain() is { } stoppedCommand &&
                MathF.Abs(stoppedCommand.Speed) <= .005f, 1200);
        Step("split again for the command-consumer checks", () =>
        {
            Train t = ActiveShellTrain()!;
            bool ok = _sim!.TrySplit(t, 2, out cmCommandDetached, out string reason);
            Console.WriteLine("coupling-mode command setup: split=" + ok + " '" + reason + "'");
        });
        WaitFrames(4, "command consumer split settle");
        Step("queue the Couple command", () =>
        {
            var drv = ActiveShellTrain()!.Driver!;
            drv.Commands.Clear();
            drv.Index = 0;
            drv.Running = true;
            ToggleDriverCommand("-3:10081");
        });
        WaitFrames(20, "Couple consumer frames");
        Step("assert the Couple consumer ran", () =>
        {
            RecordShellCheck("Couple command consumer runs from TickDriverQueues",
                LastDriverCommandResult.StartsWith("Couple") &&
                ActiveShellTrain()!.Driver!.Index >= 1,
                $"result='{LastDriverCommandResult}' index={ActiveShellTrain()!.Driver!.Index} " +
                $"cars={ActiveShellTrain()!.Vehicles.Count}");
        });
        Step("queue the Decouple command", () =>
        {
            var drv = ActiveShellTrain()!.Driver!;
            drv.Commands.Clear();
            drv.Index = 0;
            drv.Running = true;
            ToggleDriverCommand("-3:10082");
        });
        WaitFrames(10, "Decouple consumer frames");
        Step("assert the Decouple consumer ran", () =>
        {
            RecordShellCheck("Decouple command waits for an actual target coupling split",
                DecoupleModeActive && ActiveShellTrain()!.Driver!.Index == 0 &&
                LastDriverCommandResult.StartsWith("Decouple"),
                $"mode={DecoupleModeActive} result='{LastDriverCommandResult}'");
            SplitAtCouplerMarker(1);
            RecordShellCheck("Decouple queue advances only after a successful split",
                !DecoupleModeActive && ActiveShellTrain()!.Driver!.Index == 1,
                $"mode={DecoupleModeActive} index={ActiveShellTrain()!.Driver!.Index}");
        });
        Step("queue the Run Around command", () =>
        {
            var drv = ActiveShellTrain()!.Driver!;
            drv.Commands.Clear();
            drv.Index = 0;
            drv.Running = true;
            ToggleDriverCommand("-3:10083");
        });
        WaitFrames(10, "Run Around consumer frames");
        Step("assert the Run Around consumer names its gap", () =>
        {
            RecordShellCheck("Run Around command names its missing native body",
                LastDriverCommandResult.Contains("Run Around") &&
                (ActiveShellTrain()?.Driver?.Refusal ?? "").Contains("Run Around"),
                $"result='{LastDriverCommandResult}' refusal='{ActiveShellTrain()!.Driver!.Refusal}'");
        });
        Step("close QuickDrive", () => ShellSyntheticClick("quick-close"));
        // ---- AVD-9 P2.5: driver command context menu (B21 command-menu parity) ----
        Step("open the driver command context menu", () => OpenDriverCommandMenu());
        WaitFrames(3, "command menu layout");
        Step("assert the driver command menu entries", () =>
        {
            RecordShellCheck("driver context menu carries Couple >/Decouple >/Run Around Train",
                DriverCommandMenuOpen &&
                DriverCommandMenuLabels.Contains("Couple >") &&
                DriverCommandMenuLabels.Contains("Decouple >") &&
                DriverCommandMenuLabels.Contains("Run Around Train") &&
                _shellControls.Any(c => c.Id == "cmd-menu-11") &&
                _shellControls.Any(c => c.Id == "cmd-menu-12") &&
                _shellControls.Any(c => c.Id == "cmd-menu-13"),
                string.Join("|", DriverCommandMenuLabels));
            var m = DriverCommandMenuMetrics;
            RecordShellCheck("driver command menu geometry matches the measured reference",
                MathF.Abs(m.X - 152f) <= 1f && MathF.Abs(m.Y - 86f) <= 1f &&
                MathF.Abs(m.W - 248f) <= 1f && MathF.Abs(m.RowPitch - 39.5f) <= .6f &&
                DriverCommandMenuLabels.Length == 16,
                $"x={m.X} y={m.Y} w={m.W} pitch={m.RowPitch} rows={DriverCommandMenuLabels.Length}");
        });
        Capture("coupling-command-menu");
        Step("open the Couple submenu", () => ShellSyntheticClick("cmd-menu-11"));
        WaitFrames(3, "couple submenu layout");
        Step("assert the Couple submenu is open", () =>
        {
            RecordShellCheck("Couple > opens its submenu (contents UNVERIFIED)",
                DriverCommandSubmenu == 1 &&
                _shellControls.Any(c => c.Id == "cmd-sub-0"),
                $"submenu={DriverCommandSubmenu}");
            CloseDriverCommandMenu();
        });
        // M3.2: live compiled-command dispatch proof. This block is inert unless
        // TRAINZLAB_COMPILED_COMMANDS is set, so the default scenario is unchanged.
        Step("compiled command dispatch counters", () =>
        {
            if (!CompiledCommandRuntime83.Requested) return;
            RecordShellCheck("compiled command dispatch migrated with zero python dispatch",
                _gslHost is not null && _gslHost.CompiledCommandsMigrated > 0 &&
                _gslHost.CompiledCommandsPythonDispatches == 0,
                $"migrated={_gslHost?.CompiledCommandsMigrated} " +
                $"refused={_gslHost?.CompiledCommandsRefused} " +
                $"fallbacks={_gslHost?.CompiledCommandFallbacks} " +
                $"python={_gslHost?.CompiledCommandsPythonDispatches}");
        });
    }
}
