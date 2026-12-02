"""Bind authored Classic horn and bell data to the ordinary Driver and Railyard owners."""

add("PreparedHornAudio98.cs")

edit("PreparedPassiveEngine98.cs", '''            field.Name is "class" or "engine-sound" or "hornsound" or "interior" or "light"''',
     '''            field.Name is "class" or "engine-sound" or "interior" or "light"''')
edit("PreparedLocalVehicles98.cs", '''    internal PreparedDieselAudio98? DieselAudio { get; init; }''',
     '''    internal PreparedDieselAudio98? DieselAudio { get; init; }
    internal PreparedHornAudio98? HornAudio { get; init; }''')
edit("PreparedLocalVehicles98.cs", '''        var dieselAudio = diesel ? PreparedDieselAudio98.Read(directory, row, config, key) : null;''',
     '''        var dieselAudio = diesel ? PreparedDieselAudio98.Read(directory, row, config, key) : null;
        var hornAudio = diesel ? PreparedHornAudio98.Read(directory, row, config, key) : null;''')
edit("PreparedLocalVehicles98.cs", '''            DieselAudio = dieselAudio,''',
     '''            DieselAudio = dieselAudio,
            HornAudio = hornAudio,''')
edit("PreparedElectricAudio98.cs", '''            if (vehicle.DieselAudio is { } diesel) BindPreparedDiesel98(diesel);''',
     '''            if (vehicle.DieselAudio is { } diesel) BindPreparedDiesel98(diesel);
            if (vehicle.HornAudio is { } horn) BindPreparedHorn98(horn);''')
edit("NativeRailyardVehicleControls78.cs", '''        AddPreparedWagon98(vehicle.Template.Kuid);
        if (vehicle.GarrattAudio is not null)''',
     '''        AddPreparedWagon98(vehicle.Template.Kuid);
        if (vehicle.HornAudio is { } horn)
            _vehicles[horn.Traincar] = _vehicles[horn.Traincar] with { Horn = horn.HornId };
        if (vehicle.GarrattAudio is not null)''')
