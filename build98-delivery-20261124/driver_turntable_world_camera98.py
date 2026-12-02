"""Turntable selection enters the world camera before adopting its deck pose"""

edit('TrainzLabWindow.DriverUi.cs', r'''    private void SelectDriverCameraCore98(string mode, bool authoredMapOverlay)
    {
        float? mapReturnPitch = authoredMapOverlay && mode == "Free roaming view"
            ? _continuousMap93?.PreferredPitch : null;
        if(_chaseMapTransition98 || authoredMapOverlay)ResetContinuousMap93();
        _continuousMapSwitch93=false;
        if(mode=="Map view"&&DriverMapVisible){_driverCameraOpen=false;return;}
        if(!authoredMapOverlay&&mode=="Free roaming view"&&DriverMapVisible&&EnsureContinuousMapOwner93())''',
    r'''    private void SelectDriverCameraCore98(string mode, bool authoredMapOverlay, bool immediateWorldView = false)
    {
        bool useContinuousMapTransition = !authoredMapOverlay && !immediateWorldView;
        float? mapReturnPitch = authoredMapOverlay && mode == "Free roaming view"
            ? _continuousMap93?.PreferredPitch : null;
        if (_chaseMapTransition98 || !useContinuousMapTransition) ResetContinuousMap93();
        _continuousMapSwitch93=false;
        if(mode=="Map view"&&DriverMapVisible){_driverCameraOpen=false;return;}
        if(useContinuousMapTransition&&mode=="Free roaming view"&&DriverMapVisible&&EnsureContinuousMapOwner93())''')

edit('TrainzLabWindow.DriverUi.cs', r'''        if(!authoredMapOverlay&&mode=="Map view"&&FreeCameraActive&&EnsureContinuousMapOwner93())''',
    r'''        if(useContinuousMapTransition&&mode=="Map view"&&FreeCameraActive&&EnsureContinuousMapOwner93())''')

edit('TrainzLabWindow.DriverUi.cs', r'''            if(mode=="Free roaming view")
            {if(wasMap93)EnterFreeCameraFromMap93(_mapCentre, mapReturnPitch);else EnterFreeCameraFromMenu();}
            else ExitFreeCamera();''',
    r'''            if (mode == "Free roaming view")
            {
                if (wasMap93 && !immediateWorldView) EnterFreeCameraFromMap93(_mapCentre, mapReturnPitch);
                else EnterFreeCameraFromMenu();
            }
            else ExitFreeCamera();''')

edit('TrainzLabWindow.QuickDriveUi.cs', r'''        TurntableNetwork.Table table = _scene.Turntables.Tables[_turntableIndex];
        _driverCameraMode = "Free roaming view";
        TeleportCamera(table.Record.Pivot, new Vector3(0f, 46f, 6f));''',
    r'''        TurntableNetwork.Table table = _scene.Turntables.Tables[_turntableIndex];
        SelectDriverCameraCore98("Free roaming view", authoredMapOverlay: false, immediateWorldView: true);
        TeleportCamera(table.Record.Pivot, new Vector3(0f, 46f, 6f));''')
