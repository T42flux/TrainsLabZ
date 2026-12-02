"""Apply original BeginExecute declines for Industry navigation and Runaround."""

edit("GslHost.InProcessIndustry83.cs",
     '''    internal DirectIndustryNavigation83 ResolveDirectIndustryNavigation83(string industryName,string trackName)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Industry navigation has no current world.");
        var owner=IndustryNavigationSources99(world).SingleOrDefault(i=>i.Name==industryName)
            ??throw new InvalidDataException("No unique original industry named "+industryName);
        if(trackName.Length!=0&&!owner.HasTrack(trackName))throw new InvalidDataException("Industry has no original attached track named "+trackName);''',
     '''    internal DirectIndustryNavigation83 ResolveDirectIndustryNavigation83(string industryName,string trackName)
        => FindDirectIndustryNavigation98(industryName,trackName)
            ??throw new InvalidDataException("No unique original industry named "+industryName);

    private DirectIndustryNavigation83? FindDirectIndustryNavigation98(string industryName,string trackName)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Industry navigation has no current world.");
        var owner=IndustryNavigationSources99(world).SingleOrDefault(i=>i.Name==industryName);
        if(owner is null)return null;
        if(trackName.Length!=0&&!owner.HasTrack(trackName))throw new InvalidDataException("Industry has no original attached track named "+trackName);''')

edit("GslHost.InProcessIndustryNavigation83.cs",
     '''            var target=ResolveDirectIndustryNavigation83(PropertyStringInProcess83(command.Properties,"industryName"),PropertyStringInProcess83(command.Properties,"trackName"));
            var manager=world.DirectDriverManager83(driver);''',
     '''            if(driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle,out _,out _))
                return new(InProcessDriverEffectState83.NotStarted);
            var target=FindDirectIndustryNavigation98(PropertyStringInProcess83(command.Properties,"industryName"),PropertyStringInProcess83(command.Properties,"trackName"));
            if(target is null)return new(InProcessDriverEffectState83.NotStarted);
            var manager=world.DirectDriverManager83(driver);''')

edit("GslHost.InProcessRunaround83.cs",
     '''        var world=NativeServiceWorld!;
        var manager=world.DirectDriverManager83(driver);
        if(phase=="begin")
        {
            var loco=manager.Members.SingleOrDefault(c=>c.SourceKey==driver.VehicleKey)
                ??throw new InvalidDataException("Original Runaround requires the driver's actual Vehicle location.");
            int end=DirectDecoupleEnd83(manager.Members,loco);
            if(end==0)throw new InvalidOperationException("Original Runaround requires the locomotive group at an end of a multi-vehicle train.");''',
     '''        InProcessDriverEffect83 Decline(string messageKey)
        {
            WindowInProcess83("driver-notify83",ArgumentsInProcess83(new
            {
                driver=driver.IdentityKey,text=CommandStringInProcess83("-3:10083",messageKey)
            }));
            return new(InProcessDriverEffectState83.NotStarted);
        }

        var world=NativeServiceWorld!;
        if(phase=="begin" && (driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle,out _,out _)))
            return Decline("interface_handle_command0");
        var manager=world.DirectDriverManager83(driver);
        if(phase=="begin")
        {
            var loco=manager.Members.SingleOrDefault(c=>c.SourceKey==driver.VehicleKey);
            if(loco is null)return Decline("interface_handle_command1");
            if(manager.Members.Count<2)return Decline("interface_handle_command2");
            int end=DirectDecoupleEnd83(manager.Members,loco);
            if(end==0)return Decline("interface_handle_command3");''')

edit("GslHost.InProcessRequestCheckpoint83.cs",
     '''                    (kuid is not ("-3:10081" or "-3:10082") && !IsTrackmarkNavigation98(kuid)) ||''',
     '''                    (kuid is not ("-3:10058" or "-3:11058" or "-3:10081" or "-3:10082" or "-3:10083") &&
                     !IsTrackmarkNavigation98(kuid)) ||''')
