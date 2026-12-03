#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

internal sealed class SurveyorCompositeShape98
{
    private readonly uint[] _nodeSlots;
    private readonly SurveyorCompositeSpan98[] _spans;
    private readonly Dictionary<string, Vector3[]> _archiveKnots;

    internal string Kind { get; }
    internal string Name { get; }
    internal string PlacementArchive { get; }
    internal ReadOnlyMemory<byte> OriginalObs { get; }
    internal IEnumerable<string> Archives => _archiveKnots.Keys;
    internal IReadOnlyList<uint> NodeSlots98 => _nodeSlots;
    internal IReadOnlyList<SurveyorCompositeSpan98> Spans98 => _spans;

    internal SurveyorCompositeShape98(string kind, string name, string placementArchive, byte[] originalObs,
        uint[] nodeSlots, SurveyorCompositeSpan98[] spans, Dictionary<string, Vector3[]> archiveKnots)
    {
        Kind = kind;
        Name = name;
        PlacementArchive = placementArchive;
        OriginalObs = originalObs;
        _nodeSlots = nodeSlots;
        _spans = spans;
        _archiveKnots = archiveKnots;
    }

    internal SurveyorCompositeShape98 WithSpans98(SurveyorCompositeSpan98[] spans) =>
        new(Kind, Name, PlacementArchive, OriginalObs.ToArray(), _nodeSlots, spans, _archiveKnots);

    // The caller supplies the actor's committed ground-adjusted point and yaw.
    // Model ATCH offsets use east, north and up, in native metres.
    internal SurveyorCompositeTrackPlan98 Place(string archive, SurveyorNativeCoordinate actorPosition, uint yawWord)
    {
        if (!_archiveKnots.TryGetValue(archive, out var offsets))
            throw new KeyNotFoundException("No original composite shape from " + archive);
        float yaw = BitConverter.UInt32BitsToSingle(yawWord);
        NativeBytes.Finite(yaw);
        var (sin, cos) = MathF.SinCos(yaw);
        var knots = new SurveyorNativeCoordinate[offsets.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            var node = offsets[i];
            Vector2 shift = new(cos * node.X - sin * node.Y, sin * node.X + cos * node.Y);
            var horizontal = BridgeGuideGeometry97f11.OffsetKnot(actorPosition, shift);
            float height = actorPosition.Z + node.Z;
            knots[i] = horizontal with { ZBits = BitConverter.SingleToUInt32Bits(height) };
        }
        return new(Array.AsReadOnly(knots), Array.AsReadOnly(_nodeSlots), Array.AsReadOnly(_spans));
    }
}

internal static class SurveyorCompositeShapes98
{
    internal static IReadOnlyDictionary<string, SurveyorCompositeShape98> Load(Stream gzip)
    {
        using var stream = new GZipStream(gzip, CompressionMode.Decompress, leaveOpen: true);
        using var doc = JsonDocument.Parse(stream);
        var root = doc.RootElement;
        if (root.GetProperty("schema").GetString() != "surveyor-composite-shapes/1")
            throw new InvalidDataException("Unknown original compound Surveyor shape manifest.");
        var shapes = new Dictionary<string, SurveyorCompositeShape98>(StringComparer.Ordinal);
        foreach (var item in root.GetProperty("assets").EnumerateObject())
            shapes.Add(item.Name, ReadShape(item.Value));
        return new ReadOnlyDictionary<string, SurveyorCompositeShape98>(shapes);
    }

    internal static SurveyorCompositeShape98 ReadShape(JsonElement row)
    {
        var slots = row.GetProperty("localSlots").EnumerateArray().Select(value => value.GetUInt32()).ToArray();
        var names = row.GetProperty("orderedNodes").EnumerateArray()
            .Select(value => value.GetProperty("name").GetString()!).ToArray();
        int count = row.GetProperty("liveKnotMap").GetArrayLength();
        if (slots.Length != names.Length || count < 2)
            throw new InvalidDataException("Original compound shape has no valid node map.");
        int NodeIndex(uint slot) => Array.IndexOf(slots, slot);

        var variants = new Dictionary<string, Vector3[]>(StringComparer.Ordinal);
        foreach (var variant in row.GetProperty("variants").EnumerateArray())
        {
            string archive = variant.GetProperty("config").GetProperty("archive").GetString()!;
            var source = variant.GetProperty("nodes");
            var knots = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                int node = NodeIndex((uint)i);
                if (node < 0 || !source.TryGetProperty(names[node], out var attachments) || attachments.GetArrayLength() != 1)
                    throw new InvalidDataException("Ambiguous original compound model attachment in " + archive);
                var position = attachments[0].GetProperty("localPosition");
                if (position.GetArrayLength() != 3)
                    throw new InvalidDataException("Original compound mesh attachment has no 3D position.");
                knots[i] = new(position[0].GetSingle(), position[1].GetSingle(), position[2].GetSingle());
            }
            variants.Add(archive, knots);
        }

        SurveyorCompositeEnd98 ReadEnd(JsonElement span, int index)
        {
            var aliases = span.GetProperty("liveNodeAliases")[index];
            uint knot = slots[aliases[0].GetInt32()];
            if (knot >= count || aliases.EnumerateArray().Any(alias => slots[alias.GetInt32()] != knot))
                throw new InvalidDataException("Original compound span aliases disagree on their parent node.");
            var port = span.GetProperty("ports")[index];
            return new((int)knot, port.GetProperty("slot").GetByte(), port.GetProperty("group").GetByte());
        }
        var spans = new List<SurveyorCompositeSpan98>();
        foreach (var span in row.GetProperty("sessionSpans").EnumerateArray())
        {
            var resource = span.GetProperty("resource");
            var kuid = new SurveyorNativeKuid(resource[1].GetUInt32(), resource[0].GetUInt32());
            spans.Add(new(ReadEnd(span, 0), ReadEnd(span, 1), kuid, span.GetProperty("flags").GetUInt32()));
        }
        string placementArchive = row.GetProperty("placementArchive").GetString()!;
        if (!variants.ContainsKey(placementArchive))
            throw new InvalidDataException("The native compound placement archive is missing from its shape variants.");
        return new(row.GetProperty("kind").GetString()!, row.GetProperty("name").GetString()!, placementArchive,
            Convert.FromHexString(row.GetProperty("obs").GetString()!), slots, spans.ToArray(), variants);
    }
}
#endif
