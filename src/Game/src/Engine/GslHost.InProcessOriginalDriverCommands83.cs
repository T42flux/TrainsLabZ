using System.Text.Json;
namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectTriggerWait83(uint Manager,string TriggerName,uint? Trigger,string TrainName,ulong IssuedAfter,bool Complete=false,string? Error=null);
    private Dictionary<string,DirectTriggerWait83> directTriggerWaits83=new(StringComparer.Ordinal);
    private string OriginalNamedTriggerKey83(string name)
    {
        // TrackMark and Trigger are siblings. Selected-profile triggers are
        // separate named actors; map trackmarks must never be cast to Trigger.
        var targets=RouteObjects.Where(o=>o.Kind=="trigger"&&DirectSessionObjectName83(o.VmKey,o.MapName??o.Name)==name)
            .Select(o=>o.VmKey).ToList();
        if(ActiveInProcessRestoreContext83 is{}candidate)
            targets.AddRange(candidate.Assets.AuthoredObjects.Where(o=>o.Kind=="trigger"&&o.Kuid=="-1:6132"&&o.Name==name).Select(o=>o.RouteObjectId));
        else if(CurrentSession is{Bound:true}profile)
        {
            targets.AddRange(CurrentNamedProfileObjects15(profile.Id,"trigger","Trigger","-1:6132")
                .Where(trigger=>trigger.Name==name).Select(trigger=>trigger.Key));
        }
        if(NativeServiceWorld is{SourceMapTargetRegistryVersion83:>=5,AuthoredGeometry:{} geometry})
            targets.AddRange(NativeTriggerEvents is { } registered
                ? registered.SupplementalTriggerIds98(name)
                : NativeMissingMapTriggers118.Load(compiledSignalMapDir83,geometry.Route.Source)
                    .Where(row=>row.Name==name).Select(row=>row.Object.Id));
        var unique=targets.Distinct(StringComparer.Ordinal).ToArray();
        return unique.Length==1?unique[0]:throw new InvalidDataException("Original WaitForTrigger has no unique named Trigger: "+name);
    }
    private InProcessDriverEffect83 ApplyOriginalExtraCommand83(DriverAssignment driver,DriverCommandState command,string phase)
    {
        var world=NativeServiceWorld!;
        if(command.Kuid=="57344:80001")
        {
            if(phase=="end"){directTriggerWaits83.Remove(driver.IdentityKey);return new(InProcessDriverEffectState83.Completed);}
            if(phase=="begin")
            {
                string trigger=PropertyStringInProcess83(command.Properties,"TriggerId"),train=PropertyStringInProcess83(command.Properties,"TrainId");
                string key=OriginalNamedTriggerKey83(trigger);
                var windows=NativeTriggerEvents??throw new InvalidOperationException("No source trigger owner.");
                if(windows.FindWindowIdentities07(key,out uint windowIdentity)!=1)
                    throw new InvalidDataException("Original WaitForTrigger target has no unique native trigger window.");
                var manager=world.DirectDriverManager83(driver);uint identity=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
                // The original command applies CONTROL_SCRIPT and zero DCC before listening.
                StopDirectDriverForPermit83(identity);
                directTriggerWaits83.Add(driver.IdentityKey,new(identity,trigger,windowIdentity,train,NativePostedRouter!.Sequence));
            }
            var wait=directTriggerWaits83[driver.IdentityKey];
            if(wait.Error is{}error)return new(InProcessDriverEffectState83.Failed,error);
            return new(wait.Complete?InProcessDriverEffectState83.Completed:InProcessDriverEffectState83.Running);
        }
        if(phase!="begin")return new(InProcessDriverEffectState83.Completed);
        var owner=world.DirectDriverManager83(driver);uint managerId=owner.Clone?.ManagerIdentity??owner.Train.NativeIdentity;
        var cars=owner.Members.ToArray();
        var front=cars.FirstOrDefault(c=>c.Spec.OriginalDccDisabledByte==0);
        int locomotive=front is null?-1:ReferenceEquals(front,cars[0])?0:cars.Length-1;
        int requested=command.Properties.TryGetProperty("timeToWait",out var value)?checked((int)DriverAssignment.Number(value)):0;
        world.DirectDriverHandBrake83(managerId,true);
        if(requested>cars.Length-1)
        {
            string text="ERROR(UnCouplezFrom) - consist has no vehicle #"+requested;
            WindowInProcess83("driver-notify83",ArgumentsInProcess83(new{driver=driver.IdentityKey,text}));
            return new(InProcessDriverEffectState83.Completed,text);
        }
        int index=locomotive==0?requested:locomotive-requested;
        if(index<0||index>=cars.Length)throw new InvalidDataException("Original UnCouplezFrom indexed outside its current member array.");
        var car=cars[index];bool relative=world.DirectDriverDirectionRelative83(car);
        int end=locomotive==0?(relative?2:1):(relative?1:2);
        bool changed=world.DirectDriverUncouple83(car,end);
        if(changed)WindowInProcess83("driver-consist-changed83",ArgumentsInProcess83(new{driver=driver.IdentityKey,operation="decoupled",vehicle=car.SourceKey}));
        return new(InProcessDriverEffectState83.Completed);
    }
    private void ObserveOriginalTriggerWaits83(NativeScriptRouter.Delivery delivery)
    {
        var message=delivery.Message;
        if(message.Major!="Object"||message.Minor!="Enter")return;
        var world=NativeServiceWorld!;
        foreach(var pair in directTriggerWaits83.ToArray())
        {
            var wait=pair.Value;
            if(wait.Complete||delivery.Sequence<=wait.IssuedAfter||message.Destination!=wait.Trigger)continue;
            var train=world.NativeWorld!.Managers.SingleOrDefault(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==message.Source);
            if(train is null){directTriggerWaits83[pair.Key]=wait with{Error="Original WaitForTrigger Object/Enter source is not a Train actor."};continue;}
            string? name=train.Members.FirstOrDefault(c=>c.Spec.OriginalDccDisabledByte==0)?.Name;
            if(wait.TrainName.Length==0||name==wait.TrainName)directTriggerWaits83[pair.Key]=wait with{Complete=true};
        }
    }
    private Dictionary<string,DirectTriggerWait83> CaptureOriginalTriggerWaits15()
    {
        var result = new Dictionary<string,DirectTriggerWait83>(directTriggerWaits83,StringComparer.Ordinal);
        if (result.Count == 0) return result;
        foreach (var driver in DriversInProcess83.Drivers)
            if (driver.SourceVmOwned && result.TryGetValue(driver.IdentityKey,out var wait) &&
                driver.VehicleKey is { } key && NativeServiceWorld is { } world &&
                world.TryCurrentQuickDriveVehicle(key,out var car,out _))
                result[driver.IdentityKey] = wait with { Manager=world.NativeManagerIdentityOf(car) };
        return result;
    }

    private Dictionary<string,DirectTriggerWait83> PrepareOriginalTriggerWaits83(Dictionary<string,DirectTriggerWait83>? saved,Dictionary<string,DriverCommandState> executing)
    {
        saved??=new(StringComparer.Ordinal);
        if(saved.Count>4096)throw new InvalidDataException("Too many source trigger waits.");
        if(!executing.Where(p=>p.Value.Kuid=="57344:80001").Select(p=>p.Key).ToHashSet(StringComparer.Ordinal).SetEquals(saved.Keys))
            throw new InvalidDataException("Saved WaitForTrigger registry differs from the executing source command heads.");
        var drivers=(_restoringPlayerDriverOwner78??DriversInProcess83).Drivers;
        foreach(var pair in saved)
        {
            var driver=drivers.SingleOrDefault(d=>d.IdentityKey==pair.Key&&d.SourceVmOwned&&d.Running&&d.Commands.FirstOrDefault()?.Kuid=="57344:80001");
            if(pair.Value is null||driver?.VehicleKey is not{}car||RequestRestoreCar83(car).Manager!=pair.Value.Manager||
               pair.Value.Trigger is null or 0 or uint.MaxValue||pair.Value.TriggerName is null||pair.Value.TrainName is null)
                throw new InvalidDataException("Saved WaitForTrigger lost its source driver/manager/trigger binding.");
            string key=OriginalNamedTriggerKey83(pair.Value.TriggerName);
            var windows=ActiveInProcessRestoreContext83?.Document.Native?.World.TrackTriggers?.Windows??NativeTriggerEvents?.Capture().Windows??[];
            if(!windows.Any(w=>w.Identity==pair.Value.Trigger&&(w.RouteId==key||"route:"+w.RouteId==key))||
               PropertyStringInProcess83(driver.Commands[0].Properties,"TriggerId")!=pair.Value.TriggerName||
               PropertyStringInProcess83(driver.Commands[0].Properties,"TrainId")!=pair.Value.TrainName)
                throw new InvalidDataException("Saved WaitForTrigger has a foreign original trigger identity.");
        }
        return new(saved,StringComparer.Ordinal);
    }
}
