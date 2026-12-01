using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>The port-created starter for the exact TS10 Northbay route-only domain.</summary>
internal sealed record NorthbayFreeDrive98(Guid DefinitionId, NativeTrackCoordinate FrontPlane,
    byte TrackClass, PreparedLocalVehicle98 Vehicle)
{
    internal const string MapId = "northbay-county-ts10";
    internal const string MapKuid = "44700:829045:1";
    internal const string BootstrapFile = "northbay-free-drive.json";
    internal const string BootstrapSha256 = "6271070e1d407b13506260e60dbcf4e95439668efccabfdf7724dc26f7c53b2b";
    // AuthoredRouteData exposes signed packed user/revision followed by content.
    private const string PackedRailKuid = "33632005:38241";

    internal static NorthbayFreeDrive98 Load(SceneAssets assets)
    {
        if (assets.MapId != MapId || assets.AuthoredSession is not null ||
            assets.RouteQuickDrive115 is not { RouteKuid: MapKuid } identity || assets.AuthoredRoute is not { } track)
            throw new InvalidDataException("Northbay Free Drive requires the exact route-only TS10 world.");
        identity.Validate(assets);
        string source = Path.Combine(assets.AssetsDir, "maps", MapId, BootstrapFile);
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(source, 16 * 1024, BootstrapSha256));
        var row = document.RootElement;
        if (row.GetProperty("schema").GetString() != "northbay-ts10-free-drive-bootstrap/1" ||
            row.GetProperty("routeQuickDriveIdentitySha256").GetString() != identity.Hash)
            throw new InvalidDataException("Northbay Free Drive source and loaded route identities differ.");

        var marker = row.GetProperty("spawn");
        var coordinate = new NativeTrackCoordinate(marker.GetProperty("span").GetInt32(),
            PreparedLocalVehicleStore98.Number(marker.GetProperty("distance")), marker.GetProperty("flipped").GetBoolean());
        byte trackClass = marker.GetProperty("classMarker").GetByte();
        if (!track.Links.TryGetValue(checked((uint)coordinate.Edge), out var link) || link.Kind != "tSkt" ||
            link.Kuid != PackedRailKuid || TrainSim.QuickDriveTrackClass(assets, coordinate) != trackClass)
            throw new InvalidDataException("Gossen Shed's original source rail or class differs from the loaded route.");

        var starter = row.GetProperty("starter");
        string key = PreparedLocalVehicleStore98.Text(starter, "model");
        var vehicle = assets.PreparedVehicles98.SingleOrDefault(item => item.Template.Kuid == key);
        if (vehicle is null || vehicle.ManifestSha256 != starter.GetProperty("preparedModelSha256").GetString() ||
            vehicle.Template.Spec.PreparedSteam98 is not { } steam ||
            steam.Engine.Sha256 != starter.GetProperty("engineConfigSha256").GetString() ||
            vehicle.Template.Name != starter.GetProperty("name").GetString() ||
            vehicle.Template.Offsets.FrontCoupler != PreparedLocalVehicleStore98.Number(starter.GetProperty("frontCouplerM")) ||
            vehicle.Template.Offsets.RearCoupler != PreparedLocalVehicleStore98.Number(starter.GetProperty("rearCouplerM")))
            throw new InvalidDataException("Northbay Free Drive requires the exact prepared local Garratt.");

        var actualQueues = steam.ProductTemplate(vehicle.Template.Spec).Queues;
        var expectedQueues = starter.GetProperty("productRow").GetProperty("queues").EnumerateArray().ToArray();
        if (actualQueues.Count != expectedQueues.Length || actualQueues.Where((actual, i) =>
        {
            var expected = expectedQueues[i];
            return actual.Name != expected.GetProperty("name").GetString() ||
                actual.ProductKuid != expected.GetProperty("productKuid").GetString() ||
                actual.Capacity != expected.GetProperty("capacity").GetUInt32() ||
                actual.Quantity != expected.GetProperty("quantity").GetUInt32() ||
                actual.MassPerUnit != PreparedLocalVehicleStore98.Number(expected.GetProperty("massPerUnit"));
        }).Any())
            throw new InvalidDataException("Northbay's prepared Garratt coal and water differ from their source.");
        return new(starter.GetProperty("id").GetGuid(), coordinate, trackClass, vehicle);
    }

    internal NativeQuickDrivePlacementPlan Prepare(TrainSim world, SceneAssets assets,
        IReadOnlyDictionary<string, QuickDriveVehicleTemplate> models)
    {
        if (world.Trains.Count != 0 || world.AuthoredGeometry is not { } geometry)
            throw new InvalidDataException("Northbay's starter requires a fresh empty native route-only world.");
        string originalModels = Path.Combine(assets.AssetsDir, "catalog", "quickdrive_vehicle_templates.json");
        var descriptor = new QuickDriveSavedVehicle(Vehicle.Template.Kuid, true) { LocalModelSha256 = Vehicle.ManifestSha256 };
        var definition = NativeUserConsistDefinition89.Create(DefinitionId, Vehicle.Template.Name, [descriptor],
            File.ReadAllBytes(originalModels));
        var plan = NativeQuickDrivePlacement.PrepareUser89(world, assets, definition, models, FrontPlane, true);
        // The native factory starts at the front coupler plane. Require both
        // ends to stay on the authenticated 24-inch source span.
        var centre = plan.Bindings.Single().Geometry.Coordinate;
        var route = geometry.Route.Route;
        var rear = NativeTrackTraversal.Advance(route, centre, -Vehicle.Template.Offsets.RearCoupler);
        if (plan.Origin.ClassMarker != TrackClass || centre.Edge != FrontPlane.Edge ||
            !rear.Completed || rear.Coordinate.Edge != FrontPlane.Edge)
            throw new InvalidDataException("The Garratt does not fit its authored two-foot source span.");
        return plan;
    }
}

public sealed partial class TrainzLabWindow
{
    private TrainSim? _northbayStarterWorld98;

    private void AdvanceNorthbayFreeDrive98()
    {
        if (_northbayStarterWorld98 is not { } world || _shellLoad is not null || _shellState != ShellStateKind.Driver) return;
        if (!ReferenceEquals(world, _sim) || _scene?.Assets is not { MapId: NorthbayFreeDrive98.MapId } assets)
        {
            _northbayStarterWorld98 = null;
            return;
        }
        try
        {
            var identity = assets.RouteQuickDrive115 ?? throw new InvalidDataException("Northbay lost its native route-only identity.");
            var runtime = _gslHost?.DirectSessionRuntime83?.Sessions.GetValueOrDefault(identity.RuntimeId)
                ?? throw new InvalidDataException("Northbay's native route-only rules are absent.");
            var setup = runtime.Rules.Values.Single(rule => rule.ClassName == "DriverSetupRule");
            if (setup.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)
                throw new InvalidDataException("Northbay DriverSetup failed: " + setup.LastError);
            if (setup.State != CompiledSessionRuleState83.Ended) return;

            // The original timer retires prior crew before the starting train is admitted.
            _northbayStarterWorld98 = null;
            var starter = NorthbayFreeDrive98.Load(assets);
            EnsureQuickDriveSavedConsists();
            var plan = starter.Prepare(world, assets, _quickDriveVehicleTemplates!);
            if (!TryAdmitQuickDrivePlacement(plan, out string reason))
                throw new InvalidDataException("Northbay's native Garratt placement failed: " + reason);
            var car = plan.Train.Vehicles.Single();
            if (plan.Train.Driver?.VehicleKey != car.SourceKey)
                throw new InvalidDataException("The normal QuickDrive driver did not enter the Northbay Garratt.");
            ApplyQuickDriveControlMode();
            CloseQuickDrive();
            bool keepRoaming = FreeCameraActive;
            SelectActiveTrain(world.Trains.IndexOf(plan.Train), car.SourceKey);
            if (!keepRoaming)
            {
                TeleportToConsist();
                SelectDriverCamera("Chase view");
                FrameNorthbayStartupChase98();
            }
            _sessionDirty = true;
            Console.WriteLine($"Northbay Free Drive: prepared Garratt at {starter.FrontPlane}, origin {plan.Origin.SourceSha256}.");
        }
        catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error))
        {
            _northbayStarterWorld98 = null;
            Console.Error.WriteLine("Northbay Free Drive: " + error);
            SetShellState(ShellStateKind.Error, "Northbay Free Drive setup failed: " + error.Message);
        }
    }
}
