using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed record HighlandProfile4Vehicle98(uint Actor, SurveyorNativeKuid Resource, string Name, string DirectoryName,
    NativeTrackCoordinate Coordinate, int MovementOffset, bool Reversed, bool FrontConnected, bool RearConnected,
    ReadOnlyMemory<byte> MovementSource, ReadOnlyMemory<byte> NamedState,
    int ObjectOffset, ReadOnlyMemory<byte> ObjectSource);

internal sealed record HighlandProfile4Train98(uint ManagerId, uint LeadActor, IReadOnlyList<HighlandProfile4Vehicle98> Vehicles);

internal sealed record HighlandProfile4Model98(HighlandProfile4Vehicle98 Source, QuickDriveVehicleTemplate Template);

internal sealed class HighlandProfile4Placement98
{
    internal const string Map = "highland-valley-industries-trs22";
    internal const string RouteKuid = "852338:100184:0";
    internal const string ProfileKuid = "852338:100185:0";
    internal const string TrackSha = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
    internal const string ProfileSha = "6b8c7917c7f1402bb3fcd7f86c2d2dd59c341581ab22b379cff9b87e1311d9e2";
    internal const string EntrySha = "81b2b5709a0bf41a7a53248239239761f9201ee5d8f6bde16dc18b93751dfc4e";
    internal const string C41EngineSha = "322d3c852e33fefe0ff5d335530e1eff87b108c957486d466c2ad37682e45ba2";
    internal uint DriverActor { get; }
    internal IReadOnlyList<HighlandProfile4Train98> Trains { get; }

    private HighlandProfile4Placement98(uint driverActor, IReadOnlyList<HighlandProfile4Train98> trains)
    {
        DriverActor = driverActor;
        Trains = trains;
    }

    private sealed record Actor(uint Id, SurveyorNativeKuid Resource, int Start, int State, int End,
        string StoredName, string DirectoryName);

    internal static HighlandProfile4Placement98 Read(string map, string routeKuid, string profileKuid,
        AuthoredRouteData route, byte[] profile, byte[] entry)
    {
        if (map != Map || routeKuid != RouteKuid || profileKuid != ProfileKuid || route.Sha256 != TrackSha ||
            route.HighlandCurves98 is not { } curves || profile.Length != 57032 || U(profile, 0) != 4 ||
            PreparedLocalVehicleStore98.Hash(profile) != ProfileSha || PreparedLocalVehicleStore98.Hash(entry) != EntrySha)
            throw new InvalidDataException("Steaming Chips profile4 requires its exact TRS22 graph and source banks.");

        using var document = JsonDocument.Parse(entry);
        var root = document.RootElement;
        var actors = new List<Actor>(45);
        foreach (var row in root.GetProperty("vehicles").EnumerateArray())
        {
            uint id = row.GetProperty("actorId").GetUInt32();
            int start = row.GetProperty("sourceRecordOffset").GetInt32();
            int state = row.GetProperty("stateOffset").GetInt32();
            int end = checked(state + 16 + (int)U(profile, state + 12));
            int dir = row.GetProperty("directoryOffset").GetInt32();
            int nameLength = checked((int)U(profile, start + 50));
            var key = new SurveyorNativeKuid(U(profile, start + 5), U(profile, start + 9));
            if (U(profile, start) != id || U(profile, dir) != id || profile[start + 4] != 1 ||
                state != start + 54 + nameLength + 1 || !profile.AsSpan(state, 4).SequenceEqual("ACS$"u8) ||
                PreparedLocalVehicleStore98.Hash(profile.AsSpan(start, end - start)) != row.GetProperty("recordSha256").GetString())
                throw new InvalidDataException("The source vehicle directory and object records disagree.");
            actors.Add(new(id, key, start, state, end, PreparedLocalVehicleStore98.Text(row, "storedName"),
                PreparedLocalVehicleStore98.Text(row, "directoryName")));
        }

        // Object records are consecutive within each manager. The manager's
        // head coordinate follows its final object, and repeats before the
        // per-vehicle movement pass. The next actor ID closes each nonfinal row.
        var trains = new List<HighlandProfile4Train98>(5);
        int first = 0;
        for (int last = 0; last < actors.Count; last++)
        {
            if (last + 1 < actors.Count && actors[last].End == actors[last + 1].Start) continue;
            int managerFrame = actors[first].Start;
            uint managerId = U(profile, managerFrame - 23);
            if (profile[managerFrame - 24] != 2 || managerId != (uint)trains.Count + 1 ||
                U(profile, managerFrame - 9) != managerId || U(profile, managerFrame - 4) != (uint)(last - first + 1))
                throw new InvalidDataException("The profile4 manager header and object population disagree.");
            int from = actors[last].End;
            int limit = last + 1 == actors.Count ? profile.Length : actors[last + 1].Start;
            var head = Coordinate(profile, from, curves);
            var vehicles = new List<HighlandProfile4Vehicle98>(last - first + 1);
            int validHeadCopies = 0;
            for (int at = from + 9; at + 32 < limit; at++)
            {
                if (profile.AsSpan(at, 9).SequenceEqual(profile.AsSpan(from, 9))) validHeadCopies++;
                if (U(profile, at - 4) != 0 || (U(profile, at + 8) != 0 && U(profile, at + 8) != 1) ||
                    U(profile, at + 20) != 3 || U(profile, at + 24) != 3 || !curves.ContainsKey(U(profile, at)))
                    continue;

                int ordinal = first + vehicles.Count;
                if (ordinal > last || (ordinal == first && validHeadCopies != 2) ||
                    (ordinal < last && U(profile, at + 28) != actors[ordinal + 1].Id))
                    throw new InvalidDataException("The profile4 movement pass has a foreign vehicle or head.");
                var actor = actors[ordinal];
                var coordinate = Coordinate(profile, at, curves);
                if (ordinal == first && coordinate != head)
                    throw new InvalidDataException("The profile4 manager and its lead car coordinates disagree.");
                var curve = curves[(uint)coordinate.Edge].Curve;
                var tangent = curve.PlanarTangentAt(coordinate.Flipped ? coordinate.Distance : curve.Length - coordinate.Distance);
                var x = F(profile, actor.Start + 32);
                var y = F(profile, actor.Start + 36);
                var z = F(profile, actor.Start + 40);
                var w = F(profile, actor.Start + 44);
                // Original vehicle front points down the model's local north axis.
                float facing = (tangent.X * (2f * (w * z - x * y)) +
                    tangent.Y * (2f * (x * x + z * z) - 1f)) * (coordinate.Flipped ? 1f : -1f);
                bool frontConnected = profile[actor.Start + 48] == 1;
                bool rearConnected = profile[actor.Start + 49] == 1;
                if (!float.IsFinite(facing) || MathF.Abs(facing) < .98f ||
                    profile[actor.Start + 48] > 1 || profile[actor.Start + 49] > 1 ||
                    frontConnected != (ordinal > first) || rearConnected != (ordinal < last))
                    throw new InvalidDataException("The original body direction or coupled endpoints do not match its movement owner.");
                vehicles.Add(new(actor.Id, actor.Resource, actor.StoredName, actor.DirectoryName, coordinate, at,
                    facing < 0, frontConnected, rearConnected,
                    profile.AsMemory(at, 28).ToArray(), profile.AsMemory(actor.State, actor.End - actor.State).ToArray(),
                    actor.Start, profile.AsMemory(actor.Start, actor.End - actor.Start).ToArray()));
                at += 27;
            }
            if (vehicles.Count != last - first + 1)
                throw new InvalidDataException("The profile4 movement pass does not cover every source vehicle.");
            trains.Add(new(managerId, actors[first].Id, vehicles.AsReadOnly()));
            first = last + 1;
        }
        uint driver = root.GetProperty("driverActorId").GetUInt32();
        if (trains.Count != 5 || actors.Count != 45 || trains[0].LeadActor != driver)
            throw new InvalidDataException("The original Steaming Chips manager, vehicle or driver coverage differs.");
        return new(driver, trains.AsReadOnly());
    }

    // Use the same actual model/physics loader as the other authored profiles
    // and require the full local revision at the point of template admission.
    internal IReadOnlyList<IReadOnlyList<HighlandProfile4Model98>> BindModels(SceneAssets assets)
    {
        if (assets.MapId != Map || assets.AuthoredRoute?.Sha256 != TrackSha)
            throw new InvalidDataException("The profile4 model request belongs to another route.");
        var templates = QuickDriveVehicleTemplates.Load(assets,
            Path.Combine(assets.AssetsDir, "catalog", "quickdrive_vehicle_templates.json"));
        var prepared = assets.PreparedVehicles98.ToDictionary(vehicle => vehicle.Resource);
        var missing = Trains.SelectMany(train => train.Vehicles).Select(car => car.Resource).Distinct()
            .Where(resource => !prepared.TryGetValue(resource, out var model) ||
                !templates.TryGetValue(model.Template.Kuid, out var loaded) || loaded.PreparedResource98 != resource ||
                loaded.Spec.Engine is null || loaded.Parts.Count == 0 ||
                (resource.User == 43955 && resource.Content == 10150 &&
                    loaded.Spec.Engine.Sha256 != C41EngineSha)).ToArray();
        if (missing.Length != 0)
            throw new InvalidDataException("Steaming Chips needs exact prepared traincar models: " + string.Join(", ", missing));
        return Trains.Select(train => (IReadOnlyList<HighlandProfile4Model98>)Array.AsReadOnly(train.Vehicles
            .Select(car => new HighlandProfile4Model98(car, templates[prepared[car.Resource].Template.Kuid])).ToArray())).ToArray();
    }

    private static NativeTrackCoordinate Coordinate(byte[] profile, int at,
        IReadOnlyDictionary<uint, HighlandStoredCurve98> curves)
    {
        uint span = U(profile, at);
        float distance = BitConverter.UInt32BitsToSingle(U(profile, at + 4));
        byte direction = profile[at + 8];
        if (!curves.TryGetValue(span, out var stored) || !float.IsFinite(distance) || distance < 0 ||
            distance > stored.Curve.Length || direction > 1)
            throw new InvalidDataException("An authored profile4 coordinate is outside its original TRS22 rail span.");
        return new(checked((int)span), distance, direction != 0);
    }

    private static uint U(byte[] data, int at) => BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at, 4));
    private static float F(byte[] data, int at) => BitConverter.UInt32BitsToSingle(U(data, at));
}
