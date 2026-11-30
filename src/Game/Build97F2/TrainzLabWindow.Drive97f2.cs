namespace TrainzLab.Engine;

/// <summary>build97-fix2: the driver menu's "Drive" (a driver with no queued commands).
///
/// The original hands the train to the AI autopilot (Train.SetAutopilotMode CONTROL_AUTOPILOT, no target). With no target
/// the manager's own speed demand (0x57f010 obstacle scan, 0x57f9e0 request, 0x57f718 pending target) drives at the line
/// speed limit and slows or stops for speed boards, red signals and trains ahead; ForceEnabled (manager +0x1c8) is set for
/// autopilot control, which also keeps the excess-speed derail check (0x54225c) from applying to the AI-driven train.
///
/// The port's earlier stand-in for this menu item was a full manual DCC throttle: the train ignored every limit, signal
/// and train ahead, ran at its maximum speed, derailed on curves "due to excess speed" (Arcade/Realistic) or ran into other
/// trains (user report, 12 Nov 2026: "train crashes, and train curve derailment"). Stop Train / Change Direction and the
/// player's own controls are unchanged; a Stop or brake command still takes the train back to manual control.</summary>
public sealed partial class TrainzLabWindow
{
    private bool DriveWithAutopilot97f2(Train train,out string refusal)
    {
        refusal="";
        if(_network is null){refusal="The driver has no track network.";return false;}
        // The AI driver works the brakes itself; a brake handle or handbrake left on by the player is released first,
        // exactly as a Stop/brake command takes the train back from the AI.
        if(train.Physics.TrainBrake!=TrainBrakeLevel.Release&&!train.TrySetTrainBrake(TrainBrakeLevel.Release,out refusal))return false;
        if(train.Physics.Handbrake&&!train.TrySetHandbrake(false,out refusal))return false;
        train.ApplyVmControl(new GslTrainControl{Index=train.ConsistIndex,AutopilotMode=NativeTrainControl.Autopilot,Dcc=0f},_network);
        if(train.NativeManager is{} manager)NativeDesktopControlInputs.Publish(manager.State,train,initial:true);
        if(train.NativeAutopilotMode!=NativeTrainControl.Autopilot){refusal="The train did not accept autopilot control.";return false;}
        return true;
    }
}
