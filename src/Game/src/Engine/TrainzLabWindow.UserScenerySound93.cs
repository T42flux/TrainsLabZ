namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private UserScenerySoundPosePlan93? UserScenerySoundPlan93=>_activeUserSession93?.Native.SceneryConversion?.SoundPlan;
    private bool HasUserScenerySoundRequirement93=>UserScenerySoundPlan93?.RequiresConsumer==true;
    // Root InitScenerySounds: immediately after constructing actual _sceneryAudio,
    // before ANY Tick/Event/RestoreContinuation on that owner.
    private void ApplyUserScenerySound93()
    {
        var plan=UserScenerySoundPlan93;if(plan?.RequiresConsumer!=true)return;
        if(_sceneryAudio is null)throw new InvalidOperationException("Saved sound-bearing scenery needs its actual logical sound owner before Driver activation.");
        _sceneryAudio.ApplyUserPosePlan93(plan);plan.RequireConsumed(_sceneryAudio);
    }
    // Root phase5 BEFORE RegisterSelectedAuthoredProfile. Phase3's visual fence
    // remains separate because sound owners are constructed during native phase4.
    private void RequireUserPairedSceneryConsumers93()
    {
        if(_activeUserSession93?.Native.TerrainHeight93 is{}height)
            height.RequireNativeConsumed();
        _activeUserSession93?.Native.Track93?.RequireNativeConsumed();
        UserScenerySoundPlan93?.RequireConsumed(_sceneryAudio);
    }
}
