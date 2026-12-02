"""Supplier edits added with wq.py."""

edit('TrainzLabWindow.ClassicLocalSessions98.cs', r'''        var checkpoint = NorthbayRouteEditorResume98.Read(_options.StateDir, map: source.Map);
        if (checkpoint is null || checkpoint.Path != envelope)''',
    r'''        if (NorthbayRouteEditorResume98.Read(_options.StateDir, map: source.Map) is not { } checkpoint ||
            checkpoint.Path != envelope)''')
