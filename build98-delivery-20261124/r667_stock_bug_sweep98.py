"""Guarded stock interaction and snapshot corrections over Build 98 r667."""

edit("TrainzLabWindow.ButtonUi.cs", '''    private void CancelUiPointerCaptures98()
    {
        _driverToolbarRelease98=null;
''', '''    private void CancelUiPointerCaptures98()
    {
        _driverTrainPick=null;
        _quickDriveRoutePick=null;
        _junctionTap.Cancel();
        _turntableTapSide=0;
        _driverDccDragging=false;
        CancelDriverMapPointer98();
        _driverToolbarRelease98=null;
''')

edit("TrainzLabWindow.Shell.cs", '''        if(!focused){_uiPressedControl=null;CancelQuickDriveWindowGesture83();}
''', '''        if(!focused)CancelUiPointerCaptures98();
''')

edit("TrainzLabWindow.Shell.cs", '''        UpdateBrowserListWheel78(UiPointer,MouseState.ScrollDelta.Y);
''', '''        if(UpdateBrowserListWheel78(UiPointer,MouseState.ScrollDelta.Y))LayoutShellControls();
''')

edit("TrainzLabWindow.BrowserRows78.cs", '''    private void UpdateBrowserListWheel78(Vector2 point,float delta)
    {
        if(!float.IsFinite(delta)||delta==0||!BrowserListOwnsInput78||BrowserScrollCovered98(UiControlAt(point)))return;
        var b=BrowserListBounds78(ShellUiW,ShellUiH);
        if(point.X<b.X||point.X>=b.X+b.W||point.Y<b.Y||point.Y>=b.Y+b.H)return;
        // An old drag anchor must not overwrite the scroll from this wheel sample.
        _browserListGesture78=null;
        SetBrowserListScroll78(BrowserListScroll78(ShellUiW,ShellUiH)-delta*b.Pitch);
        _shellClickConsumed=true;
    }
''', '''    private bool UpdateBrowserListWheel78(Vector2 point,float delta)
    {
        if(!float.IsFinite(delta)||delta==0||_pointerRouter.Cancelled||!BrowserListOwnsInput78||BrowserScrollCovered98(UiControlAt(point)))return false;
        var b=BrowserListBounds78(ShellUiW,ShellUiH);
        if(point.X<b.X||point.X>=b.X+b.W||point.Y<b.Y||point.Y>=b.Y+b.H)return false;
        // An old drag anchor must not overwrite the scroll from this wheel sample.
        _browserListGesture78=null;
        float before=BrowserListScroll78(ShellUiW,ShellUiH);
        SetBrowserListScroll78(before-delta*b.Pitch);
        _shellClickConsumed=true;
        return BrowserListScroll78(ShellUiW,ShellUiH)!=before;
    }
''')

edit("TrainzLabWindow.Surveyor96.cs", '''            bool middle = MouseState.IsButtonDown(MouseButton.Middle);
            if (middle && _svMiddle96 && !overUi)
            {
                var delta = MouseState.Position - _svMiddleLast96;
                if (delta != Vector2.Zero)
                    TurnSurveyorRoam98(delta.X * _camera.LookSensitivity, -delta.Y * _camera.LookSensitivity);
            }
            _svMiddle96 = middle && !overUi; _svMiddleLast96 = MouseState.Position;
''', '''            if (!MouseState.IsButtonDown(MouseButton.Middle) || overUi) _svMiddle96 = false;
            else if (MouseState.IsButtonPressed(MouseButton.Middle)) _svMiddle96 = true;
            else if (_svMiddle96)
            {
                var delta = MouseState.Position - _svMiddleLast96;
                if (delta != Vector2.Zero)
                    TurnSurveyorRoam98(delta.X * _camera.LookSensitivity, -delta.Y * _camera.LookSensitivity);
            }
            _svMiddleLast96 = MouseState.Position;
''')

edit("TrainzLabWindow.SurveyorEditor90.cs", '''        if (!IsFocused || desktop.ModalOpen || desktop.TextEntryActive90 || _surveyorDiscard90 ||
''', '''        if (!IsFocused || _pointerRouter.Cancelled || desktop.ModalOpen || desktop.TextEntryActive90 || _surveyorDiscard90 ||
''')

edit("SessionSnapshot.cs", '''            if (!File.Exists(path))
            {
                error = $"snapshot not found: {path}";
                return null;
            }
            string text = File.ReadAllText(path);
            SessionSnapshotDoc? doc =
                JsonSerializer.Deserialize<SessionSnapshotDoc>(text,
                    SessionSnapshotDoc.Json);
''', '''            // A reader keeps its opened snapshot while an atomic writer replaces the path.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete);
            using var reader = new StreamReader(stream);
            SessionSnapshotDoc? doc =
                JsonSerializer.Deserialize<SessionSnapshotDoc>(reader.ReadToEnd(),
                    SessionSnapshotDoc.Json);
''')

edit("SessionSnapshot.cs", '''        catch (JsonException e)
        {
            error = $"snapshot is not valid json: {e.Message}";
''', '''        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            error = $"snapshot not found: {path}";
            return null;
        }
        catch (JsonException e)
        {
            error = $"snapshot is not valid json: {e.Message}";
''')
