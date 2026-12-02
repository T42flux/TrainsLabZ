"""Carry the native Surveyor visibility bit on a scriptless no-lamp rail buffer."""

edit("ClassicSourceTrackside98.cs",
     '                    !isSignal && field == "surveyor-only" ||',
     '                    (!isSignal || buffer) && field == "surveyor-only" ||')

edit("LocalTrackside98.cs", '''        bool surveyorOnly = false;
        if (row.TryGetProperty("surveyorOnly", out var declaredVisibility))
        {
            if (declaredVisibility.ValueKind is not (JsonValueKind.True or JsonValueKind.False) || signal is not null)
                throw new InvalidDataException("A local Track Object needs a Boolean visibility flag and no Signal.");
            surveyorOnly = declaredVisibility.GetBoolean();
        }
        float? bufferSpeed = null;''', '''        float? bufferSpeed = null;''')

edit("LocalTrackside98.cs", '''            bufferSpeed = threshold;
        }
        var declaredFiles = row.GetProperty("meshFiles");''', '''            bufferSpeed = threshold;
        }
        bool surveyorOnly = false;
        if (row.TryGetProperty("surveyorOnly", out var declaredVisibility))
        {
            // ANG1 reads visual eligibility independently of the rail-end blocking threshold.
            if (declaredVisibility.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                signal is not null && bufferSpeed is null)
                throw new InvalidDataException("A local Track Object visibility flag requires a Boolean and a passive object or rail buffer.");
            surveyorOnly = declaredVisibility.GetBoolean();
        }
        var declaredFiles = row.GetProperty("meshFiles");''')
