using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

/// <summary>
/// CAB-CATALOGUE acceptance.
///
/// The reference cab is the BR HST Class 43 interior (-1:101168, class43_interior.pm,
/// 0-200 MPH speedometer serial 3/8199, two x100 kPa gauges, the 2x4 lamp plate and
/// the EMERGENCY repeater). The archive declares one interior per locomotive in its
/// config.chump; the runtime must bind that interior by vehicle kuid and must never
/// draw one locomotive's cockpit on another (the DL500 -1:101472 is not a
/// substitute).
///
/// Four scenarios exercise it, one route each because the lead vehicle differs:
///   cab-catalogue  outback            SAR 930 Class single -> -1:101472
///   cab-hst        british-midlands   BR HST Class 43     -> -1:101168
///   cab-sd40       usa-city-country   ATSF SD40-2         -> -1:101475
///   cab-freight    usa-city-country   freight consist     -> no interior, no cab
///
/// Every scenario proves: the shipped interior set is imported per asset; the
/// cockpit is bound by the leading vehicle's own kuid; the cockpit basis follows
/// the travel tangent (dot &gt; .999, the measured 90 deg error guard); the view
/// camera uses that interior's own camerade fault entry; the cockpit geometry is
/// really drawn; and the 1600x900 Internal View capture is a real interior frame
/// (not black, not flat). Measured pixels (framing, gauge face) are taken from the
/// captures by the receipt's PIL measurement, next to the same numbers for
/// build-63.
/// </summary>
public sealed partial class TrainzLabWindow
{
    private sealed record CabScenario(string Map, string ExpectedKuid, string Capture,
        string Label, bool Freight);

    private static readonly Dictionary<string, CabScenario> CabScenarios = new()
    {
        ["cab-catalogue"] = new("outback-australia", "-1:101472", "cab-catalogue",
            "SAR 930 Class single (DL500 cockpit)", false),
        ["cab-hst"] = new("british-midlands", "-1:101168", "cab-hst",
            "BR HST Class 43 (reference cab)", false),
        ["cab-sd40"] = new("usa-city-and-country", "-1:101475", "cab-sd40",
            "ATSF SD40-2", false),
        ["cab-freight"] = new("usa-city-and-country", "", "cab-freight",
            "freight consist with no declared interior", true),
    };

    /// <summary>True when the scenario name is one of this file's cases.</summary>
    public static bool IsCabScenario(string name) => CabScenarios.ContainsKey(name);

    private void BuildCabCatalogueScenario(string scenario,
        Action<string, Action?, Func<bool>?, int> queuedStep,
        Action<string> queuedClick,
        Action<string> queuedCapture,
        Action<string, Func<bool>, Func<string>?> queuedCheck,
        Action<int, string> queuedWaitFrames,
        Action<ShellStateKind, string, int> queuedWaitState)
    {
        CabScenario spec = CabScenarios[scenario];
        Camera.Pose beforeInterior=default;
        Vector3 beforeLookEye=default,beforeLookForward=default;
        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 900)
            => queuedStep(label, run, done, max);
        void Click(string id) => queuedClick(id);
        void Capture(string name) => queuedCapture(name);
        void Check(string label, Func<bool> ok, Func<string> detail)
            => queuedCheck(label, ok, detail);
        void WaitFrames(int frames, string what) => queuedWaitFrames(frames, what);
        void WaitState(ShellStateKind state, string what, int max = 2400)
            => queuedWaitState(state, what, max);

        string CapturePath(string name) =>
            Path.Combine(_options.ShellCaptureDir ?? ".", name + ".png");

        // Measured 1600x900 frame statistics (jpg/png read back through StbImage).
        (double Mean, double Std, double NonBlack, double Dark, double Mid) Measure(string path)
        {
            using FileStream fs = File.OpenRead(path);
            ImageResult img = ImageResult.FromStream(fs, ColorComponents.RedGreenBlue);
            int w = img.Width, h = img.Height;
            int y0 = (int)(h * .55);
            double sum = 0, sum2 = 0, n = 0, nonBlack = 0, dark = 0, mid = 0;
            for (int y = y0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 3;
                double l = .2126 * img.Data[i] + .7152 * img.Data[i + 1] + .0722 * img.Data[i + 2];
                sum += l; sum2 += l * l; n++;
                if (l > 8) nonBlack++;
                if (l < 40) dark++;
                if (l is >= 40 and < 160) mid++;
            }
            double mean = n > 0 ? sum / n : 0;
            double var = n > 0 ? sum2 / n - mean * mean : 0;
            return (mean, Math.Sqrt(Math.Max(0, var)), nonBlack / Math.Max(1, n),
                    dark / Math.Max(1, n), mid / Math.Max(1, n));
        }

        bool SelectConsist()
        {
            if (_sim is null || _scene is null)
                return false;
            for (int i = 0; i < _sim.Trains.Count; i++)
            {
                Train train = _sim.Trains[i];
                if (train.Vehicles.Count == 0)
                    continue;
                TrainVehicle lead = train.Vehicles[Math.Clamp(train.FrontVehicleIndex, 0,
                    train.Vehicles.Count - 1)];
                string? kuid = _scene.InteriorKuidFor(lead.Name);
                bool match = spec.Freight ? kuid is null : kuid == spec.ExpectedKuid;
                if (!match)
                    continue;
                SelectActiveTrain(i);
                return true;
            }
            return false;
        }

        string LeadName()
        {
            Train? train = ActiveShellTrain();
            if (train is null || train.Vehicles.Count == 0)
                return "";
            return train.Vehicles[Math.Clamp(train.FrontVehicleIndex, 0,
                train.Vehicles.Count - 1)].Name;
        }

        // ---- 1. the catalog carries every declared interior -------------------
        Check("CAB capture size is 1600x900",
            () => ClientSize.X == 1600 && ClientSize.Y == 900,
            () => $"{ClientSize.X}x{ClientSize.Y}");

        Step($"load the {spec.Map} driver session ({spec.Label})",
            () => BeginShellLoad(_shellMenu!.Sessions(spec.Map).First()));
        WaitState(ShellStateKind.Driver, "cab " + spec.Map, 4800);
        WaitFrames(4, "driver scene settled");

        Check("CAB the runtime catalog carries every declared interior",
            () => _scene?.Cabs is { } cabs && cabs.Interiors.Count >= 10 &&
                cabs.DeclaredInteriors.Count >= 10 &&
                cabs.DeclaredInteriors.All(cabs.IsImported),
            () =>
            {
                var cabs = _scene?.Cabs;
                if (cabs is null) return "no cab manifests in the catalog";
                return $"imported={cabs.Interiors.Count} declared={cabs.DeclaredInteriors.Count} " +
                    $"missing=[{string.Join(",", cabs.DeclaredInteriors.Where(k => !cabs.IsImported(k)))}]";
            });
        Check("CAB every imported part resolves to catalog geometry",
            () => _scene?.Cabs is { } cabs && cabs.Interiors.Values.All(c =>
                c.AssetKind == "interior" && c.PartCount > 0 && c.VertexCount > 0 &&
                c.TriangleCount > 0) && cabs.Interiors.Values.Sum(c => c.PartCount) >= 500,
            () =>
            {
                var cabs = _scene?.Cabs;
                if (cabs is null) return "no cab";
                return $"parts={cabs.Interiors.Values.Sum(c => c.PartCount)} " +
                    $"verts={cabs.Interiors.Values.Sum(c => c.VertexCount)} " +
                    $"tris={cabs.Interiors.Values.Sum(c => c.TriangleCount)} " +
                    $"perAsset=[{string.Join(",", cabs.Interiors.Values.Select(c => c.AssetKuid + ":" + c.PartCount))}]";
            });
        Check("CAB the binding table is generated from every traincar config",
            () => _scene?.Cabs is { } cabs && cabs.VehicleCount >= 300 &&
                cabs.VehiclesWithInterior >= 17 && cabs.DeclaredInteriors.Count >= 10,
            () =>
            {
                var cabs = _scene?.Cabs;
                return cabs is null ? "no binding"
                    : $"vehicles={cabs.VehicleCount} withInterior={cabs.VehiclesWithInterior} " +
                      $"without={cabs.VehicleWithoutInterior} declared={cabs.DeclaredInteriors.Count}";
            });
        Check("CAB the reference interior -1:101168 is imported with the measured mesh totals",
            () => _scene?.Cabs?.CatalogueFor("-1:101168") is { } hst &&
                hst.MainMesh == "class43_interior.pm" &&
                hst.AttachmentPointCount == 19 &&
                hst.PartCount >= 36 && hst.TriangleCount >= 1168 &&
                Math.Abs(hst.EyeLocal.X - .42f) < 1e-4f &&
                Math.Abs(hst.EyeLocal.Y - .236f) < 1e-4f &&
                Math.Abs(hst.EyeLocal.Z + .226f) < 1e-4f &&
                Math.Abs(hst.CameraYawRad) < 1e-4f &&
                Math.Abs(hst.CameraPitchRad + .157f) < 1e-4f &&
                hst.CameraEntry == "camera2",
            () =>
            {
                var hst = _scene?.Cabs?.CatalogueFor("-1:101168");
                return hst is null ? "-1:101168 not imported"
                    : $"mesh={hst.MainMesh} parts={hst.PartCount} tris={hst.TriangleCount} " +
                      $"attachments={hst.AttachmentPointCount} camera={hst.CameraEntry} " +
                      $"eye={hst.EyeLocal.X:F3},{hst.EyeLocal.Y:F3},{hst.EyeLocal.Z:F3} " +
                      $"yaw={hst.CameraYawRad:F3} pitch={hst.CameraPitchRad:F3}";
            });
        if (spec.ExpectedKuid.Length > 0)
            Check($"CAB {spec.ExpectedKuid} uses its own camera entry (not the DL500 pose)",
                () => _scene?.Cabs?.CatalogueFor(spec.ExpectedKuid) is { } cab &&
                    (spec.ExpectedKuid != "-1:101472" ||
                     (Math.Abs(cab.EyeLocal.X - .797f) < 1e-4f &&
                      Math.Abs(cab.CameraPitchRad + .085f) < 1e-4f)),
                () =>
                {
                    var cab = _scene?.Cabs?.CatalogueFor(spec.ExpectedKuid);
                    return cab is null ? "not imported"
                        : $"{cab.AssetKuid} {cab.AssetFilename} camera={cab.CameraEntry} " +
                          $"eye={cab.EyeLocal.X:F3},{cab.EyeLocal.Y:F3},{cab.EyeLocal.Z:F3} " +
                          $"yaw={cab.CameraYawRad:F3} pitch={cab.CameraPitchRad:F3} " +
                          $"textures={cab.Parts.Count}";
                });

        // ---- 2. the driven vehicle's own kuid decides the cockpit ------------
        Step($"select the {spec.Label} consist", () => SelectConsist());
        WaitFrames(3, "selected consist");
        Check("CAB the driven consist's leading vehicle is the one under test",
            () => LeadName().Length > 0 &&
                (spec.Freight
                    ? _scene?.InteriorKuidFor(LeadName()) is null
                    : _scene?.InteriorKuidFor(LeadName()) == spec.ExpectedKuid),
            () =>
            {
                string lead = LeadName();
                return $"lead='{lead}' interior={_scene?.InteriorKuidFor(lead) ?? "(none)"} " +
                    $"expected={(spec.Freight ? "(none)" : spec.ExpectedKuid)}";
            });

        // ---- 3. Internal View draws the bound cockpit ------------------------
        Click("hud-camera");
        WaitFrames(1, "camera menu");
        Check("CAB the camera menu exposes Cab interior view with the retained Internal View identity",
            () => _shellControls.FirstOrDefault(c => c.Id == "hud-view-0") is
                { Enabled: true, Text: "Cab interior view" } && DriverCameraModes[0] == "Internal View",
            () => _shellControls.FirstOrDefault(c => c.Id == "hud-view-0")?.Text ?? "missing");
        Step("retain the actual pose before native interior target selection",()=>beforeInterior=_camera!.CapturePose());
        Click("hud-view-0");
        WaitFrames(4, "internal view");
        Check("CAB Internal View publishes CAMERA_INTERNAL",
            () => _driverCameraMode == "Internal View" &&
                _cameraService.Mode == NativeCameraService.CAMERA_INTERNAL,
            () => $"mode={_driverCameraMode} owner={_cameraService.Mode}");
        Check("CAB original compiled cabin controls run on the actual selected vehicle",
            ()=>spec.Freight||(_scene?.CurrentCabView is {} view&&CabScriptUpdates>0&&CabScriptError.Length==0&&
                CabScriptVehicle==view.Host.ConsistIndex+":"+view.Host.VehicleIndex&&
                _sim!.NativeCabControls.Any(c=>c.Vehicle.SourceKey==CabScriptVehicle&&c.Source.Kuid==spec.ExpectedKuid)),
            ()=>$"updates={CabScriptUpdates} vehicle={CabScriptVehicle} lastMs={LastCabScriptMs:F3} error='{CabScriptError}'");
        Check("CAB original interior frames hide both exterior touch camera pads",
            ()=>!_shellControls.Any(c=>c.Id is "hud-free-move" or "hud-free-look"),
            ()=>$"controls={string.Join(',',_shellControls.Where(c=>c.Id.StartsWith("hud-free-")).Select(c=>c.Id))}");
        Check("CAB the internal camera uses the bound interior's own camera entry",
            () => spec.Freight
                ? !InteriorCameraActive && InteriorCameraKuid.Length == 0 &&
                  _camera!.CapturePose()==beforeInterior
                : InteriorCameraActive && InteriorCameraKuid == spec.ExpectedKuid &&
                  _scene?.Cabs?.CatalogueFor(spec.ExpectedKuid) is { } cam &&
                  Math.Abs(InteriorCameraPitchRad - cam.CameraPitchRad) < 1e-6f &&
                  Math.Abs(InteriorCameraYawOffsetRad - cam.CameraYawRad) < 1e-6f,
            () =>
            {
                var cam = _scene?.Cabs?.CatalogueFor(spec.ExpectedKuid) ;
                return $"cameraKuid='{InteriorCameraKuid}' vehicle='{InteriorCameraVehicle}' " +
                    $"pitch={InteriorCameraPitchRad:F4} yawOffset={InteriorCameraYawOffsetRad:F4} " +
                    $"assetPitch={(cam is null ? "n/a" : cam.CameraPitchRad.ToString("F4"))} " +
                    $"assetYaw={(cam is null ? "n/a" : cam.CameraYawRad.ToString("F4"))} " +
                    $"updates={InteriorCameraUpdates}";
            });

        if (!spec.Freight)
        {
            Step("drag the real interior relative-look input",()=>
            {beforeLookEye=_camera!.Position;beforeLookForward=_camera.Forward;ApplyInteriorMouseDelta(100,-40);});
            WaitFrames(4,"interior relative look survives repeated target updates");
            Check("CAB relative look changes direction without moving the source eye",
                ()=>_camera is {} camera&&(camera.Position-beforeLookEye).Length<.01f&&
                    (camera.Forward-beforeLookForward).Length>.1f&&InteriorCameraActive,
                ()=>$"eyeDelta={(_camera!.Position-beforeLookEye).Length:F6} directionDelta={(_camera.Forward-beforeLookForward).Length:F6}");
            Step("return the relative look to its source default",()=>ApplyInteriorMouseDelta(-100,40));
            WaitFrames(2,"source default look restored");
            Check("CAB the cockpit is bound by the leading vehicle's kuid",
                () => _renderer is { } r && r.CabBoundKuid == spec.ExpectedKuid &&
                    r.CabBoundVehicle == LeadName() &&
                    _scene?.PlacedCabKuid == spec.ExpectedKuid,
                () =>
                {
                    var r = _renderer;
                    return r is null ? "no renderer"
                        : $"bound='{r.CabBoundKuid}' vehicle='{r.CabBoundVehicle}' " +
                          $"scene='{_scene?.PlacedCabKuid}' lead='{LeadName()}' " +
                          $"host={r.CabHostConsistIndex}:{r.CabHostVehicleIndex}";
                });
            Check("CAB no cockpit is substituted for another vehicle's interior",
                () => _renderer is { } r && r.CabBoundKuid == spec.ExpectedKuid &&
                    (spec.ExpectedKuid == "-1:101472" || r.CabBoundKuid != "-1:101472") &&
                    _scene?.Cabs?.InteriorFor(LeadName()) == spec.ExpectedKuid,
                () =>
                {
                    var r = _renderer;
                    return r is null ? "no renderer"
                        : $"bound='{r.CabBoundKuid}' declared='{_scene?.Cabs?.InteriorFor(LeadName())}' " +
                          $"expected='{spec.ExpectedKuid}'";
                });
            Check("CAB the cockpit basis follows the travel tangent (90 deg guard)",
                () => _renderer is { } r &&
                    r.CabBasisForwardDotTravel > CabInterior.BasisForwardMinDot &&
                    r.CabBasisRightDotTravel < CabInterior.BasisRightMaxDot,
                () =>
                {
                    var r = _renderer;
                    return r is null ? "no renderer"
                        : $"forward.travel={r.CabBasisForwardDotTravel:F6} " +
                          $"(min {CabInterior.BasisForwardMinDot}) |right.travel|=" +
                          $"{r.CabBasisRightDotTravel:F6} (max {CabInterior.BasisRightMaxDot})";
                });
            Check("CAB the eye point is inside the imported interior",
                () => _scene?.CabFor(spec.ExpectedKuid) is { Visible: true } cab &&
                    _camera is not null && cab.ContainsLocal(_camera.Position),
                () =>
                {
                    var cab = _scene?.CabFor(spec.ExpectedKuid);
                    return cab is null ? "no cab"
                        : $"visible={cab.Visible} host='{cab.HostName}' " +
                          $"origin={cab.Origin} model={cab.Model.Row3.Xyz} " +
                          $"localMin={cab.LocalMin} localMax={cab.LocalMax}";
                });
            Check("CAB the cockpit geometry was actually drawn",
                () => _renderer is { } r && _scene?.CabFor(spec.ExpectedKuid) is { } cab &&
                    r.CabDrawCalls >= cab.DrawablePartCount && r.CabTrianglesDrawn > 0 &&
                    r.CabVerticesDrawn > 0,
                () =>
                {
                    var cab = _scene?.CabFor(spec.ExpectedKuid);
                    var r = _renderer;
                    return r is null || cab is null ? "no renderer/cab"
                        : $"drawCalls={r.CabDrawCalls} (parts={cab.DrawablePartCount}) " +
                          $"tris={r.CabTrianglesDrawn} verts={r.CabVerticesDrawn}";
                });
            if(spec.ExpectedKuid=="-1:101168")
                Check("CAB HST draws every original windscreen overlay at its authored20percent opacity",
                    ()=>_scene?.CabFor(spec.ExpectedKuid) is {TranslucentPartCount:3} cab &&
                        cab.Parts.Where(p=>p.BakedWindowPane).All(p=>p.Opacity==.2f&&p.Visible&&cab.DrawnMeshIds.Contains(p.MeshId))&&
                        _renderer?.CabDrawCalls==cab.DrawablePartCount,
                    ()=>$"panes={_scene?.CabFor(spec.ExpectedKuid)?.TranslucentPartCount} drawCalls={_renderer?.CabDrawCalls} "+
                        $"drawable={_scene?.CabFor(spec.ExpectedKuid)?.DrawablePartCount} "+
                        $"drawn=[{string.Join(',',_scene?.CabFor(spec.ExpectedKuid)?.DrawnMeshIds??new HashSet<int>())}]");
            Step("record the cockpit binding metrics", () =>
            {
                var cab = _scene?.CabFor(spec.ExpectedKuid);
                var r = _renderer;
                if (cab is null || r is null) return;
                _shellConsumerLog.Add(
                    $"cab: bound={r.CabBoundKuid} vehicle='{r.CabBoundVehicle}' " +
                    $"parts={cab.DrawablePartCount} camera={cab.CameraEntry} " +
                    $"eye={cab.EyeLocal.X:F3},{cab.EyeLocal.Y:F3},{cab.EyeLocal.Z:F3} " +
                    $"yaw={cab.CameraYawRad:F4} pitch={cab.CameraPitchRad:F4} " +
                    $"basis.forward={r.CabBasisForwardDotTravel:F6} " +
                    $"basis.right={r.CabBasisRightDotTravel:F6} " +
                    $"view.pitch={_camera!.Pitch:F4} view.yaw={_camera.Yaw:F4}");
            });
        }
        else
        {
            Check("CAB a vehicle that declares no interior draws no cockpit",
                () => _renderer is { } r && r.CabDrawCalls == 0 &&
                    r.CabTrianglesDrawn == 0 && r.CabBoundKuid.Length == 0 &&
                    r.CabNoInteriorReason.Contains("declares no interior") &&
                    _scene?.PlacedCabKuid.Length == 0 &&
                    _scene?.CabNoInteriorDeclared == true,
                () =>
                {
                    var r = _renderer;
                    return r is null ? "no renderer"
                        : $"drawCalls={r.CabDrawCalls} bound='{r.CabBoundKuid}' " +
                          $"reason='{r.CabNoInteriorReason}' " +
                          $"sceneDeclared={_scene?.CabNoInteriorDeclared}";
                });
            Check("CAB the freight view is not the DL500 cockpit",
                () => _renderer is { } r && r.CabDrawCalls == 0 &&
                    r.CabBoundKuid != "-1:101472",
                () => $"drawCalls={_renderer?.CabDrawCalls} bound='{_renderer?.CabBoundKuid}'");
        }

        Step("retain actual original compiled cabin and per-car control state",()=>
        {
            if(spec.Freight)return;
            string directory=_options.ShellCaptureDir??throw new InvalidOperationException("Cab evidence directory required.");
            var state=_sim!.NativeCabControls.Single(c=>c.Vehicle.SourceKey==CabScriptVehicle).Capture();
            File.WriteAllText(Path.Combine(directory,spec.Capture+"-source-controls.json"),
                System.Text.Json.JsonSerializer.Serialize(new{CabScriptVehicle,CabScriptUpdates,CabScriptError,LastCabScriptMs,state},
                    new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
        });
        Capture(spec.Capture + "-internal-view");
        WaitFrames(3, "internal view capture flush");
        Step("capture the actual original cab viewport",()=>
        {
            string directory=_options.ShellCaptureDir??throw new InvalidOperationException("Cab reference capture directory required.");
            CaptureShellReferenceFrame(Path.Combine(directory,spec.Capture+"-internal-native.png"),3020,1440,
                ()=>{BuildLampDraws();_renderer!.Draw(_scene!,_camera!,3020f/1440,_wireframe,_debugFlat,_lampDraws);},
                ()=>DrawNativeDriverHud(3020,1440));
        });

        // ---- 4. the captured frame is a real interior frame ------------------
        Check("CAB the 1600x900 Internal View capture exists",
            () => File.Exists(CapturePath(spec.Capture + "-internal-view")),
            () => CapturePath(spec.Capture + "-internal-view"));
        Step("record the Internal View capture metrics", () =>
        {
            string path = CapturePath(spec.Capture + "-internal-view");
            if (!File.Exists(path)) return;
            (double mean, double std, double nonBlack, double dark, double mid) = Measure(path);
            _shellConsumerLog.Add(
                $"cab capture: {spec.Capture}-internal-view mean={mean:F2} std={std:F2} " +
                $"nonBlack={nonBlack:F4} dark={dark:F4} mid={mid:F4}");
        });
        if(!spec.Freight)Check("CAB the Internal View frame is not black and not flat",
            () =>
            {
                string path = CapturePath(spec.Capture + "-internal-view");
                if (!File.Exists(path)) return false;
                (double mean, double std, double nonBlack, _, _) = Measure(path);
                return mean is > 12 and < 220 && nonBlack > .5 && std > 15;
            },
            () =>
            {
                string path = CapturePath(spec.Capture + "-internal-view");
                if (!File.Exists(path)) return "capture missing";
                (double mean, double std, double nonBlack, double dark, double mid) = Measure(path);
                return $"mean={mean:F2} std={std:F2} nonBlack={nonBlack:F4} " +
                    $"dark={dark:F4} mid={mid:F4}";
            });

        if(!spec.Freight)
        {
            bool pickedControl=false,notifiedControl=false,releasedControl=false,physicalControl=false;
            string pointerDetail="not run";
            Step("operate a visible original cab control through the real pointer router",()=>
            {
                var owner=_scene!.CurrentCabView!.Controls!;
                var cab=_scene.CabFor(owner.Source.Kuid)!;
                Matrix4 projection=_camera!.ViewMatrix*_camera.ProjectionMatrix((float)ClientSize.X/ClientSize.Y);
                var candidates=new List<(Vector2 Point,CabControlRuntime.Control Control)>();
                foreach(var part in cab.Parts)
                {
                    if(part.ControlName is not {} name||!owner.Controls.TryGetValue(name,out var c)||
                        (!c.PointerInteractive&&c.CollisionParent is null))continue;
                    var mesh=part.SourceGeometry;
                    Vector3 Vertex(uint index){int at=(int)index*TrainzLab.Assets.MeshData.VertexStrideFloats;return new(mesh.Vertices[at],mesh.Vertices[at+1],mesh.Vertices[at+2]);}
                    for(int index=0;index+2<mesh.Indices.Length;index+=3)
                    {
                        Vector3 center=(Vertex(mesh.Indices[index])+Vertex(mesh.Indices[index+1])+Vertex(mesh.Indices[index+2]))/3;
                        Vector4 clip=Vector4.TransformRow(Vector4.TransformRow(new(center,1),part.Model),projection);
                        if(clip.W<=0)continue;
                        Vector2 pixel=new((clip.X/clip.W+1)*ClientSize.X*.5f,(1-clip.Y/clip.W)*ClientSize.Y*.5f);
                        if(pixel.X<4||pixel.Y<4||pixel.X>=ClientSize.X-4||pixel.Y>=ClientSize.Y-4||
                            UiControlAt(pixel/(_ui?.Scale??1f)) is not null)continue;
                        if(TryPickCabControl(pixel,owner,out var selected)&&selected is not null&&selected.MouseSpeed!=0)
                            candidates.Add((pixel/(_ui?.Scale??1f),selected));
                    }
                }
                var choice=candidates.Where(x=>x.Control.Name is "throttle_lever" or "reverser_lever")
                    .OrderBy(x=>x.Control.Name=="throttle_lever"?0:1).FirstOrDefault();
                if(choice.Control is null){pointerDetail=$"no unoccluded source control; triangles={cab.TriangleCount}";return;}
                var control=choice.Control;float previous=control.Target;
                var saved=owner.Capture();int notifications=CabPointerNotifications;
                _uiFixturePointer=choice.Point;_uiFixtureDown=true;HandleUiPointer(choice.Point,true,true);
                pickedControl=ReferenceEquals(_cabPointerControl,control)&&control.Pressed;
                float goal=previous<(control.Minimum+control.Maximum)*.5f?control.Maximum:control.Minimum;
                float delta=(goal-control.Value)/(-.003f*control.MouseSpeed);
                Vector2 dragged=choice.Point+new Vector2(0,delta/(_ui?.Scale??1f));
                _uiFixturePointer=dragged;HandleUiPointer(dragged,false,true);
                notifiedControl=CabPointerNotifications>notifications&&control.Target!=previous&&CabScriptError.Length==0;
                string engineKey=control.Name=="reverser_lever"?"reverser":"throttle";
                var physical=_sim!.GetNativeEngineSetting(owner.Vehicle,engineKey);
                physicalControl=physical.HasValue&&MathF.Abs(physical.Value-goal)<.0001f;
                _uiFixtureDown=false;HandleUiPointer(dragged,false,false);
                releasedControl=_cabPointerControl is null&&!control.Pressed;
                pointerDetail=$"control={control.Name} candidates={candidates.Count} target={control.Target} goal={goal} nativeSetting={engineKey} value={physical.Value} status={physical.Status} callbacks={CabPointerNotifications-notifications} error='{CabScriptError}'";
                owner.Restore(saved);
                _gslHost!.OriginalCabUserControl(owner.Vehicle.SourceKey,control.Name,previous);
                _uiFixturePointer=null;_uiFixtureDown=null;
            });
            Check("CAB pointer picks actual placed source control triangles",()=>pickedControl,()=>pointerDetail);
            Check("CAB pointer drag invokes original compiled UserSetControl",()=>notifiedControl,()=>pointerDetail);
            Check("CAB original pointer gesture commits the corresponding physical engine setting",()=>physicalControl,()=>pointerDetail);
            Check("CAB releasing the pointer clears the held control",()=>releasedControl,()=>pointerDetail);
        }

        if(!spec.Freight)
        {
            Step("open the actual QuickDrive control page",()=>
            {
                OpenQuickDriveOptions();
                if(_quickDriveTipOpen)AcceptQuickDriveTip();
            });
            WaitFrames(2,"QuickDrive control page");
            Click("quick-tab-0");Click("quick-cab");Click("quick-ok");
            Check("CAB QuickDrive acceptance commits realistic mode to the actual world",
                ()=>!_quickDriveOpen&&_sim!.NativeDriverMode==1&&QuickDriveControlMode==1,
                ()=>$"open={_quickDriveOpen} world={_sim!.NativeDriverMode} selected={QuickDriveControlMode}");
            Step("advance actual native realistic-mode and local-driver owners",()=>ResumeShell("cab source sound admission"));
            Step("wait for actual source cab eligibility",done:()=>_scene?.CurrentCabView?.Controls is{} controls&&
                _sim!.NativeCabSoundsEligible(controls.Vehicle),max:1200);
            Step("exercise a source-local cab sound through actual compiled control callbacks",()=>
            {
                PauseShell("cab source sound acceptance");
                BindOriginalCabSounds();
                var owner=_scene!.CurrentCabView!.Controls!;
                var control=owner.Controls["throttle_lever"];var saved=owner.Capture();float previous=control.Target;
                var player=_cabSoundPlayer??throw new InvalidDataException("No normal cab sound owner.");
                var source=_cabSoundSources!.Interiors[owner.Source.Kuid];
                var row=source.Match(control.Name,"change-notch")??throw new InvalidDataException("No source throttle sound row.");
                string sample=source.Samples[row.Sample].Id;long before=player.EventSequence;
                RecordShellCheck("CAB source parent acquires actual local manual-mode ownership",
                    _sim!.NativeCabSoundsEligible(owner.Vehicle),null);
                float goal=previous<(control.Minimum+control.Maximum)*.5f?control.Maximum:control.Minimum;
                // UserSetControl observes the original control's current raw
                // value. As in HandleCabControlPointer, first run the source
                // mouse operator, then notify the actual compiled cabin.
                control.ApplyPointerDelta((goal-control.Value)/(-.003f*control.MouseSpeed));
                _gslHost!.OriginalCabUserControl(owner.Vehicle.SourceKey,control.Name,control.Target);
                var physical=_sim.GetNativeEngineSetting(owner.Vehicle,"throttle");
                _gslHost.UpdateOriginalCab(owner.Vehicle.SourceKey);
                RecordShellCheck("CAB original mouse operator and compiled callback play the exact recording and commit physical throttle",
                    physical.HasValue&&MathF.Abs(physical.Value-goal)<.0001f&&
                    player.Receipts.Any(r=>r.Sequence>before&&r.Control==control.Name&&r.Event=="change-notch"&&r.Sample==sample&&r.Played),
                    System.Text.Json.JsonSerializer.Serialize(new{sample,goal,physical,before,after=player.EventSequence,events=player.Receipts.Where(r=>r.Sequence>before).ToArray(),CabScriptError}));
                owner.Restore(saved);
                _gslHost.OriginalCabUserControl(owner.Vehicle.SourceKey,control.Name,previous);
            });
            Step("reopen QuickDrive from its committed world mode",()=>OpenQuickDriveOptions());
            WaitFrames(2,"QuickDrive current realistic mode");
            Check("CAB a fresh QuickDrive page reads the committed control mode",
                ()=>QuickDriveControlMode==1,()=>QuickDriveControlMode.ToString());
            Click("quick-tab-0");Click("quick-dcc");Click("quick-ok");
            Step("advance original DCC mode policy",()=>ResumeShell("cab return to DCC"));
            Step("wait for original DCC cab-sound exclusion",done:()=>_scene?.CurrentCabView?.Controls is{} controls&&
                !_sim!.NativeCabSoundsEligible(controls.Vehicle),max:1200);
            Check("CAB QuickDrive DCC acceptance commits world mode and retires realistic sound eligibility",
                ()=>_sim!.NativeDriverMode==0&&QuickDriveControlMode==0&&
                    !_sim.NativeCabSoundsEligible(_scene!.CurrentCabView!.Controls!.Vehicle),
                ()=>$"world={_sim!.NativeDriverMode} selected={QuickDriveControlMode}");
        }

        // ---- 5. outside Internal View the cockpit is not drawn ---------------
        Step("return to Chase", () => SelectDriverCamera("Chase view"));
        WaitFrames(3, "chase after internal view");
        Check("CAB the cockpit is absent from Chase view",
            () => _renderer is { CabDrawCalls: 0, CabTrianglesDrawn: 0 } &&
                _driverCameraMode == "Chase view" && !InteriorCameraActive,
            () => $"drawCalls={_renderer?.CabDrawCalls} tris={_renderer?.CabTrianglesDrawn} " +
                  $"mode={_driverCameraMode} interiorCamera={InteriorCameraActive}");
        Capture(spec.Capture + "-chase");
        WaitFrames(3, "chase capture flush");
        if(!spec.Freight)Check("CAB the two views are different frames",
            () =>
            {
                string a = CapturePath(spec.Capture + "-internal-view");
                string b = CapturePath(spec.Capture + "-chase");
                if (!File.Exists(a) || !File.Exists(b)) return false;
                (double meanA, double stdA, _, _, _) = Measure(a);
                (double meanB, double stdB, _, _, _) = Measure(b);
                return Math.Abs(meanA - meanB) > .5 || Math.Abs(stdA - stdB) > .5;
            },
            () =>
            {
                string a = CapturePath(spec.Capture + "-internal-view");
                string b = CapturePath(spec.Capture + "-chase");
                if (!File.Exists(a) || !File.Exists(b)) return "capture missing";
                (double meanA, double stdA, _, _, _) = Measure(a);
                (double meanB, double stdB, _, _, _) = Measure(b);
                return $"internal mean={meanA:F2} std={stdA:F2} | " +
                       $"chase mean={meanB:F2} std={stdB:F2}";
            });

        // ---- 6. back in the seat, still drawing -----------------------------
        Step("select Internal View while the real session is paused", () =>
        {PauseShell("cab paused target regression");SelectDriverCamera("Internal View");});
        WaitFrames(4, "second internal view");
        Check("CAB the cockpit redraws after returning to Internal View",
            () => spec.Freight
                ? _renderer is { CabDrawCalls: 0 }
                : _scene?.CabFor(spec.ExpectedKuid) is { Visible: true } &&
                  _renderer is { CabDrawCalls: > 0 },
            () => spec.Freight
                ? $"freight drawCalls={_renderer?.CabDrawCalls}"
                : $"bound='{_renderer?.CabBoundKuid}' visible={_scene?.CabFor(spec.ExpectedKuid)?.Visible} " +
                  $"drawCalls={_renderer?.CabDrawCalls}");
        Capture(spec.Capture + "-internal-view-2");
        WaitFrames(3, "second internal capture flush");
        if(!spec.Freight)Step("ordinary save retains exact interior look owner",()=>
        {
            ApplyInteriorMouseDelta(73,-29);UpdateInteriorCamera();
            float yaw=_interiorLookYaw,pitch=_interiorLookPitch;string? target=_interiorLookTarget;
            Vector3 eye=_camera!.Position,forward=_camera.Forward;
            bool saved=SaveShellSession();
            RecordShellCheck("CAB ordinary save captures actual relative look",saved,_shellMessage);
            if(!saved)throw new InvalidDataException(_shellMessage);
            ApplyInteriorMouseDelta(-191,83);UpdateInteriorCamera();
            var old=_sim;LoadShellSession();
            RecordShellCheck("CAB ordinary load replaces world and restores original relative look",
                !ReferenceEquals(old,_sim)&&_interiorLookTarget==target&&_interiorLookYaw==yaw&&_interiorLookPitch==pitch&&
                (_camera.Position-eye).Length<.01f&&(_camera.Forward-forward).Length<.00001f,_shellMessage);
        });
    }
}
