namespace TrainzLab.Engine;

public sealed partial class Scene
{
    /// <summary>fix6: exact world bounds of each water batch (from the vertices it was built from), so the renderer
    /// culls water beyond the draw distance like terrain.</summary>
    public Dictionary<Mesh, (OpenTK.Mathematics.Vector3 Min, OpenTK.Mathematics.Vector3 Max)> WaterBounds927 { get; } =
        new(ReferenceEqualityComparer.Instance);
    private static (OpenTK.Mathematics.Vector3 Min, OpenTK.Mathematics.Vector3 Max) Bounds927(float[] vertices, int stride)
    {
        var min = new OpenTK.Mathematics.Vector3(float.PositiveInfinity);
        var max = new OpenTK.Mathematics.Vector3(float.NegativeInfinity);
        for (int i = 0; i + 2 < vertices.Length; i += stride)
        {
            var p = new OpenTK.Mathematics.Vector3(vertices[i], vertices[i + 1], vertices[i + 2]);
            min = OpenTK.Mathematics.Vector3.ComponentMin(min, p);
            max = OpenTK.Mathematics.Vector3.ComponentMax(max, p);
        }
        return (min, max);
    }

    /// <summary>fix6: instanced batches whose matrices or bounds are rewritten after the scene is built (animated
    /// scenery, crossing gates, turntable decks, industry parts, junction mode meshes). The renderer keeps these on
    /// its per-frame instance path; every other batch is static and keeps its uploaded instance list.</summary>
    internal HashSet<SceneryBatch> RuntimeMutableBatches927()
    {
        var set = new HashSet<SceneryBatch>(ReferenceEqualityComparer.Instance);
        foreach (var a in _sceneryAnimations) set.Add(a.Batch);
        foreach (var crossing in CrossingVisuals)
            foreach (var gate in crossing.Gates) set.Add(gate.Batch);
        foreach (var part in _turntableVisuals) set.Add(part.Batch);
        foreach (var junction in _junctionVisuals89)
            foreach (var batch in junction.Batches) set.Add(batch);
        foreach (var industry in industryDraws922) set.Add(industry.Batch);
        return set;
    }
}
