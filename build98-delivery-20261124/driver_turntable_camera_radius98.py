"""Initialize the continuous camera radius from the selected deck pose"""

edit('TrainzLabWindow.QuickDriveUi.cs', r'''        TeleportCamera(table.Record.Pivot, new Vector3(0f, 46f, 6f));
        _driverNotice = TurntableName +''',
    r'''        TeleportCamera(table.Record.Pivot, new Vector3(0f, 46f, 6f));
        // The roaming entry initialized the continuous radius from the previous camera pose.
        ResetContinuousMap93();
        _driverNotice = TurntableName +''')
