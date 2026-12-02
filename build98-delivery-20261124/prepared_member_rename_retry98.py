"""Retry transient Windows directory locks during verified prepared-content publication."""

edit('LocalKuidPackages98.cs', r'''        if (Directory.Exists(source)) Directory.Move(source, target);''',
    r'''        if (Directory.Exists(source))
            global::TrainzLab.Engine.Surveyor.SaveIntegration.SurveyorSaveArtifactFileSystem.MoveNewDirectory98(source, target);''')
