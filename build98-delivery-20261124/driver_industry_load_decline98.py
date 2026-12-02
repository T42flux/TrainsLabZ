"""Keep declined stock Load and Unload commands at their original queue head."""

edit("GslHost.InProcessIndustryLoading83.cs",
     '''        EnsureDirectIndustryLoading83();var world=NativeServiceWorld!;
        if(phase=="end")''',
     '''        var world=NativeServiceWorld!;
        if(phase=="begin" && (driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle,out _,out _)))
            return new(InProcessDriverEffectState83.NotStarted);
        EnsureDirectIndustryLoading83();
        if(phase=="end")''')

edit("GslHost.InProcessIndustryLoading83.cs",
     '                return new(InProcessDriverEffectState83.Failed,"Original industry was not found.");',
     '                return new(InProcessDriverEffectState83.NotStarted);')

edit("GslHost.InProcessRequestCheckpoint83.cs",
     '''                    (kuid is not ("-3:10058" or "-3:11058" or "-3:10081" or "-3:10082" or "-3:10083") &&
                     !IsTrackmarkNavigation98(kuid)) ||''',
     '''                    (kuid is not ("-3:10058" or "-3:11058" or "-3:10076" or "-3:10077" or "-3:10081" or "-3:10082" or "-3:10083") &&
                     !IsTrackmarkNavigation98(kuid)) ||''')
