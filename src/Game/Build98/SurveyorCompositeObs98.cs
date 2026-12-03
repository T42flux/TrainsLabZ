#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.ManagedS1;

internal static class SurveyorCompositeObs98
{
    private const int LengthWord = 16;
    private const int PositionOffset = 30;
    private const int YawOffset = 46;
    private const int LayerOffset = 58;
    private const int NameSizeOffset = 59;
    private const int NameOffset = 63;
    private const uint Industry = 0x6d494e44;
    private static readonly byte[] IndustryTail = Convert.FromHexString("010000000000803f0200000000000000010100");

    internal static bool IsSupportedTag(uint tag) => tag is 0x6f624372 or 0x74744f62 or Industry or
        TrainzLab.Assets.ClassicSourceGroundTextures98.RawFixedTrack98.ActorTag;

    internal static string Name(byte[] record)
    {
        int size = NativeBytes.Size(NativeBytes.U32(record, NameSizeOffset), 1024);
        NativeBytes.Bounds(record, NameOffset, size);
        if (size == 0 || record[NameOffset + size - 1] != 0)
            throw new InvalidDataException("Missing original attached actor name terminator.");
        return System.Text.Encoding.UTF8.GetString(record, NameOffset, size - 1);
    }

    internal static uint[] OwnedSpans(byte[] record, SurveyorNativeKuid key) => ReadOwners(record, key).Spans;

    internal static (uint[] Spans, HashSet<uint> Vertices) ReadOwners(byte[] record, SurveyorNativeKuid key,
        bool allowIndustryIncidence98 = false)
    {
        var (nodes, spans, ring) = Locate(record, key);
        var owners = new uint[NativeBytes.Size(NativeBytes.U32(record, spans - 4))];
        var counts = new uint[NativeBytes.Size(NativeBytes.U32(record, ring - 4))];
        int nodeCount = NativeBytes.Size(NativeBytes.U32(record, nodes - 4));
        bool industryIncidence = allowIndustryIncidence98 && NativeBytes.U32(record, 4) == Industry;
        var incidence = new uint[counts.Length];
        for (int index = 0; index < nodeCount; index++)
        {
            uint slot = NativeBytes.U32(record, nodes + index * 4);
            if (slot == uint.MaxValue) continue;
            if (slot >= counts.Length) throw new InvalidDataException("Missing native attached node slot.");
            counts[slot]++;
            if (industryIncidence) incidence[slot] += index == 0 || index == nodeCount - 1 ? 1u : 2u;
        }

        // The original live single-track MOIndustry serializer counts incident
        // spans. Earlier authored Build 98 OBS rings count the mesh nodes.
        bool nodesMatch = true;
        bool incidenceMatches = industryIncidence;
        var vertices = new HashSet<uint>();
        for (int index = 0; index < counts.Length; index++)
        {
            uint id = NativeBytes.U32(record, ring + index * 8);
            uint count = NativeBytes.U32(record, ring + index * 8 + 4);
            if (id == uint.MaxValue || !vertices.Add(id) || count == 0)
                throw new InvalidDataException("The native attached vertex ring has inconsistent ownership.");
            nodesMatch &= count == counts[index];
            incidenceMatches &= count == incidence[index];
        }
        if (!nodesMatch && !incidenceMatches && !NorthbayLegacyCompoundRings98.Matches(record, key, nodes - 8))
            throw new InvalidDataException("The native attached vertex ring has inconsistent ownership.");

        var unique = new HashSet<uint>();
        for (int index = 0; index < owners.Length; index++)
        {
            uint id = NativeBytes.U32(record, spans + index * 4);
            if (id == uint.MaxValue || !unique.Add(id))
                throw new InvalidDataException("The compound actor lacks a unique attached stretch.");
            owners[index] = id;
        }
        return (owners, vertices);
    }

    internal static byte[] Stamp(byte[] template, SurveyorNativeKuid key, uint id,
        SurveyorNativeCoordinate position, uint yaw, byte layer, SurveyorCompositeTrackPlacement98 track, string? name = null)
    {
        var (nodeWords, spanWords, ringWords) = Locate(template, key);
        if (track.NodeSlots.Count != NativeBytes.U32(template, nodeWords - 4) ||
            track.SpanIds.Count != NativeBytes.U32(template, spanWords - 4))
            throw new InvalidDataException("The carried track placement differs from the original node or span layout.");

        int originalRingBytes = checked(8 * NativeBytes.Size(NativeBytes.U32(template, ringWords - 4)));
        int replacementRingBytes = checked(8 * track.Knots.Count);
        var stamped = NativeBytes.Replace(template, ringWords, originalRingBytes, new byte[replacementRingBytes]);
        NativeBytes.U32(stamped, 0, id);
        position.Bytes().CopyTo(stamped, PositionOffset);
        NativeBytes.U32(stamped, YawOffset, yaw);
        stamped[LayerOffset] = layer;
        for (int i = 0; i < track.NodeSlots.Count; i++)
            NativeBytes.U32(stamped, nodeWords + i * 4, track.NodeSlots[i]);
        for (int i = 0; i < track.SpanIds.Count; i++)
            NativeBytes.U32(stamped, spanWords + i * 4, track.SpanIds[i]);
        NativeBytes.U32(stamped, ringWords - 4, checked((uint)track.Knots.Count));
        for (int i = 0; i < track.Knots.Count; i++)
        {
            var knot = track.Knots[i];
            NativeBytes.U32(stamped, ringWords + i * 8, knot.Handle);
            NativeBytes.U32(stamped, ringWords + i * 8 + 4, knot.Uses);
        }
        if (name is not null)
        {
            if (NativeBytes.U32(template, 4) != Industry || name.Length == 0 || name.Contains('\0'))
                throw new ArgumentException("Expected an original industry name.", nameof(name));
            byte[] encoded = System.Text.Encoding.UTF8.GetBytes(name + '\0');
            stamped = NativeBytes.Replace(stamped, NameOffset, NativeBytes.Size(NativeBytes.U32(stamped, NameSizeOffset)), encoded);
            NativeBytes.U32(stamped, NameSizeOffset, checked((uint)encoded.Length));
        }
        NativeBytes.U32(stamped, LengthWord, checked((uint)stamped.Length - 20));
        return stamped;
    }

    private static (int NodeWords, int SpanWords, int RingWords) Locate(byte[] record, SurveyorNativeKuid key)
    {
        var tag = NativeBytes.U32(record, 4);
        uint tint = key is { Content: 100824, PackedUser: uint.MaxValue } ? 0xff00ff00u : 0xff000000u;
        if (!IsSupportedTag(tag) || NativeBytes.U32(record, 8) != key.Content ||
            NativeBytes.U32(record, 12) != key.PackedUser || NativeBytes.U32(record, LengthWord) != record.Length - 20 ||
            NativeBytes.U32(record, 20) != 4 || NativeBytes.U32(record, 24) != tint ||
            record[28] != 0 || record[29] != 1 || (tag == Industry) != (Name(record).Length > 0))
            throw new InvalidDataException("The compound actor template is not the original MapObject4 frame.");
        int subclass = NameOffset + NativeBytes.Size(NativeBytes.U32(record, NameSizeOffset));
        if (NativeBytes.U32(record, subclass) != 0)
            throw new InvalidDataException("Unknown compound actor wire version.");
        int nodeWords = subclass + 8;
        int spanCount = EndOfArray(record, nodeWords, 4);
        int spanWords = checked(spanCount + 4);
        int ringCount = EndOfArray(record, spanWords, 4);
        int ringWords = checked(ringCount + 4);
        int tail = EndOfArray(record, ringWords, 8);
        bool validTail = tag switch
        {
            0x6f624372 => tail == record.Length - 4 && NativeBytes.U32(record, tail) == uint.MaxValue,
            Industry => record.AsSpan(tail).SequenceEqual(IndustryTail),
            _ => tail == record.Length
        };
        if (!validTail)
            throw new InvalidDataException("The compound actor has an unexpected class trailer.");
        return (nodeWords, spanWords, ringWords);
    }

    private static int EndOfArray(byte[] record, int firstWord, int stride)
    {
        int bytes = checked(stride * NativeBytes.Size(NativeBytes.U32(record, firstWord - 4)));
        NativeBytes.Bounds(record, firstWord, bytes);
        return firstWord + bytes;
    }
}
#endif
