"""Use the original pre-2.5 TrainCar number-font filename fallback."""

edit("PreparedVehicleNumbers98.cs",
    '''        if (!config.Fields.Any(field => field.Name is "fonts" or "fonts-path")) return null;
        float declared = PreparedElectricVehicle98.Number(config, "fonts");''',
    '''        float declared = PreparedElectricVehicle98.Number(config, "fonts", -1f);
        if (declared is -1 or 0) return null;''')

edit("PreparedVehicleNumbers98.cs",
    '''        string prefix = ClassicSourceGroundTextures98.ResolveRelative(config.ReadText("fonts-path"), "");''',
    '''        string? fontPath = config.Fields.Any(field => field.Name == "fonts-path") ? config.ReadText("fonts-path") : null;
        if (string.IsNullOrEmpty(fontPath) && PreparedElectricVehicle98.Number(config, "trainz-build", 0f) < 2.5f)
            fontPath = config.ReadText("asset-filename").ToLowerInvariant();
        if (string.IsNullOrEmpty(fontPath))
            throw new InvalidDataException("Classic TrainCar fonts lack an authored path.");
        string prefix = ClassicSourceGroundTextures98.ResolveRelative(fontPath, "");''')
