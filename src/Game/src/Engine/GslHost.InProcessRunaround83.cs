using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectRunaround83(int Phase,string Locomotive,string Target,bool RequestedEnd,
        uint? RestartManager83=null,ulong? RestartAfter83=null,bool RestartReady83=false,long Reissues83=0);
    private Dictionary<string,DirectRunaround83> inProcessRunarounds83=new(StringComparer.Ordinal);
    private Dictionary<string,(byte Disabled,byte Tender)>? inProcessDriverVehicleTypes83;
    private IReadOnlyDictionary<string,(byte Disabled,byte Tender)> DriverVehicleTypes83()
    {
        if(inProcessDriverVehicleTypes83 is not null)return inProcessDriverVehicleTypes83;
        string root=Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","catalog"));
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,"driver_vehicle_types83.json")));
        var top=doc.RootElement;
        string actual=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Path.Combine(root,"railyard_vehicle_controls78.json")))).ToLowerInvariant();
        if(top.GetProperty("schema").GetString()!="trainzlab-original-driver-vehicle-types/1"||top.GetProperty("sourceCatalogSha256").GetString()!=actual)
            throw new InvalidDataException("Original vehicle engine/tender input catalog changed.");
        var values=new Dictionary<string,(byte Disabled,byte Tender)>(StringComparer.Ordinal);
        foreach(var row in top.GetProperty("vehicles").EnumerateArray())
        {
            byte disabled=row.GetProperty("dccDisabled").GetByte(),tender=row.GetProperty("tenderByte").GetByte();
            if(disabled!=NativeDccVehicleSpecification.DisabledFromEngineTag(row.GetProperty("engine").GetInt32())||tender!=unchecked((byte)row.GetProperty("tender").GetInt32())||
               !values.TryAdd(row.GetProperty("kuid").GetString()!, (disabled,tender)))
                throw new InvalidDataException("Invalid original Vehicle.GetVehicleTypeFlags specification input.");
        }
        return inProcessDriverVehicleTypes83=values;
    }
    private bool DirectPartOfLocomotive83(TrainVehicle car)
    {
        string key=car.SourceTraincarKuid??car.Spec.Traincar;
        if(!DriverVehicleTypes83().TryGetValue(key,out var row)||car.Spec.DccDisabledByte!=row.Disabled)
            throw new InvalidDataException("Vehicle type flags have no matching original engine/tender source: "+key);
        //51eb50 returns disabledByte XOR1 and OR2 for nonzero tenderByte.
        //RunaroundUtil.IsPartOfLocomotive tests only the source mask3.
        return ((row.Disabled^1)|(row.Tender!=0?2:0))!=0;
    }
    private int DirectDecoupleEnd83(IReadOnlyList<TrainVehicle> cars,TrainVehicle locomotive)
    {
        if(cars.Count<2)return 0;
        int index=cars.ToList().IndexOf(locomotive);if(index<0)return 0;
        if(index==0)return 1;if(index==cars.Count-1)return 2;
        int left=index;while(left>0&&DirectPartOfLocomotive83(cars[left-1]))left--;
        if(left==0)return 1;
        int right=index;while(right<cars.Count-1&&DirectPartOfLocomotive83(cars[right+1]))right++;
        return right==cars.Count-1?2:0;
    }
    private InProcessDriverEffect83 ApplyInProcessRunaround83(DriverAssignment driver,string phase)
    {
        if(phase=="end"){inProcessRunarounds83.Remove(driver.IdentityKey);return new(InProcessDriverEffectState83.Completed);}
        InProcessDriverEffect83 Decline(string messageKey)
        {
            WindowInProcess83("driver-notify83",ArgumentsInProcess83(new
            {
                driver=driver.IdentityKey,text=CommandStringInProcess83("-3:10083",messageKey)
            }));
            return new(InProcessDriverEffectState83.NotStarted);
        }

        var world=NativeServiceWorld!;
        if(phase=="begin" && (driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle,out _,out _)))
            return Decline("interface_handle_command0");
        var manager=world.DirectDriverManager83(driver);
        if(phase=="begin")
        {
            var loco=manager.Members.SingleOrDefault(c=>c.SourceKey==driver.VehicleKey);
            if(loco is null)return Decline("interface_handle_command1");
            if(manager.Members.Count<2)return Decline("interface_handle_command2");
            int end=DirectDecoupleEnd83(manager.Members,loco);
            if(end==0)return Decline("interface_handle_command3");
            var target=end==1?manager.Members[^1]:manager.Members[0];
            bool relative=world.DirectDriverDirectionRelative83(target);
            inProcessRunarounds83.Add(driver.IdentityKey,new(1,loco.SourceKey,target.SourceKey,end==1?!relative:relative));
            world.DirectDriverControl83(manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity,NativeTrainControl.Script,0);
        }
        if(!inProcessRunarounds83.TryGetValue(driver.IdentityKey,out var state))throw new InvalidOperationException("Original Runaround has no executing source phase.");
        if(state.RestartAfter83 is not null)
        {
            if(!state.RestartReady83)return new(InProcessDriverEffectState83.Running);
            BeginDirectVehicleNavigation83(driver,state.Target,state.RequestedEnd);
            state=state with{RestartManager83=null,RestartAfter83=null,RestartReady83=false};
            inProcessRunarounds83[driver.IdentityKey]=state;
        }
        if(state.Phase==1)
        {
            //Custom.HandleDecouple waits on the original manager+1ec byte,
            //not a fitted speed flag. Its handbrake writes the real per-car164
            //stores before a native physical split migrates their owners.
            if(manager.ManagerGraph.State.Stop==0)return new(InProcessDriverEffectState83.Running);
            var cars=manager.Members.ToArray();
            TrainVehicle? splitVehicle = null;
            // HandleDecouple returns normally when the stopped Train now has fewer than two vehicles.
            // The schedule still owns the target and coupling end it chose before waiting.
            if (cars.Length >= 2)
            {
                var loco=cars.Single(c=>c.SourceKey==state.Locomotive);
                int end=DirectDecoupleEnd83(cars,loco);
                if(end==0)throw new InvalidOperationException("Runaround locomotive group changed before its source decouple stage.");
                world.DirectDriverHandBrake83(manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity,true);
                int selected=end==1?0:cars.Length-1;
                if(end==1)while(selected<cars.Length-2&&DirectPartOfLocomotive83(cars[selected+1]))selected++;
                else while(selected>1&&DirectPartOfLocomotive83(cars[selected-1]))selected--;
                splitVehicle = cars[selected];
                bool relative=world.DirectDriverDirectionRelative83(splitVehicle);
                int physicalEnd=end==1?(relative?2:1):(relative?1:2);
                if(!world.DirectDriverUncouple83(splitVehicle,physicalEnd))
                    throw new InvalidOperationException("Original Runaround's selected physical coupling was already free.");
            }
            state=state with{Phase=2};inProcessRunarounds83[driver.IdentityKey]=state;
            BeginDirectVehicleNavigation83(driver,state.Target,state.RequestedEnd);
            if (splitVehicle is not null)
                WindowInProcess83("driver-consist-changed83",ArgumentsInProcess83(new{driver=driver.IdentityKey,operation="runaround-decoupled",vehicle=splitVehicle.SourceKey}));
        }
        var domain=inProcessDriverDomains83[driver.IdentityKey];TickDirectDriverDomain83(domain);
        if(domain.Error is{} error)
        {
            if(!domain.RetryableScheduleFailure83)return new(InProcessDriverEffectState83.Failed,error);
            // ScheduleThread reissues after unsuccessful RunSchedule. The
            // original FailExecute keeps state2, target and end; no new split.
            BeginDirectRunaroundReissue83(state,domain,error);
            return new(InProcessDriverEffectState83.Running,error);
        }
        if(!domain.Completed)return new(InProcessDriverEffectState83.Running);
        inProcessRunarounds83[driver.IdentityKey]=state with{Phase=3};
        return new(InProcessDriverEffectState83.Completed);
    }
    private void ObserveDirectRunaroundReissue83(NativeScriptRouter.Delivery delivery)
    {
        var message=delivery.Message;
        if(message.Major!="Schedule"||message.Minor!="Complete")return;
        foreach(var pair in inProcessRunarounds83.ToArray())
            if(pair.Value.RestartAfter83 is{}after&&delivery.Sequence>after&&message.Source==pair.Value.RestartManager83)
                inProcessRunarounds83[pair.Key]=pair.Value with{RestartReady83=true};
    }
    private void BeginDirectVehicleNavigation83(DriverAssignment driver,string vehicle,bool? requestedEnd)
    {
        var world=NativeServiceWorld!;var manager=world.DirectDriverManager83(driver);uint identity=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
        if(!world.TryCurrentQuickDriveVehicle(vehicle,out var target,out _))throw new InvalidDataException("Original NavigateToVehicle target was retired.");
        if(manager.Members.Contains(target))throw new InvalidDataException("Runaround did not separate its actual target from the locomotive group.");
        var ai=EnsureCompiledAi()??throw new InvalidOperationException("Native driver planner is not attached.");
        ulong request=checked(++inProcessDriverRequest83);string key="vehicle:"+vehicle;
        var domain=new DirectDriverDomain83{Request=request,Driver=driver.IdentityKey,Manager=identity,Target=key,CoupleVehicle=vehicle,
            SourceVehicles=manager.Members.Select(c=>c.NativeIdentity).ToArray(),RequestedVehicleEnd=requestedEnd};
        inProcessDriverDomains83.Add(driver.IdentityKey,domain);
        //Both original native NavigateToVehicle wrappers set descriptor byte18=1.
        if(!ai.Submit(new(request,request,driver.IdentityKey,driver.NativeScriptIdentity??throw new InvalidOperationException("Source driver has no identity."),
            identity,key,"Vehicle",key,true,CompiledAiMode83.Autopilot,LastAuthoritativeSubmittedClock)))
        {inProcessDriverDomains83.Remove(driver.IdentityKey);throw new InvalidOperationException("The actual source vehicle-navigation request was refused.");}
    }
    private Dictionary<string,DirectRunaround83> PrepareDirectRunarounds83(Dictionary<string,DirectRunaround83> saved)
    {
        if(saved is null||saved.Count>4096)throw new InvalidDataException("Invalid Runaround continuation registry.");
        var drivers=(_restoringPlayerDriverOwner78??DriversInProcess83).Drivers;
        foreach(var pair in saved)
        {
            _=RequestRestoreCar83(pair.Value.Locomotive);_=RequestRestoreCar83(pair.Value.Target);
            if(pair.Value.Phase is <1 or >3||
               pair.Value.Reissues83<0||(pair.Value.RestartManager83 is null)!=(pair.Value.RestartAfter83 is null)||
               pair.Value.RestartAfter83 is not null&&(pair.Value.Phase!=2||!DirectRunaroundRestartOwnerMatches83(pair.Value))||
               pair.Value.RestartAfter83 is null&&pair.Value.RestartReady83||
               !drivers.Any(d=>d.IdentityKey==pair.Key&&d.SourceVmOwned&&d.Running&&d.Commands.FirstOrDefault()?.Kuid=="-3:10083"))
                throw new InvalidDataException("Saved Runaround has no actual candidate source command/vehicle phase.");
        }
        return new(saved,StringComparer.Ordinal);
    }
}
