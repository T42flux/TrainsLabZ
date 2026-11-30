using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Explicit port-created fleet, not a claimed recovered authored profile.
/// Each locomotive starts at an exact named source TrackMark coordinate; native
/// placement factories own its geometry, controls, identities and save lineage.</summary>
internal static class RosworthFreeDrive922
{
    internal const string SessionId="port-free-drive:rosworth-vale-sp2:class55-class47";
    internal static readonly (string Model,string Name,string Trackmark,Guid Id)[] Fleet=[
        ("-1:100029","BR Class 55 Deltic","Rosworth Platform 1 E S",Guid.Parse("d2446ea0-e974-4922-9568-daff6dc49220")),
        ("79563:1185","BR Class 47 blue","Rosworth Platform 2 W S",Guid.Parse("d2446ea0-e974-4922-9568-daff6dc49221")),
        ("79563:1226","BR Class 47 silver roof","Rosworth Goods 2",Guid.Parse("d2446ea0-e974-4922-9568-daff6dc49222"))];
}

public sealed partial class TrainzLabWindow
{
    private bool _seedRosworthPending922;

    private static TracksideObject FindRosworthFleetTrackmark98(IReadOnlyList<TracksideObject> tracks,
        NativeMapNameSource names, string trackmark)
        => tracks.Single(t => t.Kind == "trackmark" && names.TryActor("route:" + t.Id, out var named) &&
            named.Name == trackmark);

    private Camera? TryPreviewRosworthFleetView98(Scene prepared, Camera current)
    {
        var assets = prepared.Assets;
        var entry = RosworthFreeDrive922.Fleet[0];
        if (assets.AuthoredRoute is not { } authored || RosworthPlacementAssets97f11.TryGet(assets) is not { } placement ||
            !placement.Models.TryGetValue(entry.Model, out var model)) return null;

        try
        {
            string map = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
            var marker = FindRosworthFleetTrackmark98(TracksideObjectSource.Load(map, authored).Objects,
                NativeMapNameSource.Load(map), entry.Trackmark);
            var route = NativeSourceSplineGeometry.RequireCurrentSourceBinding93(assets).Route;
            var offsets = model.Offsets;
            var centre = NativeQuickDrivePlacement.FactoryCoordinates(route, marker.Coordinate,
                [offsets], [model.Spec.MaxCouplerGap])[0];
            var frontCoordinate = NativeTrackTraversal.Advance(route, centre, offsets.FrontCoupler);
            var rearCoordinate = NativeTrackTraversal.Advance(route, centre, -offsets.RearCoupler);
            if (!frontCoordinate.Completed || !rearCoordinate.Completed) return null;

            var front = route.SamplePoint(frontCoordinate.Coordinate);
            var rear = route.SamplePoint(rearCoordinate.Coordinate);
            var target = NativeCarPositionWorldPoint89.RenderTarget(NativeCarPositionWorldPoint89.OnTrack(
                front, rear, offsets.FrontCoupler, offsets.FrontCoupler + offsets.RearCoupler));
            // Prewarm uses the source body axis. Live Chase still resolves its
            // heading through the admitted train's directed network endpoint.
            var axis = NativeVehicleRenderPlacement.ToRender(NativePortDirection.Difference(front.Coordinates, rear.Coordinates));
            if (!float.IsFinite(axis.LengthSquared) || axis.LengthSquared == 0f ||
                !float.IsFinite(target.X) || !float.IsFinite(target.Y) || !float.IsFinite(target.Z)) return null;
            var preview = new Camera(current.Position, current.Yaw, current.Pitch)
            {
                Up = current.Up, Near = current.Near, Far = current.Far,
                FovDegrees = current.FovDegrees, Zoom = current.Zoom,
                StableTransitionView93 = current.StableTransitionView93
            };
            preview.TeleportTo(target, Vector3.Normalize(axis) * 28 + Vector3.UnitY * 11);
            return preview;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or InvalidOperationException or
            UnauthorizedAccessException or NotSupportedException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private void AdvanceRosworthFreeDrive922()
    {
        if(!_seedRosworthPending922||_shellLoad is not null||_shellState!=ShellStateKind.Driver)return;
        if(_scene?.Assets.MapId!=NativeRouteContent111.Rosworth){_seedRosworthPending922=false;return;}
        var identity=_scene.Assets.RouteQuickDrive115??throw new InvalidDataException("Free Drive lost its generated route domain.");
        var session=_gslHost?.DirectSessionRuntime83?.Sessions.GetValueOrDefault(identity.RuntimeId)??throw new InvalidDataException("Free Drive source constructor is absent.");
        var setup=session.Rules.Values.Single(r=>r.ClassName=="DriverSetupRule");
        if(setup.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)throw new InvalidDataException("Free Drive original DriverSetup did not complete: "+setup.LastError);
        if(setup.State!=CompiledSessionRuleState83.Ended)return;
        if(FleetPrewarmHolds97f13())return; // build97-fix13: fleet textures decoded on workers first (bounded, world visible)
        // The genuine DriverSetup zero-delay Timer first removes the old crew.
        // Seed after that source checkpoint, never before its delayed cleanup or
        // by suppressing/removing the original rule. Restore never enters here.
        _seedRosworthPending922=false;
        try
        {
            SeedRosworthFreeDrive922();
#if !TRAINZLAB_ANDROID
            _collectColdSourceWorld922=true;
#else
            // build97-fix13: the cold load already compacted before the first Driver frame. A second forced blocking
            // compaction here froze the visible world right after the trains appeared (Mono collects the whole heap);
            // the seed's short-lived catalogues are left to the normal collector.
#endif
        }
        catch(Exception error)when(error is InvalidDataException or InvalidOperationException or NotSupportedException)
        {Console.Error.WriteLine("free-drive922: "+error);SetShellState(ShellStateKind.Error,"Free Drive setup failed: "+error.Message);}
    }
    private void SeedRosworthFreeDrive922()
    {
        var assets=_scene?.Assets??throw new InvalidOperationException("Free Drive requires its loaded route.");
        if(assets.MapId!=NativeRouteContent111.Rosworth||assets.RouteQuickDrive115 is null||_sim is null||_nativeSession is null||_sim.Trains.Count!=0)
            throw new InvalidDataException("Rosworth fleet must seed only a fresh, empty native route-only world.");
        using var seedTiming = new LoadTiming("Rosworth Free Drive fleet");
        using var sharedNames = PreparedGeometry97f11.ShareMapNames(assets);
        EnsureQuickDriveSavedConsists();var names=NativeMapNameSource.Load(Path.Combine(assets.AssetsDir,"maps",assets.MapId));
        var tracks=TracksideObjectSource.Load(Path.Combine(assets.AssetsDir,"maps",assets.MapId),assets.AuthoredRoute??throw new InvalidDataException("Free Drive has no original route.")).Objects;
        var prepared = RosworthPlacementAssets97f11.TryGet(assets);
        var models = prepared?.Identity ?? new NativeUserConsistDefinition89.ExactModelCatalog97f11(
            File.ReadAllBytes(Path.Combine(assets.AssetsDir,"catalog","quickdrive_vehicle_templates.json")));
        using var roster=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"catalog","quickdrive_driver_assets.json")));
        var sourceDrivers=roster.RootElement.GetProperty("drivers").EnumerateArray().OrderBy(d=>d.GetProperty("order").GetInt32()).Take(RosworthFreeDrive922.Fleet.Length).ToArray();
        if(sourceDrivers.Length!=RosworthFreeDrive922.Fleet.Length)throw new InvalidDataException("Free Drive source driver roster is incomplete.");
        // All three parked cars use the same bound rail graph before the
        // next world step. Their admission leaves the rail geometry intact.
        var seedRailPoses = NativeRailPoseMap.ReuseStartup97f11 && PreparedGeometry97f11.IsImmutableDriver(assets) &&
            _sim.AuthoredGeometry is { } geometry
                ? _nativeSession.Readback.StartupRailPoses98(assets, _sim.Network, geometry.Route.Route)
                    ?? new NativeRailPoseMap(assets, _sim.Network, geometry.Route.Route)
                : null;
        int driverIndex=0;
        foreach(var entry in RosworthFreeDrive922.Fleet)
        {
            var marker=FindRosworthFleetTrackmark98(tracks,names,entry.Trackmark);
            var definition=NativeUserConsistDefinition89.Create(entry.Id,entry.Name,[new(entry.Model,true)],models);
            _quickDrivePlacementUser89=definition;_quickDrivePlacementConsist=new("",definition.Name,definition.Vehicles,definition.DefinitionSha256);
            _quickDrivePlacementForward=true;_quickDrivePlacementWorld=_sim;
            CreateQuickDriveConsist(marker.Coordinate, seedRailPoses);
            if(_quickDriveLastPlacedTrain is null||_quickDriveLastPlacedCars.Count!=1||_quickDriveLastPlacedCars[0].Spec.Traincar!=entry.Model)
                throw new InvalidDataException("Free Drive source fleet placement was not committed: "+entry.Model);
            if(_quickDriveLastPlacedTrain.Driver is null)
            {
                var host=_gslHost??throw new InvalidOperationException("Free Drive source driver host is absent.");
                string kuid=sourceDrivers[driverIndex].GetProperty("kuid").GetString()!;
                var actor=_sim.NativeDrivers.Drivers.FirstOrDefault(d=>d.Kuid==kuid&&d.VehicleKey is null);
                if(actor is null&&!host.CreateDriver(kuid,out actor,out string? createError))throw new InvalidOperationException(createError??"Free Drive source driver creation refused.");
                if(!host.SetDriverLocation(actor!,_quickDriveLastPlacedCars[0].SourceKey,out string? locationError))throw new InvalidOperationException(locationError??"Free Drive source driver location refused.");
            }
            if(_quickDriveLastPlacedTrain.Driver?.VehicleKey!=_quickDriveLastPlacedCars[0].SourceKey)throw new InvalidDataException("Free Drive driver is not associated with its physical locomotive.");
            driverIndex++;
        }
        _quickDrivePlacementUser89=null;_quickDrivePlacementConsist=null;_quickDrivePlacementWorld=null;
        ApplyQuickDriveControlMode();
        CloseQuickDrive();
        bool keepRoaming925=FreeCameraActive;
        SelectActiveTrain(0,_sim.Trains[0].Vehicles[0].SourceKey);
        if(!keepRoaming925){TeleportToConsist();SelectDriverCamera("Chase view");}
        if (Environment.GetEnvironmentVariable("TRAINZLAB_ROSWORTH_PRIME_SCENERY97F11") != "0" &&
            PreparedGeometry97f11.IsImmutableDriver(assets) && _scene is { } scene && _renderer is { } renderer &&
            _camera is { } camera && ClientSize.X > 0 && ClientSize.Y > 0)
        {
            using var admission = new LoadTiming("initial fleet view scenery admission");
            if (!keepRoaming925) renderer.BeginFleetSceneryView98(camera);
            renderer.PrepareInitialScenery97f11(scene, camera, ClientSize.X / (float)ClientSize.Y);
        }
        Console.WriteLine("free-drive922: three native source locomotives seeded; port-created user definitions, original route/vehicle identities retained");
    }
}
