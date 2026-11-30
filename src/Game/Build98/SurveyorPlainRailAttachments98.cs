#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private static void CollectPlainRailRefresh98(SurveyorSourcePacket20 before, SurveyorSourcePacket20 after,
        uint movedKnot, Dictionary<uint, List<NativePortCurveState>> rebuilds)
    {
        if (ReferenceEquals(before, after) || before.Source is not { } source) return;
        // ANG1 0x48a318 restores the edited knot's own ports through 0x5f0ed4.
        // Opposite knots influence the curve controls and the occupancy test.
        foreach (uint handle in source.Knots[movedKnot].Handles)
        {
            if (!before.Links.TryGetValue(handle, out var link) || link.Kind != "tSkt" ||
                source.CompositeParents.ContainsKey(handle) ||
                !before.NativeCurves.ContainsKey(handle) ||
                !after.NativeCurves.TryGetValue(handle, out var curve)) continue;
            rebuilds.TryAdd(handle, [curve]);
        }
    }

    private static float StoredSplineSide98(SurveyorSourcePacket20 before, SplineAttachment98 actor)
    {
        var curve = before.NativeCurves[actor.Handle];
        float arc = actor.Forward ? actor.Distance : curve.TraversalLength - actor.Distance;
        var tangent = curve.Cache.SamplingCurve().PlanarTangentAt(arc);
        if (!actor.Forward) tangent = -tangent;
        var lateral = new Vector2(tangent.Y, tangent.X);
        if (lateral.LengthSquared == 0) return 0;

        var center = CompositeTracksidePose98(before, before, actor, actor.Handle, curve, actor.Distance, 0);
        var delta = SurveyorSourcePacketView96.World(actor.Position) - SurveyorSourcePacketView96.World(center);
        return Vector2.Dot(delta.Xz, lateral.Normalized());
    }
}
#endif
