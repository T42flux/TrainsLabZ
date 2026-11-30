"""Restore the imported routes' authored trackside visuals, labels and audio."""

supplier = patch_path.with_name("highland_trackside_visuals98.py")
exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))
add("NorthbayJunctionAudio98.cs")

edit("JunctionOverlay.cs", '''        var sourceIds89 = LoadSourceLeverRecordIds89(documents.Scenery);
''', '''        var sourceIds89 = LoadSourceLeverRecordIds89(documents.Scenery);
        bool highland = assets.MapId == HighlandCompoundDriver98.Map && _nativeRoute?.Sha256 == HighlandProfile4Placement98.TrackSha;
        bool northbay = assets.MapId == NorthbayFreeDrive98.MapId;
        var importedNames = !documents.Edited && (highland || northbay)
            ? NativeMapNameSource.Load(Path.GetDirectoryName(path)!) : null;
''')

edit("JunctionOverlay.cs", '''            bool session = SessionLeverBank98(row);
            int placement =''', '''            bool session = SessionLeverBank98(row);
            uint? sourceId = row.TryGetProperty("recordOffset", out var offset89) &&
                sourceIds89.TryGetValue((session, offset89.GetInt32()), out uint id89) ? id89 : null;
            if (importedNames is not null && !session && sourceId is uint actor &&
                importedNames.TryActor("route:native:route:" + actor, out var original) &&
                original.Family == NativeMapNameFamily.Junction)
            {
                name = original.AuthoredName.Length == 0 ? "Unnamed junction" : original.AuthoredName;
                if (highland)
                    leverYaw929 = MathHelper.RadiansToDegrees(row.GetProperty("rotation").GetSingle());
            }
            int placement =''')

edit("JunctionOverlay.cs", '''                SourceRecordId89 = row.TryGetProperty("recordOffset", out var offset89) &&
                    sourceIds89.TryGetValue((session, offset89.GetInt32()), out uint id89) ? id89 : null,
''', '''                SourceRecordId89 = sourceId,
''')

edit("JunctionOverlay.cs", '''            foreach (NamedJunction named in _named.OrderBy(n => n.Hidden98).ThenBy(n => n.Name.Length == 0))
            {
                if (named.SourceHandle''', '''            if (_nativeRoute.Sha256 == HighlandProfile4Placement98.TrackSha &&
                ReferenceEquals(network.AuthoredRoute, _nativeRoute))
            {
                var levers = _named.Where(lever => !lever.SourceSession98 && lever.SourceRecordId89.HasValue)
                    .ToDictionary(lever => "native:route:" + lever.SourceRecordId89.GetValueOrDefault(), StringComparer.Ordinal);
                foreach (var record in owner.Records)
                {
                    if (!vertices.TryGetValue(record.Knot, out int vertex) || !levers.TryGetValue(record.Id, out var lever))
                        continue;
                    lever.MappedVertex = vertex;
                    lever.MappedDistance = (network.Vertex(vertex) - lever.Position).Length;
                    _labelAtVertex.Add(vertex, lever);
                }
                return;
            }
            foreach (NamedJunction named in _named.OrderBy(n => n.Hidden98).ThenBy(n => n.Name.Length == 0))
            {
                if (named.SourceHandle''')

edit("NorthbayJunctionScene98.cs", '    private const string AssetProof', '    internal const string AssetProof')
edit("RoutePreparation926.cs", '''                    _audio.BindPreparedVehicleAudio98(assets.PreparedVehicles98);
''', '''                    _audio.BindPreparedVehicleAudio98(assets.PreparedVehicles98);
                    _audio.BindNorthbayJunctionAudio98(assets);
''')
edit("TrainzLabWindow.cs", '''            _audio.BindPreparedVehicleAudio98(_scene.Assets.PreparedVehicles98);
''', '''            _audio.BindPreparedVehicleAudio98(_scene.Assets.PreparedVehicles98);
            _audio.BindNorthbayJunctionAudio98(_scene.Assets);
''')

# The C-41 has an original a.light0 mount but isn't an electric marker-lamp asset.
# Use the shared native headlight state and beam path without changing its body material.
edit("PreparedElectricLamps98.cs", 'using OpenTK.Mathematics;\n', 'using OpenTK.Mathematics;\nusing TrainzLab.Assets;\n')
edit("PreparedElectricLamps98.cs", '''    internal static NativeRailyardVehicleControls78.Emitter? NativeHeadlight(TrainzLab.Assets.PreparedLocalVehicle98 vehicle, int index)
    {
        if (!vehicle.Skeletons.TryGetValue("local:" + vehicle.Template.Kuid + "/body", out var source)) return null;
''', '''    internal static bool TryHeadlightBody98(TrainzLab.Assets.PreparedLocalVehicle98 vehicle, out VehicleAnimationCatalogue.Model source)
    {
        string prefix = vehicle.HighlandC41Audio98 is null ? "local:" : "highland:";
        return vehicle.Skeletons.TryGetValue(prefix + vehicle.Template.Kuid + "/body", out source!);
    }

    internal static NativeRailyardVehicleControls78.Emitter? NativeHeadlight(TrainzLab.Assets.PreparedLocalVehicle98 vehicle, int index)
    {
        if (!TryHeadlightBody98(vehicle, out var source)) return null;
''')
edit("PreparedElectricLamps98.cs", '''        _electricLampAssets98 ??= Assets.PreparedVehicles98.Where(vehicle => vehicle.ElectricLamps98 is not null)
''', '''        _electricLampAssets98 ??= Assets.PreparedVehicles98.Where(vehicle => vehicle.ElectricLamps98 is not null || vehicle.HighlandC41Audio98 is not null)
''')
edit("PreparedElectricLamps98.cs", '''                var lamp = _electricMarkerOwners98.GetValue(car, _ => vehicle.ElectricLamps98!.CreateInstance());
                bool derailed = sim.DerailState(car).Derailed != 0;
                lamp.Sample(index == 0, index == members.Count - 1, sim.DirectDriverDirectionRelative83(car), derailed,
                    sim.FrameTime.Seconds);
                if (!TryVehicleBodyFrame(car.SourceConsistIndex, car.SourceVehicleIndex, out var body)) continue;
                var counts = lamp.Append(body.Model, output);
                white += counts.White;
                red += counts.Red;
''', '''                bool derailed = sim.DerailState(car).Derailed != 0;
                PreparedElectricLamps98.Instance? lamp = null;
                if (vehicle.ElectricLamps98 is { } electric)
                {
                    lamp = _electricMarkerOwners98.GetValue(car, _ => electric.CreateInstance());
                    lamp.Sample(index == 0, index == members.Count - 1, sim.DirectDriverDirectionRelative83(car), derailed,
                        sim.FrameTime.Seconds);
                }
                if (!TryVehicleBodyFrame(car.SourceConsistIndex, car.SourceVehicleIndex, out var body)) continue;
                if (lamp is not null)
                {
                    var counts = lamp.Append(body.Model, output);
                    white += counts.White;
                    red += counts.Red;
                }
''')
edit("PreparedElectricLamps98.cs", '''            !vehicle.Skeletons.TryGetValue("local:" + vehicle.Template.Kuid + "/body", out var source)) return 0;
''', '''            !PreparedElectricLamps98.TryHeadlightBody98(vehicle, out var source)) return 0;
''')

supplier = patch_path.with_name("garratt_rear_influences98.py")
exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))

edit("PreparedHighlandC41Audio98.cs", 'byte[] Start, byte[] Loop)', 'byte[] Start, byte[] Loop, byte[] Bell)')
edit("PreparedHighlandC41Audio98.cs", '''        return new(steam, Sample(whistle.GetProperty("horn_start.wav")), Sample(whistle.GetProperty("horn_loop.wav")));
''', '''        // The original TrainCar bell lookup uses idle 1.wav from this exact hornsound owner.
        byte[] bell = PreparedLocalVehicleStore98.Read(Path.Combine(root, "original", "hornsound", "idle 1.wav"),
            128 * 1024, "25498cb1a1f177e550ae0e4ca60ba186790a1ea6da009003a8af5ea137812c4c");
        if (!AudioEngine.MatchesPreparedPcm98(bell, 52210, 1, 11025))
            throw new InvalidDataException("The original C-41 bell PCM waveform extent differs.");
        return new(steam, Sample(whistle.GetProperty("horn_start.wav")), Sample(whistle.GetProperty("horn_loop.wav")), bell);
''')
edit("PreparedHighlandC41Audio98.cs", '''        Register(loop, audio.Loop);
''', '''        Register(loop, audio.Loop);
        const string bell = "local_bell_43955_10150";
        Register(bell, audio.Bell);
        _nativeBells83.Add("43955:54003", bell);
''')
edit("PreparedHighlandC41Audio98.cs", '''        Prewarm(audio.Steam.Keys.Select(PreparedHighlandC41Audio98.SteamId).Concat([start, loop]));
''', '''        Prewarm(audio.Steam.Keys.Select(PreparedHighlandC41Audio98.SteamId).Concat([start, loop, bell]));
''')
edit("PreparedHighlandC41Audio98.cs", '''            "43955:54003", "horn_start.wav", NativeHornReleaseSeconds, "two-part"));
''', '''            // This authored sustain is shorter than the attack. Keep both clips on the sequential voice path.
            "43955:54003", "horn_start.wav", NativeHornReleaseSeconds, "start-loop"));
''')
