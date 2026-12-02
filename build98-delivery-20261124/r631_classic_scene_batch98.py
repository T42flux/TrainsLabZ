"""Bind source-proven legacy TrackMark IDs to their original map actor."""

edit("NativeMapNameSource.External98.cs",
     "        var ambiguities = new HashSet<TrackKey>();",
     "        var ambiguities = new HashSet<TrackKey>();\n        var legacyTrackmarkActors = new HashSet<uint>();")
edit("NativeMapNameSource.External98.cs",
     '            result._actors.Add("route:native:route:" + id, record);',
     '            result._actors.Add("route:native:route:" + id, record);\n'
     '            if (tag == "2Ost" && kuid == "-1:6131") legacyTrackmarkActors.Add(id);')
edit("NativeMapNameSource.External98.cs", "#if TRAINZLAB_SURVEYOR_90S1\n        var cameras = new List<DriverLinesideCamera98>();", """
        if (root.TryGetProperty("trackmarkAliases", out var trackmarkAliases))
        {
            foreach (var row in trackmarkAliases.EnumerateArray())
            {
                if (row.GetArrayLength() != 2 || row[0].GetString() is not { Length: > 0 and <= 4096 } key ||
                    !legacyTrackmarkActors.Remove(row[1].GetUInt32()) ||
                    !result._actors.TryAdd("route:" + key, result._records[row[1].GetUInt32()]))
                    throw new InvalidDataException("Duplicate or foreign external TrackMark alias.");
            }
        }
#if TRAINZLAB_SURVEYOR_90S1
        var cameras = new List<DriverLinesideCamera98>();""".lstrip("\n"))
