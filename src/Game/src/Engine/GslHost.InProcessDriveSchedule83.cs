using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed class DirectDriveSchedule83
    {
        public required string Driver {get;set;}
        public uint Manager {get;set;}
        public int CommandState {get;set;}
        public int RetryTimer {get;set;}
        public string? SubCommandKuid {get;set;}
        public string LastVisitedIndustry {get;set;}="";
        public double? PauseUntil {get;set;}
        public int SavedAutopilotMode {get;set;}
        public DriverCommandState? Child {get;set;}
        public bool Navigating {get;set;}

        internal DirectDriveSchedule83 CaptureForManager98(uint manager)
        {
            var copy = (DirectDriveSchedule83)MemberwiseClone();
            copy.Manager = manager;
            return copy;
        }
    }
    private Dictionary<uint,InProcessTrainTimetable83> directTrainTimetables83=[];
    private Dictionary<string,DirectDriveSchedule83> directDriveSchedules83=new(StringComparer.Ordinal);

    public InProcessTrainTimetable83? GetInProcessTrainTimetable83(uint manager)=>directTrainTimetables83.GetValueOrDefault(manager);
    public void SetInProcessTrainTimetable83(InProcessTrainTimetable83 timetable)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No actual native timetable world.");
        var owner=world.ResolveNativePriorityManager(timetable.Manager);
        if(timetable.SourceOwnerKey.Length is 0 or >1024||!owner.Members.Any(c=>c.SourceKey==timetable.SourceVehicle)||timetable.CurrentIndex<0||
            timetable.Schedule.Length>4096||timetable.Schedule.Any(i=>i is null||!float.IsFinite(i.ArrivalTime)||!float.IsFinite(i.DepartureTime)))
            throw new InvalidDataException("The original timetable rule has invalid identity/state.");
        bool admitted=directRuleActors83.TryGetValue(timetable.SourceOwnerKey,out var actor)&&actor.ClassName=="ScheduleRule"&&actor.LibrarySha256==InProcessTrainTimetable83.SourceBodySha256
            ||inProcessServiceActors83.TryGetValue(timetable.SourceOwnerKey,out var library)&&library.ClassName=="ScheduleRule"&&library.SourceSha==InProcessTrainTimetable83.SourceBodySha256;
        if(!admitted)throw new InvalidDataException("A timetable requires its real admitted original ScheduleRule owner.");
        if(directTrainTimetables83.ContainsKey(timetable.Manager))throw new InvalidOperationException("Train.SetTrainTimetable> train already has timetable set");
        var locomotive = owner.Members.Single(car => car.SourceKey == timetable.SourceVehicle);
        timetable.MonitorOwner98 = new(owner.Train.ConsistIndex,locomotive.NativeIdentity,owner.Clone is not null);
        timetable.RetainedOwner98 = null;
        directTrainTimetables83.Add(timetable.Manager,timetable);
    }
    public void ClearInProcessTrainTimetable83(uint manager,string sourceOwnerKey)
    {if(directTrainTimetables83.TryGetValue(manager,out var table)&&table.SourceOwnerKey==sourceOwnerKey)directTrainTimetables83.Remove(manager);}

    private void PauseInProcessDriveSchedule83(DirectDriveSchedule83 state,double seconds)
    {
        var world=NativeServiceWorld!;state.SavedAutopilotMode=checked((int)world.ResolveNativePriorityManager(state.Manager).ManagerGraph.State.ControlType);
        world.DirectDriverControl83(state.Manager,NativeTrainControl.Script,0);
        state.PauseUntil=LastAuthoritativeSubmittedClock+seconds;
    }
    private bool ValidateInProcessDriveTimetable83(DirectDriveSchedule83 state)
    {
        if(directTrainTimetables83.ContainsKey(state.Manager)||state.RetryTimer>=3)return true;
        PauseInProcessDriveSchedule83(state,1);state.RetryTimer++;return false;
    }
    private void SaveInProcessDriveScheduleProperties83(DirectDriveSchedule83 state,DriverCommandState command)
    {
        var properties=command.Properties.ValueKind==JsonValueKind.Object?command.Properties.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.Clone(),StringComparer.Ordinal):new(StringComparer.Ordinal);
        properties["DriveScheduleCommand.commandState"]=JsonSerializer.SerializeToElement(state.CommandState);
        properties["DriveScheduleCommand.commandKUID"]=JsonSerializer.SerializeToElement(state.SubCommandKuid);
        properties["DriveScheduleCommand.lastVisitedIndustry"]=JsonSerializer.SerializeToElement(state.LastVisitedIndustry);
        command.Properties=JsonSerializer.SerializeToElement(properties);
    }
    private bool ExecuteInProcessDriveTimetable83(DriverAssignment driver,DirectDriveSchedule83 state)
    {
        if(!directTrainTimetables83.TryGetValue(state.Manager,out var table))return false;
        var item=table.Current;state.Child=null;
        if(item is null){state.CommandState=0;PauseInProcessDriveSchedule83(state,5);return true;}
        if(state.CommandState==1)
        {
            if(table.ArrivedAtDestination)state.CommandState=2;
            else
            {
                if(item.Mode==1)
                {
                    var industry=IndustryNavigationSources99(NativeServiceWorld!).SingleOrDefault(i=>i.Name==item.DestinationName);
                    if(industry is null||!industry.HasTrack(item.TrackName))return false;
                    _=ResolveDirectIndustryNavigation83(item.DestinationName,item.TrackName);
                    state.LastVisitedIndustry=item.DestinationName;
                    state.Child=new(){Kuid="-3:10058",Properties=JsonSerializer.SerializeToElement(new{industryName=item.DestinationName,trackName=item.TrackName})};
                }
                else if(item.Mode==2)
                {
                    try { if(FindOriginalNamedTrackMark98(item.DestinationName) is null)return false; }
                    catch(InvalidDataException) { return false; }
                    state.LastVisitedIndustry="";state.Child=new(){Kuid="-3:10149",Properties=JsonSerializer.SerializeToElement(new{trackmarkName=item.DestinationName})};
                }
                else return false;
                state.SubCommandKuid=item.CommandKuid;state.Navigating=true;
                var result=ApplyInProcessNestedDriverCommand83(driver,state.Child,"begin");
                if(result.State!=InProcessDriverEffectState83.Running)
                {ApplyInProcessNestedDriverCommand83(driver,state.Child,"end");state.Child=null;}
                // Source PerformTimetableItem ignores NavigateTo*'s bool after
                // validating the actual destination and intentionally returns true.
                return true;
            }
        }
        if(state.CommandState==2)
        {
            SetInProcessLastVisitedIndustry83(state.Manager,state.LastVisitedIndustry);
            if(state.SubCommandKuid is{}kuid&&CommandSourceInProcess83().ContainsKey(kuid))
            {
                if(kuid=="-3:10186")throw new InvalidDataException("A DriveSchedule timetable cannot recursively install itself as its sub-command.");
                state.Child=new(){Kuid=kuid,Properties=JsonSerializer.SerializeToElement(new{})};state.Navigating=false;
                var result=ApplyInProcessNestedDriverCommand83(driver,state.Child,"begin");
                if(result.State==InProcessDriverEffectState83.Running)return true;
                if (result.State != InProcessDriverEffectState83.NotStarted)
                    ApplyInProcessNestedDriverCommand83(driver,state.Child,"end");
                state.Child=null;
                if(result.State==InProcessDriverEffectState83.Completed)return true;
            }
            state.CommandState=0;PauseInProcessDriveSchedule83(state,10);return true;
        }
        state.CommandState=0;PauseInProcessDriveSchedule83(state,5);return true;
    }
    private void SetInProcessLastVisitedIndustry83(uint manager,string name)
    {
        var industry=IndustryNavigationSources99(NativeServiceWorld!).SingleOrDefault(i=>i.Name==name);
        if(industry is null)directLastVisitedIndustries83.Remove(manager);
        else RecordDirectIndustryVisit83(manager,"route:"+industry.RecordOffset);
    }
    internal InProcessDriverEffect83 ApplyInProcessDriveSchedule83(DriverAssignment driver,DriverCommandState command,string phase)
    {
        if(phase=="end")
        {
            if(directDriveSchedules83.Remove(driver.IdentityKey,out var ended))
            {
                if(ended.Child is{}child)ApplyInProcessNestedDriverCommand83(driver,child,"end");
                ended.RetryTimer=0;ended.CommandState=0;SaveInProcessDriveScheduleProperties83(ended,command);
            }
            // Source EndExecute resets retry/state only. A cancelled sleeping
            // PauseCustom body has not reached its restore statement.
            return new(InProcessDriverEffectState83.Completed);
        }
        var world=NativeServiceWorld!;
        if(driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle,out _,out _))
            return new(phase=="begin"?InProcessDriverEffectState83.NotStarted:InProcessDriverEffectState83.Completed);
        var manager=world.DirectDriverManager83(driver);uint identity=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
        bool begin=!directDriveSchedules83.TryGetValue(driver.IdentityKey,out var state);
        if(begin)
        {
            if(phase!="begin")throw new InvalidDataException("DriveSchedule has no current source command owner.");
            state=new(){Driver=driver.IdentityKey,Manager=identity,CommandState=checked((int)CompiledSessionProperties83.Number(command.Properties,"DriveScheduleCommand.commandState")),
                SubCommandKuid=CompiledSessionProperties83.Find(command.Properties,"DriveScheduleCommand.commandKUID")is{}value&&value.ValueKind!=JsonValueKind.Null?CompiledSessionProperties83.Scalar(value):null,
                LastVisitedIndustry=CompiledSessionProperties83.Text(command.Properties,"DriveScheduleCommand.lastVisitedIndustry")};
            directDriveSchedules83.Add(driver.IdentityKey,state);
        }
        state!.Manager=identity;
        if(state.PauseUntil is double due)
        {
            if(LastAuthoritativeSubmittedClock<due)return new(InProcessDriverEffectState83.Running);
            NativeServiceWorld.DirectDriverControl83(identity,state.SavedAutopilotMode);state.PauseUntil=null;
        }
        if(state.Child is{}active)
        {
            var child=ApplyInProcessNestedDriverCommand83(driver,active,"tick");
            if(child.State==InProcessDriverEffectState83.Running)return child;
            if(child.State==InProcessDriverEffectState83.Failed&&TryBeginDirectScheduleFailure83(driver))
                return new(InProcessDriverEffectState83.Running,child.Detail);
            ApplyInProcessNestedDriverCommand83(driver,active,"end");state.Child=null;
        }
        if(!ValidateInProcessDriveTimetable83(state))
        {if(begin)state.CommandState--;SaveInProcessDriveScheduleProperties83(state,command);return new(InProcessDriverEffectState83.Running);}
        if(!begin)state.CommandState++;
        bool running=ExecuteInProcessDriveTimetable83(driver,state);
        SaveInProcessDriveScheduleProperties83(state,command);
        if(running)return new(InProcessDriverEffectState83.Running);
        if(!begin)return new(InProcessDriverEffectState83.Completed,"Source timetable command ended.");
        directDriveSchedules83.Remove(driver.IdentityKey);
        WindowInProcess83("driver-notify83",ArgumentsInProcess83(new{driver=driver.IdentityKey,text="No schedule specified."}));
        return new(InProcessDriverEffectState83.NotStarted);
    }
}
