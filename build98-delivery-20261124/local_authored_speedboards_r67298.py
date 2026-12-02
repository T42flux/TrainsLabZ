"""Publish standalone authored speed limits through the existing Track Objects registry."""

edit('LocalTrackside98.cs', r'''            ["positionSource"] = "track-coordinate"''',
    r'''            ["positionSource"] = "saved-track-coordinate-and-asset-offset"''')

edit('LocalTrackside98.cs', r'''        return new(template, attachment, []) { MeshFiles98 = files };''',
    r'''        JsonObject? speedboard = null;
        if (row.TryGetProperty("speedMps", out var declaredSpeed))
        {
            float speed = declaredSpeed.GetSingle();
            if (!float.IsFinite(speed) || speed <= 0)
                throw new InvalidDataException("Speedboard needs a positive finite limit in metres per second.");
            speedboard = new JsonObject
            {
                ["kind"] = "speedboard",
                ["asset"] = new JsonObject { ["kuid"] = SurveyorTrackside97.Wire(key), ["username"] = name },
                ["speedLimitKmh"] = 3.6d * speed,
                ["speedMps"] = speed
            };
        }
        return new(template, attachment, []) { MeshFiles98 = files, Speedboard98 = speedboard };''')
