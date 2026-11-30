using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectTrainSchedulesSaved83(string SourceSha256,InProcessTrainTimetable83[] Tables,
        DirectDriveSchedule83[] Commands,DirectSchedulePage83[] Pages);
    private sealed record DirectTrainSchedulesLive83(Dictionary<uint,InProcessTrainTimetable83> Tables,
        Dictionary<string,DirectDriveSchedule83> Commands,Dictionary<uint,DirectSchedulePage83> Pages);
    private DirectTrainSchedulesSaved83 CaptureInProcessTrainSchedules83()=>new(directScheduleSourceSha83!,
        directTrainTimetables83.Values.Select(CaptureTimetableOwner98).ToArray(),
        directDriveSchedules83.Values.Select(CaptureDriveScheduleOwner98).ToArray(),directSchedulePages83.Values.ToArray());

    private DirectDriveSchedule83 CaptureDriveScheduleOwner98(DirectDriveSchedule83 schedule)
    {
        var driver = DriversInProcess83.Drivers.SingleOrDefault(row => row.IdentityKey == schedule.Driver);
        // A paused native split can move the driver's car before the schedule
        // receives another Tick. Rebind a parent delay or a clock-based child.
        // A posted Wait or cargo child may own an original Train packet.
        if (driver is { SourceVmOwned: true, Running: true, VehicleKey: { } vehicle } &&
            driver.Commands.FirstOrDefault()?.Kuid == "-3:10186" &&
            (schedule.Child is null or { Kuid: "131986:1091" }) &&
            NativeServiceWorld is { } world && world.TryCurrentQuickDriveVehicle(vehicle,out var car,out _))
            return schedule.CaptureForManager98(world.NativeManagerIdentityOf(car));
        return schedule;
    }
    private DirectTrainSchedulesLive83 PrepareInProcessTrainSchedules83(DirectTrainSchedulesSaved83 saved)
    {
        if(saved is null||saved.SourceSha256!=directScheduleSourceSha83||
            saved.Tables is not { Length: <=4096 }||saved.Commands is not { Length: <=4096 }||saved.Pages is not { Length: <=4096 }||
            saved.Tables.Any(t=>t is null)||saved.Commands.Any(t=>t is null)||saved.Pages.Any(t=>t is null)||
            saved.Tables.Select(t=>t.Manager).Distinct().Count()!=saved.Tables.Length||saved.Commands.Select(t=>t.Driver).Distinct().Count()!=saved.Commands.Length||
            saved.Pages.Select(t=>t.Manager).Distinct().Count()!=saved.Pages.Length)throw new InvalidDataException("Original Train schedule checkpoint source/owner inventory differs.");
        var native=ActiveInProcessRestoreContext83?.Document.Native;
        HashSet<uint> managers=native is null?RequestRestoreWorld83().NativeWorld!.Managers.Select(m=>m.Clone?.ManagerIdentity??m.Train.NativeIdentity).ToHashSet():
            native.Trains.Where(t=>!t.Consumed).Select(t=>t.NativeIdentity).Concat(native.Clones.Where(c=>c.Activated&&!c.Retired).Select(c=>c.ManagerIdentity)).ToHashSet();
        var checkpoint=ActiveInProcessRestoreContext83 is{}context?InProcessCheckpoint83.ReadVerifiedDocument(context.Document.VmStatics!):null;
        var browsers=checkpoint is null?directBrowsers83.Values.Select(b=>b.View).ToArray():
            checkpoint.Sections["session-domain"].State.GetProperty("browsers").EnumerateArray()
                .Select(b=>JsonSerializer.Deserialize<SourceSessionBrowser83>(b.GetProperty("view"),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})!).ToArray();
        foreach(var page in saved.Pages)
        {
            var car=RequestRestoreCar83(page.Vehicle);
            if(car.Manager!=page.Manager||page.LastName is null||page.Browser is{}id&&!browsers.Any(v=>v.Id==id&&v.Visible&&IsDirectScheduleBrowser83(v)))
                throw new InvalidDataException("Saved Train schedule Browser has no exact candidate manager/window.");
        }
        if(browsers.Any(v=>v.Visible&&IsDirectScheduleBrowser83(v)&&!saved.Pages.Any(p=>p.Browser==v.Id)))
            throw new InvalidDataException("Saved Train schedule Browser has no canonical owning Train page.");
        foreach(var table in saved.Tables)
        {
            if(table.Manager is 0 or uint.MaxValue||table.SourceOwnerKey is not{Length:>0}||table.SourceVehicle is not{Length:>0}||table.InScenery<0||
                table.Schedule is not { Length: <=4096 }||table.CurrentIndex<0||table.CurrentIndex>table.Schedule.Length||
                table.Schedule.Any(i=>i is null||i.DestinationName is null||i.TrackName is null||!float.IsFinite(i.ArrivalTime)||!float.IsFinite(i.DepartureTime)))
                throw new InvalidDataException("Saved source timetable has an invalid canonical rule/train/item.");
            bool authored, service;
            if(checkpoint is null)
            {
                authored=directRuleActors83.TryGetValue(table.SourceOwnerKey,out var actor)&&actor.ClassName=="ScheduleRule"&&actor.LibrarySha256==InProcessTrainTimetable83.SourceBodySha256;
                service=inProcessServiceActors83.TryGetValue(table.SourceOwnerKey,out var library)&&library.ClassName=="ScheduleRule"&&library.SourceSha==InProcessTrainTimetable83.SourceBodySha256;
            }
            else
            {
                var rules=checkpoint.Sections["driver-setup"].State.GetProperty("actors");
                var libraries=checkpoint.Sections["request-lifecycle"].State.GetProperty("serviceActors");
                authored=rules.TryGetProperty(table.SourceOwnerKey,out var rule)&&rule.GetProperty("className").GetString()=="ScheduleRule"&&rule.GetProperty("librarySha256").GetString()==InProcessTrainTimetable83.SourceBodySha256;
                service=libraries.TryGetProperty(table.SourceOwnerKey,out var savedLibrary)&&savedLibrary.GetProperty("className").GetString()=="ScheduleRule"&&savedLibrary.GetProperty("sourceSha").GetString()==InProcessTrainTimetable83.SourceBodySha256;
            }
            if(!authored&&!service)throw new InvalidDataException("Saved timetable has no admitted original ScheduleRule actor.");
            RestoreTimetableMonitorOwner98(table,native,managers,authored);
        }
        var drivers=(_restoringPlayerDriverOwner78??DriversInProcess83).Drivers;
        foreach(var command in saved.Commands)
        {
            var driver=drivers.SingleOrDefault(d=>d.IdentityKey==command.Driver);
            if(driver?.VehicleKey is not{}vehicle||RequestRestoreCar83(vehicle).Manager!=command.Manager||command.RetryTimer is <0 or >3||
                command.PauseUntil is double due&&(!double.IsFinite(due)||due<0)||command.PauseUntil is not null&&command.SavedAutopilotMode is <1 or >4||
                command.LastVisitedIndustry is null||command.Child is{}child&&!CommandSourceInProcess83().ContainsKey(child.Kuid))
                throw new InvalidDataException("Saved DriveSchedule coroutine lost its actual driver/native command owner.");
        }
        return new(saved.Tables.ToDictionary(t=>t.Manager),saved.Commands.ToDictionary(t=>t.Driver,StringComparer.Ordinal),saved.Pages.ToDictionary(t=>t.Manager));
    }
    private void BindInProcessTrainSchedulesCheckpoint83()
    {
        EnsureInProcessTrainSchedule83();
        BindCheckpointOwner83<DirectTrainSchedulesSaved83,DirectTrainSchedulesLive83>("train-schedules","direct-train-schedules83/1",
            CaptureInProcessTrainSchedules83,PrepareInProcessTrainSchedules83,()=>new(directTrainTimetables83,directDriveSchedules83,directSchedulePages83),
            prepared=>{directTrainTimetables83=prepared.Tables;directDriveSchedules83=prepared.Commands;directSchedulePages83=prepared.Pages;});
    }
}
