using System.Security.Cryptography;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed record SurveyorHighlandRosterMove98(uint Manager, uint LeadActor, string SourceRecordSha256, uint ShiftBits);

public sealed record SurveyorHighlandRosterEdits98(string TrackSha256, string ProfileSha256, SurveyorHighlandRosterMove98[] Moves);

public sealed partial class SurveyorAuthoring93
{
    internal SurveyorHighlandRosterEdits98? HighlandRoster98 => _document.HighlandRoster98;

    internal void CommitHighlandRosterMove98(SurveyorHighlandRosterMove98 edit)
    {
        Permit(SurveyorScope93.Session);
        var moves = (HighlandRoster98?.Moves ?? Array.Empty<SurveyorHighlandRosterMove98>())
            .Where(move => move.Manager != edit.Manager);
        if (edit.ShiftBits != 0) moves = moves.Append(edit);
        var rows = moves.OrderBy(move => move.Manager).ToArray();
        var state = rows.Length == 0 ? null : new SurveyorHighlandRosterEdits98(
            HighlandProfile4Placement98.TrackSha, HighlandProfile4Placement98.ProfileSha, rows);
        Commit(_document with { HighlandRoster98 = state }, "Move authored Highland consist along its rail");
    }
}

/// <summary>Original Steaming Chips roster and the source-bound position overlay.</summary>
internal sealed class SurveyorHighlandRoster98
{
    internal sealed record Member(HighlandProfile4Vehicle98 Source, byte Layer, NativeTrackCoordinate Coordinate);
    internal sealed record Consist(HighlandProfile4Train98 Source, string SourceRecordSha256, IReadOnlyList<Member> Members);

    private readonly byte[] _profile;
    private readonly byte _layer;
    private readonly HighlandProfile4Placement98 _placement;
    private readonly NativeAuthoredTrackRoute _rail;
    private readonly SurveyorAuthoring93 _authoring;
    private readonly IReadOnlyDictionary<uint, string> _sourceRecords;

    internal SurveyorHighlandRoster98(AuthoredRouteData route, byte[] profile, byte[] entry,
        byte[] profileLayers, SurveyorAuthoring93 authoring)
    {
        var document = authoring.Snapshot();
        if (document.SourceSha256 != HighlandProfile4Placement98.ProfileSha)
            throw new InvalidDataException("Highland roster authoring belongs to the exact original Steaming Chips profile.");
        _profile = (byte[])profile.Clone();
        _placement = HighlandProfile4Placement98.Read(HighlandProfile4Placement98.Map,
            document.RouteId, document.SessionId, route, _profile, entry);
        var layerBank = new SurveyorNativeLayers(profileLayers, 2);
        if (layerBank.Version != 4 || layerBank.Layers.Count != 1 || layerBank.Layers[0].Slot != 128)
            throw new InvalidDataException("The original Highland roster requires its sole profile layer.");
        _layer = layerBank.Layers[0].Slot;
        _rail = route.OpenHighlandDriverGraph98();
        _authoring = authoring;
        _sourceRecords = _placement.Trains.ToDictionary(train => train.ManagerId, SourceHash);
        _ = Read();
    }

    internal uint DriverActor => _placement.DriverActor;
    internal byte[] CaptureProfile() => (byte[])_profile.Clone();

    internal IReadOnlyList<IReadOnlyList<HighlandProfile4Model98>> BindModels(SceneAssets assets)
        => _placement.BindModels(assets);

    internal IReadOnlyList<NativeEditorTrain93> EditorTrains()
        => Array.AsReadOnly(Read().Select(train => new NativeEditorTrain93(new(true, train.Source.ManagerId),
            train.SourceRecordSha256, Array.AsReadOnly(train.Members.Select((row, ordinal) =>
            {
                var car = row.Source;
                const int unavailableLegacyFrame = -1;
                return new NativeEditorVehicle93(ordinal, car.Resource, car.Reversed, car.Name, row.Layer, row.Coordinate,
                    unavailableLegacyFrame, car.ObjectOffset, car.ObjectSource.Length, car.ObjectOffset,
                    car.ObjectOffset + 54, checked((int)NativeDomainBytes93.U(_profile, car.ObjectOffset + 50)), car.MovementOffset)
                    { HighlandActor98 = car.Actor };
            }).ToArray()), TailOffset: -1)).ToArray());

    internal IReadOnlyList<Consist> Read()
    {
        var moves = _authoring.HighlandRoster98?.Moves.ToDictionary(move => move.Manager) ?? new();
        var trains = new List<Consist>(_placement.Trains.Count);
        foreach (var train in _placement.Trains)
        {
            float shift = 0;
            string source = _sourceRecords[train.ManagerId];
            if (moves.Remove(train.ManagerId, out var move))
            {
                if (move.LeadActor != train.LeadActor || move.SourceRecordSha256 != source)
                    throw new InvalidDataException("Highland roster move lost its original manager or lead actor.");
                shift = BitConverter.UInt32BitsToSingle(move.ShiftBits);
            }
            var members = Project(train, shift);
            if (shift != 0 && !HasMoved(train, members))
                throw new InvalidDataException("Highland roster move has no effect on the stored rail coordinates.");
            trains.Add(new(train, source, members));
        }
        if (moves.Count != 0) throw new InvalidDataException("Highland roster edit has no original manager.");
        return trains.AsReadOnly();
    }

    internal IReadOnlyList<Member> PlanSourceRailShift98(uint manager, float shift)
        => Project(_placement.Trains.Single(train => train.ManagerId == manager), shift);

    internal bool SetSourceRailShift(uint manager, float shift)
    {
        if (!float.IsFinite(shift)) throw new ArgumentException("Choose a finite native rail displacement.");
        var train = _placement.Trains.Single(train => train.ManagerId == manager);
        uint bits = shift == 0 ? 0 : BitConverter.SingleToUInt32Bits(shift);
        var prior = _authoring.HighlandRoster98?.Moves.SingleOrDefault(move => move.Manager == manager);
        if ((prior?.ShiftBits ?? 0) == bits) return false;
        var shifted = Project(train, shift);
        if (bits != 0 && !HasMoved(train, shifted)) return false;
        _authoring.CommitHighlandRosterMove98(new(manager, train.LeadActor, _sourceRecords[manager], bits));
        return true;
    }

    private IReadOnlyList<Member> Project(HighlandProfile4Train98 train, float shift)
    {
        var result = new List<Member>(train.Vehicles.Count);
        foreach (var car in train.Vehicles)
        {
            var coordinate = car.Coordinate;
            if (shift != 0)
            {
                var moved = NativeTrackTraversal.Advance(_rail, coordinate, shift);
                if (!moved.Completed || moved.Crossings != 0 || moved.Coordinate.Edge != coordinate.Edge ||
                    moved.Coordinate.Flipped != coordinate.Flipped)
                    throw new InvalidDataException("Highland consist displacement must keep every car on its original directed rail span.");
                coordinate = moved.Coordinate;
            }
            result.Add(new(car, _layer, coordinate));
        }
        return result.AsReadOnly();
    }

    private static bool HasMoved(HighlandProfile4Train98 train, IReadOnlyList<Member> members)
        => !members.Select(member => member.Coordinate).SequenceEqual(train.Vehicles.Select(car => car.Coordinate));

    private string SourceHash(HighlandProfile4Train98 train)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(_profile.AsSpan(train.Vehicles[0].ObjectOffset - 24, 24));
        foreach (var car in train.Vehicles)
        {
            hash.AppendData(car.ObjectSource.Span);
            hash.AppendData(car.MovementSource.Span);
        }
        return Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
    }

    internal static void ValidateDocument(SurveyorAuthoringDocument93 document, SurveyorHighlandRosterEdits98 state)
    {
        if (document.RouteId != HighlandProfile4Placement98.RouteKuid || document.SessionId != HighlandProfile4Placement98.ProfileKuid ||
            document.SourceSha256 != HighlandProfile4Placement98.ProfileSha || state.ProfileSha256 != document.SourceSha256 ||
            state.TrackSha256 != HighlandProfile4Placement98.TrackSha || state.Moves is not { Length: > 0 and <= 5 })
            throw new InvalidDataException("Highland roster journal has a different source route, profile or extent.");
        uint prior = 0;
        foreach (var move in state.Moves)
        {
            if (move is null || move.Manager <= prior || move.Manager > 5 || move.LeadActor == 0 ||
                move.SourceRecordSha256 is not { Length: 64 } || !move.SourceRecordSha256.All(Uri.IsHexDigit) ||
                !float.IsFinite(BitConverter.UInt32BitsToSingle(move.ShiftBits)) || BitConverter.UInt32BitsToSingle(move.ShiftBits) == 0)
                throw new InvalidDataException("Highland roster journal has a foreign or noncanonical move.");
            prior = move.Manager;
        }
    }
}
