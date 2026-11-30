namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Root phase0, immediately AFTER its existing AdoptForDesktopPublication and
    // BEFORE Renderer construction/first culling/native startup. No duplicate owner.
    private void ApplyUserNativeScenery93(Scene actualScene)
    {
        var plan=_activeUserSession93;if(plan is null)return;
        plan.Native.WaterConversion?.Consume(actualScene);
        plan.Native.TerrainHeight93?.ConsumeScene(actualScene);
        plan.Native.Track93?.ConsumeScene(actualScene);
        plan.TopologyConsumer93?.ConsumeScene(actualScene);
        if(plan.Native.SceneryConversion is null)return;
        plan.RequireSceneConversionBound(actualScene);
        plan.SceneryBinding!.ConsumeAfterOwnerAdoption(actualScene.SurveyorScenery);
    }
}
