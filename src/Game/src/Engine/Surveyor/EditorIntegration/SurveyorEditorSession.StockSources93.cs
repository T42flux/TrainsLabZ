#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.TrainAuthoring;
namespace TrainzLab.Engine.Surveyor.EditorIntegration;
public sealed partial class SurveyorEditorSession
{
    // Root initialization loads the actual installed context banks once, before
    // receipt replay; normal preview hydration receives precisely the same set.
    private IReadOnlyList<NativeTrainStockSource93> _installedTrainStockUi93=Array.Empty<NativeTrainStockSource93>();
}
#endif
