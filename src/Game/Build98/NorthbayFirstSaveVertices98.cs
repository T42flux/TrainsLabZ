using System.Buffers.Binary;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

internal sealed class NorthbayFirstSaveVertices98
{
    internal const string Directory = "session/northbay-vtx/";
    internal const string Owner = "northbay-first-save-vtx2";
    private static readonly byte[] Header = Convert.FromHexString("0800000002000000ffffffffffffffff");
    private static readonly byte[] Trailer = Convert.FromHexString("ffffffffffffffff00000000");
    private sealed record Slot(string File, int Offset, NorthbayFirstSavePoint98 Point);
    private readonly Dictionary<uint, Slot> slots;
    private readonly Dictionary<string, byte[]> original;

    private NorthbayFirstSaveVertices98(Dictionary<uint, Slot> slots, Dictionary<string, byte[]> original)
    {
        this.slots = slots;
        this.original = original;
    }

    internal IEnumerable<string> Files => original.Keys;
    internal static bool IsMember(string file) => file.StartsWith(Directory, StringComparison.OrdinalIgnoreCase);

    internal static NorthbayFirstSaveVertices98 Read(PartitionedNativeProfileImports98.Profile profile,
        JsonElement ledger, IReadOnlyDictionary<uint, NorthbayFirstSavePoint98> points)
    {
        var byVertex = points.Values.ToDictionary(point => point.ModernVertexId);
        var slots = new Dictionary<uint, Slot>();
        var original = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        var seen = new HashSet<uint>();
        foreach (var bank in ledger.EnumerateArray().GroupBy(row => row.GetProperty("partition").GetString()!, StringComparer.Ordinal))
        {
            string file = Directory + bank.Key;
            byte[] data = profile.ReadMember(bank.Key);
            int body = data.Length - Header.Length - Trailer.Length;
            var ordered = bank.OrderBy(row => row.GetProperty("offset").GetInt32()).ToArray();
            if (body != 10 * ordered.Length || !data.AsSpan().StartsWith(Header) || !data.AsSpan().EndsWith(Trailer))
                throw new InvalidDataException("Native Northbay VTX2 partition framing differs.");
            bool owned = false;
            for (int i = 0; i < ordered.Length; i++)
            {
                var row = ordered[i];
                int at = Header.Length + 10 * i;
                uint vertex = row.GetProperty("sourceVertexId").GetUInt32();
                byte branch = row.GetProperty("flags").GetByte();
                if (row.GetProperty("offset").GetInt32() != at || row.GetProperty("version").GetInt32() != 2 ||
                    row.GetProperty("kind").GetInt32() != 7 || branch > 1 || !seen.Add(vertex) ||
                    BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at, 4)) != vertex ||
                    BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(at + 4, 4)) != 2 ||
                    data[at + 8] != 7 || data[at + 9] != branch)
                    throw new InvalidDataException("Native Northbay VTX2 vertex or flags differ.");
                if (!byVertex.TryGetValue(vertex, out var point)) continue;
                if (point.LegacyKnotId != row.GetProperty("legacyKnotId").GetUInt32() || point.Branch != branch)
                    throw new InvalidDataException("Northbay VTX2 point has a different route vertex or original branch.");
                slots.Add(point.ActorId, new(file, at + 9, point));
                owned = true;
            }
            if (owned) original.Add(file, data);
        }
        if (seen.Count != 116 || slots.Count != 109 || original.Count != 22)
            throw new InvalidDataException("The original Northbay VTX2 point census differs.");
        return new(slots, original);
    }

    internal void Validate(IReadOnlyList<SurveyorProfileJunctionEdit98> edits)
    {
        var seen = new HashSet<uint>();
        foreach (var edit in edits)
        {
            if (!slots.TryGetValue(edit.Actor, out var slot) || slot.Point.LegacyKnotId != edit.Knot ||
                edit.Branch is < 0 or > 1 || edit.Branch == slot.Point.Branch || !seen.Add(edit.Actor))
                throw new InvalidDataException("A Northbay VTX2 edit does not name a distinct original route point and changed branch.");
        }
    }

    internal byte[] Encode(string file, IReadOnlyList<SurveyorProfileJunctionEdit98> edits, bool keepOriginal)
    {
        byte[]? result = keepOriginal ? (byte[])original[file].Clone() : null;
        foreach (var edit in edits)
        {
            var slot = slots[edit.Actor];
            if (slot.File != file) continue;
            result ??= (byte[])original[file].Clone();
            result[slot.Offset] = checked((byte)edit.Branch);
        }
        return result ?? Array.Empty<byte>();
    }

    internal void RequireReadback(IReadOnlyDictionary<string, byte[]> files, IReadOnlyList<SurveyorProfileJunctionEdit98>? edits)
    {
        edits ??= Array.Empty<SurveyorProfileJunctionEdit98>();
        Validate(edits);
        if (files.Keys.Any(file => IsMember(file) && !original.ContainsKey(file)))
            throw new InvalidDataException("Saved Northbay VTX2 envelope contains a foreign partition.");
        foreach (string file in original.Keys)
        {
            bool present = files.TryGetValue(file, out byte[]? actual);
            var expected = Encode(file, edits, present);
            if (present ? !actual!.AsSpan().SequenceEqual(expected) : expected.Length != 0)
                throw new InvalidDataException("Saved Northbay VTX2 bytes differ from the original bank and its exact branch edits.");
        }
    }
}
