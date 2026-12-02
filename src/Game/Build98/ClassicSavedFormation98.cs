using System.Buffers.Binary;
using System.Text;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed record ClassicSavedVehicle98(uint Actor, SurveyorNativeKuid Asset, string Name,
    int Offset, int ObjectLength, int MovementOffset, NativeTrackCoordinate Coordinate, bool FrontConnected,
    bool RearConnected);

internal sealed record ClassicSavedFormation98(uint Manager, NativeTrackCoordinate Head,
    IReadOnlyList<ClassicSavedVehicle98> Vehicles)
{
    private sealed record ObjectRecord(uint Actor, SurveyorNativeKuid Asset, string Name, int Start, int End,
        bool FrontConnected, bool RearConnected);

    // A Classic save emits the TrainControls object pass, a repeated head, and
    // a movement record for each actor. The final movement is followed by the manager ID.
    // Keep both source locations so callers retain the full script and physics state.
    internal static ClassicSavedFormation98 Read(ReadOnlySpan<byte> source, int start, int end, uint leadActor)
    {
        if (start < 0 || end > source.Length || end < start || leadActor == 0)
            throw new InvalidDataException("Invalid Classic saved formation source bounds.");
        var bytes = source[..end];
        int first = FindFirstObject(bytes, start, leadActor);
        uint manager = Word(bytes, first - 23);
        int count = checked((int)Word(bytes, first - 4));
        var objects = new List<ObjectRecord>();
        var actors = new HashSet<uint>();
        int at = first;
        for (int i = 0; i < count; i++)
        {
            var row = ReadObject(bytes, at);
            if (row.Actor == manager || !actors.Add(row.Actor))
                throw new InvalidDataException("Duplicate or invalid Classic saved vehicle actor ID.");
            objects.Add(row);
            at = row.End;
        }

        int headAt = at;
        var head = ReadCoordinate(bytes, headAt, narrowDirection: true);
        var vehicles = new List<ClassicSavedVehicle98>();
        int headCopies = 1;
        for (at += 9; at <= bytes.Length - 32 && vehicles.Count < objects.Count; at++)
        {
            if (bytes.Slice(at, 9).SequenceEqual(bytes.Slice(headAt, 9))) headCopies++;
            int ordinal = vehicles.Count;
            uint next = ordinal + 1 < objects.Count ? objects[ordinal + 1].Actor : manager;
            if (Word(bytes, at - 4) != 0 || Word(bytes, at + 8) > 1 ||
                Word(bytes, at + 20) != 3 || Word(bytes, at + 24) != 3 || Word(bytes, at + 28) != next)
                continue;

            var row = objects[ordinal];
            var coordinate = ReadCoordinate(bytes, at, narrowDirection: false);
            if (ordinal == 0 && (headCopies != 3 || coordinate != head))
                throw new InvalidDataException("Classic saved manager and lead vehicle coordinates differ.");
            vehicles.Add(new(row.Actor, row.Asset, row.Name, row.Start, row.End - row.Start, at, coordinate,
                row.FrontConnected, row.RearConnected));
            at += 27;
        }
        if (vehicles.Count != objects.Count)
            throw new InvalidDataException("Classic saved movement records do not cover the formation.");
        return new(manager, head, vehicles.AsReadOnly());
    }

    private static int FindFirstObject(ReadOnlySpan<byte> bytes, int start, uint leadActor)
    {
        const int managerHeaderSize = 24;
        int first = -1;
        for (int at = start + managerHeaderSize; at <= bytes.Length - 55; at++)
        {
            if (bytes[at - managerHeaderSize] != 2 || bytes[at + 4] != 1 || Word(bytes, at) != leadActor)
                continue;
            uint manager = Word(bytes, at - 23);
            uint count = Word(bytes, at - 4);
            if (manager == 0 || manager != Word(bytes, at - 9) || count == 0 || count > (bytes.Length - at) / 55)
                continue;
            if (first >= 0)
                throw new InvalidDataException("Multiple Classic saved managers claim the same lead vehicle.");
            first = at;
        }
        if (first < 0) throw new InvalidDataException("Classic saved train manager is missing.");
        return first;
    }

    private static ObjectRecord ReadObject(ReadOnlySpan<byte> bytes, int at)
    {
        if (at > bytes.Length - 55 || bytes[at + 4] != 1 || bytes[at + 48] > 1 || bytes[at + 49] > 1)
            throw new InvalidDataException("Invalid Classic saved vehicle object record.");
        uint actor = Word(bytes, at);
        var asset = new SurveyorNativeKuid(Word(bytes, at + 5), Word(bytes, at + 9));
        int nameAt = at + 54;
        uint size = Word(bytes, at + 50);
        if (actor == 0 || size == 0 || size > bytes.Length - nameAt - 17)
            throw new InvalidDataException("Classic saved vehicle name exceeds its source extent.");
        int nameSize = checked((int)size);
        int state = nameAt + nameSize + 1;
        if (bytes[state - 2] != 0 || bytes[state - 1] != 1 || !bytes.Slice(state, 4).SequenceEqual("ACS$"u8))
            throw new InvalidDataException("Missing Classic saved vehicle name terminator or state.");
        uint stateSize = Word(bytes, state + 12);
        if (stateSize > bytes.Length - state - 16)
            throw new InvalidDataException("Classic saved vehicle state exceeds its source extent.");
        int stateLength = 16 + checked((int)stateSize);
        _ = new SurveyorNativeConfig(bytes.Slice(state, stateLength).ToArray());
        string name = new UTF8Encoding(false, true).GetString(bytes.Slice(nameAt, nameSize - 1));
        return new(actor, asset, name, at, state + stateLength, bytes[at + 48] == 1, bytes[at + 49] == 1);
    }

    private static NativeTrackCoordinate ReadCoordinate(ReadOnlySpan<byte> bytes, int at, bool narrowDirection)
    {
        if (at < 0 || at > bytes.Length - (narrowDirection ? 9 : 12))
            throw new InvalidDataException("Truncated Classic saved rail coordinate.");
        uint span = Word(bytes, at);
        float distance = BitConverter.UInt32BitsToSingle(Word(bytes, at + 4));
        uint direction = narrowDirection ? bytes[at + 8] : Word(bytes, at + 8);
        if (span > int.MaxValue || !float.IsFinite(distance) || distance < 0 || direction > 1)
            throw new InvalidDataException("Invalid Classic saved rail coordinate.");
        return new((int)span, distance, direction == 1);
    }

    private static uint Word(ReadOnlySpan<byte> bytes, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.Slice(at, 4));
}
