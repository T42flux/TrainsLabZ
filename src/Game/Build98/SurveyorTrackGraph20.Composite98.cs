#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine.Surveyor.Backend20;

internal readonly record struct SurveyorCompositeEnd98(int Knot, byte Port, byte Group);

internal readonly record struct SurveyorCompositeSpan98(SurveyorCompositeEnd98 Start,
    SurveyorCompositeEnd98 End, SurveyorNativeKuid Resource, uint Flags);

internal sealed record SurveyorCompositeTrackPlan98(IReadOnlyList<SurveyorNativeCoordinate> Knots,
    IReadOnlyList<uint> NodeSlots, IReadOnlyList<SurveyorCompositeSpan98> Spans);

internal readonly record struct SurveyorCompositeKnot98(uint Handle, uint Uses);

internal sealed record SurveyorCompositeTrackPlacement98(IReadOnlyList<uint> NodeSlots,
    IReadOnlyList<SurveyorCompositeKnot98> Knots, IReadOnlyList<uint> SpanIds);

public sealed partial class SurveyorTrackGraph20
{
    private readonly Dictionary<uint, (SurveyorNativeKuid Resource, uint Flags)> _createdCompositeSpans98 = new();
    // Undo can return to any retained committed style. An attempt that fails
    // geometry validation never contributes to this actor's save ownership.
    private readonly Dictionary<uint, HashSet<SurveyorNativeKuid>> _adjoiningStyles98 = new();

    // Original fixed-track Add emits 0x84. Crossings, turntables and
    // industries retain their own stationary attached-track roles.
    private static bool CompositeSpanFlags98(uint flags) => flags is 0x54u or 0x84u or 0x94u;

    internal SurveyorCompositeTrackPlacement98 CreateCompositeTracks98(SurveyorCompositeTrackPlan98 plan, byte layer)
    {
        Layer(layer);
        MembershipTail();
        var nodeSlots = plan.NodeSlots.ToArray();
        var coordinates = plan.Knots.ToArray();
        var spans = plan.Spans.ToArray();
        if (coordinates.Length < 2 || spans.Length == 0)
            throw new InvalidDataException("Compound track placement has no authored topology.");
        foreach (var coordinate in coordinates)
            Position(coordinate);

        var knotUses = new uint[coordinates.Length];
        foreach (uint slot in nodeSlots)
        {
            if (slot == uint.MaxValue) continue;
            if (slot >= coordinates.Length)
                throw new InvalidDataException("Original composite node slot has no knot.");
            knotUses[slot]++;
        }
        if (knotUses.Any(uses => uses == 0))
            throw new InvalidDataException("Original composite knot has no named node.");

        var occupiedPorts = new byte[coordinates.Length];
        void CheckEnd(SurveyorCompositeEnd98 end)
        {
            if ((uint)end.Knot >= coordinates.Length || end.Port >= 4 || end.Port != occupiedPorts[end.Knot]++)
                throw new InvalidDataException("Original composite knot ports are not in their authored order.");
        }
        foreach (var span in spans)
        {
            if (span.Start.Knot == span.End.Knot || span.Resource.IsNullResource97f11 || !CompositeSpanFlags98(span.Flags))
                throw new InvalidDataException("Original composite stretch has an unsupported constructor.");
            CheckEnd(span.Start);
            CheckEnd(span.End);
        }
        if (occupiedPorts.Any(count => count == 0))
            throw new InvalidDataException("Original composite knot has no carried stretch.");

        var handles = new uint[coordinates.Length];
        var spanIds = new uint[spans.Length];
        Change((model, links, points) =>
        {
            for (int i = 0; i < coordinates.Length; i++)
                handles[i] = AddPointRow97f11(model, points, coordinates[i], layer);
            for (int i = 0; i < spans.Length; i++)
            {
                var span = spans[i];
                uint id = AddStretchRow97f11(model, links, handles[span.Start.Knot], handles[span.End.Knot],
                    span.Resource, layer, false, span.Start.Group, span.End.Group);
                NativeBytes.U32(Link(model, id), 40, span.Flags);
                spanIds[i] = id;
            }
        });
        _createdPoints.UnionWith(handles);
        _createdLinks.UnionWith(spanIds);
        for (int i = 0; i < spans.Length; i++)
        {
            _adjoiningStyles98.Remove(spanIds[i]);
            _createdCompositeSpans98[spanIds[i]] = (spans[i].Resource, spans[i].Flags);
        }

        var knots = handles.Select((handle, i) => new SurveyorCompositeKnot98(handle, knotUses[i])).ToArray();
        return new(Array.AsReadOnly(nodeSlots), Array.AsReadOnly(knots), Array.AsReadOnly(spanIds));
    }

    // Original actor retirement removes its own stretches and only the
    // endpoints whose last reciprocal link was one of those stretches.
    // The caller pairs this graph edit with the typed actor retirement.
    internal SurveyorTrackChange20 DeleteCompositeTracks98(IReadOnlyList<uint> ownerSpanIds, byte layer)
    {
        Layer(layer);
        MembershipTail();
        var handles = ownerSpanIds.Where(id => id != uint.MaxValue).ToHashSet();
        if (handles.Count == 0)
            throw new InvalidDataException("Compound track retirement has no live owner stretches.");
        return Change((model, _, _) =>
        {
            var parents = Parents20(model);
            var candidates = new HashSet<uint>();
            foreach (uint handle in handles)
            {
                var row = Link(model, handle);
                if (Tag(row) != 0x746b5374 || row[44] != layer ||
                    !CompositeSpanFlags98(NativeBytes.U32(row, 40)) || parents.ContainsKey(handle))
                    throw new InvalidDataException("Typed actor retirement has a foreign or non-carried stretch.");
                if (DetachedLink98(row)) continue;
                uint start = NativeBytes.U32(row, 24), end = NativeBytes.U32(row, 28);
                Detach(Point(model, start), handle);
                Detach(Point(model, end), handle);
                candidates.Add(start);
                candidates.Add(end);
            }
            foreach (uint handle in handles)
                model.Links.Remove(handle);
            foreach (uint point in candidates)
                if (Ports(Point(model, point)).All(port => port.Handle == uint.MaxValue))
                    model.Knots.Remove(point);
        });
    }

    private bool IsCreatedCompositeSpan98(uint id, byte[] row)
    {
        if (!_createdCompositeSpans98.TryGetValue(id, out var source) || NativeBytes.U32(row, 40) != source.Flags)
            return false;
        var style = new SurveyorNativeKuid(NativeBytes.U32(row, 8), NativeBytes.U32(row, 12));
        if (style != source.Resource && ((source.Flags & 0xc0) != 0x40 ||
            !_adjoiningStyles98.TryGetValue(id, out var inherited) || !inherited.Contains(style)))
            return false;
        var plain = (byte[])row.Clone();
        NativeBytes.U32(plain, 40, 0);
        return SurveyorTrackWire98.NewPlainStretch(plain);
    }
}
#endif
