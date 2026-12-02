"""Give the open script report authority over Surveyor camera and F2 input."""

edit("TrainzLabWindow.SurveyorEditor90.cs", '''        if (!IsFocused || _pointerRouter.Cancelled || desktop.ModalOpen || desktop.TextEntryActive90 || _surveyorDiscard90 ||
''', '''        if (!IsFocused || _pointerRouter.Cancelled || ExceptionModal98 || desktop.ModalOpen || desktop.TextEntryActive90 || _surveyorDiscard90 ||
''')
