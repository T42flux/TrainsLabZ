"""Admit original compact builtin TrainCar KUIDs through the prepared asset loader."""

edit("PreparedFreshNativeStock98.cs", '''    private static bool OwnKuid(SurveyorNativeConfig body, SurveyorNativeKuid resource)''', '''    internal static bool OwnKuid(SurveyorNativeConfig body, SurveyorNativeKuid resource)''')
edit("PreparedLocalVehicles98.cs", '''        if (config.ReadText("kind") != "traincar" || config.ReadKuid("kuid") != resource)
            throw new InvalidDataException("Prepared traincar differs from its exact original identity.");''', '''        if (config.ReadText("kind") != "traincar" ||
            !PreparedFreshNativeStock98.OwnKuid(config, resource))
            throw new InvalidDataException("Prepared traincar differs from its exact original identity.");''')
