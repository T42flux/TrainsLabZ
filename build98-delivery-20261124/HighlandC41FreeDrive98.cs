using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>A private route-only starter derived from the first two Steaming Chips placements.</summary>
internal sealed record HighlandC41FreeDrive98(NativeTrackCoordinate FrontPlane, byte TrackClass,
    IReadOnlyList<PreparedLocalVehicle98> Vehicles, IReadOnlyList<NativeTrackCoordinate> ExpectedCentres)
{
    internal const string BootstrapFile = "highland-c41-free-drive.json";
    internal const string BootstrapSha = "557943d8b3d02c51945d50e456bdc161525b391950a3beffcec325fe25ee458f";
    private const string EmptyRouteTrainBankSha = "86ac38c676c6d547ba1957a08f8e131ea398b54505f7a6e08bd1885a0442abc1";
    private static readonly Guid DefinitionId = Guid.ParseExact(BootstrapSha[..32], "N");

    private static string MapDirectory(SceneAssets assets) => Path.Combine(assets.AssetsDir, "maps", HighlandProfile4Placement98.Map);

    internal static bool HasBootstrap(SceneAssets assets) => assets.MapId == HighlandProfile4Placement98.Map &&
        assets.AuthoredSession is null && File.Exists(Path.Combine(MapDirectory(assets), BootstrapFile));

    internal static HighlandC41FreeDrive98 Load(SceneAssets assets)
    {
        if (assets.MapId != HighlandProfile4Placement98.Map || assets.AuthoredSession is not null ||
            assets.RouteQuickDrive115 is not { RouteKuid: HighlandProfile4Placement98.RouteKuid } identity ||
            assets.AuthoredRoute is not { Sha256: HighlandProfile4Placement98.TrackSha } track)
            throw new InvalidDataException("The C-41 starter requires the exact TRS22 Highland route-only world.");
        identity.Validate(assets);
        string map = MapDirectory(assets);
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(map, BootstrapFile), 8192, BootstrapSha));
        var row = document.RootElement;
        if (row.GetProperty("schema").GetString() != "trainzlab-highland-c41-free-drive-source/1" ||
            row.GetProperty("map").GetString() != identity.MapId || row.GetProperty("routeKuid").GetString() != identity.RouteKuid ||
            row.GetProperty("trackSha256").GetString() != identity.RouteSha256 ||
            row.GetProperty("donorSha256").GetString() != AssetLoader.HighlandC41DonorSha98 ||
            row.GetProperty("routeTrainBank").GetProperty("sha256").GetString() != EmptyRouteTrainBankSha)
            throw new InvalidDataException("The C-41 starter receipt does not match its source route.");
        byte[] trainBank = PreparedLocalVehicleStore98.Read(Path.Combine(map, "native-source", "route", "mapfile.trc"),
            32, EmptyRouteTrainBankSha);
        if (trainBank.Length != 32) throw new InvalidDataException("The source Highland route train bank must be empty.");

        var marker = row.GetProperty("track");
        var factory = row.GetProperty("factory");
        var anchor = new NativeTrackCoordinate(marker.GetProperty("span").GetInt32(),
            factory.GetProperty("frontPlaneDistance").GetSingle(), factory.GetProperty("flipped").GetBoolean());
        byte classMarker = marker.GetProperty("currentQuickDriveClassByte").GetByte();
        if (!track.Links.TryGetValue(checked((uint)anchor.Edge), out var link) || link.Kind != "tSkt" || link.Kuid != "-1:101038" ||
            link.RecordOffset != marker.GetProperty("graphTagOffset").GetInt32() ||
            TrainSim.QuickDriveTrackClass(assets, anchor) != classMarker)
            throw new InvalidDataException("The C-41 starter rail or its current placement class differs from the retained source.");

        string session = Path.Combine(map, "sessions", "steaming-chips");
        var provenance = row.GetProperty("sourceProfile");
        string profileKuid = PreparedLocalVehicleStore98.Text(provenance, "kuid");
        var profile = HighlandProfile4Placement98.Read(identity.MapId, identity.RouteKuid, profileKuid, track,
            PreparedLocalVehicleStore98.Read(Path.Combine(session, "profile.dat"), 57032, HighlandProfile4Placement98.ProfileSha),
            PreparedLocalVehicleStore98.Read(Path.Combine(session, "entry.json"), 512 * 1024, HighlandProfile4Placement98.EntrySha));
        var manager = profile.Trains[0];
        if (manager.ManagerId != provenance.GetProperty("managerId").GetUInt32() || manager.LeadActor != profile.DriverActor)
            throw new InvalidDataException("The C-41 provenance no longer names the authored lead manager.");

        string[] models = ["43955:10150", "43955:10151"];
        var vehicles = new PreparedLocalVehicle98[models.Length];
        var centres = new NativeTrackCoordinate[models.Length];
        for (int i = 0; i < models.Length; i++)
        {
            var saved = manager.Vehicles[i];
            var expected = row.GetProperty("cars")[i];
            if (saved.Actor != expected.GetProperty("actorId").GetUInt32() || saved.Coordinate.Edge != anchor.Edge ||
                saved.Coordinate.Distance != expected.GetProperty("distance").GetSingle() || !saved.Coordinate.Flipped || saved.Reversed ||
                saved.FrontConnected != (i > 0) || !saved.RearConnected ||
                PreparedLocalVehicleStore98.Hash(saved.MovementSource.Span) != expected.GetProperty("movementSha256").GetString())
                throw new InvalidDataException("The C-41 pair differs from its saved profile movement records.");
            var vehicle = assets.PreparedVehicles98.SingleOrDefault(item => item.Template.Kuid == models[i]);
            if (vehicle is null || vehicle.Resource != saved.Resource || vehicle.ManifestSha256 != AssetLoader.HighlandC41DonorSha98 ||
                vehicle.Template.Spec.Powered != (i == 0) || vehicle.Template.Spec.Engine is not { } engine ||
                (i == 0 ? engine.Sha256 != HighlandProfile4Placement98.C41EngineSha : engine.Kuid != "-1:42004201") ||
                vehicle.Template.Spec.MaxCouplerGap != factory.GetProperty("portDefaultCouplerGapMetres").GetSingle())
                throw new InvalidDataException("The C-41 route starter requires both exact prepared donor models.");
            vehicles[i] = vehicle;
            centres[i] = new(anchor.Edge, factory.GetProperty("distances")[i].GetSingle(), anchor.Flipped);
        }
        return new(anchor, classMarker, Array.AsReadOnly(vehicles), Array.AsReadOnly(centres));
    }

    internal NativeQuickDrivePlacementPlan Prepare(TrainSim world, SceneAssets assets,
        IReadOnlyDictionary<string, QuickDriveVehicleTemplate> models)
    {
        if (world.Trains.Count != 0 || world.AuthoredGeometry is not { } geometry)
            throw new InvalidDataException("The C-41 starter requires a fresh empty native route-only world.");
        var descriptors = Vehicles.Select(vehicle => new QuickDriveSavedVehicle(vehicle.Template.Kuid, true)
            { LocalModelSha256 = vehicle.ManifestSha256 }).ToArray();
        byte[] catalog = File.ReadAllBytes(Path.Combine(assets.AssetsDir, "catalog", "quickdrive_vehicle_templates.json"));
        var definition = NativeUserConsistDefinition89.Create(DefinitionId, Vehicles[0].Template.Name + " and tender", descriptors, catalog);
        var plan = NativeQuickDrivePlacement.PrepareUser89(world, assets, definition, models, FrontPlane);
        var lead = plan.Bindings[0].Geometry;
        var tender = plan.Bindings[1].Geometry;
        var tail = NativeTrackTraversal.Advance(geometry.Route.Route, tender.Coordinate, -tender.Offsets.RearCoupler);
        if (plan.Origin.ClassMarker != TrackClass || !plan.Bindings.Select(binding => binding.Geometry.Coordinate).SequenceEqual(ExpectedCentres) ||
            !tail.Completed || tail.Coordinate.Edge != FrontPlane.Edge || lead.Motion.FrontConnected || !lead.Motion.RearConnected ||
            !tender.Motion.FrontConnected || tender.Motion.RearConnected)
            throw new InvalidDataException("The prepared C-41 pair does not fit the pinned track with its two free ends.");
        return plan;
    }
}

public sealed partial class TrainzLabWindow
{
    private TrainSim? _highlandStarterWorld98;

    private void AdvanceHighlandC41FreeDrive98()
    {
        if (_highlandStarterWorld98 is not { } world || _shellLoad is not null || _shellState != ShellStateKind.Driver) return;
        if (!ReferenceEquals(world, _sim) || _scene?.Assets is not { MapId: HighlandProfile4Placement98.Map } assets)
        {
            _highlandStarterWorld98 = null;
            return;
        }
        try
        {
            var identity = assets.RouteQuickDrive115 ?? throw new InvalidDataException("Highland lost its native route-only identity.");
            var runtime = _gslHost?.DirectSessionRuntime83?.Sessions.GetValueOrDefault(identity.RuntimeId)
                ?? throw new InvalidDataException("Highland's native route-only rules are absent.");
            var setup = runtime.Rules.Values.Single(rule => rule.ClassName == "DriverSetupRule");
            if (setup.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)
                throw new InvalidDataException("Highland DriverSetup failed: " + setup.LastError);
            if (setup.State != CompiledSessionRuleState83.Ended) return;

            _highlandStarterWorld98 = null;
            var starter = HighlandC41FreeDrive98.Load(assets);
            EnsureQuickDriveSavedConsists();
            var plan = starter.Prepare(world, assets, _quickDriveVehicleTemplates!);
            if (!TryAdmitQuickDrivePlacement(plan, out string reason))
                throw new InvalidDataException("Highland's native C-41 placement failed: " + reason);
            var lead = plan.Train.Vehicles[0];
            if (plan.Train.Driver?.VehicleKey != lead.SourceKey)
                throw new InvalidDataException("The normal Quick Drive driver did not enter the C-41.");
            ApplyQuickDriveControlMode();
            CloseQuickDrive();
            bool keepRoaming = FreeCameraActive;
            SelectActiveTrain(world.Trains.IndexOf(plan.Train), lead.SourceKey);
            if (!keepRoaming)
            {
                TeleportToConsist();
                SelectDriverCamera("Chase view");
            }
            _sessionDirty = true;
            Console.WriteLine($"Highland Free Drive: prepared C-41 and tender at {starter.FrontPlane}, origin {plan.Origin.SourceSha256}.");
        }
        catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error))
        {
            _highlandStarterWorld98 = null;
            Console.Error.WriteLine("Highland Free Drive: " + error);
            SetShellState(ShellStateKind.Error, "Highland Free Drive setup failed: " + error.Message);
        }
    }
}
