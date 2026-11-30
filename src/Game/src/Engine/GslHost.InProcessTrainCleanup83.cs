namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Train.TrainCleanup168 clears its schedule16 and permit reference
    /// arrays17/19/21/20/23 before Deleted. Native GamePermit2ee928 releases
    /// its record on final ownership destruction. This direct representation
    /// releases only the exact old schedule's owned handles; no OwnerID sweep.</summary>
    private void CleanupInProcessTrain83(uint manager)
    {
        var domains=inProcessDriverDomains83.Values.Where(d=>d.Manager==manager).ToArray();
        var world=NativeServiceWorld??throw new InvalidOperationException("Train/Cleanup has no native world.");
        bool wholeRelease = world.IsInProcessWholeManagerRelease119(manager);
        CleanupSplitWaits98(manager);
        if(wholeRelease)
        {
            CleanupReleasedInProcessTrain119(manager,domains);
            ObserveTrainTimetableCleanup98(manager);
            return;
        }
        if(domains.Length==0)
        {
            ObserveTrainTimetableCleanup98(manager);
            return;
        }
        world.ValidateInProcessTrainCleanup83(manager);
        if(NativePostedRouter is null||compiledAi83 is null)
            throw new InvalidOperationException("Train/Cleanup has no actual source schedule/router owners.");
        // Validate every owner and reference before dropping a single one.
        foreach(var domain in domains)
        {
            if(!inProcessRunarounds83.TryGetValue(domain.Driver,out var state))
            {
                var generic=ValidateDirectScheduleReissueOwner83(domain,migrated:true);
                ValidateDirectGenericSchedulePolicy83(generic,domain);
                var pending=new DirectScheduleReissue84(domain.Manager,generic.VehicleKey!,generic.NativeScriptIdentity!.Value,
                    domain.Request,generic.Commands[0].Kuid,System.Text.Json.JsonSerializer.Serialize(generic.Commands[0].Properties),
                    NativePostedRouter.Sequence,unchecked(NativePostedRouter.Posted.ClockWord+100)&NativePostedMessages.TimeMask,
                    MigratedManager104:RequestRestoreCar83(generic.VehicleKey!).Manager,SourceVehicles104:domain.SourceVehicles.ToArray());
                if(!DirectScheduleReissueOwnerMatches104(pending))
                    throw new InvalidDataException("Train/Cleanup lost the generic schedule's migrated canonical membership.");
                continue;
            }
            if(state.Phase!=2||state.RestartAfter83 is not null)
                throw new InvalidDataException("Train/Cleanup has no current Runaround phase2 source owner.");
            var driver=DriversInProcess83.Drivers.SingleOrDefault(d=>d.IdentityKey==domain.Driver&&d.SourceVmOwned&&d.Running&&d.Commands.FirstOrDefault()?.Kuid=="-3:10083")
                ??throw new InvalidDataException("Train/Cleanup lost its exact executing source driver.");
            if(driver.VehicleKey!=state.Locomotive||domain.CoupleVehicle!=state.Target||domain.RequestedVehicleEnd!=state.RequestedEnd||
               !world.TryCurrentQuickDriveVehicle(state.Locomotive,out var loco,out _)||!domain.SourceVehicles.Contains(loco.NativeIdentity)||
               world.NativeManagerIdentityOf(loco)==manager)
                throw new InvalidDataException("Train/Cleanup is not the old schedule of the driver's actual migrated locomotive.");
            var request=compiledAi83.Capture().Instances.SingleOrDefault(i=>i.Request.Id==domain.Request)?.Request;
            if(request is null||request.ManagerIdentity!=manager||request.DriverKey!=domain.Driver||request.DriverScriptIdentity!=driver.NativeScriptIdentity)
                throw new InvalidDataException("Train/Cleanup lost its exact original driver/request/manager ownership.");
            var owned=ValidateDirectDriverPermits83(domain).Select(p=>p.Identity).ToHashSet();
            if(inProcessDriverDomains83.Values.Where(d=>!ReferenceEquals(d,domain)).Any(d=>DirectDriverPermitIds83(d).Any(owned.Contains)))
                throw new NotSupportedException("Train/Cleanup cannot destroy a permit still held by another direct schedule.");
        }
        foreach(var domain in domains)
            if(inProcessRunarounds83.TryGetValue(domain.Driver,out var runaround))
                BeginDirectRunaroundReissue83(runaround,domain,
                    "The original Train/Cleanup retired the old physical manager's schedule.",stopOldManager:false);
            else BeginDirectGenericScheduleReissue83(domain,
                "The original Train/Cleanup retired the old physical manager's schedule.",stopOldManager:false,migrated:true);
        ObserveTrainTimetableCleanup98(manager);
    }

    // Original TrainCleanup168 releases the Train's schedule and owned permit
    // references without requiring its physical list to be empty. For a whole
    // DeleteTrain, its source vehicle has been deferred rather than migrated.
    // Use the canonical location/EndExecute owner for that now-absent Train;
    // never create an empty-manager migration retry or advance the queue head.
    private void CleanupReleasedInProcessTrain119(uint manager,DirectDriverDomain83[] domains)
    {
        var world=NativeServiceWorld!;var router=NativePostedRouter??throw new InvalidOperationException("Released Train/Cleanup has no source router.");
        var members=world.ResolveNativePriorityManager(manager).Members.ToArray();
        var known=world.NativeWorld!.MovementWorldOrder.Select(c=>c.NativeIdentity).ToHashSet();
        var owners=new Dictionary<string,DriverAssignment>(StringComparer.Ordinal);
        // A Runaround can be waiting for the initial stop (phase1), own its
        // physical vehicle-navigation schedule (phase2), or have completed its
        // native rejoin (phase3). A pending old-manager retry has no new domain.
        foreach(var pair in inProcessRunarounds83.Where(p=>members.Any(c=>c.SourceKey==p.Value.Locomotive)))
        {
            var driver=DriversInProcess83.Drivers.SingleOrDefault(d=>d.IdentityKey==pair.Key&&d.SourceVmOwned&&d.Running)
                ??throw new InvalidDataException("Released Runaround lost its exact source driver.");
            var state=pair.Value;
            if(driver.VehicleKey!=state.Locomotive||state.Phase is <1 or >3||driver.Commands.FirstOrDefault()?.Kuid!="-3:10083"||
                !inProcessDriverQueueActive83.TryGetValue(pair.Key,out var head)||!ReferenceEquals(head,driver.Commands[0])||
                state.Reissues83<0||(state.RestartManager83 is null)!=(state.RestartAfter83 is null)||
                state.RestartAfter83 is{}after&&(state.Phase!=2||after>router.Sequence)||
                state.RestartAfter83 is null&&state.RestartReady83)
                throw new InvalidDataException("Released Runaround differs from its actual phase/head/locomotive owner.");
            owners.Add(pair.Key,driver);
        }
        foreach(var domain in domains)
        {
            var driver=DriversInProcess83.Drivers.SingleOrDefault(d=>d.IdentityKey==domain.Driver&&d.SourceVmOwned&&d.Running)
                ??throw new InvalidDataException("Released Train/Cleanup lost its exact source driver.");
            if(driver.NativeScriptIdentity is null||driver.VehicleKey is not{}key||
                !members.Any(c=>c.SourceKey==key&&domain.SourceVehicles.Contains(c.NativeIdentity))||
                domain.SourceVehicles.Length==0||domain.SourceVehicles.Distinct().Count()!=domain.SourceVehicles.Length||
                !domain.SourceVehicles.All(known.Contains)||driver.Commands.Count==0||
                !inProcessDriverQueueActive83.TryGetValue(driver.IdentityKey,out var active)||!ReferenceEquals(active,driver.Commands[0]))
                throw new InvalidDataException("Released Train/Cleanup lost its original driver/head/member ownership.");
            // SourceVehicles is the immutable Begin-time event-source set, not
            // the current member container: a legitimate split can move some
            // historical members, while a couple can add new current members.
            if(inProcessRunarounds83.TryGetValue(domain.Driver,out var around))
            {
                if(around.Phase is not(2 or 3)||around.RestartAfter83 is not null||around.Locomotive!=driver.VehicleKey||
                    domain.CoupleVehicle!=around.Target||domain.RequestedVehicleEnd!=around.RequestedEnd)
                    throw new InvalidDataException("Released Runaround lost its actual navigation phase/target/end.");
            }
            else ValidateDirectGenericSchedulePolicy83(driver,domain);
            var instance=compiledAi83?.Capture().Instances.SingleOrDefault(i=>i.Request.Id==domain.Request);
            if(instance is null||instance.Request.ManagerIdentity!=manager||instance.Request.DriverKey!=domain.Driver||
                instance.Request.DriverScriptIdentity!=driver.NativeScriptIdentity||instance.State==CompiledAiState83.Reached&&!domain.Completed)
                throw new InvalidDataException("Released Train/Cleanup lost its exact source AI request/manager/state.");
            var owned=ValidateDirectDriverPermits83(domain).Select(p=>p.Identity).ToHashSet();
            if(inProcessDriverDomains83.Values.Where(d=>!ReferenceEquals(d,domain)).Any(d=>DirectDriverPermitIds83(d).Any(owned.Contains)))
                throw new NotSupportedException("Released Train/Cleanup cannot destroy another schedule's retained permit reference.");
            owners[driver.IdentityKey]=driver;
        }
        foreach(var domain in domains)
        {
            if(!domain.Completed)compiledAi83!.ObserveDirectScheduleAbort83(domain.Request,"Original World.DeleteTrain released this actual source Train.");
            ReleaseDirectDriverPermits83(domain);inProcessDriverDomains83.Remove(domain.Driver);
        }
        foreach(var driver in owners.Values)
        {
            // Execute the exact phase End owner before canonical location(null)
            // captures any handback. Its original body never GetTrain()s: it
            // resets phase7/target8, even when Driver.GetTrain is now null.
            if(inProcessRunarounds83.ContainsKey(driver.IdentityKey))ApplyInProcessRunaround83(driver,"end");
            ApplyInProcessDriverLifecycle83(ArgumentsInProcess83(new{action="location",driver=driver.IdentityKey,vehicle=(string?)null}));
        }
        EndReleasedWaits14(manager,members);
        EndOtherReleasedLeaves16(manager,members);
        if(owners.Count>0)
            // Exact source RunSchedule1790..1813 broadcasts old completion with
            // binary32 .1 seconds. No target arrival, successful queue advance
            // or changed-manager retry is invented for the destroyed Train.
            if(!router.Post(manager,0,"Schedule","Complete",100))throw new InvalidOperationException("Released source schedule completion could not be posted.");
    }

    private void EndOtherReleasedLeaves16(uint manager,IReadOnlyList<TrainVehicle> members)
    {
        foreach (var driver in DriversInProcess83.Drivers)
        {
            if (!driver.SourceVmOwned || driver.VehicleKey is not { } vehicle ||
                !members.Any(car=>car.SourceKey==vehicle) ||
                !inProcessDriverQueueActive83.TryGetValue(driver.IdentityKey,out var head) ||
                !ReferenceEquals(driver.Commands.FirstOrDefault(),head)) continue;
            var leaf=head;
            if (head.Kuid=="-3:10186" && directDriveSchedules83.TryGetValue(driver.IdentityKey,out var timetable) &&
                timetable.Child is { } child) leaf=child;
            bool owned=leaf.Kuid switch
            {
                "57344:80001" => directTriggerWaits83.ContainsKey(driver.IdentityKey),
                "131986:1091" => directUntilTimes99.TryGetValue(driver.IdentityKey,out var wait) &&
                    wait.Vehicle==vehicle && wait.DriverIdentity==driver.NativeScriptIdentity,
                "-3:10076" or "-3:10077" => directIndustryCommands83.TryGetValue(driver.IdentityKey,out var industry) &&
                    industry.Manager==manager && industry.Kuid==leaf.Kuid,
                "-3:10186" => directDriveSchedules83.TryGetValue(driver.IdentityKey,out var sleeping) &&
                    sleeping.Manager==manager && sleeping.PauseUntil is not null,
                _ => false
            };
            if (!owned) continue;
            // Industry End only drops this record and restores its physical
            // controls. The latter has no receiver during whole release.
            if (leaf.Kuid is "-3:10076" or "-3:10077")
                directIndustryCommands83.Remove(driver.IdentityKey);
            EndInProcessDriverQueue83(driver,handBack:false);
            driver.Running=false;
        }
    }

    private void EndReleasedWaits14(uint manager, IReadOnlyList<TrainVehicle> members)
    {
        foreach (var driver in DriversInProcess83.Drivers)
        {
            if (!driver.SourceVmOwned || driver.VehicleKey is not { } vehicle ||
                !members.Any(car => car.SourceKey == vehicle) ||
                !inProcessDriverQueueActive83.TryGetValue(driver.IdentityKey, out var head) ||
                !ReferenceEquals(driver.Commands.FirstOrDefault(), head))
                continue;
            var command = head;
            if (head.Kuid == "-3:10186" && directDriveSchedules83.TryGetValue(driver.IdentityKey, out var schedule) &&
                schedule.Manager == manager && schedule.Child is { } child) command = child;
            if (command.Kuid != "-3:10090") continue;
            if (directWaitTimers96.TryGetValue(driver.IdentityKey, out var wait))
            {
                if (wait.Manager != manager || wait.Vehicle != vehicle || wait.DriverIdentity != driver.NativeScriptIdentity)
                    continue;
            }
            else if (driver.WaitUntil is null) continue; // Historical deadline-only Wait.

            // DeleteTrain has already deferred every car. Finish the exact leaf
            // while the old Train is still the Cleanup receiver, with no control handback.
            EndInProcessDriverQueue83(driver, handBack: false);
            driver.Running = false;
        }
    }

    private void BeginDirectRunaroundReissue83(DirectRunaround83 state,DirectDriverDomain83 domain,string reason,bool stopOldManager=true)
    {
        // The source ScheduleThread reissues after an unsuccessful old train
        // schedule. Preserve phase2, target/end and the actual source driver.
        compiledAi83!.ObserveDirectScheduleAbort83(domain.Request,reason);
        ReleaseDirectDriverPermits83(domain);
        inProcessDriverDomains83.Remove(domain.Driver);
        if(stopOldManager)
        {
            var world=NativeServiceWorld!;
            world.ClearDirectDriverTarget83(domain.Manager);StopDirectDriverForPermit83(domain.Manager);
            if(domain.ClearanceAdvisory83 is{}limit)world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State.Advisory=limit;
        }
        var router=NativePostedRouter!;ulong after=router.Sequence;
        if(!router.Post(domain.Manager,0,"Schedule","Complete",100))
            throw new InvalidOperationException("Failed source schedule completion could not be posted.");
        inProcessRunarounds83[domain.Driver]=state with{RestartManager83=domain.Manager,RestartAfter83=after,
            RestartReady83=false,Reissues83=checked(state.Reissues83+1)};
    }

    private bool DirectRunaroundRestartOwnerMatches83(DirectRunaround83 state)
    {
        if(state.RestartManager83 is not{}old)return false;
        if(RequestRestoreCar83(state.Locomotive).Manager==old)return true;
        // A cleanup retry waits on the OLD source's genuine Complete packet,
        // while the driver already follows the same car on its new manager.
        // The100ms delay precedes the old empty clone's age17 destruction.
        if(ActiveInProcessRestoreContext83 is{}candidate)
            return candidate.Document.Native?.Clones.Any(c=>c.ManagerIdentity==old&&c.Activated&&!c.Retired&&c.Members.Count==0)==true;
        return RequestRestoreWorld83().NativeWorld?.Managers.Any(m=>m.Clone?.ManagerIdentity==old&&m.Members.Count==0)==true;
    }
}
