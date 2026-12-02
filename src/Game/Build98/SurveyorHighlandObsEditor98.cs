using System.Buffers.Binary;
using System.Collections.Frozen;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed partial class SurveyorHighlandObsEditor98
{
    internal sealed record Origin(string Member, int Offset, int Bytes, string Sha256);
    internal sealed record Scenery(uint Id, int Placement, string Name, Origin Source);
    internal sealed record Trackside(uint Id, SurveyorNativeKuid Asset, NativeTrackCoordinate Coordinate, Origin Source);
    internal sealed record ProfileReference(uint Actor, Origin Profile, Origin Route);
    internal sealed record Move(uint Actor, Origin Source, SurveyorNativeCoordinate Before, SurveyorNativeCoordinate After);

    private const uint Absent = uint.MaxValue, MapObject = 0x6d4f424a;
    private static readonly byte[] Header9 = Convert.FromHexString("090000000500000009000000");
    private static readonly byte[] Tail9 = Convert.FromHexString("ffffffff10000000ebceedfe0500000009000000ffffffff");
    private static readonly byte[] Terminator = Convert.FromHexString("ffffffffffffffffffffffffffffffff");
    private static readonly byte[] ProfileTerminator = Convert.FromHexString("ffffffffffffffffffffffff00000000");
    private static readonly uint[] ScopedScenery = [472, 474];
    private const string ScenerySha = "2fe65022c5f8a96d67b54715408f6080ccda44d1348fe57765112450adc9d170";
    private const string LayerSha = "9747d09e910e3671ea1fb3bd027d9c11ba8e58cf52dde9f5ed2b146479f1553f";

    private readonly Dictionary<string, byte[]> _members = new(StringComparer.Ordinal);
    private readonly Dictionary<uint, SurveyorNativeRecord> _actors = new();
    private readonly Dictionary<uint, Origin> _actorOrigins = new();
    private readonly byte[] _routeView;
    private readonly byte[] _profileView = [.. Header9, .. Tail9];
    internal IReadOnlySet<uint> RouteActorIds { get; }
    internal IReadOnlyDictionary<uint, Scenery> EditableScenery { get; }
    internal IReadOnlyDictionary<uint, Trackside> TracksideActors { get; }
    internal IReadOnlyDictionary<uint, ProfileReference> ProfileReferences { get; }

    internal SurveyorHighlandObsEditor98(SceneAssets assets, string? profileSourceDirectory)
    {
        if (assets.MapId != HighlandProfile4Placement98.Map || assets.AuthoredRoute?.Sha256 != HighlandProfile4Placement98.TrackSha)
            throw new InvalidDataException("Highland OBS admission requires the actual authored route and scene.");
        string map = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        var names = NativeMapNameSource.Load(map);
        const string prefix = "native-source/";
        foreach (var pinned in names.SourceHashes.Where(row => row.Key.StartsWith(prefix + "route/", StringComparison.Ordinal) &&
                     row.Key.EndsWith(".obs", StringComparison.Ordinal)).OrderBy(row => row.Key, StringComparer.Ordinal))
        {
            string member = pinned.Key[prefix.Length..];
            byte[] data = ReadMember(map, pinned.Key, pinned.Value, 256 * 1024);
            _members.Add(member, data);
            if (member != "route/mapfile_index.obs") ReadRoutePartition(member, data);
        }
        if (_members.Count != 9 || !_members.ContainsKey("route/mapfile_index.obs") || !_actors.Keys.ToHashSet().SetEquals(names.Records.Keys))
            throw new InvalidDataException("Incomplete original Highland OBS actor domains.");
        RouteActorIds = _actors.Keys.ToFrozenSet();

        string sceneDirectory = Path.Combine(map, SceneInputRoot98);
        var installed = Directory.Exists(sceneDirectory) ? ReadInstalledScenery98(assets, sceneDirectory) : ReadScopedScenery98(assets, map);
        _routeView = installed.View;
        EditableScenery = installed.Actors;
        TracksideActors = ReadTrackside(map, names, assets.AuthoredRoute!);
        ProfileReferences = ReadProfile(map, profileSourceDirectory);
    }

    private (byte[] View, IReadOnlyDictionary<uint, Scenery> Actors) ReadScopedScenery98(SceneAssets assets, string map)
    {
        var scenery = new Dictionary<uint, Scenery>();
        byte[] layer = ReadMember(map, "native-source/route/mapfile.lyr", LayerSha, 128);
        if (!layer.AsSpan(0, 6).SequenceEqual(new byte[] { 4, 0, 0, 0, 1, 0 }))
            throw new InvalidDataException("Original Highland scenery layer authority differs.");
        using var ledger = JsonDocument.Parse(ReadMember(map, "source_scenery.json", ScenerySha, 2 * 1024 * 1024));
        var placed = ledger.RootElement.GetProperty("records").EnumerateArray().Where(row => ScopedScenery.Contains(Word(row, "recordId")))
            .ToDictionary(row => Word(row, "recordId"));
        using var stream = new MemoryStream();
        using (var output = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            output.Write(Header9);
            foreach (uint id in ScopedScenery)
            {
                var source = _actorOrigins[id];
                var record = _actors[id];
                byte[] raw = _members[source.Member];
                int body = record.PayloadOffset, actor = body + 10;
                int nameBytes = checked((int)NativeBytes.U32(raw, actor + 35));
                string name = new UTF8Encoding(false, true).GetString(raw, actor + 39, nameBytes - 1);
                var row = placed[id];
                int placement = row.GetProperty("placementIndices").EnumerateArray().Single().GetInt32();
                var position = SurveyorNativeCoordinate.Read(raw, actor + 1);
                var world = new Vector3(position.X + position.SectorX * 720f, position.Z, -(position.Y + position.SectorY * 720f));
                if (record.Tag != MapObject || record.Asset != new SurveyorNativeKuid(226, unchecked((uint)-14)) ||
                    NativeBytes.U32(raw, body) != 5 || raw[body + 8] != 0 || raw[body + 9] != 0 || raw[actor] != 3 ||
                    nameBytes < 2 || actor + 39 + nameBytes != body + record.PayloadLength || raw[actor + 38 + nameBytes] != 0 ||
                    raw[actor + 33] != layer[5] || row.GetProperty("name").GetString() != name ||
                    row.GetProperty("native_source_member").GetString() != source.Member ||
                    row.GetProperty("sourceOffset").GetInt32() != source.Offset ||
                    row.GetProperty("bodySha256").GetString() != NativeBytes.Hash(raw.AsSpan(body, record.PayloadLength).ToArray()) ||
                    (uint)placement >= (uint)assets.Placements.Count || assets.Placements[placement].Name != name ||
                    assets.Placements[placement].Position != world || (uint)assets.Placements[placement].MeshId >= (uint)assets.Meshes.Count)
                    throw new InvalidDataException("Highland scenery has no exact placed source owner: " + id);

                output.Write(id);
                output.Write(record.Tag);
                output.Write(record.Asset.Content);
                output.Write(record.Asset.PackedUser);
                output.Write(43 + nameBytes);
                output.Write(4u); // Portable MapObject4 and Actor1 view.
                output.Write(raw.AsSpan(body + 4, 4));
                output.Write(raw[body + 9]);
                output.Write((byte)1);
                output.Write(raw.AsSpan(actor + 1, 28));
                output.Write(layer[5]);
                output.Write(raw.AsSpan(actor + 35, 4 + nameBytes));
                scenery.Add(id, new(id, placement, name, source));
            }
            output.Write(Tail9);
        }
        return (stream.ToArray(), scenery.ToFrozenDictionary());
    }

    private void ReadRoutePartition(string member, byte[] data)
    {
        if (data.Length < 28 || NativeBytes.U32(data, 0) != 8 || NativeBytes.U32(data, 4) != 12)
            throw new InvalidDataException("Unknown original Highland OBS12 partition.");
        int at = 8;
        while (!data.AsSpan(at).StartsWith(Terminator))
        {
            uint id = NativeBytes.U32(data, at);
            int size = NativeBytes.Size(NativeBytes.U32(data, at + 16), 65536);
            int next = checked(at + 20 + size);
            NativeBytes.Bounds(data, at, next - at);
            if (id == Absent || size == 0 || !_actors.TryAdd(id, new(id, NativeBytes.U32(data, at + 4),
                new(NativeBytes.U32(data, at + 8), NativeBytes.U32(data, at + 12)), at, at + 20, size)))
                throw new InvalidDataException("Invalid or repeated Highland route actor.");
            _actorOrigins.Add(id, Frame(member, data, at, next - at));
            at = next;
        }
        if (data.Length - at != 20 + 12L * NativeBytes.U32(data, at + 16))
            throw new InvalidDataException("Original Highland OBS resource trailer differs.");
    }

    private IReadOnlyDictionary<uint, Trackside> ReadTrackside(string map, NativeMapNameSource names, AuthoredRouteData track)
    {
        using var document = JsonDocument.Parse(ReadMember(map, "source_attachments.json", names.SourceHashes["source_attachments.json"], 512 * 1024));
        var result = new Dictionary<uint, Trackside>();
        foreach (var row in document.RootElement.GetProperty("instances").EnumerateArray())
        {
            uint id = Word(row, "recordId"), handle = Word(row, "resolvedHandle"), bits = Word(row, "distanceWord");
            var record = _actors[id];
            var source = _actorOrigins[id];
            byte[] raw = _members[source.Member];
            int nameSize = NativeBytes.Size(NativeBytes.U32(raw, record.PayloadOffset + 45), 4096);
            int offset = record.PayloadOffset + 49 + nameSize;
            var frame = raw.AsSpan(offset, record.PayloadOffset + record.PayloadLength - offset);
            uint facing = Word(row, "facingByte");
            if (record.Tag is not (0x74734f32 or 0x6a6e4f62 or 0x73674f62) || frame.Length < 61 ||
                BinaryPrimitives.ReadUInt32LittleEndian(frame) != 5u || frame[42] > 1 || facing > 1 ||
                source.Member != row.GetProperty("native_source_member").GetString() || source.Offset != row.GetProperty("sourceOffset").GetInt32() ||
                NativeBytes.Hash(frame.ToArray()) != row.GetProperty("frameSha256").GetString() || !track.Links.ContainsKey(handle))
                throw new InvalidDataException("Unknown original Highland trackside owner: " + id);
            int coordinate = offset + 47 + frame[42] * 8;
            if (NativeBytes.U32(raw, coordinate) != handle || NativeBytes.U32(raw, coordinate + 4) != bits || raw[coordinate + 8] != facing)
                throw new InvalidDataException("Highland trackside coordinate differs: " + id);
            result.Add(id, new(id, record.Asset, new((int)handle, BitConverter.UInt32BitsToSingle(bits), facing != 0), source));
        }
        if (result.Count != 392) throw new InvalidDataException("Incomplete original Highland trackside cohort.");
        return result.ToFrozenDictionary();
    }

    private IReadOnlyDictionary<uint, ProfileReference> ReadProfile(string map, string? directory)
    {
        var result = new Dictionary<uint, ProfileReference>();
        if (directory is null) return result.ToFrozenDictionary();
        using var entry = JsonDocument.Parse(ReadMember(map, HighlandProfile4Session98.Bank + "/entry.json", HighlandProfile4Placement98.EntrySha, 64 * 1024));
        var pins = entry.RootElement.GetProperty("sourceMembers");
        foreach (var pin in pins.EnumerateObject().Where(row => row.Name.EndsWith(".obs", StringComparison.Ordinal)))
        {
            string member = "session/" + pin.Name;
            byte[] data = ReadMember(directory, pin.Name, pin.Value.GetString()!, 256 * 1024);
            _members.Add(member, data);
            if (pin.Name == "profile_index.obs") continue;
            if (data.Length < 28 || NativeBytes.U32(data, 0) != 8 || NativeBytes.U32(data, 4) != 12 || NativeBytes.U32(data, 8) != Absent)
                throw new InvalidDataException("Unknown original Highland profile OBS references.");
            int at = 12;
            while (!data.AsSpan(at).SequenceEqual(ProfileTerminator))
            {
                uint id = NativeBytes.U32(data, at), tag = NativeBytes.U32(data, at + 4);
                int length = checked(16 + NativeBytes.Size(NativeBytes.U32(data, at + 8), 65536));
                NativeBytes.Bounds(data, at, length);
                if (!_actors.TryGetValue(id, out var actor) || actor.Tag != tag ||
                    _actorOrigins[id].Member != "route/mapfile_" + pin.Name[8..] ||
                    !result.TryAdd(id, new(id, Frame(member, data, at, length), _actorOrigins[id])))
                    throw new InvalidDataException("Profile reference lacks its exact original Highland route actor.");
                at += length;
            }
        }
        if (_members.Count != 18 || result.Count != 397 || ScopedScenery.Any(id => !result.ContainsKey(id)))
            throw new InvalidDataException("Incomplete original Highland profile OBS members or references.");
        return result.ToFrozenDictionary();
    }

    internal byte[] SceneProjection(bool session) => (byte[])(session ? _profileView : _routeView).Clone();
    internal IReadOnlyDictionary<string, byte[]> CaptureOriginalMembers() =>
        _members.ToDictionary(row => row.Key, row => (byte[])row.Value.Clone(), StringComparer.Ordinal);

    internal void RequireOriginalMembers(IReadOnlyDictionary<string, byte[]> current)
    {
        if (current.Count != _members.Count || _members.Any(row => !current.TryGetValue(row.Key, out var raw) || !raw.AsSpan().SequenceEqual(row.Value)))
            throw new InvalidDataException("Highland OBS save changed an original member or reference bank.");
    }

    internal byte[] ReplayMoves(IReadOnlyList<Move> edits)
    {
        var view = new SurveyorNativeRecords(_routeView, 0, 9);
        var owned = new HashSet<uint>();
        foreach (var move in edits)
        {
            if (!owned.Add(move.Actor) || !EditableScenery.TryGetValue(move.Actor, out var actor) || actor.Source != move.Source ||
                MovableActorIds98?.Contains(move.Actor) == false ||
                view.ReadActor(move.Actor).Position != move.Before || !ValidMovePosition98(move.Before, move.After))
                throw new InvalidDataException("Highland scenery move escaped its original actor or board.");
            view.SetActorPose(move.Actor, move.After);
        }
        return view.Encode();
    }

    internal IReadOnlyList<Move> CaptureMoves(byte[] routeView, byte[] profileView)
    {
        if (!profileView.AsSpan().SequenceEqual(_profileView))
            throw new InvalidDataException("Highland profile OBS references have no session-local placement owner.");
        return ReviewMovePositions98(_routeView, routeView, MovableActorIds98 ?? EditableScenery.Keys.ToHashSet())
            .Select(move => new Move(move.Actor, EditableScenery[move.Actor].Source, move.Before, move.After)).ToArray();
    }

    internal static IReadOnlyList<(uint Actor, SurveyorNativeCoordinate Before, SurveyorNativeCoordinate After)>
        ReviewMovePositions98(byte[] originalView, byte[] routeView, IReadOnlySet<uint> movable)
    {
        var replay = new SurveyorNativeRecords(originalView, 0, 9);
        var current = new SurveyorNativeRecords(routeView, 0, 9);
        var moves = new List<(uint, SurveyorNativeCoordinate, SurveyorNativeCoordinate)>();
        foreach (uint actor in movable.OrderBy(id => id))
        {
            var before = replay.ReadActor(actor).Position;
            var after = current.ReadActor(actor).Position;
            if (before == after) continue;
            if (!ValidMovePosition98(before, after))
                throw new InvalidDataException("Highland scenery move escaped its original actor or board.");
            replay.SetActorPose(actor, after);
            moves.Add((actor, before, after));
        }
        if (!routeView.AsSpan().SequenceEqual(replay.Encode()))
            throw new InvalidDataException("Highland OBS view changed outside the proven scenery position fields.");
        return moves.AsReadOnly();
    }

    private static bool ValidMovePosition98(SurveyorNativeCoordinate before, SurveyorNativeCoordinate after) =>
        before != after && (before.SectorX, before.SectorY) == (after.SectorX, after.SectorY) &&
        float.IsFinite(after.X) && float.IsFinite(after.Y) && float.IsFinite(after.Z) &&
        after.X is >= 0 and < 720 && after.Y is >= 0 and < 720;

    private static uint Word(JsonElement row, string field) => row.GetProperty(field).GetUInt32();
    private static Origin Frame(string member, byte[] data, int at, int bytes) =>
        new(member, at, bytes, NativeBytes.Hash(data.AsSpan(at, bytes).ToArray()));
    private static byte[] ReadMember(string root, string relative, string pin, int maximum) =>
        PreparedLocalVehicleStore98.Read(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)), maximum, pin);
}
