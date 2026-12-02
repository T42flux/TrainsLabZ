"""Retain the original unstarted Drive Schedule head after BeginExecute declines."""

edit("GslHost.InProcessDriveSchedule83.cs",
     '''        if(driver.VehicleKey is null)return new(phase=="begin"?InProcessDriverEffectState83.Failed:InProcessDriverEffectState83.Completed,"Source DriverCharacter.GetTrain is null.");
        var manager=NativeServiceWorld!.DirectDriverManager83(driver);uint identity=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;''',
     '''        var world=NativeServiceWorld!;
        if(driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle,out _,out _))
            return new(phase=="begin"?InProcessDriverEffectState83.NotStarted:InProcessDriverEffectState83.Completed);
        var manager=world.DirectDriverManager83(driver);uint identity=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;''')

edit("GslHost.InProcessDriveSchedule83.cs",
     '''        return running?new(InProcessDriverEffectState83.Running):new(begin?InProcessDriverEffectState83.Failed:InProcessDriverEffectState83.Completed,begin?"No schedule specified.":"Source timetable command ended.");''',
     '''        if(running)return new(InProcessDriverEffectState83.Running);
        if(!begin)return new(InProcessDriverEffectState83.Completed,"Source timetable command ended.");
        directDriveSchedules83.Remove(driver.IdentityKey);
        WindowInProcess83("driver-notify83",ArgumentsInProcess83(new{driver=driver.IdentityKey,text="No schedule specified."}));
        return new(InProcessDriverEffectState83.NotStarted);''')

# Apply after driver_industry_load_decline98.py in a combined candidate.
edit("GslHost.InProcessRequestCheckpoint83.cs",
     '                     !IsTrackmarkNavigation98(kuid)) ||',
     '                     kuid != "-3:10186" && !IsTrackmarkNavigation98(kuid)) ||')
