"""Use the original Train admission before starting Couple or To/Via Trackmark."""

edit("GslHost.InProcessDriverDomain83.cs",
     '''                bool coupling=command.Kuid=="-3:10081";
                string name=PropertyStringInProcess83(command.Properties,coupling?"vehicleName":"trackmarkName");
                string? target = null;
                if (!coupling)
                {
                    // The original To/Via BeginExecute declines without a Train or TrackMark.
                    if (driver.VehicleKey is null) return new(InProcessDriverEffectState83.NotStarted);
                    target = FindOriginalNamedTrackMark98(name);''',
     '''                // Couple and To/Via Trackmark first require DriverCharacter.GetTrain().
                if (driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle, out _, out _))
                    return new(InProcessDriverEffectState83.NotStarted);
                bool coupling=command.Kuid=="-3:10081";
                string name=PropertyStringInProcess83(command.Properties,coupling?"vehicleName":"trackmarkName");
                string? target = null;
                if (!coupling)
                {
                    target = FindOriginalNamedTrackMark98(name);''')
