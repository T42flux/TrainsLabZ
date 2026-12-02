"""Make the authored Show/Hide Minimap rule use the live Driver Map overlay."""

edit("TrainzLabWindow.CompiledPresentation83.cs",
     '            case "ShowHideMinimap":SetDriverMapVisible(B("genericboolhandler.boolvalue"),true);return new(true);',
     '''            case "ShowHideMinimap":
                SetAuthoredDriverMap98(B("genericboolhandler.boolvalue"));
                return new(true);''')

edit("TrainzLabWindow.DriverUi.cs",
     '''    private void SelectDriverCamera(string mode)
    {
        if(_chaseMapTransition98)ResetContinuousMap93();''',
     '''    private void SetAuthoredDriverMap98(bool visible)
    {
        if (_scene is null || _camera is null || visible == DriverMapVisible) return;
        // Interface.SetMapView toggles the overlay over the retained camera.
        string mode = visible ? "Map view" : _mapCameraModeBeforeOverlay ?? "Chase view";
        SelectDriverCameraCore98(mode, authoredMapOverlay: true);
    }

    private void SelectDriverCamera(string mode) => SelectDriverCameraCore98(mode, authoredMapOverlay: false);

    private void SelectDriverCameraCore98(string mode, bool authoredMapOverlay)
    {
        float? mapReturnPitch = authoredMapOverlay && mode == "Free roaming view"
            ? _continuousMap93?.PreferredPitch : null;
        if(_chaseMapTransition98 || authoredMapOverlay)ResetContinuousMap93();''')

edit("TrainzLabWindow.DriverUi.cs",
     '        if(mode=="Free roaming view"&&DriverMapVisible&&EnsureContinuousMapOwner93())',
     '        if(!authoredMapOverlay&&mode=="Free roaming view"&&DriverMapVisible&&EnsureContinuousMapOwner93())')

edit("TrainzLabWindow.DriverUi.cs",
     '        if(mode=="Map view"&&FreeCameraActive&&EnsureContinuousMapOwner93())',
     '        if(!authoredMapOverlay&&mode=="Map view"&&FreeCameraActive&&EnsureContinuousMapOwner93())')

edit("TrainzLabWindow.DriverUi.cs",
     '''            {if(wasMap93)EnterFreeCameraFromMap93(_mapCentre);else EnterFreeCameraFromMenu();}''',
     '''            {if(wasMap93)EnterFreeCameraFromMap93(_mapCentre, mapReturnPitch);else EnterFreeCameraFromMenu();}''')

edit("TrainzLabWindow.DriverUi.cs",
     '        if(mode=="Chase view"&&!_preservePickedChaseOrbit89)ResetDriverChase();',
     '        if(mode=="Chase view"&&!authoredMapOverlay&&!_preservePickedChaseOrbit89)ResetDriverChase();')

edit("TrainzLabWindow.MapRoaming93.cs",
     '''    private void EnterFreeCameraFromMap93(Vector2 location)''',
     '''    private void EnterFreeCameraFromMap93(Vector2 location, float? retainedPitch)''')

edit("TrainzLabWindow.MapRoaming93.cs",
     '''        float pitch=_nativeRoamingCamera.IsAdopted?_nativeRoamingCamera.Pitch:_camera.Pitch;''',
     '''        float pitch=retainedPitch??(_nativeRoamingCamera.IsAdopted?_nativeRoamingCamera.Pitch:_camera.Pitch);''')
