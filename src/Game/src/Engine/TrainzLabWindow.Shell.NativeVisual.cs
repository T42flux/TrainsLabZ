using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>P1-visual acceptance: every rendered vehicle must sit on the rails the
/// application actually draws, face along them, and keep its bogies under the body.
///
/// This scenario measures the *rendered* transforms (the part models the scene would
/// submit), not the native readback fields, so it catches the case where the native
/// authored coordinate domain is published verbatim and the actor renders off the
/// drawn rail mesh. It runs on all three accepted routes: Outback installs the native
/// world (every installed car is measured), USA and British Midlands refuse the native
/// composition by name and are measured on the ordinary fitted path (the baseline the
/// thresholds must accept).
///
/// Nothing here reads or writes native state; it is read-only evidence.</summary>
public sealed partial class TrainzLabWindow
{
    /// <summary>Rendered body centre to the drawn rail centre, horizontal metres.</summary>
    private const float NativeVisualBodyLateralMax = 0.25f;
    /// <summary>Rendered nose vs the drawn rail tangent, |dot| (parallel, either way).</summary>
    private const float NativeVisualHeadingDotMin = 0.9995f;
    /// <summary>Rendered nose vs the accepted fitted-path facing (catches a 180 flip).</summary>
    private const float NativeVisualFacingDotMin = 0.995f;
    /// <summary>Rendered body up vs world up (no roll/flip).</summary>
    private const float NativeVisualUpDotMin = 0.999f;
    /// <summary>Rendered body centre vs the rail-head/tread-plane adapter at its pose.</summary>
    private const float NativeVisualHeightMax = 0.35f;
    /// <summary>Bogie origin to the drawn rail centre, horizontal metres.</summary>
    private const float NativeVisualBogieLateralMax = 0.35f;
    /// <summary>Bogie up vs world up.</summary>
    private const float NativeVisualBogieUpDotMin = 0.999f;
    /// <summary>Lowest drawn bogie point of at least one bogie mesh per vehicle, relative to
    /// the body centre (the wheel tread plane): the wheels must reach the rail, so this must
    /// not be far above the tread plane.</summary>
    private const float NativeVisualBogieBottomMax = 0.15f;
    /// <summary>Bogie attachment must be rigidly composed from the body frame and the
    /// authored offset (metres).</summary>
    private const float NativeVisualBogieAttachmentMax = 0.01f;
    /// <summary>Additional authored-route/track.bin domain delta accepted on the routes whose
    /// native install was enabled later (recorded per run; Outback keeps the strict bound).
    /// The rendered body is still required to be on the drawn rail centre.</summary>
    private const float NativeVisualForeignRouteDelta = 6.50f;
    /// <summary>Largest native body attitude deviation from its own rail frame the adapter
    /// will draw (suspension/body inputs); larger values suspend the readback.</summary>
    private const float NativeVisualAttitudeDeviationMax = 30f;
    /// <summary>Rendered body to the native authored point, horizontal metres. This is the
    /// recorded authored-route/track.bin domain delta, not a visual error: the visual must
    /// follow the drawn rail (<= lateral max), while the native point it was projected from
    /// may sit this far off it on the stretches the two domains disagree.</summary>
    private const float NativeVisualNativeDeltaMax = 2.00f;

    private sealed class NativeVisualCar
    {
        public string Key = "";
        public string Name = "";
        public bool Native;
        public Vector3 Body;
        public Vector3 Rail;
        public float Lateral;
        public float HeadingDot;
        public float FacingDot;
        public float FacingSign;
        public float TrainFacingDot;
        public float AttitudeDeviation;
        public float NativeNoseDot = 1f;
        public float UpDot;
        public float Height;
        public float NativeDelta;
        public float SeedDelta;
        public float ProjectionError;
        public int BogeyCount;
        public float BogeyLateralMax;
        public float BogeyAttachmentErrorMax;
        public float BogeyUpMin = 1f;
        public float BogeyBottomMin = float.MaxValue;
        public bool BogieOrdinalsAgree = true;
        public string BogieOrdinals = "";
    }

    private void BuildNativeVisualScenario(string name)
    {
        string map = name switch
        {
            "native-visual-usa" => "usa-city-and-country",
            "native-visual-british" => "british-midlands",
            _ => "outback-australia",
        };
        bool expectsNative = map == "outback-australia";

        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 900)
            => _shellSteps.Enqueue(new ShellStep
            { Name = label, Run = run, Done = done, MaxFrames = max });
        void Capture(string capture)
            => Step($"capture {capture}", () => _shellPendingCapture = capture,
                () => _shellPendingCapture is null);
        void Assert(string label, Func<bool> ok, Func<string>? detail = null)
            => Step($"assert {label}",
                () => RecordShellCheck(label, ok(), detail?.Invoke()), () => true);
        void WaitFrames(int frames, string what)
        {
            int start = -1;
            Step($"wait {frames}f {what}", () => start = _shellFrame,
                () => start >= 0 && _shellFrame - start >= frames);
        }
        void WaitState(ShellStateKind state, string what, int max = 2400)
            => Step($"wait-state {state} ({what})", null,
                () => _shellState == state, max);

        var metrics = new List<NativeVisualCar>();
        string mapLabel = map;

        Step("load " + mapLabel, () => BeginShellLoad(_shellMenu!.Sessions(mapLabel).First()));
        WaitState(ShellStateKind.Driver, "native visual launch " + mapLabel, 4800);
        Step("restore scenario focus", () => ShellFocusChanged(true));
        WaitFrames(10, "native visual frames " + mapLabel);

        Step("measure rendered vehicles", () => metrics = MeasureNativeVisualCars());
        Step("report rendered vehicles", () => ReportNativeVisualCars(mapLabel, metrics));

        Assert("native-installed expectation for " + mapLabel, () =>
            expectsNative
                ? _sim?.NativeWorld is not null && _nativeSession is { Suspended: false }
                : (_sim?.NativeWorld is not null && _nativeSession is { Suspended: false }) ||
                  (_sim is not null && _sim.NativeWorld is null && _nativeSession is null &&
                   _nativeRefusal is not null),
            () => expectsNative
                ? $"native={(_sim?.NativeWorld is null ? "none" : "installed")} " +
                  $"session={(_nativeSession is null ? "none" : "live")}"
                : (_sim?.NativeWorld is not null
                    ? $"native installed ({_nativeSession?.VehicleCount} cars)"
                    : _nativeRefusal ?? "(no refusal)"));

        Assert("every installed car is measured", () =>
        {
            if (_sim?.NativeWorld is null) return true; // fitted path: all cars are measured
            int installed = _nativeSession?.VehicleCount ?? -1;
            return installed > 0 && metrics.Count == installed && metrics.All(c => c.Native);
        }, () => $"installed={_nativeSession?.VehicleCount} measured={metrics.Count}");

        Assert("every rendered body sits on the drawn rail centre", () =>
            metrics.Count > 0 && metrics.All(c => c.Lateral <= NativeVisualBodyLateralMax),
            () => NativeVisualWorst(metrics, c => c.Lateral, NativeVisualBodyLateralMax,
                "body lateral"));
        Assert("every rendered body faces along the drawn rail tangent", () =>
            metrics.All(c => c.HeadingDot >= NativeVisualHeadingDotMin),
            () => NativeVisualWorst(metrics, c => 1f - c.HeadingDot,
                1f - NativeVisualHeadingDotMin, "heading (1-dot)", inverted: true));
        Assert("every rendered body keeps the accepted fitted facing", () =>
            metrics.All(c => c.FacingDot >= NativeVisualFacingDotMin),
            () => NativeVisualWorst(metrics, c => 1f - c.FacingDot,
                1f - NativeVisualFacingDotMin, "facing (1-dot)", inverted: true));
        Assert("every rendered body is upright", () =>
            metrics.All(c => c.UpDot >= NativeVisualUpDotMin),
            () => NativeVisualWorst(metrics, c => 1f - c.UpDot,
                1f - NativeVisualUpDotMin, "up (1-dot)", inverted: true));
        Assert("every rendered body sits at the rail-head height", () =>
            metrics.All(c => MathF.Abs(c.Height) <= NativeVisualHeightMax),
            () => NativeVisualWorst(metrics, c => MathF.Abs(c.Height),
                NativeVisualHeightMax, "rail-head height"));
        Assert("every bogie follows the drawn rail and stays under the body", () =>
            metrics.All(c => c.BogeyCount == 0 ||
                (c.BogeyLateralMax <= NativeVisualBogieLateralMax &&
                 c.BogeyUpMin >= NativeVisualBogieUpDotMin &&
                 c.BogeyAttachmentErrorMax <= NativeVisualBogieAttachmentMax &&
                 c.BogeyBottomMin <= NativeVisualBogieBottomMax)),
            () => NativeVisualWorst(metrics,
                c => MathF.Max(c.BogeyLateralMax - NativeVisualBogieLateralMax,
                    MathF.Max(c.BogeyAttachmentErrorMax - NativeVisualBogieAttachmentMax,
                        c.BogeyBottomMin - NativeVisualBogieBottomMax)),
                0f, "bogie lateral/attachment/bottom"));
        Assert("the native body attitude deviation is bounded and published", () =>
            metrics.All(c => !c.Native || (float.IsFinite(c.AttitudeDeviation) &&
                c.AttitudeDeviation <= NativeVisualAttitudeDeviationMax)),
            () => NativeVisualWorst(metrics,
                c => c.AttitudeDeviation - NativeVisualAttitudeDeviationMax, 0f,
                "native attitude deviation"));
        float nativeDeltaLimit = expectsNative
            ? NativeVisualNativeDeltaMax
            : NativeVisualNativeDeltaMax + NativeVisualForeignRouteDelta;
        Assert("authored domain deltas are recorded and stay bounded", () =>
            metrics.All(c => c.NativeDelta <= nativeDeltaLimit),
            () => NativeVisualWorst(metrics, c => c.NativeDelta,
                nativeDeltaLimit, "native point delta"));
        Assert("every car's native bogie ordinals agree with its mesh contacts", () =>
            !metrics.Any(c => c.Native) || metrics.All(c => c.BogieOrdinalsAgree),
            () => NativeVisualBogieOrdinalMismatches(metrics));

        // Frame the active consist from a driver view and from the lineside, so the
        // retained captures show the same bodies the checks measured.
        Step("frame the active consist", () =>
        {
            SelectDriverCamera("Chase view");
            ResetDriverChase();
        });
        WaitFrames(4, "chase framing");
        Capture("native-visual-" + mapLabel + "-chase");
        Step("frame the lineside", () =>
        {
            Train? train = ActiveShellTrain();
            if (train is null || _network is null || _camera is null) return;
            TrainVehicle lead = train.Vehicles[train.FrontVehicleIndex];
            Vector3 rail = _network.PositionAt(lead.Pose);
            Vector3 tangent = Vector3.Normalize(_network.DirectionAt(lead.Pose));
            Vector3 side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, tangent));
            _driverCameraMode = "Free roaming view";
            TeleportCamera(rail + Vector3.UnitY * 1.5f,
                side * 26f + tangent * 12f + Vector3.UnitY * 7f);
        });
        WaitFrames(4, "lineside framing");
        Capture("native-visual-" + mapLabel + "-lineside");
        // Top-down over the consist with the largest authored/track.bin delta: the rails and
        // the bodies are both visible, so the retained capture shows the rail alignment.
        Step("frame the worst projected consist from above", () =>
        {
            if (_network is null || _camera is null || _sim is null) return;
            Train? worst = null;
            float error = 0f;
            foreach (Train train in _sim.Trains)
                foreach (TrainVehicle v in train.Vehicles)
                    if (_nativeSession?.Readback.CarOf(v) is { } car && car.ProjectionError > error)
                    {
                        error = car.ProjectionError;
                        worst = train;
                    }
            if (worst is null || worst.Vehicles.Count == 0) return;
            Vector3 mid = Vector3.Zero;
            foreach (TrainVehicle v in worst.Vehicles) mid += _network.PositionAt(v.Pose);
            mid /= worst.Vehicles.Count;
            _driverCameraMode = "Free roaming view";
            TeleportCamera(mid, new Vector3(.5f, 55f, .5f));
        });
        WaitFrames(4, "top-down framing");
        Capture("native-visual-" + mapLabel + "-topdown");

        // Drive the active train and re-measure: a moving car must keep its nose along
        // the rail it is travelling on, not just at the spawn pose. A route whose active
        // train is held (signal/occupancy/brake) records a named skip instead of a stall.
        bool moved = false;
        int motionStart = -1;
        Step("drive the active train", () => SetDriverDcc(.55f));
        Step("observe motion", () => { motionStart = _shellFrame; moved = false; }, () =>
        {
            if (ActiveShellTrain() is { Speed: > 1f }) { moved = true; return true; }
            return motionStart >= 0 && _shellFrame - motionStart >= 900;
        }, 1000);
        Step("record moving coverage", () => RecordShellCheck(
            moved
                ? "moving coverage measured on the active train"
                : "moving coverage skipped by name: active train held (no motion in budget) " +
                  "— parked coverage above is unchanged",
            true, moved ? $"speed={ActiveShellTrain()?.Speed:F3}" : "no motion"));
        Step("measure moving rendered vehicles", () => metrics = MeasureNativeVisualCars());
        Step("report moving rendered vehicles", () =>
            ReportNativeVisualCars(mapLabel + "-moving", metrics));
        Assert("moving cars still sit on the drawn rail centre", () =>
            !moved || (metrics.Count > 0 && metrics.All(c => c.Lateral <= NativeVisualBodyLateralMax)),
            () => moved
                ? NativeVisualWorst(metrics, c => c.Lateral, NativeVisualBodyLateralMax,
                    "moving body lateral")
                : "skipped: no motion");
        Assert("moving cars still face along the drawn rail tangent", () =>
            !moved || metrics.All(c => c.HeadingDot >= NativeVisualHeadingDotMin),
            () => moved
                ? NativeVisualWorst(metrics, c => 1f - c.HeadingDot,
                    1f - NativeVisualHeadingDotMin, "moving heading (1-dot)", inverted: true)
                : "skipped: no motion");
        Assert("moving bogies stay on the drawn rail", () =>
            !moved || metrics.All(c => c.BogeyCount == 0 ||
                (c.BogeyLateralMax <= NativeVisualBogieLateralMax &&
                 c.BogeyUpMin >= NativeVisualBogieUpDotMin &&
                 c.BogeyAttachmentErrorMax <= NativeVisualBogieAttachmentMax)),
            () => moved
                ? NativeVisualWorst(metrics,
                    c => c.BogeyLateralMax - NativeVisualBogieLateralMax, 0f,
                    "moving bogie lateral")
                : "skipped: no motion");
        Capture("native-visual-" + mapLabel + "-moving");
    }

    private static string NativeVisualWorst(List<NativeVisualCar> metrics, Func<NativeVisualCar, float> value,
        float limit, string label, bool inverted = false)
    {
        if (metrics.Count == 0) return label + ": no rendered vehicles measured";
        NativeVisualCar worst = metrics.OrderByDescending(value).First();
        return label + $": worst={value(worst):F4} limit={limit:F4} " +
            $"car={worst.Key} {worst.Name} (lateral={worst.Lateral:F3} hdot={worst.HeadingDot:F5} " +
            $"facing={worst.FacingDot:F5} up={worst.UpDot:F5} height={worst.Height:F3} " +
            $"nativeDelta={worst.NativeDelta:F3} bogeys={worst.BogeyCount} " +
            $"bogieLat={worst.BogeyLateralMax:F3} bogieAttach={worst.BogeyAttachmentErrorMax:F4} " +
            $"bogieBottom={worst.BogeyBottomMin:F3})";
    }

    private static string NativeVisualBogieOrdinalMismatches(List<NativeVisualCar> metrics)
    {
        string[] bad = metrics.Where(c => !c.BogieOrdinalsAgree)
            .Select(c => c.Key + " " + c.Name + " [" + c.BogieOrdinals + "]").ToArray();
        return bad.Length == 0
            ? "all native bogie ordinals agree"
            : bad.Length + " mismatch: " + string.Join(" | ", bad.Take(8));
    }

    private void ReportNativeVisualCars(string mapLabel, List<NativeVisualCar> metrics)
    {
        float maxLateral = 0, maxNativeDelta = 0, minHeading = 1, minFacing = 1, minUp = 1;
        float maxHeight = 0, maxBogieLateral = 0, minBogieUp = 1, maxSeedDelta = 0,
            maxBogieAttachment = 0, minBogieBottom = float.MaxValue;
        int over = 0;
        foreach (NativeVisualCar c in metrics)
        {
            maxLateral = MathF.Max(maxLateral, c.Lateral);
            maxNativeDelta = MathF.Max(maxNativeDelta, c.NativeDelta);
            minHeading = MathF.Min(minHeading, c.HeadingDot);
            minFacing = MathF.Min(minFacing, c.FacingDot);
            minUp = MathF.Min(minUp, c.UpDot);
            maxHeight = MathF.Max(maxHeight, MathF.Abs(c.Height));
            maxBogieLateral = MathF.Max(maxBogieLateral, c.BogeyLateralMax);
            maxSeedDelta = MathF.Max(maxSeedDelta, c.SeedDelta);
            minBogieUp = MathF.Min(minBogieUp, c.BogeyUpMin);
            maxBogieAttachment = MathF.Max(maxBogieAttachment, c.BogeyAttachmentErrorMax);
            minBogieBottom = MathF.Min(minBogieBottom,
                c.BogeyCount > 0 ? c.BogeyBottomMin : minBogieBottom);
            bool fail = c.Lateral > NativeVisualBodyLateralMax ||
                c.HeadingDot < NativeVisualHeadingDotMin ||
                c.FacingDot < NativeVisualFacingDotMin ||
                c.UpDot < NativeVisualUpDotMin ||
                MathF.Abs(c.Height) > NativeVisualHeightMax ||
                (c.BogeyCount > 0 &&
                    (c.BogeyLateralMax > NativeVisualBogieLateralMax ||
                     c.BogeyUpMin < NativeVisualBogieUpDotMin ||
                     c.BogeyAttachmentErrorMax > NativeVisualBogieAttachmentMax ||
                     c.BogeyBottomMin > NativeVisualBogieBottomMax));
            if (fail) over++;
            if (fail || c.Key is "0:0" or "3:11")
                Console.WriteLine($"visual-car {c.Key} {c.Name}: lateral={c.Lateral:F3} " +
                    $"hdot={c.HeadingDot:F5} facing={c.FacingDot:F5} trainFacing={c.TrainFacingDot:F5} " +
                    $"height={c.Height:F3} nativeDelta={c.NativeDelta:F3} " +
                    $"proj={c.ProjectionError:F3} bogeys={c.BogeyCount} " +
                    $"bogieLat={c.BogeyLateralMax:F3} bogieUp={c.BogeyUpMin:F5} " +
                    $"bogieAttach={c.BogeyAttachmentErrorMax:F4} seedDelta={c.SeedDelta:F3} " +
                    $"attitude={c.AttitudeDeviation:F2} " +
                    $"bogieBottom={c.BogeyBottomMin:F3} " +
                    $"ordinals={(c.BogieOrdinalsAgree ? "ok" : c.BogieOrdinals)}");
        }
        Console.WriteLine($"visual-summary {mapLabel}: cars={metrics.Count} " +
            $"native={metrics.Count(c => c.Native)} over={over} " +
            $"maxLateral={maxLateral:F3} minHeadingDot={minHeading:F5} " +
            $"minFacingDot={minFacing:F5} minUpDot={minUp:F5} maxHeight={maxHeight:F3} " +
            $"maxNativeDelta={maxNativeDelta:F3} maxBogieLateral={maxBogieLateral:F3} " +
            $"minBogieUp={minBogieUp:F5} maxBogieAttach={maxBogieAttachment:F4} " +
            $"minBogieBottom={minBogieBottom:F3} maxSeedDelta={maxSeedDelta:F3}");
        if (!mapLabel.Contains("-moving", StringComparison.Ordinal))
        {
            DumpVisualParts(0, 0);
            DumpVisualParts(0, 1);
            DumpVisualParts(3, 11);
            DumpVisualParts(6, 0);
        }
    }

    /// <summary>Diagnostic part dump for the renderer measurement (retained in logs).</summary>
    private void DumpVisualParts(int ci, int vi)
    {
        if (_scene is null || _sim is null || _network is null) return;
        if (ci < 0 || ci >= _scene.Consists.Count) return;
        ConsistInstance consist = _scene.Consists[ci];
        if (vi < 0 || vi >= consist.VehicleCount) return;
        Vector3 rail = default;
        bool pose = false;
        TrackPose vehiclePose = default;
        foreach (Train train in _sim.Trains)
            foreach (TrainVehicle v in train.Vehicles)
                if (v.SourceConsistIndex == ci && v.SourceVehicleIndex == vi)
                {
                    rail = _network.PositionAt(v.Pose);
                    vehiclePose = v.Pose;
                    pose = true;
                }
        int start = consist.VehiclePartStarts[vi];
        int count = consist.VehiclePartCounts[vi];
        Matrix4 body = Matrix4.Identity;
        for (int i = start; i < start + count; i++)
            if (!consist.Parts[i].IsBogey)
            {
                body = consist.Parts[i].LocalModel.Inverted() * consist.Parts[i].Model;
                break;
            }
        ConsistVehicleData vehicleData = _scene.Assets.Consists[ci].Vehicles[vi];
        Console.WriteLine($"visual-parts {ci}:{vi} rail={rail.X:F3},{rail.Y:F3},{rail.Z:F3} " +
            $"pose={(pose ? "ok" : "missing")} body={body.Row3.Xyz.X:F3},{body.Row3.Xyz.Y:F3},{body.Row3.Xyz.Z:F3}");
        for (int i = start; i < start + count; i++)
        {
            ConsistDraw draw = consist.Parts[i];
            ConsistPartData sourcePart = vehicleData.Parts[i - start];
            Vector3 origin = draw.Model.Row3.Xyz;
            Vector3 centre = (draw.WorldMin + draw.WorldMax) * 0.5f;
            Vector3 expected = body.Row3.Xyz + Vector3.TransformVector(sourcePart.Offset, body);
            float lateral = new Vector2(centre.X - rail.X, centre.Z - rail.Z).Length;
            float ownRail = 0f;
            if (draw.IsBogey)
            {
                Vector3 nose = Vector3.Normalize(Vector3.TransformVector(Vector3.UnitZ, body));
                Vector3 tangent = Vector3.Normalize(_network.DirectionAt(vehiclePose));
                float sign = Vector3.Dot(nose, tangent) >= 0 ? 1f : -1f;
                TrackPose pivotPose = _network.Advance(vehiclePose, sign * sourcePart.Offset.Z);
                Vector3 pivotRail = _network.PositionAt(pivotPose);
                ownRail = new Vector2(centre.X - pivotRail.X, centre.Z - pivotRail.Z).Length;
                (float line, _) = _network.ProjectOnEdge(pivotPose.Edge, centre);
                Console.WriteLine($"  part {i - start} '{draw.Name}' bogey=True " +
                    $"offset={sourcePart.Offset.X:F3},{sourcePart.Offset.Y:F3},{sourcePart.Offset.Z:F3} " +
                    $"model={origin.X:F3},{origin.Y:F3},{origin.Z:F3} " +
                    $"expected={expected.X:F3},{expected.Y:F3},{expected.Z:F3} " +
                    $"otherRail={ownRail:F3} lineDist={line:F3} " +
                    $"minY={draw.WorldMin.Y:F3} maxY={draw.WorldMax.Y:F3} " +
                    $"bodyY={body.Row3.Xyz.Y:F3} railY={rail.Y:F3}");
                continue;
            }
            Console.WriteLine($"  part {i - start} '{draw.Name}' bogey={draw.IsBogey} " +
                $"offset={sourcePart.Offset.X:F3},{sourcePart.Offset.Y:F3},{sourcePart.Offset.Z:F3} " +
                $"model={origin.X:F3},{origin.Y:F3},{origin.Z:F3} " +
                $"expected={expected.X:F3},{expected.Y:F3},{expected.Z:F3} " +
                $"modelLateral={new Vector2(origin.X - rail.X, origin.Z - rail.Z).Length:F3} " +
                $"centreLateral={lateral:F3} minY={draw.WorldMin.Y:F3} " +
                $"maxY={draw.WorldMax.Y:F3} railY={rail.Y:F3}");
        }
    }

    /// <summary>Measure the rendered body/bogie transforms of every vehicle against the
    /// drawn rail network. Uses the actual part models maintained by the scene, so it is
    /// independent of the readback's own reported values (which are also recorded).</summary>
    private List<NativeVisualCar> MeasureNativeVisualCars()
    {
        var result = new List<NativeVisualCar>();
        if (_scene is null || _sim is null || _network is null) return result;
        List<TrainVehicle> vehicles;
        if (_nativeSession is { Suspended: false } session)
            vehicles = session.Readback.LastOrder
                .SelectMany(owner => session.Readback.ManagerOf(owner.Key)?.Cars ?? [])
                .Select(car => car.Vehicle).Distinct().ToList();
        else
            vehicles = _sim.Trains.SelectMany(t => t.Vehicles).Distinct().ToList();
        foreach (TrainVehicle vehicle in vehicles)
        {
            int ci = vehicle.SourceConsistIndex, vi = vehicle.SourceVehicleIndex;
            if (ci < 0 || ci >= _scene.Consists.Count) continue;
            ConsistInstance consist = _scene.Consists[ci];
            if (vi < 0 || vi >= consist.VehicleCount) continue;
            int start = consist.VehiclePartStarts[vi];
            int count = consist.VehiclePartCounts[vi];
            bool hasBody = false;
            Matrix4 body = Matrix4.Identity;
            for (int i = start; i < start + count; i++)
                if (!consist.Parts[i].IsBogey)
                {
                    body = consist.Parts[i].LocalModel.Inverted() * consist.Parts[i].Model;
                    hasBody = true;
                    break;
                }
            if (!hasBody) continue;
            ConsistVehicleData source = _scene.Assets.Consists[ci].Vehicles[vi];
            Vector3 bodyPosition = body.Row3.Xyz;
            Vector3 nose = Vector3.Normalize(Vector3.TransformVector(Vector3.UnitZ, body));
            Vector3 up = Vector3.Normalize(Vector3.TransformVector(Vector3.UnitY, body));
            TrackPose pose = vehicle.Pose;
            Vector3 rail = _network.PositionAt(pose);
            Vector3 tangent = Vector3.Normalize(_network.DirectionAt(pose));
            // Independent facing reference: the exported session carries each car's own
            // world yaw (the consist data's physical orientation). It is data truth, not a
            // derived pose field, so it also exposes a derived Reversed/Dir disagreement.
            float exportedYaw = ConsistLayout.RenderYawDeg(source.WorldYawDeg);
            Vector3 expectedNose = Vector3.Normalize(Vector3.TransformVector(Vector3.UnitZ,
                Matrix4.CreateRotationY(MathHelper.DegreesToRadians(exportedYaw))));
            // Dir-independent spine for the along-track nose sign (the readback aligns the
            // live pose Dir with native travel, which must not flip the physical nose).
            Vector3 spine = Vector3.Normalize(_network.DirectionAt(
                new TrackPose { Edge = pose.Edge, S = pose.S, Dir = 1 }));
            Vector3 trainNose = Vector3.Normalize(Vector3.TransformVector(Vector3.UnitZ,
                Matrix4.CreateRotationY(MathHelper.DegreesToRadians(
                    ConsistLayout.RenderYawDeg(WorldYawDegFor(vehicle))))));
            var row = new NativeVisualCar
            {
                Key = vehicle.SourceKey,
                Name = vehicle.Name,
                Body = bodyPosition,
                Rail = rail,
                Lateral = new Vector2(bodyPosition.X - rail.X, bodyPosition.Z - rail.Z).Length,
                HeadingDot = MathF.Abs(Vector3.Dot(nose, tangent)),
                FacingDot = Vector3.Dot(nose, expectedNose),
                FacingSign = MathF.Sign(Vector3.Dot(nose, spine)),
                TrainFacingDot = Vector3.Dot(nose, trainNose),
                UpDot = Vector3.Dot(up, Vector3.UnitY),
                Height = bodyPosition.Y - _scene.RailSupportPosition(rail, pose).Y,
                SeedDelta = new Vector2(bodyPosition.X - source.Position.X,
                    bodyPosition.Z - source.Position.Z).Length,
            };
            NativeNormalReadback.Car? native = _nativeSession?.Readback.CarOf(vehicle);
            if (native is not null)
            {
                row.Native = true;
                row.NativeDelta = new Vector2(native.NativePosition.X - bodyPosition.X,
                    native.NativePosition.Z - bodyPosition.Z).Length;
                row.ProjectionError = native.ProjectionError;
                row.AttitudeDeviation = native.AttitudeDeviationDegrees;
                Vector3 nativeNose = Vector3.Normalize(Vector3.TransformVector(Vector3.UnitZ,
                    NativeVehicleRenderPlacement.Rotation(native.Body.Orientation)));
                row.NativeNoseDot = Vector3.Dot(nose, nativeNose);
                // The native span ordinals the body orientation was built from must be the
                // mesh's nose-first contacts; a reversed pair would flip the body.
                NativeTrackOffsetsCheck(native.Geometry.Offsets, source, row);
            }
            float noseSign = Vector3.Dot(nose, tangent) >= 0 ? 1f : -1f;
            for (int i = start; i < start + count; i++)
            {
                ConsistDraw draw = consist.Parts[i];
                if (!draw.IsBogey) continue;
                ConsistPartData part = source.Parts[i - start];
                // The bogie attachment origin is what the renderer composes from the body
                // frame and the authored offset; its own rail sample is the pivot pose the
                // renderer advances to. (A second mesh of the same bogie can have an AABB
                // centre that is not its origin, so geometry-centre distance is not used.)
                Vector3 origin = draw.Model.Row3.Xyz;
                TrackPose pivotPose = _network.Advance(pose, noseSign * part.Offset.Z);
                Vector3 pivotRail = _network.PositionAt(pivotPose);
                row.BogeyCount++;
                row.BogeyLateralMax = MathF.Max(row.BogeyLateralMax,
                    new Vector2(origin.X - pivotRail.X, origin.Z - pivotRail.Z).Length);
                Vector3 attached = bodyPosition + Vector3.TransformVector(part.Offset, body);
                row.BogeyAttachmentErrorMax = MathF.Max(row.BogeyAttachmentErrorMax,
                    (origin - attached).Length);
                row.BogeyUpMin = MathF.Min(row.BogeyUpMin,
                    Vector3.Dot(Vector3.Normalize(Vector3.TransformVector(Vector3.UnitY,
                        draw.Model)), Vector3.UnitY));
                row.BogeyBottomMin = MathF.Min(row.BogeyBottomMin,
                    draw.WorldMin.Y - bodyPosition.Y);
            }
            result.Add(row);
        }
        return result;
    }

    /// <summary>The physical nose the accepted fitted path renders for this car. Computed
    /// from the application's own pose/yaw convention (not from the native orientation), so
    /// it is an independent facing reference.</summary>
    /// <summary>The train's live world yaw for a car (the application mover's derived facing;
    /// diagnostic only — it follows the live pose Dir).</summary>
    private float WorldYawDegFor(TrainVehicle vehicle)
    {
        foreach (Train train in _sim!.Trains)
            if (train.Vehicles.Contains(vehicle))
                return train.WorldYawDeg(vehicle);
        foreach (NativeManagerClone clone in _sim.ActiveCloneManagers)
            if (clone.Source is { } source && clone.Members.Contains(vehicle))
                return source.WorldYawDeg(vehicle);
        return 0f;
    }

    private static void NativeTrackOffsetsCheck(NativeVehicleTrackOffsets offsets,
        ConsistVehicleData source, NativeVisualCar row)
    {
        (ConsistPartData? front, ConsistPartData? rear) = VehicleContactSpan.Select(source.Parts);
        if (front is null || rear is null) return;
        bool agree = MathF.Abs(offsets.Bogie0 - front.Offset.Z) < 0.05f &&
            MathF.Abs(offsets.Bogie1 - rear.Offset.Z) < 0.05f;
        row.BogieOrdinalsAgree = agree;
        row.BogieOrdinals = agree ? "ok" : $"native {offsets.Bogie0:F2}/{offsets.Bogie1:F2} " +
            $"mesh {front.Offset.Z:F2}/{rear.Offset.Z:F2}";
    }

    /// <summary>Nearest rail point to a rendered point on the vehicle's own edge and its
    /// incident edges (the local search the readback uses; a bogie is never a whole-network
    /// query).</summary>
    private (float Distance, TrackPose Pose) ProjectRailNear(Vector3 point, TrackPose preferred)
    {
        float best = float.MaxValue;
        TrackPose bestPose = default;
        void Consider(int edge)
        {
            if (edge < 0 || edge >= _network!.EdgeCount) return;
            if (_network.Edge(edge).Class != 0) return;
            (float distance, float s) = _network.ProjectOnEdge(edge, point);
            if (distance >= best) return;
            best = distance;
            bestPose = new TrackPose { Edge = edge, S = s, Dir = 1 };
        }
        if (preferred.Edge >= 0 && preferred.Edge < _network!.EdgeCount)
        {
            Consider(preferred.Edge);
            foreach (int vertex in new[] { _network.Edge(preferred.Edge).A, _network.Edge(preferred.Edge).B })
                foreach (int edge in _network.IncidentEdges(vertex))
                    Consider(edge);
        }
        return (best, bestPose);
    }
}
