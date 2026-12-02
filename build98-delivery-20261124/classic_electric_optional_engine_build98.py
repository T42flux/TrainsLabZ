"""Keep the original absence of optional build metadata on electric EngineSpecs."""

edit("PreparedElectricVehicle98.cs",
    '''        float build = Number(config, "trainz-build");''',
    '''        float? build = config.Fields.Any(field => field.Name == "trainz-build") ? Number(config, "trainz-build") : null;''')

edit("PreparedElectricVehicle98.cs",
    '''            MaxAccelLbf = NativeEngineLimits.Acceleration(maxAccel, build),
            MaxDecelLbf = NativeEngineLimits.Deceleration(maxDecel, build),''',
    '''            MaxAccelLbf = NativeEngineLimits.Acceleration(maxAccel, build ?? NativeEngineLimits.MissingBuild),
            MaxDecelLbf = NativeEngineLimits.Deceleration(maxDecel, build ?? NativeEngineLimits.MissingBuild),''')
