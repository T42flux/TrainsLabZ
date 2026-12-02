"""Resolve prepared Classic turntable part numbers through the mounted catalogue."""

add("AssetLoader.ClassicTurntableParts98.cs")

edit("AssetLoader.cs", '''        if(scene.NativeVehicleInitialInputs is {} vehicleInputs)
            TrainzLab.Engine.NativeProductionVehicleInputs.BindSidecarContacts(scene,vehicleInputs);''', '''#if TRAINZLAB_SURVEYOR_90S1
        if (mapMan.TryGetProperty("routePreparationOnly98", out var preparedRoute) && preparedRoute.GetBoolean())
            BindClassicTurntableParts98(scene, mapDir, placements);
#endif
        if(scene.NativeVehicleInitialInputs is {} vehicleInputs)
            TrainzLab.Engine.NativeProductionVehicleInputs.BindSidecarContacts(scene,vehicleInputs);''')

edit("Turntable.cs", '''    public required int RecordOffset { get; init; }
    public NativeDomainKey93? CompoundOwner98 { get; init; }''', '''    public required int RecordOffset { get; init; }
    internal uint? SourceActorId98 { get; init; }
    public NativeDomainKey93? CompoundOwner98 { get; init; }''')

edit("Turntable.cs", '''            RecordOffset = offset,
            RouteSourceStopAngles98 = routeSourceStops,''', '''            RecordOffset = offset,
            SourceActorId98 = row.TryGetProperty("recordId", out var sourceId98) ? sourceId98.GetUInt32() : null,
            RouteSourceStopAngles98 = routeSourceStops,''')

edit("Scene.Turntables.cs", '''            AddVisual(table);
            return;
        }
#endif
        if (assets.HighlandTurntableVisuals98 is { } highland)''', '''            AddVisual(table);
            return;
        }
        if (assets.ClassicTurntableParts98?.TryGetValue(placement, out var prepared) == true)
        {
            if (prepared.Spinner)
            {
                var owner = Turntables.Tables.SingleOrDefault(candidate => candidate.Record.CompoundOwner98 is null &&
                    candidate.Record.SourceActorId98 == prepared.Actor);
                if (owner is not null) AddVisual(owner);
            }
            return;
        }
#endif
        if (assets.HighlandTurntableVisuals98 is { } highland)''')

edit("Scene.Turntables.cs", '''                    assets.NativeRemainingPlan93?.Scenery.DriverCompoundSpinners98.Values.Contains(owner) == true)
                    continue;
#endif
                var asset=assemblyAssets.GetProperty(table.Record.Kuid);''', '''                    assets.NativeRemainingPlan93?.Scenery.DriverCompoundSpinners98.Values.Contains(owner) == true)
                    continue;
                if (assets.ClassicTurntableParts98?.Values.Any(part => part.Actor == table.Record.SourceActorId98) == true)
                    continue;
#endif
                var asset=assemblyAssets.GetProperty(table.Record.Kuid);''')
