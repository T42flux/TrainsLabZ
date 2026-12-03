using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record ClassicRoadTrafficBinding98(
    IReadOnlyList<ClassicRoadTrafficSpan98> Spans, ClassicRoadTrafficGraph98 Graph)
{
    internal static ClassicRoadTrafficBinding98 FromRoute(SceneAssets assets, NativeAuthoredRouteBinding route,
        IReadOnlyDictionary<string, ClassicRoadTrafficDefinition98> definitions,
        IReadOnlyList<ClassicRoadTrafficGraph98.Crossing> crossings)
    {
        if (assets.AuthoredRoute?.Sha256 != route.Source.Sha256)
            throw new InvalidDataException("Classic road graph belongs to a different current authored route.");

        var spans = new List<ClassicRoadTrafficSpan98>();
        var bounds = new Dictionary<uint, NativeCellBounds>();
        foreach (var row in assets.LinkHandles)
        {
            if (row.Class != "road" || !route.Source.Links.TryGetValue(row.Handle, out var link)) continue;
            if (row.Kuid != link.Kuid || row.Kind != link.Kind || row.KnotA != checked((int)link.Start) ||
                row.KnotB != checked((int)link.End) || !assets.SplineAssets.TryGetValue(link.Kuid, out var style) ||
                NativeTopologyGraph93.SourceClass93(assets, link, style) != "road")
                throw new InvalidDataException("Classic road lost its current source link and resource: " + row.Handle);

            var state = route.Catalog.Build(row.Handle);
            if (!float.IsFinite(state.TraversalLength) || state.TraversalLength < 0f || state.Curve is null)
                throw new InvalidDataException("Classic road has no initialized source curve: " + row.Handle);
            if (state.TraversalLength == 0f) continue;

            int handle = checked((int)row.Handle);
            var definition = definitions.GetValueOrDefault(link.Kuid);
            // TrackSpec reads the legacy defaults of zero and 10 m/s when its source omits the tags.
            spans.Add(new(row.Handle, link.Start, link.End, state.TraversalLength,
                definition?.EffectiveRateSeconds ?? 0f, definition?.SpeedMetersPerSecond ?? 10f,
                arc => route.Route.Position(new(handle, arc, true)),
                arc => NativeVehicleRenderPlacement.ToRender(route.Route.Tangent(new(handle, arc, true))),
                style.GroundedOffsetM.GetValueOrDefault()));
            bounds.Add(row.Handle, state.Bounds);
        }

        if (crossings.Any(crossing => crossing.Roads.Any(handle => !bounds.ContainsKey(handle))))
            throw new InvalidDataException("Classic crossing's source road is outside the initialized road graph.");
        return new(spans, new(spans, bounds, route.Catalog, crossings));
    }

    internal static ClassicRoadTrafficGraph98.Crossing? CrossingFromSource(int index, JsonElement owner,
        AuthoredRouteData current, ClassicRoadTrafficGraph98.CrossingPhase phase)
    {
        var roads = owner.GetProperty("attached").EnumerateArray()
            .Where(row => row.TryGetProperty("rail", out var rail) && rail.ValueKind == JsonValueKind.False)
            .Select(row => row.GetProperty("handle").GetUInt32())
            .Where(current.Links.ContainsKey).ToArray();
        if (roads.Length == 0) return null;

        var stops = new HashSet<uint>();
        foreach (var pair in owner.GetProperty("trigger_pairs").EnumerateArray())
        {
            if (pair.GetArrayLength() != 2 || pair[1].GetInt32() != 1)
                throw new InvalidDataException("Classic crossing has an invalid authored knot reference: " + index);
            uint knot = pair[0].GetUInt32();
            // The original crossing loader skips unresolved serialized references.
            if (current.Knots.ContainsKey(knot)) stops.Add(knot);
        }
        if (stops.Count == 0)
            throw new InvalidDataException("Classic crossing has roads but no current authorized stop knots: " + index);
        return new(index, stops.ToArray(), roads, phase);
    }
}
