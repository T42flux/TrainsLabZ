#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Backend21;
namespace TrainzLab.Engine;
public static partial class TerrainOpenings
{
    public static (float[] Vertices,uint[] Indices) CutSurveyor21(SurveyorTerrainInputs21 current,float[] vertices,uint[] indices,int stride)
    {
        current.AssertUnchanged();
        return CutBoundSurveyor98(current, vertices, indices, stride);
    }

    internal static (float[] Vertices, uint[] Indices) CutBoundSurveyor98(
        SurveyorTerrainInputs21 current, float[] vertices, uint[] indices, int stride)
        => CutVolumes21(SurveyorVolumes98(current), vertices, indices, stride);

    private static List<Volume> SurveyorVolumes98(SurveyorTerrainInputs21 current)
    {
        var volumes=new List<Volume>();
        foreach(var tunnel in current.Tunnels)AppendTunnel21(volumes,current.Assets,current.Assets.SplineAssets[tunnel.Kuid],tunnel.Points);
        foreach(var table in current.Pits)AppendPit21(volumes,table);
        return volumes;
    }

    internal static Func<float[],uint[],(float[] Vertices,uint[] Indices)> PrepareSplineCuts98(SurveyorTerrainInputs21 current)
    {
        var volumes = SurveyorVolumes98(current);
        var index = volumes.Count == 0 ? null : IndexCutVolumes98(volumes);
        return (vertices,indices) => CutVolumes21(volumes,vertices,indices,TerrainBoards97f1.Stride,preview98:true,volumeIndex:index);
    }
}
#endif
