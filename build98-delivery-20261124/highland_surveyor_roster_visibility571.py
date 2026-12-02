"""Use the admitted modern roster when publishing Highland's vehicle layer state."""

edit("SurveyorEditorSession.cs",
    """        return _profileTrains20.Members.ToDictionary(m=>m.BodyOffset,m=>(_layers.EffectiveFlags(m.Layer)&4)==0);""",
    """        if (_highlandRoster98 is { } highland)
            return highland.EditorTrains().SelectMany(train => train.Vehicles)
                .ToDictionary(vehicle => vehicle.BodyOffset, vehicle => (_layers.EffectiveFlags(vehicle.Layer)&4)==0);
        return _profileTrains20.Members.ToDictionary(m=>m.BodyOffset,m=>(_layers.EffectiveFlags(m.Layer)&4)==0);""")
