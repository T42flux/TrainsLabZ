using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97-fix13 (user 24 Nov 2026: things behind the player hidden, far trains costing near nothing, 20 trains on a
/// big route must not lag). Parts were already culled one by one (draw distance by part origin, then view frustum by part
/// bounds; Fix 6). A whole consist is now tested once per frame against the union of every part's bounds, every LOD
/// alternate's bounds and every part origin: when that union is beyond the vehicle draw distance or outside the view
/// frustum, every part would have been culled by those same tests, so the consist's per-part work (frustum tests, GPU pose
/// lookups, instance submission) is skipped. Exactly the same parts are drawn. Engine smoke is no longer emitted for
/// locomotives beyond the draw distance (+300 m for drifting particles): those particles were discarded by the smoke shader
/// anyway and used up the shared particle budget. Simulation, readback, saves and sounds do not read any of this.
/// TRAINZLAB_TRAIN_RELEVANCE97F13=0 disables.</summary>
public sealed partial class Renderer
{
    internal static readonly bool TrainRelevance97f13 = System.Environment.GetEnvironmentVariable("TRAINZLAB_TRAIN_RELEVANCE97F13") != "0";
    private const float SmokeMargin97f13 = 300f;
    public int VehicleConsistsCulled97f13 { get; private set; }
    public int VehicleConsistsDrawn97f13 { get; private set; }
    private int _relevanceFrame97f13 = -1;

    private bool VehicleConsistOutOfView97f13(ConsistInstance consist, Frustum frustum, Vector3 eye, float vehicleDistance)
    {
        if (_relevanceFrame97f13 != _frame927) { _relevanceFrame97f13 = _frame927; VehicleConsistsCulled97f13 = VehicleConsistsDrawn97f13 = 0; }
        if (!TrainRelevance97f13) return false;
        Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
        foreach (var draw in consist.Parts)
        {
            if (draw.QueueInstanceCargo98 && (draw.SourceInstanceModels?.Count ?? 0) == 0) continue;
            Include(draw, ref min, ref max);
            if (draw.LodAlternates is { } alternates)
                foreach (var alternate in alternates) Include(alternate, ref min, ref max);
        }
        if (!(min.X <= max.X && min.Y <= max.Y && min.Z <= max.Z) || !float.IsFinite(min.X + max.X + min.Y + max.Y + min.Z + max.Z))
        { VehicleConsistsDrawn97f13++; return false; } // no usable bounds: keep the per-part path
        bool culled = false;
        if (vehicleDistance > 0)
        {
            float limit = vehicleDistance + VehicleCullMargin927;
            Vector3 nearest = Vector3.Clamp(eye, min, max);
            if ((nearest - eye).LengthSquared > limit * limit) culled = true;
        }
        if (!culled && !frustum.IntersectsAabb(min, max)) culled = true;
        if (culled) { VehicleConsistsCulled97f13++; PlacementsCulled += consist.Parts.Count; }
        else VehicleConsistsDrawn97f13++;
        return culled;

        static void Include(ConsistDraw draw, ref Vector3 min, ref Vector3 max)
        {
            min = Vector3.ComponentMin(min, draw.WorldMin); max = Vector3.ComponentMax(max, draw.WorldMax);
            Vector3 origin = draw.Model.ExtractTranslation();
            min = Vector3.ComponentMin(min, origin); max = Vector3.ComponentMax(max, origin);
        }
    }

    /// <summary>True when smoke emitted at <paramref name="position"/> could not be seen within the current draw distance.</summary>
    internal bool BeyondSmokeRange97f13(Vector3 position)
    {
        if (!TrainRelevance97f13 || !(_drawDistance927 > 0)) return false;
        float limit = _drawDistance927 + SmokeMargin97f13;
        return (position - _eye927).LengthSquared > limit * limit;
    }
}
