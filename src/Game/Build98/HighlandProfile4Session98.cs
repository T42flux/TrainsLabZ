using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine
{
    internal sealed record HighlandProfile4ConsistMember98(HighlandProfile4Model98 Vehicle, AuthoredVehicleSeed Seed);

    internal sealed class HighlandProfile4Session98
    {
        internal const string Id = "852338-100185";
        internal const string Bank = "sessions/steaming-chips";
        internal const string InputFingerprint = HighlandProfile4Placement98.EntrySha;

        internal IReadOnlyList<IReadOnlyList<HighlandProfile4ConsistMember98>> Fleet { get; }
        internal uint DriverActor => DriverSetup98.Actor;
        internal HighlandDriverSetup98 DriverSetup98 { get; }
        internal IReadOnlyDictionary<uint, sbyte> JunctionBranches { get; }
        internal IReadOnlyDictionary<uint, NativeProductInventory.Snapshot> Cargo { get; }

        private HighlandProfile4Session98(IReadOnlyList<IReadOnlyList<HighlandProfile4ConsistMember98>> fleet, HighlandDriverSetup98 driverSetup,
            IReadOnlyDictionary<uint, sbyte> points, IReadOnlyDictionary<uint, NativeProductInventory.Snapshot> cargo)
        {
            Fleet = fleet;
            DriverSetup98 = driverSetup;
            JunctionBranches = points;
            Cargo = cargo;
        }

        internal static bool Matches(string mapId, string sessionId) =>
            mapId == HighlandProfile4Placement98.Map && sessionId is Id or HighlandProfile4Placement98.ProfileKuid;

        internal static ConsistVehicleData DescribeCar98(HighlandProfile4Model98 car, AuthoredRouteData sourceTrack,
            NativeAuthoredTrackRoute track, NativeTrackCoordinate coordinate)
        {
            var original = car.Source.Coordinate;
            var seed = new AuthoredVehicleSeed(1, InputFingerprint, HighlandProfile4Placement98.ProfileSha,
                car.Source.MovementOffset, (uint)original.Edge, BitConverter.SingleToUInt32Bits(original.Distance), original.Flipped,
                (uint)coordinate.Edge, BitConverter.SingleToUInt32Bits(coordinate.Distance), coordinate.Flipped, false);
            sourceTrack.ValidateSeed(seed);
            var tangent = track.Tangent(coordinate);
            if (car.Source.Reversed) tangent = -tangent;
            var parts = car.Template.Parts.Select(part => new ConsistPartData
            {
                MeshId = part.MeshId, Name = part.Name, IsBogey = part.IsBogey,
                QueueInstanceCargo98 = part.QueueInstanceCargo98,
                Offset = part.Offset, YawDeg = part.YawDeg, BoneBinding = part.BoneBinding, BoneMatrix = part.BoneMatrix,
                OriginalContact0 = part.OriginalContact0, OriginalContact1 = part.OriginalContact1,
                OriginalCouplerFront = part.OriginalCouplerFront, OriginalCouplerRear = part.OriginalCouplerRear
            }).ToList();
            return new() { Name = car.Source.Name, TraincarKuid = car.Template.Kuid, AuthoredSeed = seed,
                PreparedPhysics98 = car.Template.Spec, Parts = parts, Position = track.Position(coordinate),
                WorldYawDeg = MathHelper.RadiansToDegrees(MathF.Atan2(-tangent.X, -tangent.Y)) };
        }

        internal static SceneAssets Apply(SceneAssets assets, SurveyorHighlandRoster98? roster = null)
        {
            var sourceTrack = assets.AuthoredRoute ?? throw new InvalidDataException("Steaming Chips needs its native Highland graph.");
            string root = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
            using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "manifest.json")));
            string routeKuid = manifest.RootElement.GetProperty("sourceRoute").GetProperty("kuid").GetString()!;
            string directory = Path.Combine(root, Bank);
            string source = Path.Combine(directory, "profile.dat"), entry = Path.Combine(directory, "entry.json");
            byte[] entryData = PreparedLocalVehicleStore98.Read(entry, 64 * 1024, HighlandProfile4Placement98.EntrySha);
            byte[] profileData = PreparedLocalVehicleStore98.Read(source, 64 * 1024, HighlandProfile4Placement98.ProfileSha);
            var profile = HighlandProfile4Placement98.Read(assets.MapId, routeKuid, HighlandProfile4Placement98.ProfileKuid,
                sourceTrack, profileData, entryData);
            var points = HighlandProfile4Points98.Read(directory, sourceTrack, entryData);
            var cargo = HighlandProfile4Cargo98.Read(directory, profileData, entryData, profile);
            var models = profile.BindModels(assets);
            var positions = roster?.Read().SelectMany(train => train.Members)
                .ToDictionary(car => car.Source.Actor, car => car.Coordinate);
            var track = sourceTrack.OpenHighlandDriverGraph98();
            var consists = new List<ConsistInfo>();
            var fleet = new List<IReadOnlyList<HighlandProfile4ConsistMember98>>();
            foreach (var train in models)
            {
                var cars = new List<ConsistVehicleData>();
                var group = new List<HighlandProfile4ConsistMember98>();
                foreach (var car in train)
                {
                    var coordinate = positions is null ? car.Source.Coordinate : positions[car.Source.Actor];
                    var placed = DescribeCar98(car, sourceTrack, track, coordinate);
                    cars.Add(placed);
                    group.Add(new(car, placed.AuthoredSeed!));
                }
                consists.Add(new() { Name = cars[0].Name, Position = cars[0].Position, WorldYawDeg = cars[0].WorldYawDeg, Vehicles = cars });
                fleet.Add(group.AsReadOnly());
            }

            uint highest = profile.Trains.SelectMany(train => train.Vehicles).Max(car => car.Actor);
            highest = Math.Max(highest, sourceTrack.Knots.Keys.Concat(sourceTrack.SerializedLinks98.Keys).Max());
            var names = NativeMapNameSource.Load(root);
            if (names.Records.Count > 0) highest = Math.Max(highest, names.Records.Keys.Max());
            var selection = new AuthoredSessionSelection(Id, HighlandProfile4Placement98.ProfileKuid,
                HighlandProfile4Placement98.ProfileSha, entry, InputFingerprint, source, InputFingerprint, highest);
            highest = Math.Max(highest, points.Keys.Max());
            var driverSetup = HighlandDriverSetup98.ReadEntry(entryData, profile.DriverActor);
            return assets.WithHighlandProfile4(selection, new(fleet.AsReadOnly(), driverSetup, points, cargo), consists);
        }
    }

    public sealed partial class NativeProductionVehicleInputs
    {
        internal static NativeProductionVehicleInputs CreateHighlandProfile498(TrainSim world,
            HighlandProfile4Session98 source, AuthoredSeedCoordinateKind kind, bool restoredSubset = false)
        {
            var actual = world.Trains.SelectMany(train => train.Vehicles).ToArray();
            if (restoredSubset)
            {
                if (actual.Any(car => car.AuthoredSeed is null && !world.ValidateQuickDriveVehicleOrigin(car)))
                    throw new InvalidDataException("Restored Highland train has an unverified QuickDrive identity.");
                actual = actual.Where(car => car.AuthoredSeed is not null).ToArray();
            }
            if (actual.Length != source.Fleet.Sum(train => train.Count) ||
                actual.Any(car => car.SourceGeometry is not null || car.AuthoredSeed is null))
                throw new InvalidDataException("The real Steaming Chips roster must fully bind to its source.");
            var owners = actual.ToDictionary(car => (car.SourceConsistIndex, car.SourceVehicleIndex));
            var groups = new List<TrainVehicle[]>();
            var orientations = new Dictionary<TrainVehicle, byte>();
            var hoses = new Dictionary<TrainVehicle, (bool Front, bool Rear)>();
            var spans = new Dictionary<TrainVehicle, NativeVehicleTrackOffsets>();
            foreach (var train in source.Fleet)
            {
                var group = new TrainVehicle[train.Count];
                for (int i = 0; i < train.Count; i++)
                {
                    var member = train[i];
                    var row = member.Vehicle.Source;
                    var template = member.Vehicle.Template;
                    if (!owners.TryGetValue((groups.Count, i), out var car) ||
                        car.AuthoredSeed != member.Seed || car.Name != row.Name || car.SourceTraincarKuid != template.Kuid ||
                        !ReferenceEquals(car.Spec, template.Spec) || Spans(car) != template.Offsets)
                        throw new InvalidDataException("Steaming Chips lost an authenticated model, actor, or rail owner.");
                    group[i] = car;
                    orientations.Add(car, row.Reversed ? (byte)1 : (byte)0);
                    hoses.Add(car, (row.FrontConnected, row.RearConnected));
                    spans.Add(car, template.Offsets);
                }
                groups.Add(group);
            }
            return Publish(actual, groups, orientations, hoses, spans, kind, car => new()
            {
                Id = car.SourceKey, MassKg = car.Spec.MassKg, SlackMeters = car.Spec.MaxCouplerGap,
                HasControls = car.Dynamics is not null, HasPhysics = car.Dynamics is not null, HasManager = true
            });
        }
    }
}

namespace TrainzLab.Assets
{
    public sealed partial class SceneAssets
    {
        internal HighlandProfile4Session98? HighlandProfile498 { get; private set; }

        internal SceneAssets WithHighlandProfile4(AuthoredSessionSelection selection, HighlandProfile4Session98 profile,
            List<ConsistInfo> consists)
        {
            var scene = (SceneAssets)MemberwiseClone();
            scene._exportedConsists = ExportedConsists;
            scene.AuthoredSession = selection;
            scene.HighlandProfile498 = profile;
            scene._consists = consists;
            scene._nativeVehicleInitialInputs = null;
            scene._counts = _counts with { Consists = consists.Count, ConsistVehicles = consists.Sum(c => c.Vehicles.Count),
                ConsistParts = consists.Sum(c => c.Vehicles.Sum(v => v.Parts.Count)) };
            return scene;
        }
    }
}
