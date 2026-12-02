"""Resolve prepared Classic cab controls consistently for live binding and cold restore."""

edit("PreparedLocalVehicles98.cs",
    '''    internal (CabControlSources.Interior Source, string Digest)? ClassicElectricCab98 { get; init; }''',
    '''    internal (CabControlSources.Interior Source, string Digest)? ClassicElectricCab98 { get; init; }
    internal (CabControlSources.Interior Source, string Digest)? PreparedCabControls98 =>
        ClassicSteamCab98 ?? ClassicElectricCab98;''')

edit("TrainSim.NativeCabControls.cs",
    '''            if ((vehicle.ClassicSteamCab98 ?? vehicle.ClassicElectricCab98) is { } cab)''',
    '''            if (vehicle.PreparedCabControls98 is { } cab)''')

edit("TrainSim.NativeCabControls.cs",
    '''            if ((prepared?.ClassicSteamCab98 ?? prepared?.ClassicElectricCab98) is { } local)''',
    '''            if (prepared?.PreparedCabControls98 is { } local)''')

edit("GslHost.InProcessRequestCheckpoint83.cs",
    '''                if (prepared?.ClassicSteamCab98 is { } local)''',
    '''                if (prepared?.PreparedCabControls98 is { } local)''')
