"""Pass an authored speedlimit from scenery Track Objects to the shared restriction receiver."""

owner = "ClassicSourceTrackside98.cs"
edit(owner, '''            bool isSignal = kind == "mosignal", isSpeedboard = kind == "mospeedboard";''',
     '''            bool isSignal = kind == "mosignal", isSpeedboard = kind == "mospeedboard";
            // The original MOTrackside spec sets the restriction flag on tag presence.
            bool hasSpeed = isSpeedboard || kind == "scenery" && config.ContainsKey("speedlimit");''')
edit(owner, '''                    isSpeedboard && field == "speedlimit" ||''', '''                    hasSpeed && field == "speedlimit" ||''')
edit(owner, '''            if (isSpeedboard)
            {
                speed = Number(config.GetValueOrDefault("speedlimit"), "speedlimit");
                if (speed <= 0)
                    throw new InvalidDataException("A Classic speedboard needs a positive authored speedlimit in metres per second.");
            }''',
     '''            if (hasSpeed)
            {
                speed = Number(config.GetValueOrDefault("speedlimit"), "speedlimit");
                if (speed <= 0)
                    throw new InvalidDataException("A Classic Track Object needs a positive authored speedlimit in metres per second.");
            }''')
