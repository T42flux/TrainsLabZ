namespace TrainzLab.Engine;

/// <summary>Build 98: the DCC HUD Pantographs button for any train with pantograph slots. Original TrainControlsHUDlib
/// (Base.ja 447264:1111, lines 558 and 918-931): enabled when Train.HasPantographs(); a click cycles
/// GetPantographState 0-&gt;1, 1-&gt;3, 3-&gt;2, anything else -&gt;0; the button shows "on" while the state is not 0. The state is
/// Train+0x18c, written through the same engine setting "pantograph" the Misc Tools items use.</summary>
public sealed partial class TrainzLabWindow
{
    private bool ActiveTrainHasPantographs98()
    {
        return _sim is { } world &&
            ActiveUiMembers().Any(car => world.VehicleAnimation(car)?.HasPantographs98 == true);
    }

    private uint ActivePantographState98()
    {
        return _sim is { NativeWorld: not null } world && ActiveUiMembers().FirstOrDefault() is { } car
            ? world.ResolveNativePriorityManager(world.NativeManagerIdentityOf(car)).ManagerGraph.State.Parameter : 0u;
    }

    private void CyclePantographs98()
    {
        if (_sim is not { NativeWorld: not null } world || ActiveUiMembers().FirstOrDefault() is not { } car) return;
        uint current = world.ResolveNativePriorityManager(world.NativeManagerIdentityOf(car)).ManagerGraph.State.Parameter;
        int next = NativeRailyardVehicleControls78.NextPantographState(unchecked((int)current));
        if (world.SetNativeEngineSetting(car, "pantograph", next) == NativeEngineQueryStatus.Success) _sessionDirty = true;
    }
}
