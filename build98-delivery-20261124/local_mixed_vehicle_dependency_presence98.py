"""Resolve prepared vehicle dependencies only through verified stores and package payloads."""

edit('LocalKuidPackages98.cs', '''        var available = new HashSet<SurveyorNativeKuid>(known);
        available.UnionWith(preparedVehicles);
        available.UnionWith(traincars.Values.Select(row => row.Key));''', '''        var available = new HashSet<SurveyorNativeKuid>(known);
        // Indexed traincars reserve their family, but only a verified vehicle is a dependency provider.
        available.ExceptWith(indexedTraincars);
        available.UnionWith(preparedVehicles);
        available.UnionWith(traincars.Values.Select(row => row.Key));''')
