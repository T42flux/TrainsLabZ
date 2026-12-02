using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    private const uint Absent = uint.MaxValue;
    private const uint StretchTag = 0x746b5374, BridgeTag = 0x746b4272, KnotTag = 0x746b5678;
    private static readonly byte[] LegacyTrackHead = TrackWords(2, 4);
    private static readonly byte[] TrackHead = TrackWords(2, 5, 2);
    private static readonly byte[] TrackLinkTail = TrackWords(Absent, 16, 0xfeedceeb, 5, 2, Absent, 5, 2);
    private static readonly byte[] TrackKnotTail = TrackWords(Absent, 16);
    private static readonly byte[] TrackKnotFullTail = TrackWords(Absent, 16, 0xfeedceeb, 5, 2, Absent);
    private static readonly byte[] LegacyTrackKnotTail = TrackWords(Absent, 12, 0xfeedceeb, 1, Absent);
    private static readonly byte[] LegacyTrackLinkTail = TrackWords(Absent, 12, 0xfeedceeb, 1, Absent, 4);

    internal static Graph NormalizeRail(byte[] source)
    {
        bool legacy = source.AsSpan().StartsWith(LegacyTrackHead);
        if (!legacy && !source.AsSpan().StartsWith(TrackHead))
            throw new NotSupportedException("Classic track preparation supports monolithic TRK2/version 4 or 5.");
        int offset = legacy ? LegacyTrackHead.Length : TrackHead.Length;
        using var output = new MemoryStream(source.Length);
        using var writer = new BinaryWriter(output);
        writer.Write(TrackHead);
        var knots = new Dictionary<uint, uint[]>();
        var links = new Dictionary<uint, (uint Start, uint End, uint Tag)>();
        var convertedChildren = new List<(uint Parent, uint Child, uint Start, uint End)>();
        bool knotBank = false, complete = false;
        int stretchCount = 0, bridgeCount = 0;
        while (offset <= source.Length - 8)
        {
            uint identity = NativeBytes.U32(source, offset);
            if (identity == Absent)
            {
                if (!knotBank)
                {
                    byte[] tail = legacy ? LegacyTrackLinkTail : TrackLinkTail;
                    if (!source.AsSpan(offset).StartsWith(tail))
                        throw new InvalidDataException("Invalid Classic TRK link trailer.");
                    offset += tail.Length;
                    writer.Write(TrackLinkTail);
                    knotBank = true;
                    continue;
                }
                ReadOnlySpan<byte> remaining = source.AsSpan(offset);
                if (legacy && remaining.SequenceEqual(LegacyTrackKnotTail)) writer.Write(TrackKnotTail);
                else if (!legacy && (remaining.SequenceEqual(TrackKnotTail) || remaining.SequenceEqual(TrackKnotFullTail)))
                    writer.Write(remaining);
                else throw new InvalidDataException("Invalid Classic TRK knot trailer.");
                complete = true;
                break;
            }

            NativeBytes.Bounds(source, offset, 24);
            uint tag = NativeBytes.U32(source, offset + 4);
            int extent = NativeBytes.Size(NativeBytes.U32(source, offset + 16));
            if (extent < 4) throw new InvalidDataException("Invalid Classic TRK record length.");
            int body = offset + 20;
            byte[] payload = NativeBytes.Slice(source, body, extent);
            uint version = NativeBytes.U32(payload, 0);
            if (knotBank)
            {
                if (tag != KnotTag || version != 3 || extent != 41 ||
                    !knots.TryAdd(identity, Enumerable.Range(0, 4).Select(port => NativeBytes.U32(payload, 20 + port * 5))
                        .Where(port => port != Absent).ToArray()))
                    throw new NotSupportedException("Unsupported or repeated Classic TRK knot " + identity);
            }
            else
            {
                if ((tag, version, extent) == (StretchTag, 4, 24))
                {
                    Array.Resize(ref payload, 29);
                    NativeBytes.U32(payload, 0, 6);
                    stretchCount++;
                }
                else if ((tag, version, extent) == (BridgeTag, 2, 88) && NativeBytes.U32(payload, 4) == 4)
                {
                    var children = new List<(uint Child, uint Start, uint End)>();
                    for (int index = 0; index < 5; index++)
                    {
                        uint child = NativeBytes.U32(payload, 28 + index * 4);
                        uint start = NativeBytes.U32(payload, 48 + index * 4);
                        uint end = NativeBytes.U32(payload, 68 + index * 4);
                        if (child == Absent && start == Absent && end == Absent) continue;
                        if (child == Absent || start == Absent || end == Absent || children.Any(row => row.Child == child))
                            throw new InvalidDataException("Incomplete or duplicate Classic bridge child.");
                        children.Add((child, start, end));
                    }
                    byte[] normalized = new byte[34 + children.Count * 12];
                    NativeBytes.U32(normalized, 0, 3);
                    NativeBytes.U32(normalized, 4, 6);
                    payload.AsSpan(8, 20).CopyTo(normalized.AsSpan(8));
                    normalized[33] = (byte)children.Count;
                    for (int index = 0; index < children.Count; index++)
                    {
                        var (child, start, end) = children[index];
                        NativeBytes.U32(normalized, 34 + index * 12, start);
                        NativeBytes.U32(normalized, 38 + index * 12, end);
                        NativeBytes.U32(normalized, 42 + index * 12, child);
                        convertedChildren.Add((identity, child, start, end));
                    }
                    payload = normalized;
                    bridgeCount++;
                }
                else if (!(tag == StretchTag && version == 6 && extent >= 29) &&
                         !(tag == BridgeTag && version == 3 && extent >= 34))
                    throw new NotSupportedException($"Unsupported Classic TRK link {identity}, tag {tag:x8}, version {version}.");
                int endpoint = tag == StretchTag ? 4 : 8;
                if (!links.TryAdd(identity, (NativeBytes.U32(payload, endpoint), NativeBytes.U32(payload, endpoint + 4), tag)))
                    throw new InvalidDataException("Repeated Classic TRK link " + identity);
            }
            writer.Write(source.AsSpan(offset, 16));
            writer.Write(payload.Length);
            writer.Write(payload);
            offset = body + extent;
        }
        if (!complete) throw new InvalidDataException("Incomplete Classic TRK bank.");
        foreach (var (id, link) in links)
            if (!knots.TryGetValue(link.Start, out var start) || !start.Contains(id) ||
                !knots.TryGetValue(link.End, out var end) || !end.Contains(id))
                throw new InvalidDataException("Nonreciprocal endpoints for Classic TRK link " + id);
        foreach (var (id, ports) in knots)
            foreach (uint port in ports)
                if (!links.TryGetValue(port, out var link) || (link.Start != id && link.End != id))
                    throw new InvalidDataException($"Unresolved Classic TRK port {id}:{port}");
        foreach (var (parent, child, start, end) in convertedChildren)
            if (parent == child || !links.TryGetValue(child, out var link) || link.Tag != StretchTag ||
                !((link.Start == start && link.End == end) || (link.Start == end && link.End == start)))
                throw new InvalidDataException($"Classic bridge {parent} has nonmatching child {child}.");

        byte[] bytes = output.ToArray();
        // The short trailer retains the validated source form, as does the
        // host projector. The editor's general record reader needs its owning
        // container tail to open a topology object.
        byte[] reader = bytes.AsSpan().EndsWith(TrackKnotFullTail) ? bytes :
            bytes.Concat(TrackKnotFullTail.Skip(TrackKnotTail.Length)).ToArray();
        var track = new SurveyorNativeTrack(reader);
        foreach (var row in track.RawLinks)
            if (row.Tag == StretchTag) _ = track.ReadLink(row.Id);
        foreach (var row in track.RawKnots) _ = track.ReadKnot(row.Id);
        return new(bytes, track, stretchCount, bridgeCount, convertedChildren.Count);
    }

    private static byte[] TrackWords(params uint[] words)
    {
        byte[] bytes = new byte[words.Length * 4];
        for (int index = 0; index < words.Length; index++)
            NativeBytes.U32(bytes, index * 4, words[index]);
        return bytes;
    }
}
