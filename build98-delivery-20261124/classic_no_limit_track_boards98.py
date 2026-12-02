"""Admit known passive no-limit Classic boards without fabricating any restriction."""

owner = "ClassicSourceTrackside98.cs"
edit(owner, '''            bool hasSpeed = isSpeedboard || kind == "scenery" && config.ContainsKey("speedlimit");''',
     '''            bool hasSpeed = !isSignal && config.ContainsKey("speedlimit");''')
edit(owner, '''                if (field == "light" && Number(value, field) == 1 ||''',
     '''                // Legacy CDP no-limit boards may carry a single zero-payload separator.
                // Keep it in the original config. Explicit crossing triggers and visibility flags still need their owners.
                if (isSpeedboard && !hasSpeed && field == "___" && binary is not null && value is byte[] { Length: 0 } &&
                    new SurveyorNativeConfig(binary).Fields.Any(entry => entry.Name == "___" && entry.Kind == 5))
                    continue;
                if (isSpeedboard && field == "trigger")
                    throw new InvalidDataException("An authored Classic crossing trigger needs its own runtime receiver.");
                if (field == "light" && Number(value, field) == 1 ||''')
