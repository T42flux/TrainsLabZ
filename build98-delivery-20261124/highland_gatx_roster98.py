"""Admit the exact GATX source whose Vehicle subclass adds no authored overrides."""

edit('AssetLoader.HighlandFreight98.cs', '''        (33, "e0f958f702b349da257f6a2fd589341158e3b32ce2626abcdebf1f1ae5d5bb81"),
        (88,''', '''        (33, "e0f958f702b349da257f6a2fd589341158e3b32ce2626abcdebf1f1ae5d5bb81"),
        (52, "2420183f4aade3e2d6e449bf79d730fb4349e9c011857775e136ff92f39b8ba2"),
        (88,''')

edit('AssetLoader.HighlandFreight98.cs', '''            var resource = new SurveyorNativeKuid(content, unchecked((uint)-25));
            var (body, config, bodyBase) = LoadBank(folder, digest, key + ":127");''', r'''            bool tanker = content == 52;
            if (tanker && !Directory.Exists(folder)) continue;
            var resource = new SurveyorNativeKuid(content, unchecked((uint)-25));
            var (body, config, bodyBase) = LoadBank(folder, digest, key + ":127");
            if (tanker)
            {
                if (config.ReadText("script") != "GATX_oilco" || config.ReadText("class") != "GATX_oilco")
                    throw new InvalidDataException("The original GATX vehicle class differs.");
                byte[] script = PreparedLocalVehicleStore98.Read(Path.Combine(folder, "gatx_oilco.gs"), 4096,
                    "7a7e560b148d54988b88995da9501578ce8e2aa90213e4ec45c533cd47eea6ae");
                if (!script.AsSpan().SequenceEqual("include \"vehicle.gs\"\r\n\r\n\r\nclass GATX_oilco isclass Vehicle\r\n{\r\n\r\n};\r\n\r\n\r\n\r\n"u8))
                    throw new InvalidDataException("Unexpected behavior in the original GATX vehicle source.");
            }''')

edit('AssetLoader.HighlandFreight98.cs', '''                config.Fields.Any(field => field.Name is "script" or "class" or "enginesound" or "hornsound"))''',
    '''                config.Fields.Any(field => (!tanker && field.Name is ("script" or "class")) || field.Name is ("enginesound" or "hornsound")))''')
