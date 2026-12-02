"""Route World Origin's authored standard OK key to the existing confirmation."""

edit("TrainzLabWindow.SurveyorDialogs96.cs",
     '''    // ---- layout + input (called from LayoutSurveyorOriginalHost93)''',
     '''    private bool HandleSurveyorDialogShortcut98(Keys key, bool repeat)
    {
        // Origin.txt binds std_ok to OKAY. Its numeric edits have noreturn.
        if (repeat || key is not (Keys.Enter or Keys.KeyPadEnter) ||
            _shellState != ShellStateKind.Surveyor || SurveyorOverlayOwnsInput98 || _surveyorDiscard90 || SurveyorDriverLoading98 ||
            _svDialog96 is not { Def.Name: "Origin", Focus: null } dialog ||
            !dialog.Commands.TryGetValue("OKAY", out var confirm)) return false;
        confirm();
        return true;
    }

    // ---- layout + input (called from LayoutSurveyorOriginalHost93)''')

edit("TrainzLabWindow.SettingsEditor.cs",
     '''        if(HandleSurveyorKey90(args.Key,control,shift))return;
#endif''',
     '''        if(HandleSurveyorKey90(args.Key,control,shift))return;
        if(HandleSurveyorDialogShortcut98(args.Key,args.IsRepeat))return;
#endif''')
