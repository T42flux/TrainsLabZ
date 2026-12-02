"""Supplier edits added with wq.py."""

edit('TrainzLabWindow.Shell.cs', r'''    private bool _shellFocus = true;''',
    r'''    private bool _shellFocus = true;
    private bool _surveyorFocusCancellationPending90;''')

edit('TrainzLabWindow.Shell.cs', r'''        if(!focused)
        {
            _hornHeldActive=false;HornUp(immediate:true);''',
    r'''        if(!focused)
        {
            if (_shellState == ShellStateKind.Surveyor) _surveyorFocusCancellationPending90 = true;
            _hornHeldActive=false;HornUp(immediate:true);''')

edit('TrainzLabWindow.Shell.cs', r'''        _pointerRouter.Poll(now);
    }''',
    r'''        _pointerRouter.Poll(now);
        if (_surveyorFocusCancellationPending90)
        {
            _surveyorFocusCancellationPending90 = false;
            // Poll resets frame flags. Preserve a host focus loss until Surveyor's
            // input owners can cancel any stroke, even if focus returned first.
            if (_shellState == ShellStateKind.Surveyor) _pointerRouter.Cancel("focus-loss");
        }
    }''')
