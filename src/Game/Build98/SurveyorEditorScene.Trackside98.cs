#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed partial class SurveyorEditorScene
{
    private Dictionary<SurveyorEditorActor,List<(SceneryBatch Batch,int Slot)>> _tracksideSlots98 = new();
    private (SceneryBatch Batch,int Slot)[] _tracksidePreview98 = [];

    internal void BeginTracksidePreview98(SurveyorEditorActor actor)
    {
        Context();
        EndTracksidePreview98();
        _tracksidePreview98 = _tracksideSlots98.TryGetValue(actor,out var list) ? list.ToArray() :
            actor.Session ? [] : _originalLayers26.TracksideSlots98(actor.Id);
    }

    internal void SetTracksidePreview98(Matrix4? transform)
    {
        foreach (var (batch,slot) in _tracksidePreview98)
        {
            if (transform is { } delta) (batch.SurveyorTracksidePreview98 ??= new())[slot] = delta;
            else batch.SurveyorTracksidePreview98?.Remove(slot);
        }
    }

    internal void EndTracksidePreview98()
    {
        SetTracksidePreview98(null);
        _tracksidePreview98 = [];
    }
}
#endif
