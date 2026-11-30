using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectUntilTime99(uint Manager,string Vehicle,uint DriverIdentity,string Properties,double Clock,float SleepRemaining);
    private Dictionary<string,DirectUntilTime99> directUntilTimes99=new(StringComparer.Ordinal);

    // Original Str.ToInt callback9039f4 -> Android strtol(base10).
    private static int OriginalTimeInt99(string text)
    {
        int index=0;
        while(index<text.Length&&" \t\n\r\v\f".Contains(text[index]))index++;
        bool negative=index<text.Length&&text[index]=='-';
        if(index<text.Length&&text[index] is '+' or '-')index++;
        uint limit=negative?2147483648u:2147483647u,magnitude=0;
        while(index<text.Length&&text[index] is >='0' and <='9')
        {
            uint digit=(uint)(text[index]-'0');
            if(magnitude>(limit-digit)/10)return negative?int.MinValue:int.MaxValue;
            magnitude=magnitude*10+digit;index++;
        }
        return negative?unchecked(-(int)magnitude):(int)magnitude;
    }

    // Original WaitUntilTimeCustomCommand.Execute, including its midnight,
    // 24:00 and invalid-range behavior. It does not issue a train control setter.
    private static bool UntilTimeReached99(DriverCommandState command,float fraction)
    {
        int Number(string name)=>OriginalTimeInt99(PropertyStringInProcess83(command.Properties,name));
        int hour=Number("timeHour"),minute=Number("timeMinute");
        if(hour==0&&minute==0)return true;
        if(hour is <0 or >24)hour=0;
        if(minute is <0 or >59)minute=0;
        string flexibility=PropertyStringInProcess83(command.Properties,"flexibility");
        float shifted=fraction<=.5f?fraction+.5f:fraction-.5f;
        if(flexibility=="EQUALS")return (int)(shifted*86400f/60f)==(int)((hour*3600f+minute*60f)/60f);
        if(flexibility=="GREATER")return (int)(shifted*86400f)>=(int)(hour*3600f+minute*60f);
        return true;
    }

    private InProcessDriverEffect83 ApplyInProcessUntilTime99(DriverAssignment driver,DriverCommandState command,string phase)
    {
        if(phase=="end"){directUntilTimes99.Remove(driver.IdentityKey);return new(InProcessDriverEffectState83.Completed);}
        var world=NativeServiceWorld??throw new InvalidOperationException("WaitUntilTime has no actual world.");
        var owner=world.DirectDriverManager83(driver);uint manager=owner.Clone?.ManagerIdentity??owner.Train.NativeIdentity;
        double now=LastAuthoritativeSubmittedClock;
        DirectUntilTime99 wait;
        if(phase=="begin")
        {
            if(directUntilTimes99.ContainsKey(driver.IdentityKey))throw new InvalidOperationException("WaitUntilTime already owns a custom thread.");
            wait=new(manager,driver.VehicleKey??throw new InvalidDataException("WaitUntilTime has no vehicle."),
                driver.NativeScriptIdentity??throw new InvalidDataException("WaitUntilTime has no original driver actor."),
                JsonSerializer.Serialize(command.Properties),now,0);
        }
        else
        {
            if(!directUntilTimes99.TryGetValue(driver.IdentityKey,out wait!))throw new InvalidDataException("WaitUntilTime lost its original custom thread.");
            if(wait.Vehicle!=driver.VehicleKey||wait.DriverIdentity!=driver.NativeScriptIdentity||
               !SameExecutingCommandProperties83(command.Properties,wait.Properties)||!double.IsFinite(now)||now<wait.Clock)
                throw new InvalidDataException("WaitUntilTime changed its exact driver/manager/command owner.");
            // Native interpreter 8fc410 stores a binary32 timeout at thread+68,
            // subtracts this context's float elapsed seconds once, and resumes
            // only when <=0. It is separate from posted-message millisecond time.
            wait=wait with{Manager=manager,Clock=now,SleepRemaining=wait.SleepRemaining-(float)(now-wait.Clock)};
            if(wait.SleepRemaining>0){directUntilTimes99[driver.IdentityKey]=wait;return new(InProcessDriverEffectState83.Running);}
        }
        if(UntilTimeReached99(command,world.WorldSettings.TimeFraction))return new(InProcessDriverEffectState83.Completed);
        directUntilTimes99[driver.IdentityKey]=wait with{SleepRemaining=1};
        return new(InProcessDriverEffectState83.Running);
    }

    private Dictionary<string,DirectUntilTime99> CaptureInProcessUntilTimes16()
    {
        var result=new Dictionary<string,DirectUntilTime99>(directUntilTimes99,StringComparer.Ordinal);
        if (result.Count==0 || NativeServiceWorld is not { } world) return result;
        // A pause-time split can precede a save at the same authoritative clock.
        // Carry the actual new manager without spending the sleeping thread time.
        foreach (var driver in DriversInProcess83.Drivers)
            if (driver.SourceVmOwned && result.TryGetValue(driver.IdentityKey,out var wait) &&
                wait.Vehicle==driver.VehicleKey && wait.DriverIdentity==driver.NativeScriptIdentity &&
                world.TryCurrentQuickDriveVehicle(wait.Vehicle,out var car,out _))
                result[driver.IdentityKey]=wait with { Manager=world.NativeManagerIdentityOf(car) };
        return result;
    }

    private Dictionary<string,DirectUntilTime99> PrepareInProcessUntilTimes99(
        Dictionary<string,DirectUntilTime99>? saved,Dictionary<string,DriverCommandState> executing)
    {
        saved??=new(StringComparer.Ordinal);
        if(saved.Count>4096)throw new InvalidDataException("Too many WaitUntilTime threads.");
        var context=ActiveInProcessRestoreContext83;
        var checkpoint=context is null?null:InProcessCheckpoint83.ReadVerifiedDocument(context.Document.VmStatics!);
        double clock=checkpoint?.Clock??LastAuthoritativeSubmittedClock;
        var nested=directDriveSchedules83;
        if(checkpoint is not null)
            nested=checkpoint.Sections.TryGetValue("train-schedules",out var section)?
                (JsonSerializer.Deserialize<DirectDriveSchedule83[]>(section.State.GetProperty("commands").GetRawText(),
                    new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??[]).ToDictionary(c=>c.Driver,StringComparer.Ordinal):new(StringComparer.Ordinal);
        var leaves=executing.ToDictionary(p=>p.Key,p=>p.Value,StringComparer.Ordinal);
        foreach(var parent in executing.Where(p=>p.Value.Kuid=="-3:10186"))
            if(nested.TryGetValue(parent.Key,out var schedule)&&schedule.Child is{}child)leaves[parent.Key]=child;
        if(!leaves.Where(p=>p.Value.Kuid=="131986:1091").Select(p=>p.Key).ToHashSet(StringComparer.Ordinal).SetEquals(saved.Keys))
            throw new InvalidDataException("WaitUntilTime threads differ from the exact executing command leaves.");
        var drivers=(_restoringPlayerDriverOwner78??DriversInProcess83).Drivers;
        foreach(var pair in saved)
        {
            var wait=pair.Value;var driver=drivers.SingleOrDefault(d=>d.IdentityKey==pair.Key&&d.SourceVmOwned&&d.Running);
            if(wait is null||driver is null||wait.Manager is 0 or uint.MaxValue||wait.DriverIdentity is 0 or uint.MaxValue||
               driver.VehicleKey!=wait.Vehicle||driver.NativeScriptIdentity!=wait.DriverIdentity||RequestRestoreCar83(wait.Vehicle).Manager!=wait.Manager||
               !double.IsFinite(wait.Clock)||wait.Clock!=clock||!float.IsFinite(wait.SleepRemaining)||wait.SleepRemaining is <=0 or >1||
               wait.Properties is null||!SameExecutingCommandProperties83(leaves[pair.Key].Properties,wait.Properties)||
               executing[pair.Key].Kuid=="-3:10186"&&nested[pair.Key].Manager!=wait.Manager)
                throw new InvalidDataException("Saved WaitUntilTime lost its exact source driver, manager, properties or float Sleep continuation.");
        }
        return new(saved,StringComparer.Ordinal);
    }
}
