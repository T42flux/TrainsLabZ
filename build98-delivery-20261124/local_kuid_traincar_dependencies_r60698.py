"""Resolve ordinary KUID dependencies against the prepared traincar store."""

owner = "LocalKuidPackages98.cs"
edit(owner,
     '''                var bridgeRoadAlias = PortableBridgeRoadAlias98(assets, builtIn)?.Requested;
                while (packages.Length != 0)''',
     '''                var bridgeRoadAlias = PortableBridgeRoadAlias98(assets, builtIn)?.Requested;
                var preparedVehicles = PortablePreparedVehicleKeys98(userData);
                while (packages.Length != 0)''')
edit(owner,
     '''                            AdmitLocalKuidPackage98(package, local, localIndex, legacyIndex, builtIn, textures, ground, startup, assets, bridgeRoadAlias);''',
     '''                            AdmitLocalKuidPackage98(package, local, localIndex, legacyIndex, builtIn, textures, ground,
                                startup, assets, bridgeRoadAlias, preparedVehicles);''')
edit(owner,
     '''    private static void AdmitLocalKuidPackage98(string package, string local, string localIndex, string legacyIndex,
        HashSet<SurveyorNativeKuid> builtIn, Dictionary<string, TextureImage> textures, GroundData? ground,
        bool startup, string assets, SurveyorNativeKuid? bridgeRoadAlias)''',
     '''    private static HashSet<SurveyorNativeKuid> PortablePreparedVehicleKeys98(string userData)
    {
        var keys = new HashSet<SurveyorNativeKuid>();
        try
        {
            foreach (string directory in PreparedLocalVehicleStore98.Directories(userData))
            {
                try
                {
                    using var vehicle = PreparedLocalVehicleStore98.Open(directory, out var key, out _);
                    string meshes = Path.Combine(directory, "meshes.bin");
                    UserSessionRegistry93.NoLinks(meshes);
                    if (File.Exists(meshes) && new FileInfo(meshes).Length is > 0 and <= 64 * KuidMiB98)
                        keys.Add(key);
                }
                catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error)) { }
            }
        }
        catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error)) { }
        return keys;
    }

    private static void AdmitLocalKuidPackage98(string package, string local, string localIndex, string legacyIndex,
        HashSet<SurveyorNativeKuid> builtIn, Dictionary<string, TextureImage> textures, GroundData? ground,
        bool startup, string assets, SurveyorNativeKuid? bridgeRoadAlias, HashSet<SurveyorNativeKuid> preparedVehicles)''')
edit(owner,
     '''        var available = new HashSet<SurveyorNativeKuid>(known);
        available.UnionWith(known.Select(key => new SurveyorNativeKuid(key.Content, key.PackedUser & 0x01ffffffu)));''',
     '''        var available = new HashSet<SurveyorNativeKuid>(known);
        available.UnionWith(preparedVehicles);
        available.UnionWith(known.Concat(preparedVehicles).Select(key => new SurveyorNativeKuid(key.Content, key.PackedUser & 0x01ffffffu)));''')
edit(owner,
     '''                PublishPortableTraincar98(scratch, local, assets, traincar, startup);
                return;''',
     '''                PublishPortableTraincar98(scratch, local, assets, traincar, startup);
                preparedVehicles.Add(traincar.Key);
                return;''')
