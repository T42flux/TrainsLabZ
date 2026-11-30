using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly PlayerInputLease93 _playerInputLease93=new();
    private bool SelectedPlayerConsistHealthy93=>_sim is{} world&&world.CanPlayerControlMembers93(ActiveUiMembers());
    private bool PlayerDrivingInputAllowed93=>SelectedPlayerConsistHealthy93&&_playerInputLease93.Ready&&!_driverViewPending93;

    private void ReconcilePlayerInput93()
    {
        var members=ActiveUiMembers();
        object? owner=members.Count==0?null:_sim?.CurrentManagerOwner93(members[0]);
        bool healthy=_sim is{} world&&world.CanPlayerControlMembers93(members)&&!_driverViewPending93;
        bool held=UiPointerDown||KeyboardState.IsKeyDown(Keys.W)||KeyboardState.IsKeyDown(Keys.Up)||
            KeyboardState.IsKeyDown(Keys.S)||KeyboardState.IsKeyDown(Keys.Down)||KeyboardState.IsKeyDown(Keys.H)||
            KeyboardState.IsKeyDown(Keys.V)||KeyboardState.IsKeyDown(Keys.N)||
            KeyboardState.IsKeyDown(Keys.A)||KeyboardState.IsKeyDown(Keys.Apostrophe);
        if(!_playerInputLease93.Observe(_sim,owner,_activeSelectedVehicleKey,healthy,held))return;
        _driverDccDragging=false;_cabHudDrag=-1;_cabHudKeyUp=_cabHudKeyDown=false;
        _uiPressedControl=_uiPressActivatedControl=null;
        ReleaseCabControlPointer89();
        if(_hornHeldActive||_nativeHornRequested)HornUp(immediate:true);
        _hornHeldActive=false;
        // Merely viewing another train does not cancel an AI/queued command's
        // separately retained target. Only the manual coupling mode follows
        // this selection's input lease.
        if(_queuedDecouple is null)
        {
            if(ContinuousMapBlocksWorldActions93)SettleManualCouplerMode93();
            else ExitDecoupleMode();
        }
        if(_driverViewPending93)_driverNotice="Preparing the selected view; driving input returns when its resources are ready.";
        else if(!healthy&&members.Count>0)_driverNotice="This consist is derailed or unavailable; select another train.";
        // No throttle, brake, derail or AI store is rewritten to cancel a UI
        // capture. The authoritative world retains responsibility for those.
    }

    private static bool IsPlayerDrivingControl93(string id)=>id is
        "hud-dcc" or "hud-stop" or "hud-reverse" or "hud-bell" or "hud-ditchlights" or
        "hud-lights" or "hud-horn" or "hud-decouple" or "hud-pantographs"||
        id.StartsWith("hud-cab-",StringComparison.Ordinal)||id.StartsWith("coupler-marker-",StringComparison.Ordinal);
}
