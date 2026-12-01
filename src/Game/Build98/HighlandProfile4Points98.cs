using System.Buffers.Binary;
using System.Collections.ObjectModel;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class HighlandProfile4Points98
{
    internal static IReadOnlyDictionary<uint, sbyte> Read(string directory, AuthoredRouteData route, byte[] entry,
        Dictionary<uint, string>? sourceRecordHashes = null)
    {
        if (route.Sha256 != HighlandProfile4Placement98.TrackSha ||
            PreparedLocalVehicleStore98.Hash(entry) != HighlandProfile4Placement98.EntrySha)
            throw new InvalidDataException("Steaming Chips profile point overlays require the exact TRS22 route and entry.");
        using var descriptor = JsonDocument.Parse(entry);
        var members = descriptor.RootElement.GetProperty("sourceMembers");
        byte[] FileFor(string name) => PreparedLocalVehicleStore98.Read(Path.Combine(directory, name), 4096,
            PreparedLocalVehicleStore98.Text(members, name));
        byte[] index = FileFor("profile_index.vtx");
        if (index.Length != 36 || Word(index, 0) != 2 || Word(index, 4) != 4)
            throw new InvalidDataException("Unrecognised Steaming Chips point partition index.");
        var points = new Dictionary<uint, sbyte>();
        for (uint sector = 0; sector < 4; sector++)
        {
            int slot = 8 + (int)sector * 5;
            if (Word(index, slot) != sector || index[slot + 4] != 0)
                throw new InvalidDataException("The profile point index changed sector order.");
            byte[] data = FileFor(FormattableString.Invariant($"profile_{sector}_0.vtx"));
            if (data.Length < 28 || (data.Length - 28) % 10 != 0 || Word(data, 0) != 8 || Word(data, 4) != 2 ||
                Word(data, 8) != uint.MaxValue || Word(data, 12) != uint.MaxValue ||
                Word(data, data.Length - 12) != uint.MaxValue || Word(data, data.Length - 8) != uint.MaxValue ||
                Word(data, data.Length - 4) != 0)
                throw new InvalidDataException("Unsupported Steaming Chips junction overlay framing.");
            for (int at = 16; at < data.Length - 12; at += 10)
            {
                uint key = Word(data, at);
                if (Word(data, at + 4) != 2 || data[at + 8] != 7 || data[at + 9] > 1 ||
                    !route.Knots.TryGetValue(key, out var knot) || knot.Point.Sector != sector ||
                    !points.TryAdd(key, (sbyte)data[at + 9]))
                    throw new InvalidDataException("Foreign or repeated Steaming Chips source junction.");
                sourceRecordHashes?.Add(key, PreparedLocalVehicleStore98.Hash(data.AsSpan(at, 10).ToArray()));
            }
        }
        if (points.Count != 76) throw new InvalidDataException("Incomplete original Steaming Chips junction overlay.");
        return new ReadOnlyDictionary<uint, sbyte>(points);
    }

    private static uint Word(byte[] bytes, int at) => BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(at, 4));
}
