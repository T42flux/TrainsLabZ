using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Direct managed representation of the old Train's asynchronous failed
    // RunSchedule lifetime. It never mutates the original request's manager,
    // consumes a queue head or recreates a DriverCharacter actor.
    private sealed record DirectScheduleReissue84(uint Manager,string Vehicle,uint DriverIdentity,
        ulong Request,string Kuid,string Properties,ulong After,uint Due,bool Ready=false,ulong? Delivered=null,
        uint? MigratedManager104=null,uint[]? SourceVehicles104=null);
    private Dictionary<string,DirectScheduleReissue84> directScheduleReissues83=new(StringComparer.Ordinal);

    private static bool HasSourceFalseFailExecute84(string kuid)
        =>kuid is "-3:10149" or "-3:11149" or "-3:10209" or "-3:11209" or "-3:10081" or "-3:10058" or "-3:11058" or "-3:10186";

    private DriverAssignment ValidateDirectScheduleReissueOwner83(DirectDriverDomain83 domain,bool migrated)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Schedule reissue has no actual native world.");
        var driver=DriversInProcess83.Drivers.SingleOrDefault(d=>d.IdentityKey==domain.Driver&&d.SourceVmOwned&&d.Running)
            ??throw new InvalidDataException("Schedule reissue lost its exact executing source driver.");
        if(driver.VehicleKey is not{}vehicle||driver.NativeScriptIdentity is null||driver.Commands.Count==0||
           !inProcessDriverQueueActive83.TryGetValue(driver.IdentityKey,out var active)||!ReferenceEquals(active,driver.Commands[0])||
           !world.TryCurrentQuickDriveVehicle(vehicle,out var car,out _)||!domain.SourceVehicles.Contains(car.NativeIdentity)||
           (world.NativeManagerIdentityOf(car)!=domain.Manager)!=migrated)
            throw new InvalidDataException("Schedule reissue differs from the actual source driver/head/vehicle/manager boundary.");
        return driver;
    }

    private void ValidateDirectGenericSchedulePolicy83(DriverAssignment driver,DirectDriverDomain83 domain)
    {
        string kuid=driver.Commands[0].Kuid;
        if(!HasSourceFalseFailExecute84(kuid)||directScheduleReissues83.ContainsKey(driver.IdentityKey))
            throw new NotSupportedException("Schedule reissue has no current source false-FailExecute policy: "+kuid);
        if(kuid=="-3:10186"&&(!directDriveSchedules83.TryGetValue(driver.IdentityKey,out var schedule)||
            !schedule.Navigating||schedule.Child is not{}child||!HasSourceFalseFailExecute84(child.Kuid)||child.Kuid=="-3:10186"))
            throw new InvalidDataException("DriveSchedule reissue lost its exact current navigation child.");
        var request=compiledAi83?.Capture().Instances.SingleOrDefault(i=>i.Request.Id==domain.Request)?.Request;
        if(request is null||request.ManagerIdentity!=domain.Manager||request.DriverKey!=domain.Driver||request.DriverScriptIdentity!=driver.NativeScriptIdentity)
            throw new InvalidDataException("Schedule reissue lost its exact submitted source request/manager.");
        var owned=ValidateDirectDriverPermits83(domain).Select(p=>p.Identity).ToHashSet();
        if(inProcessDriverDomains83.Values.Where(d=>!ReferenceEquals(d,domain)).Any(d=>DirectDriverPermitIds83(d).Any(owned.Contains)))
            throw new NotSupportedException("Schedule reissue cannot destroy a permit still held by another direct schedule.");
    }

    private void BeginDirectGenericScheduleReissue83(DirectDriverDomain83 domain,string reason,bool stopOldManager,bool migrated=false)
    {
        var driver=ValidateDirectScheduleReissueOwner83(domain,migrated);
        ValidateDirectGenericSchedulePolicy83(driver,domain);
        var router=NativePostedRouter??throw new InvalidOperationException("Schedule reissue has no actual posted router.");
        uint? current=migrated?RequestRestoreCar83(driver.VehicleKey!).Manager:null;
        var retry=new DirectScheduleReissue84(domain.Manager,driver.VehicleKey!,driver.NativeScriptIdentity!.Value,
            domain.Request,driver.Commands[0].Kuid,JsonSerializer.Serialize(driver.Commands[0].Properties),router.Sequence,
            unchecked(router.Posted.ClockWord+100)&NativePostedMessages.TimeMask,MigratedManager104:current,
            SourceVehicles104:migrated?domain.SourceVehicles.ToArray():null);
        if(!DirectScheduleReissueOwnerMatches104(retry))throw new InvalidDataException("Failed schedule migration lost its exact current source membership.");
        compiledAi83!.ObserveDirectScheduleAbort83(domain.Request,reason);
        ReleaseDirectDriverPermits83(domain);inProcessDriverDomains83.Remove(domain.Driver);
        if(stopOldManager)
        {
            var world=NativeServiceWorld!;
            world.ClearDirectDriverTarget83(domain.Manager);StopDirectDriverForPermit83(domain.Manager);
            var state=world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State;
            if(domain.IndustryAdvisory is{}industry)state.Advisory=industry;
            if(domain.ClearanceAdvisory83 is{}clearance)state.Advisory=clearance;
        }
        if(!router.Post(domain.Manager,0,"Schedule","Complete",100))
            throw new InvalidOperationException("Failed source schedule completion could not be posted.");
        directScheduleReissues83.Add(driver.IdentityKey,retry);
        if(migrated&&driver.Commands[0].Kuid=="-3:10186")
            // This coroutine's manager is its current Driver.GetTrain context;
            // the retired AI request/domain Manager is never rewritten.
            directDriveSchedules83[driver.IdentityKey].Manager=current!.Value;
    }

    private bool TryBeginDirectScheduleFailure83(DriverAssignment driver)
    {
        if(!inProcessDriverDomains83.TryGetValue(driver.IdentityKey,out var domain)||
           !domain.RetryableScheduleFailure83||domain.Error is not{}error||inProcessRunarounds83.ContainsKey(driver.IdentityKey))return false;
        ValidateDirectScheduleReissueOwner83(domain,migrated:false);
        BeginDirectGenericScheduleReissue83(domain,error,stopOldManager:true);return true;
    }

    private bool TickDirectScheduleReissue83(DriverAssignment driver)
    {
        if(!directScheduleReissues83.TryGetValue(driver.IdentityKey,out var retry))return false;
        if(driver.VehicleKey!=retry.Vehicle||driver.NativeScriptIdentity!=retry.DriverIdentity||driver.Commands.Count==0||
           driver.Commands[0].Kuid!=retry.Kuid||!SameExecutingCommandProperties83(driver.Commands[0].Properties,retry.Properties)||
           !inProcessDriverQueueActive83.TryGetValue(driver.IdentityKey,out var active)||!ReferenceEquals(active,driver.Commands[0])||
           !DirectScheduleReissueOwnerMatches104(retry)||inProcessDriverDomains83.ContainsKey(driver.IdentityKey))
            throw new InvalidDataException("Failed source schedule lost its retained exact driver/command head.");
        if(!retry.Ready)return true;
        // Managed tick supplies native593884/5936e8's status check after the
        // genuine old Complete. Only a still-running exact canonical head may
        // enter59245c; the old ScheduleThread itself ignores a changed Train.
        // Native59245c: false FailExecute calls reset then issues the existing
        // queue head. It never uses successful ProceedToNextCommand.
        EndInProcessDriverQueue83(driver);return false;
    }

    private void ObserveDirectScheduleReissues83(NativeScriptRouter.Delivery delivery)
    {
        var message=delivery.Message;
        if(message.Major!="Schedule"||message.Minor!="Complete")return;
        foreach(var pair in directScheduleReissues83.ToArray())
            if(delivery.Sequence>pair.Value.After&&message.Source==pair.Value.Manager&&message.Destination==0&&
               message.RawDelay==100&&message.TimeWord==pair.Value.Due)
                directScheduleReissues83[pair.Key]=pair.Value with{Ready=true,Delivered=delivery.Sequence};
    }
}
