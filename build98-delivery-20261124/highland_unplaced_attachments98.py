"""Separate saved physical attachment rows from their rendered placements."""

edit("AssetLoader.cs",
    '''            JsonElement pos = row.GetProperty("resolvedPosition");
            foreach (JsonElement index in row.GetProperty("placementIndices").EnumerateArray())''',
    '''            var indices = row.GetProperty("placementIndices");
            if (indices.GetArrayLength() == 0) continue;
            JsonElement pos = row.GetProperty("resolvedPosition");
            foreach (JsonElement index in indices.EnumerateArray())''')
