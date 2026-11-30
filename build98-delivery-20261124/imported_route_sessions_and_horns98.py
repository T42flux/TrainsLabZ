"""Close the imported Sessions launch and prepared Railyard horn failures."""

sessions = patch_path.with_name("imported_route_free_drive98.py")
exec(compile(sessions.read_text(encoding="utf-8"), str(sessions), "exec"))

edit("AudioEngine.cs",
    '''    public string? ResolveHornForTraincar(string traincar) =>
        !string.IsNullOrEmpty(traincar) && _traincarHorn.TryGetValue(traincar,out string? id) &&
        _files.ContainsKey(id) ? id : null;''',
    '''    public string? ResolveHornForTraincar(string traincar)
    {
        if (string.IsNullOrEmpty(traincar) || !_traincarHorn.TryGetValue(traincar, out string? id)) return null;
        if (_files.ContainsKey(id)) return id;
        // Prepared horns use a logical ID for the verified clip sequence.
        return _horns.TryGetValue(id, out var horn) && horn.Start is { } start &&
            _preparedWaves98.ContainsKey(start) &&
            (horn.Loop is null || _preparedWaves98.ContainsKey(horn.Loop)) &&
            (horn.End is null || _preparedWaves98.ContainsKey(horn.End)) ? id : null;
    }''')

edit("RailyardPreview.cs",
    '''        if(Audio.ResolveHornForTraincar(Controls.Kuid)!=id)
            throw new InvalidDataException("Railyard horn differs from its original traincar resource.");''',
    '''        if (Audio.ResolveHornForTraincar(Controls.Kuid) != id)
        {
            DebugLog.Add(DebugSeverity.Error, "Railyard horn",
                $"{Selected?.Name ?? Controls.Kuid}: horn {id} could not be resolved from the traincar resource.");
            return;
        }''')
