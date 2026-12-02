"""Share the Classic steam decoder with assets that use the original omitted-tag defaults."""

edit("PreparedGarrattSteam98.cs", '''    internal static EngineData ReadSteamEngine98(SurveyorNativeConfig source, string key, string hash, int pistonCount)
    {
        var motor = Section(source, "motor");
        var mass = Section(source, "mass");
        float build = Scalar(source, "trainz-build");''', '''    internal static EngineData ReadSteamEngine98(SurveyorNativeConfig source, string key, string hash, int? pistonCount = null)
    {
        if (source.ReadText("kind") != "steam-engine")
            throw new InvalidDataException("The original enginespec must be a steam engine.");
        var motor = Section(source, "motor");
        var mass = Section(source, "mass");
        // Original producers 0x7c239c and 0x5db8d0 supply the omitted Classic fields.
        float build = source.Fields.Any(field => field.Name == "trainz-build") ? Scalar(source, "trainz-build") : 1.3f;
        float notches = motor.Fields.Any(field => field.Name == "throttle-notches") ? Scalar(motor, "throttle-notches") : 8f;''')
edit("PreparedGarrattSteam98.cs", '''        if (steam["piston-angular-offsets"].Length != pistonCount)
            throw new InvalidDataException("The original steam specification has a different piston-angle array: " + key);''', '''        if (!steam.TryGetValue("piston-angular-offsets", out var angles) || angles.Length == 0 ||
            pistonCount.HasValue && angles.Length != pistonCount.Value)
            throw new InvalidDataException("The original steam specification has a different piston-angle array: " + key);''')
edit("PreparedGarrattSteam98.cs", '''            ThrottleNotches = Scalar(motor, "throttle-notches"), BrakeRatio = Scalar(motor, "brakeratio"),''', '''            ThrottleNotches = notches, BrakeRatio = Scalar(motor, "brakeratio"),''')
