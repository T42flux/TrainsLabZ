#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.LayerIntegration;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed partial class SurveyorEditorScene
{
    private Dictionary<SurveyorS1Instance,(SceneryBatch Batch,int Slot)> _plainPoseSlots98 =
        new(ReferenceEqualityComparer.Instance);
    internal int PlainPosePublications98 { get; private set; }
    internal int PlainPoseSlotsUpdated98 { get; private set; }

    private bool TryPublishPlainPose98(SurveyorS1SceneData route, SurveyorS1SceneData session,
        SurveyorLayerDocument layers)
    {
        SurveyorS1SceneData.PlainPoseDelta98? delta =
            session.Generation==_sessionGeneration && route.PlainPose98?.PreviousGeneration==_routeGeneration
                ? route.PlainPose98
                : route.Generation==_routeGeneration && session.PlainPose98?.PreviousGeneration==_sessionGeneration
                    ? session.PlainPose98 : null;
        if (delta is null) return false;
        using var timing=SurveyorS1Source.TraceObjectDrag98 ? new LoadTiming("Surveyor object slot publication") : null;
        RequirePublishedScenery97f11();
        _occurrences21.Verify();

        var slots=new (SceneryBatch Batch,int Slot)[delta.Previous.Length];
        for (int i=0;i<slots.Length;i++)
        {
            var old=delta.Previous[i];
            if ((layers.EffectiveFlags(old.Layer)&4)!=0) continue;
            if (!_plainPoseSlots98.TryGetValue(old,out var slot) ||
                !slot.Batch.Models[slot.Slot].Equals(old.Model) ||
                !slot.Batch.WorldMin[slot.Slot].Equals(old.Min) ||
                !slot.Batch.WorldMax[slot.Slot].Equals(old.Max))
                return false;
            slots[i]=slot;
        }
        int updated=0;
        for (int i=0;i<slots.Length;i++)
        {
            var (batch,slot)=slots[i];
            if (batch is null) continue;
            var next=delta.Current[i];
            _plainPoseSlots98.Remove(delta.Previous[i]);
            _plainPoseSlots98.Add(next,(batch,slot));
            batch.Models[slot]=next.Model;
            batch.WorldMin[slot]=next.Min;
            batch.WorldMax[slot]=next.Max;
            _scene.PendingSurveyorPoseCells98.Add(batch);
            updated++;
        }
        _layers=layers;
        _routeGeneration=route.Generation;
        _sessionGeneration=session.Generation;
        PlainPosePublications98++;
        PlainPoseSlotsUpdated98+=updated;
        return true;
    }
}
#endif
