#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Backend21;
namespace TrainzLab.Engine;
public static partial class RailGroundFit
{
    public static (float[] Vertices,uint[] Indices) FitSurveyor21(SurveyorTerrainInputs21 current,float[] vertices,uint[] indices,int stride)
    {current.AssertUnchanged();return FitSegments21(current.RailSegments,vertices,indices,stride);}
}
#endif
