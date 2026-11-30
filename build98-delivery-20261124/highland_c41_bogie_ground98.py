"""Carry the exact original C-41 ground frames into fresh and restored Driver worlds."""

edit("AssetLoader.HighlandC4198.cs",
    '''        var locomotive = Bank("locomotive");
        var tender = Bank("tender");''',
    '''        var locomotive = Bank("locomotive");
        using var originalGround = JsonDocument.Parse(Read(root, "bogie-ground.json", 16 * 1024,
            "a7b3a3f4886ca9b950dee2ce04a2276e166407538c76b5bf121b83be18f3d9b4"));
        var groundSource = originalGround.RootElement;
        if (groundSource.GetProperty("schema").GetString() != "trainzlab-highland-c41-bogie-ground/1" ||
            Text(groundSource, "geometrySha256") != Text(donor.GetProperty("geometry"), "locomotive"))
            throw new InvalidDataException("The C-41 ground attachments belong to another original geometry bank.");
        var tender = Bank("tender");''')

edit("AssetLoader.HighlandC4198.cs",
    '''                    AddTruck(bank, row, ordinal, Text(row, "kuid"), clip, bones, period, direct, []);''',
    '''                    var source = groundSource.GetProperty("slots").GetProperty(ordinal.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if (Text(source, "kuid") != Text(row, "kuid") || Text(source, "geometrySha256") != Text(row, "sha256"))
                        throw new InvalidDataException("The C-41 ground attachments differ from the actual bogie hull.");
                    AddTruck(bank, row, ordinal, Text(row, "kuid"), clip, bones, period, direct,
                        SleeperMounts98(source.GetProperty("frames")));''')

edit("AssetLoader.HighlandC4198.cs",
    '''                int first = parts.Count;
                foreach (var part in row.GetProperty("parts").EnumerateArray())
                {
                    string partName''',
    '''                int first = parts.Count;
                // An empty original attachment set is still a known profile.
                var points = wheelFrames.Select(attachment => attachment.Position).ToArray();
                foreach (var part in row.GetProperty("parts").EnumerateArray())
                {
                    string partName''')

edit("AssetLoader.HighlandC4198.cs",
    '''                    if (wheelFrames.Length > 0) ground[meshes[id - meshList.Count].Name] = wheelFrames.Select(row => row.Position).ToArray();''',
    '''                    string meshName = meshes[id - meshList.Count].Name;
                    if (!ground.TryAdd(meshName, points) && !ground[meshName].SequenceEqual(points))
                        throw new InvalidDataException("Shared C-41 bogie geometry carries differing original ground profiles.");''')
