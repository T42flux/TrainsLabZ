using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    /// <summary>build97-fix1: the route's terrain as 720 m baseboards of 10 m tiles (TerrainBoards97f1).</summary>
    public TerrainBoards97f1? Boards97f1 { get; private set; }

    /// <summary>Surveyor terrain publication: adopt the edited board set (unchanged boards keep their GPU mesh, touched
    /// boards upload only their changed rows) and the editor's identity token + water.</summary>
    internal void SetSurveyorPreviewBoards98(TerrainBoards97f1 boards)
        => Boards97f1 = TerrainBoards97f1.Adopt(Boards97f1, boards);

    internal void SetSurveyorBoards97f1(Mesh token, TerrainBoards97f1 boards, IReadOnlyList<(Mesh Mesh, Vector3 Centre)> water)
    {
        WaterMeshes.EnsureCapacity(water.Count);
        Boards97f1 = TerrainBoards97f1.Adopt(Boards97f1, boards);
        TerrainMesh = token; TerrainChunks136 = TerrainBoards97f1.TokenChunks;
        WaterMeshes.Clear(); WaterMeshes.AddRange(water);
    }
}
