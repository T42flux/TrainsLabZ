"""Carry native electric headlight anchors and optical values independently of scripted markers."""

add("PreparedAuthoredElectricHeadlights98.cs")

edit("PreparedLocalVehicles98.cs", '''    internal PreparedElectricLamps98? ElectricLamps98 { get; init; }
''', '''    internal PreparedElectricLamps98? ElectricLamps98 { get; init; }
    internal PreparedAuthoredElectricHeadlights98? AuthoredElectricHeadlights98 { get; init; }
''')

edit("PreparedLocalVehicles98.cs", '''        var bodyFrames = PreparedLocalVehicleStore98.ReadAttachmentFrames(directory, sourceBody, bodySha);
''', '''        var bodyFrames = PreparedLocalVehicleStore98.ReadAttachmentFrames(directory, sourceBody, bodySha);
        bool scriptedElectricLamps = row.TryGetProperty("lamps", out var lampManifest);
        var authoredElectricHeadlights = electric && !scriptedElectricLamps
            ? PreparedAuthoredElectricHeadlights98.Read(config, bodyFrames) : null;
''')

edit("PreparedLocalVehicles98.cs", '''            ElectricLamps98 = electric ? PreparedElectricLamps98.Load(directory, row.GetProperty("lamps")) : null,
''', '''            ElectricLamps98 = electric && scriptedElectricLamps ? PreparedElectricLamps98.Load(directory, lampManifest) : null,
            AuthoredElectricHeadlights98 = authoredElectricHeadlights,
''')

edit("PreparedElectricLamps98.cs", '''        if (vehicle.ElectricLamps98 is null) return controls;
''', '''        if (vehicle.AuthoredElectricHeadlights98 is { } authored)
            return controls with
            {
                Emitters = authored.Emitters, LightColor = authored.Color, LowBeam = authored.LowBeam,
                HighBeam = authored.HighBeam, FlashScale = 1f, RequiresFuel = authored.RequiresFuel,
                Fuel = vehicle.Template.Spec.Engine?.FuelMassKg ?? 0
            };
        if (vehicle.ElectricLamps98 is null) return controls;
''')

edit("PreparedElectricLamps98.cs", '''        _electricLampAssets98 ??= Assets.PreparedVehicles98.Where(vehicle => vehicle.ElectricLamps98 is not null || vehicle.HighlandC41Audio98 is not null)
''', '''        _electricLampAssets98 ??= Assets.PreparedVehicles98.Where(vehicle => vehicle.ElectricLamps98 is not null ||
            vehicle.AuthoredElectricHeadlights98 is { Emitters.Length: > 0 } || vehicle.HighlandC41Audio98 is not null)
''')

edit("PreparedElectricLamps98.cs", '''        bool forward = sim.DirectDriverDirectionRelative83(car);
        int end = NativeLighting.ActiveEnd(true, true, sim.EngineControls(car).Fuel,
            (byte)(forward ? 0 : 1), geometry.Motion.Front is not null, geometry.Motion.Rear is not null);
        if (end == 0) return 0;
        var states = _electricHeadlampOwners98.GetValue(car, static _ => [new(), new()]);
''', '''        var authored = vehicle.AuthoredElectricHeadlights98;
        bool forward = sim.DirectDriverDirectionRelative83(car);
        int end = NativeLighting.ActiveEnd(true, authored?.RequiresFuel ?? true, sim.EngineControls(car).Fuel,
            (byte)(forward ? 0 : 1), geometry.Motion.Front is not null, geometry.Motion.Rear is not null);
        if (end == 0) return 0;
        var states = _electricHeadlampOwners98.GetValue(car, _ => Enumerable.Range(0, authored?.Emitters.Length ?? 2)
            .Select(_ => new NativeCoronaState()).ToArray());
''')

edit("PreparedElectricLamps98.cs", '''            var light = PreparedElectricLamps98.NativeHeadlight(vehicle, i);
            if (light is null || (light.Position.Z > 0 ? 1 : 2) != end) continue;
            float alpha = NativeLighting.TargetAlpha(environment, car.Highbeam, false, false, i, 0, 1, 2, 1);
            output.Add(new(Vector3.TransformPosition(light.Position, body), Vector3.One, alpha * .2f,
''', '''            var light = authored is null ? PreparedElectricLamps98.NativeHeadlight(vehicle, i) : authored.Emitters[i];
            if (light is null) continue;
            float direction = authored is null ? light.Position.Z : Vector3.Normalize(light.Position).Z;
            float threshold = authored is null ? 0 : .2f;
            int emitterEnd = direction > threshold ? 1 : direction < -threshold || authored is null ? 2 : 0;
            if (emitterEnd != end) continue;
            float alpha = NativeLighting.TargetAlpha(environment, car.Highbeam, false, false, i, 0, 1,
                authored?.LowBeam[i] ?? 2, authored?.HighBeam[i] ?? 1);
            output.Add(new(Vector3.TransformPosition(light.Position, body), authored?.Color ?? Vector3.One, alpha * .2f,
''')
