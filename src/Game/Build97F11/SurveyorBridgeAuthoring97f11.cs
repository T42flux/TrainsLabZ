#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed record SurveyorBridgePlan97f11(SurveyorNativeKuid Carried, float[] Offsets, uint Flags)
{
    internal IReadOnlyList<bool> LaneDirections98 { get; init; } = [];
}

internal static partial class BridgeGuideGeometry97f11
{
    internal static bool TryNativeConstructor97f11(string key, out string carried, out int lanes, out uint flags)
    {
        carried = "";
        lanes = 0;
        flags = 0;
        if (!AuthoredChildOffsets.TryGetValue(key, out var offsets) ||
            !AuthoredChildResources.TryGetValue(key, out var resource) ||
            !BridgeConstructorFlags97f11.TryGetValue(key, out flags)) return false;
        carried = resource;
        lanes = offsets.Length;
        return true;
    }

    internal static SurveyorBridgePlan97f11? AuthoringPlan(SceneAssets assets, SplineAssetInfo asset)
    {
        if (asset.LocalBridge98 is { } local)
        {
            if (local.Offsets.Length != 0 &&
                (!assets.SplineAssets.TryGetValue(LocalBridgeDefinition98.Wire(local.Carried), out var carriedAsset) ||
                 carriedAsset.Class is not ("rail" or "road" or "wire" or "other") ||
                 !assets.HasSplineGeometry98(carriedAsset)))
                return null;
            return new(local.Carried, local.Offsets, local.Flags) { LaneDirections98 = asset.BridgeLaneDirections98 };
        }
        if (asset.Class is not ("bridge" or "road-bridge") ||
            assets.SourceBridgeSpecifications is not { } definitions ||
            !definitions.Specifications.TryGetValue(asset.Kuid, out var spec) || spec.Kind != "bridge")
            return null;

        if (spec.Construction98 is { } route)
        {
            if (route.Offsets.Length != 0 &&
                (!assets.SplineAssets.TryGetValue(LocalBridgeDefinition98.Wire(route.Carried), out var carriedAsset) ||
                 carriedAsset.Class is not ("rail" or "road" or "wire" or "other") ||
                 !assets.HasSplineGeometry98(carriedAsset)))
                return null;
            return new(route.Carried, route.Offsets, spec.Height > 0f ? 8u : 0u) { LaneDirections98 = route.Directions };
        }

        if (!AuthoredChildOffsets.TryGetValue(asset.Kuid, out var offsets) ||
            !AuthoredChildResources.TryGetValue(asset.Kuid, out var carried)) return null;
        if (offsets.Length == 0) return new(default, offsets, spec.Height > 0f ? 8u : 0u);
        if (!assets.SplineAssets.TryGetValue(carried, out var child) ||
            child.Class is not ("rail" or "road" or "wire" or "other") ||
            !assets.HasSplineGeometry98(child))
            return null;
        var key = carried.Split(':');
        var resource = new SurveyorNativeKuid(uint.Parse(key[1], System.Globalization.CultureInfo.InvariantCulture),
            unchecked((uint)int.Parse(key[0], System.Globalization.CultureInfo.InvariantCulture)));
        // TrackStretch constructor 0x5ff1f8 begins with zero flags. Bridge
        // creation 0x615444 adds bit 8 for a positive authored height (0x5d8bac).
        return new(resource,offsets,spec.Height > 0f ? 8u : 0u) { LaneDirections98 = asset.BridgeLaneDirections98 };
    }

    internal static SurveyorNativeCoordinate ConstrainEndpoint98(SceneAssets assets, SplineAssetInfo asset,
        SurveyorNativeCoordinate requested, SurveyorNativeCoordinate opposite, bool normalize = true)
    {
        // BridgeSpec constructors set +0x9e. The base istunnel setting or
        // BridgeSpec::Load with positive authored height sets +0xa0.
        if (assets.SourceBridgeSpecifications is not { } definitions ||
            !definitions.Specifications.TryGetValue(asset.Kuid, out var spec) || spec.Kind != "bridge" ||
            (spec.Height <= 0f && !asset.IsTunnelSnap98))
            return requested;

        var fitted = ConstrainGridEndpoint98(requested, opposite);
        return normalize ? NormalizeEndpoint98(fitted) : fitted;
    }

    // ANG1 0x5ff5c4 leaves locals in the original request sector.
    // Normalize only once before entering the port's persisted graph.
    internal static SurveyorNativeCoordinate NormalizeEndpoint98(SurveyorNativeCoordinate fitted)
        => fitted.X is >= 0f and < 720f && fitted.Y is >= 0f and < 720f
            ? fitted : OffsetKnot(fitted, Vector2.Zero);

    private static SurveyorNativeCoordinate ConstrainGridEndpoint98(SurveyorNativeCoordinate requested,
        SurveyorNativeCoordinate opposite)
    {
        float anchorX = opposite.X + (opposite.SectorX - requested.SectorX) * 720f;
        float anchorY = opposite.Y + (opposite.SectorY - requested.SectorY) * 720f;
        float dx = requested.X - anchorX, dy = requested.Y - anchorY;
        float x = MathF.Floor(requested.X / 10f + .5f) * 10f;
        float y = MathF.Floor(requested.Y / 10f + .5f) * 10f;
        if (x == anchorX && y == anchorY)
        {
            // 0x5ff698 translates the rounded point along the pre-round
            // direction, then floors instead of rounding to the grid.
            float scale = 1f / MathF.Sqrt(dy * dy + dx * dx + .0001f);
            x = MathF.Floor((x + dx * scale * 30.9f) / 10f) * 10f;
            y = MathF.Floor((y + dy * scale * 30.9f) / 10f) * 10f;
        }
        return requested with { XBits = BitConverter.SingleToUInt32Bits(x), YBits = BitConverter.SingleToUInt32Bits(y) };
    }

    internal static Vector2 ChildNormal(SurveyorNativeCoordinate from, SurveyorNativeCoordinate to)
    {
        float dx = (to.SectorX - from.SectorX) * 720f + (to.X - from.X);
        float dy = (to.SectorY - from.SectorY) * 720f + (to.Y - from.Y);
        float squared = dx * dx + dy * dy;
        if (!(squared > 0f) || !float.IsFinite(squared))
            throw new InvalidDataException("Bridge child knots need a nonzero horizontal direction.");
        float distance = squared * (1f / MathF.Sqrt(squared));
        return new(-dy / distance, dx / distance);
    }

    internal static SurveyorNativeCoordinate OffsetKnot(SurveyorNativeCoordinate parent, Vector2 shift)
    {
        float x = parent.X + shift.X, y = parent.Y + shift.Y;
        int sx = (int)MathF.Floor(x / 720f), sy = (int)MathF.Floor(y / 720f);
        return SurveyorNativeCoordinate.FromLocal(checked((short)(parent.SectorX + sx)),
            checked((short)(parent.SectorY + sy)), x - sx * 720f, y - sy * 720f, parent.Z);
    }
}
#endif
