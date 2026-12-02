"""Retain the original null EngineSoundSpec branch on verified basic diesels."""

edit("PreparedLocalVehicles98.cs", '''            OriginalDccDisabledByte = garratt || classicSteam || diesel''',
     '''            VerifiedNoEngineSoundSpec98 = diesel,
            OriginalDccDisabledByte = garratt || classicSteam || diesel''')

edit("TrainPhysicsCatalog.cs", '''    internal PreparedGarrattSteam98? PreparedSteam98 { get; init; }''',
     '''    internal PreparedGarrattSteam98? PreparedSteam98 { get; init; }
    internal bool VerifiedNoEngineSoundSpec98 { get; init; }''')
edit("NativeEngineSound.cs", '''        ArgumentNullException.ThrowIfNull(car);
        if(!float.IsFinite(speedAbs)||speedAbs<0||!float.IsFinite(maxSpeed)||maxSpeed<=0)''',
     '''        ArgumentNullException.ThrowIfNull(car);
        // ANG1 0x524640 returns before creating a voice when the authored sound lookup is empty.
        if(car.Spec?.VerifiedNoEngineSoundSpec98 == true)return;
        if(!float.IsFinite(speedAbs)||speedAbs<0||!float.IsFinite(maxSpeed)||maxSpeed<=0)''')
edit("NativeProductionAudio.cs", '''                if (!_host.Engine.HasPreparedEngineTransitions98(car.Spec.Traincar))
                    ReportEngineLoopMissing(car);''', '''                if (!car.Spec.VerifiedNoEngineSoundSpec98 && !_host.Engine.HasPreparedEngineTransitions98(car.Spec.Traincar))
                    ReportEngineLoopMissing(car);''')
edit("NativeProductionAudio.cs", '''    private string? EngineTag(TrainVehicle car)
        => _host.Engine.ResolveEngineTagForTraincar(car.Spec.Traincar)
            ?? _host.Engine.ResolveEngineTag([car.Name]);''', '''    private string? EngineTag(TrainVehicle car)
        => car.Spec.VerifiedNoEngineSoundSpec98 ? null :
            _host.Engine.ResolveEngineTagForTraincar(car.Spec.Traincar) ?? _host.Engine.ResolveEngineTag([car.Name]);''')
edit("TrainAudio.cs", '''    private string? EngineTag(TrainVehicle? owner) => owner is null ? null :''',
     '''    private string? EngineTag(TrainVehicle? owner) => owner is null || owner.Spec.VerifiedNoEngineSoundSpec98 ? null :''')
