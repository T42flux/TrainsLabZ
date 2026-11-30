#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private NativeLayerSceneLease93? _nativeLayerLease93;
    public IDisposable ConsumeEditedDomainLayers93(NativeRemainingScenePlan93 plan)
    {
        if(!ReferenceEquals(Assets.NativeRemainingPlan93,plan)||_nativeLayerLease93 is not null||_surveyorOriginalLayerOwner26 is not null||SurveyorVehicleVisible90 is not null)throw new InvalidOperationException("Edited native layers require the exact current Driver source and exclusive visibility owner.");
        var owner=new NativeLayerSceneLease93(this,plan);owner.Commit();_nativeLayerLease93=owner;return owner;
    }
    private sealed class NativeLayerSceneLease93:IDisposable
    {
        private readonly Scene scene;private readonly NativeRemainingScenePlan93 plan;private readonly int thread=Environment.CurrentManagedThreadId;
        private readonly Dictionary<SceneryBatch,bool[]?> previous=new();private readonly Dictionary<SceneryBatch,bool[]> masks=new();private readonly Func<int,int,bool> vehicleVisible;private bool active;
        internal NativeLayerSceneLease93(Scene scene,NativeRemainingScenePlan93 plan)
        {
            this.scene=scene;this.plan=plan;vehicleVisible=(c,v)=>plan.Vehicles.Visible(plan.Source.Layers,c,v);
            foreach(var pair in scene._surveyorOccurrences21)
            {
                var occurrence=pair.Value;if(!masks.TryGetValue(occurrence.Batch,out var mask)){mask=new bool[occurrence.Batch.Count];masks.Add(occurrence.Batch,mask);previous.Add(occurrence.Batch,occurrence.Batch.SurveyorOriginalHiddenSlots26);}
                if(occurrence.Slot<0||occurrence.Slot>=mask.Length)throw new InvalidDataException("Actual scenery occurrence no longer owns its native visibility slot.");
                mask[occurrence.Slot]=plan.Scenery.HiddenPlacements.Contains(pair.Key)||(previous[occurrence.Batch]?[occurrence.Slot]??false);
            }
            foreach(int index in plan.Scenery.HiddenPlacements)if(!scene._surveyorOccurrences21.ContainsKey(index)&&index<plan.Scenery.Placements.Count)throw new InvalidDataException("Hidden/retired native actor has no actual scene occurrence to mask.");
        }
        internal void Commit()
        {
            if(active||Environment.CurrentManagedThreadId!=thread)throw new InvalidOperationException("Native layer source owner thread required.");
            foreach(var pair in masks)pair.Key.SurveyorOriginalHiddenSlots26=pair.Value;scene.SurveyorVehicleVisible90=vehicleVisible;active=true;
        }
        public void Dispose()
        {
            if(!active)return; // build97: closing the window retires this lease from the window thread (it was committed while loading)
            foreach(var pair in masks)if(!ReferenceEquals(pair.Key.SurveyorOriginalHiddenSlots26,pair.Value))throw new InvalidOperationException("Native visibility mask was replaced by another owner.");
            if(!ReferenceEquals(scene.SurveyorVehicleVisible90,vehicleVisible))throw new InvalidOperationException("Native vehicle layer owner changed outside its lifetime.");
            foreach(var pair in previous)pair.Key.SurveyorOriginalHiddenSlots26=pair.Value;scene.SurveyorVehicleVisible90=null;scene._nativeLayerLease93=null;active=false;
        }
    }
}
#endif
