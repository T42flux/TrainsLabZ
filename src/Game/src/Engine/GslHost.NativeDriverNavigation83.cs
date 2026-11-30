using System.Text.Json;
namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private object ApplyNativeDriverNavigation83(JsonElement arguments)
    {
        if(arguments.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Navigation requires a typed source request.");
        var world=NativeServiceWorld??throw new InvalidOperationException("Navigation has no current native world.");
        string phase=arguments.GetProperty("phase").GetString()??"";
        if(phase=="stop-object")
        {
            var source=world.ReadAutopilotStopObject83(arguments.GetProperty("manager").GetUInt32());
            return new{status="Observed",manager=source.Manager,limiting=source.Limiting,kind=source.Kind,
                key=source.Key,flags=source.Flags,policy=source.Policy,junction=source.Junction};
        }
        string driverKey=arguments.GetProperty("driver").GetString()??"";
        var driver=world.NativeDrivers.Drivers.SingleOrDefault(d=>d.IdentityKey==driverKey&&d.SourceVmOwned)
            ??throw new InvalidDataException("Navigation driver is not a canonical current source actor.");
        uint manager=arguments.GetProperty("manager").GetUInt32();world.AdmitDriverNavigation83(driver,manager);
        string? targetKey=arguments.GetProperty("target").GetString();
        var target=targetKey is null?null:world.SourceTrackside(targetKey);
        if(phase=="admit")return new{status="Admitted",entered=true,driver="driver:"+driverKey,manager,target=targetKey};
        if(phase!="plan")throw new InvalidDataException("Unknown source navigation phase.");
        bool drive=arguments.GetProperty("drive").GetBoolean();
        var plan=target is null?new NativeDriverNavigationPlan83.Result(false,false,[],[],[],0,0,"null source target"):
            world.PlanDriverNavigation83(manager,target,drive,driverKey,
                driver.NativeScriptIdentity ?? 0,"Trackside",targetKey);
        nativeTrackGraph=world.SourceTrackGraph;
        return new{status="Planned",entered=true,found=plan.Found,driver="driver:"+driverKey,manager,target=targetKey,
            graph=NativeTrackGraphPayload(),steps=plan.Steps.Select(s=>new{method=s.Method,receiver=s.Receiver,direction=s.Direction}).ToArray(),
            targetMethod=target is not null&&(target.Classification&0x14000)==0x14000?"DriverVisitTrackMark":"DriverNullCommand",
            reverseCommitted=plan.Reverse,stage=plan.Stage};
    }
}
