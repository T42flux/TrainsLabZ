namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private InProcessDriverEffect83 ApplyInProcessIndustryNavigation83(DriverAssignment driver,DriverCommandState command,string phase)
    {
        var world=NativeServiceWorld!;
        if(phase=="begin")
        {
            if(driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle,out _,out _))
                return new(InProcessDriverEffectState83.NotStarted);
            var target=FindDirectIndustryNavigation98(PropertyStringInProcess83(command.Properties,"industryName"),PropertyStringInProcess83(command.Properties,"trackName"));
            if(target is null)return new(InProcessDriverEffectState83.NotStarted);
            var manager=world.DirectDriverManager83(driver);uint identity=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
            var ai=EnsureCompiledAi()??throw new InvalidOperationException("The source industry planner is not attached.");
            ulong request=checked(++inProcessDriverRequest83);
            var domain=new DirectDriverDomain83{Request=request,Driver=driver.IdentityKey,Manager=identity,Target=target.RouteKey,
                IndustryRoute=target.RouteKey,IndustryActor=target.IndustryIdentity,IndustryLine=target.LineIdentity,
                SourceVehicles=manager.Members.Select(c=>c.NativeIdentity).ToArray()};
            inProcessDriverDomains83.Add(driver.IdentityKey,domain);
            if(!ai.Submit(new(request,request,driver.IdentityKey,driver.NativeScriptIdentity??throw new InvalidDataException("Source driver has no identity."),
                identity,target.RouteKey,"Industry",target.RouteKey,command.Kuid=="-3:11058",CompiledAiMode83.Autopilot,LastAuthoritativeSubmittedClock)))
            {inProcessDriverDomains83.Remove(driver.IdentityKey);throw new InvalidOperationException("Actual native Industry navigation was refused.");}
        }
        var current=inProcessDriverDomains83[driver.IdentityKey];TickDirectDriverDomain83(current);
        if(current.Error is{} failure)return new(InProcessDriverEffectState83.Failed,failure);
        return new(current.Completed?InProcessDriverEffectState83.Completed:InProcessDriverEffectState83.Running);
    }
}
