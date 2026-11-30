"""Bind the exact Highland C-41 and tender through the existing prepared stock owners."""

add('AssetLoader.HighlandC4198.cs')
add('PreparedHighlandC41Audio98.cs')

edit('AssetLoader.cs', '''        preparedVehicles98 = LoadHighlandFreight98(mapDir, preparedVehicles98, meshes, materials, textures);
        foreach (var vehicle in preparedVehicles98)''', '''        preparedVehicles98 = LoadHighlandFreight98(mapDir, preparedVehicles98, meshes, materials, textures);
        preparedVehicles98 = LoadHighlandC4198(mapDir, assetsDir, cabs, preparedVehicles98, meshes, materials, textures);
        foreach (var vehicle in preparedVehicles98)''')

edit('PreparedLocalVehicles98.cs', '''    internal PreparedGarrattAudio98? GarrattAudio { get; init; }''',
    '''    internal PreparedGarrattAudio98? GarrattAudio { get; init; }
    internal PreparedHighlandC41Audio98? HighlandC41Audio98 { get; init; }
    internal NativeProductInventory.Snapshot? PreparedProducts98 { get; init; }''')

edit('NativeProductCatalog.cs', '''                templates.Add(vehicle.Template.Kuid, new NativeProductInventory.Snapshot());''',
    '''                templates.Add(vehicle.Template.Kuid, vehicle.PreparedProducts98 ?? new NativeProductInventory.Snapshot());''')

edit('NativeSteamRuntimeCatalog.cs', '''        foreach (var vehicle in prepared.Where(vehicle => vehicle.Template.Spec.PreparedSteam98 is not null))''',
    '''        foreach (var vehicle in prepared.Where(vehicle => vehicle.Template.Spec.PreparedSteam98 is not null ||
            vehicle.HighlandC41Audio98 is not null))''')

edit('NativeSteamRuntimeCatalog.cs', '''                var data = new Bogie(bogey.DirectDrive, bogey.AnimationDistance!.Value);''',
    '''                // The C-41 source explicitly mounts one static dummy without a KIN clock.
                float distance = bogey.AnimationDistance ?? (bogey is { Animation: null, DirectDrive: 0 } ? 0f :
                    throw new InvalidDataException("An authored steam animation lacks its travel period."));
                var data = new Bogie(bogey.DirectDrive, distance);''')

edit('PreparedElectricAudio98.cs', '''            if (vehicle.GarrattAudio is { } garratt) BindPreparedGarrattAudio98(garratt);''',
    '''            if (vehicle.GarrattAudio is { } garratt) BindPreparedGarrattAudio98(garratt);
            if (vehicle.HighlandC41Audio98 is { } c41) BindPreparedHighlandC41Audio98(c41);''')

edit('NativeProductionAudio.cs', '''        string diesel = string.Join(",", sets.Where(s => s != "pb15"));''',
    '''        string diesel = string.Join(",", sets.Where(s => s != "pb15" && s != PreparedHighlandC41Audio98.Tag));''')

edit('NativeProductionAudio.cs', '''    private string? ResolveAnnouncement(TrainVehicle car,int state)
    {
        string? tag = EngineTag(car);''', '''    private string? ResolveAnnouncement(TrainVehicle car,int state)
    {
        string? tag = EngineTag(car);
        if (tag == PreparedHighlandC41Audio98.Tag)
        {
            string submitted = PreparedHighlandC41Audio98.SteamId(NativeAnnouncementSound.Key(state));
            return _host.Engine.HasSound(submitted) ? submitted : null;
        }''')

edit('NativeProductionAudio.cs', '''    private string? ResolveSteamClip(TrainVehicle car,string key)
    {
        string? tag = EngineTag(car);''', '''    private string? ResolveSteamClip(TrainVehicle car,string key)
    {
        string? tag = EngineTag(car);
        if (tag == PreparedHighlandC41Audio98.Tag)
        {
            string submitted = PreparedHighlandC41Audio98.SteamId(key);
            return _host.Engine.HasSound(submitted) ? submitted : null;
        }''')
