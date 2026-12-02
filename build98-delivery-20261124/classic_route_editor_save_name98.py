"""Display the selected Classic route name after writing its editor checkpoint."""

edit("TrainzLabWindow.SurveyorEditor90.cs", '                _shellMessage = "Northbay County route saved.";',
    '                _shellMessage = classic.Name + " route saved.";')
