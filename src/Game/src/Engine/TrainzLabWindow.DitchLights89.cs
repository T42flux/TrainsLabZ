namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private string? _ditchCapabilityRoot89;
    private NativeDitchCapabilities89? _ditchCapabilities89;
    private bool SelectedHasDitchLights89()
    {
        if(_scene is null)return false;
        string root=_scene.Assets.AssetsDir;
        if(_ditchCapabilities89 is null||_ditchCapabilityRoot89!=root)
        {_ditchCapabilities89=NativeDitchCapabilities89.Load(root);_ditchCapabilityRoot89=root;}
        return _ditchCapabilities89.HasAny(ActiveUiMembers());
    }
    private bool SelectedDitchFlashing89=>HasSelectedNativeRouteManager?
        ((NativeManagerClone)_quickDriveNativeSelection!.Manager).State.DitchFlag!=0:ActiveShellTrain()?.DitchFlashing??false;
    private void ToggleDitchLightsCommand89()
    {
        if(_sim is null){PlayerMessage("No active train.");return;}
        var members=ActiveUiMembers();
        if(members.Count==0){PlayerMessage("No active train.");return;}
        if(!SelectedHasDitchLights89()){PlayerMessage("Selected stock has no original ditch-light attachment.");return;}
        bool requested=!SelectedDitchFlashing89;
        // Original HUD calls SetDitchlightState(!GetDitchlightState()), without
        // NotifyHeadlights or forcing headlight power. Preserve its permission wrapper.
        if(!_sim.SetNativeDitchLights83(members[0],requested))
        {PlayerMessage("The actual native ditch-light receiver refused control.");return;}
        _gslHost?.SendControl(HasSelectedNativeRouteManager?SelectedNativeRouteWireId:_consistIndex,ditchFlashing:requested);
        _sessionDirty=true;
    }
}
