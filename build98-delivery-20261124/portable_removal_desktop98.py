"""Let Windows use the same checked remove-on-restart operation as Android."""

edit("AndroidLocalContentRestart98.cs", "applyAndroidRemovals: true", "windowsDrops: false")
edit("AndroidLocalContentRestart98.cs", "applyAndroidRemovals: false", "windowsDrops: true")
edit("AndroidLocalContentRestart98.cs", "string state, bool applyAndroidRemovals)", "string state, bool windowsDrops)")
edit("AndroidLocalContentRestart98.cs",
     "string? removals = applyAndroidRemovals ? AndroidRemovalsDirectory98(userData) : null;",
     "string removals = AndroidRemovalsDirectory98(userData);")
edit("AndroidLocalContentRestart98.cs", "if (!applyAndroidRemovals)", "if (windowsDrops)")
edit("AndroidLocalContentRestart98.cs", "if (removals is not null && Directory.Exists(removals))",
     "if (Directory.Exists(removals))")
edit("TrainzLabWindow.ImportedContent98.cs",
     "if (_options.PickLocalKuidPackage98 is not null && vehicle.RemovablePreparedTraincar98)",
     "if (vehicle.RemovablePreparedTraincar98)")
edit("TrainzLabWindow.ImportedContent98.cs",
     '''else if (_options.PickLocalKuidPackage98 is not null &&
            _importedSelected98 is { Kind: "scenery" or "track" or "trackside" or "groundtexture" or "consist" } portable)''',
     '''else if (_importedSelected98 is { Kind: "scenery" or "track" or "trackside" or "groundtexture" or "consist" } portable)''')
