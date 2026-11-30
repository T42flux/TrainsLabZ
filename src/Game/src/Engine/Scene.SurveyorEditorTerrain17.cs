#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Collections.Generic;
using System.Linq;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

// Root-owned NEW partial-file proposal. Scene is ALREADY partial in f6. Requires
// ONLY the TerrainMesh/TerrainChunks136 setter hunks; no old full Scene copy.
public sealed partial class Scene
{
    internal void SetSurveyorTerrain17(Mesh terrain,IReadOnlyList<(Mesh Mesh,Vector3 Centre)> water,IReadOnlyList<TerrainChunk136> chunks)
    {
        if(terrain is null||water.Any(w=>w.Mesh is null))throw new ArgumentException("Actual completed editor GPU resources are required.");
        if(chunks.Sum(c=>c.IndexCount)!=terrain.IndexCount)throw new ArgumentException("Terrain chunk/index ownership differs from actual GPU geometry.");
        WaterMeshes.EnsureCapacity(water.Count);TerrainMesh=terrain;TerrainChunks136=chunks;WaterMeshes.Clear();WaterMeshes.AddRange(water);
    }
}
#endif
