namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Source DriverCharacter.ScheduleThread247..263 returns the captured
    // completed Train to mode1, then StopTrainGently, before queue advance.
    // This adapter is called only by canonical top-level active EndExecute.
    private sealed record DirectDriverHandback115(uint Manager,object Key,NativeManagerState State);

    // Extracted unchanged from the existing navigation EndExecute selection.
    private uint? DirectDriverDomainEndManager115(DriverAssignment driver,DirectDriverDomain83 old)
    {
        var world=NativeServiceWorld!;
        uint? current=world.NativeWorld!.Managers.Any(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==old.Manager)?old.Manager:null;
        if(current is null&&old.CoupleVehicle is not null&&DirectDriverCouplingJoined83(old))
        {
            //The source driver follows its same actual vehicle through
            //a native merge; EndExecute addresses that current manager.
            current=world.DirectDriverManager83(driver) is{} manager?manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity:null;
        }
        return current;
    }

    private DirectDriverHandback115? CaptureDirectDriverHandback115(DriverAssignment driver,DriverCommandState command)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Driver EndExecute has no actual native world.");
        if(!driver.SourceVmOwned||driver.NativeScriptIdentity is null||
           !DriversInProcess83.Drivers.Any(d=>ReferenceEquals(d,driver))||
           driver.Commands.Count==0||!ReferenceEquals(driver.Commands[0],command))
            throw new InvalidDataException("Driver EndExecute lost its exact source actor/command head.");
        uint? identity=null;
        DriverCommandState leaf=command;
        directDriveSchedules83.TryGetValue(driver.IdentityKey,out var timetable);
        if(command.Kuid=="-3:10186"&&timetable?.Child is{}child)leaf=child;
        if(directScheduleReissues83.TryGetValue(driver.IdentityKey,out var retry))
        {
            if(driver.VehicleKey!=retry.Vehicle||driver.NativeScriptIdentity!=retry.DriverIdentity||
               command.Kuid!=retry.Kuid||!SameExecutingCommandProperties83(command.Properties,retry.Properties)||
               !DirectScheduleReissueOwnerMatches104(retry))
                throw new InvalidDataException("Driver handback lost the exact old schedule retry owner.");
            // Old Complete belongs to this captured manager, even after the
            // driver migrated. Never substitute MigratedManager104 here.
            identity=retry.Manager;
        }
        else if(inProcessDriverDomains83.TryGetValue(driver.IdentityKey,out var domain))
        {
            if(domain.Driver!=driver.IdentityKey)throw new InvalidDataException("Driver handback has a foreign navigation owner.");
            identity=DirectDriverDomainEndManager115(driver,domain);
        }
        else if(leaf.Kuid=="-3:10090")
        {
            if(directWaitTimers96.TryGetValue(driver.IdentityKey,out var wait))
            {
                if(driver.VehicleKey!=wait.Vehicle||driver.NativeScriptIdentity!=wait.DriverIdentity||
                   !SameExecutingCommandProperties83(leaf.Properties,wait.Properties)||WaitManager96(driver)!=wait.Manager)
                    throw new InvalidDataException("Driver handback lost the exact Wait owner.");
                identity=wait.Manager;
            }
            // Historical Wait carriers have only their retained deadline.
            else if(driver.WaitUntil is not null)identity=CurrentDirectDriverHandbackManager115(driver);
        }
        else if(leaf.Kuid=="-3:10083"&&inProcessRunarounds83.TryGetValue(driver.IdentityKey,out var around))
        {
            if(driver.VehicleKey!=around.Locomotive)throw new InvalidDataException("Driver handback lost its actual Runaround locomotive.");
            if(around.RestartManager83 is{}old)
            {
                if(!DirectRunaroundRestartOwnerMatches83(around))throw new InvalidDataException("Driver handback lost the old Runaround schedule.");
                identity=old;
            }
            else identity=CurrentDirectDriverHandbackManager115(driver);
        }
        else if(leaf.Kuid==HaltTrain98.Asset&&directHaltTrainWaits98.TryGetValue(driver.IdentityKey,out var halt))
        {
            if(driver.VehicleKey!=halt.Vehicle||driver.NativeScriptIdentity!=halt.DriverIdentity||
               !SameExecutingCommandProperties83(leaf.Properties,halt.Properties))
                throw new InvalidDataException("Halt Train handback lost its captured source command.");
            identity=halt.Manager; // The original completion uses its captured Train receiver.
        }
        else if(leaf.Kuid=="57344:80001"&&directTriggerWaits83.ContainsKey(driver.IdentityKey))
            identity=CurrentDirectDriverHandbackManager115(driver);
        else if(leaf.Kuid is "-3:10076" or "-3:10077"&&directIndustryCommands83.TryGetValue(driver.IdentityKey,out var industry)&&industry.Phase==2&&industry.Remaining.Count!=0)
        {
            if(industry.Driver!=driver.IdentityKey||industry.Kuid!=leaf.Kuid||CurrentDirectDriverHandbackManager115(driver)!=industry.Manager)
                throw new InvalidDataException("Driver handback lost its actual controlled industry manager.");
            identity=industry.Manager;
        }
        else if(command.Kuid=="-3:10186"&&timetable?.PauseUntil is not null)
        {
            if(timetable.Driver!=driver.IdentityKey||CurrentDirectDriverHandbackManager115(driver)!=timetable.Manager)
                throw new InvalidDataException("Driver handback lost its sleeping timetable manager.");
            identity=timetable.Manager;
        }
        else if(leaf.Kuid=="-3:10082")
            identity=_namedDecouples98.TryGetValue(driver.IdentityKey,out var decouple)
                ? decouple.Train : CurrentDirectDriverHandbackManager115(driver);
        // UntilTime, horn and other immediate leaves issue no schedule control
        // setter and have no captured native execution owner to return.
        if(identity is not{}id)return null;
        var owner=world.NativeWorld!.Managers.SingleOrDefault(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==id);
        // A canonical old empty manager still owns its captured native state.
        // Only an absent/retired owner has no receiver; never substitute the
        // driver's migrated/current manager for this old completion.
        if(owner is null||owner.ManagerGraph.State.ControlType is not(2 or 4))return null;
        return new(id,owner.Key,owner.ManagerGraph.State);
    }

    private uint CurrentDirectDriverHandbackManager115(DriverAssignment driver)
    {
        var manager=NativeServiceWorld!.DirectDriverManager83(driver);
        return manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
    }

    private void ApplyDirectDriverHandback115(DirectDriverHandback115? handback)
    {
        if(handback is null)return;
        var world=NativeServiceWorld!;
        var owner=world.NativeWorld!.Managers.SingleOrDefault(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==handback.Manager);
        if(owner is null||!ReferenceEquals(owner.Key,handback.Key)||
           !ReferenceEquals(owner.ManagerGraph.State,handback.State))
            throw new InvalidDataException("EndExecute changed its captured native control receiver.");
        if(handback.State.ControlType is not(1 or 2 or 4))return; // Preserve an explicit different control policy.
        if(owner.Members.Count==0)
            // Empty split managers remain canonical until native retirement,
            // but the application/clone control wrapper requires live members.
            // Execute the exact registered setter on this captured old state.
            NativeTrainControl.ApplyMode(handback.State,NativeTrainControl.Manual);
        else world.DirectDriverControl83(handback.Manager,NativeTrainControl.Manual);
        handback.State.Hold=1; // Original StopTrainGently follows mode1/Hold0.
    }
}
