"""Reserve native IDs for a verified map-only editor population."""

edit("NativeRouteIdentityFloor922.cs", '''        if(assets.AuthoredSession is not null||assets.NativeVehicleInitialInputs is not null||assets.Consists.Count!=0)
            throw new InvalidDataException("A source route-only floor cannot replace an authored session ceiling.");''',
    '''        if(assets.AuthoredSession is not null||assets.NativeVehicleInitialInputs is not null||
            assets.Consists.Count!=0&&!assets.HasVerifiedRouteOnlyPopulation98)
            throw new InvalidDataException("A source route-only floor cannot replace an authored session ceiling.");''')
edit("NativeRouteIdentityFloor922.cs", '''        foreach (uint id in source.Knots.Keys.Concat(source.SerializedLinks98.Keys)) floor = Math.Max(floor, id);
        if(floor>=uint.MaxValue-1)''', '''        foreach (uint id in source.Knots.Keys.Concat(source.SerializedLinks98.Keys)) floor = Math.Max(floor, id);
        if (assets.HasVerifiedRouteOnlyPopulation98 && assets.NativeRemainingPlan93 is { } edited)
        {
            foreach (uint id in edited.Source.Obs.Actors.Keys.Select(key => key.Id)
                         .Concat(edited.Source.Vehicles.Trains.Select(train => train.Key.Id)))
                floor = Math.Max(floor, id);
        }
        if(floor>=uint.MaxValue-1)''')
