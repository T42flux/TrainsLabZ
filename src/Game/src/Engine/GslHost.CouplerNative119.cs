using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Shared synchronous owner for original compiled source API calls,
    /// the direct request boundary and the explicitly supported old transport.
    /// Every invocation is one setter call; no frame-demand replay is retained.</summary>
    internal object InvokeOriginalCouplerApi119(string operation,uint? train,string? vehicle,int value)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No current original coupler world.");
        if(operation is "Train.SetCouplingMask" or "Train.SetDecouplingMask")
            return new{status=world.SetNativeTrainCouplerMask119(train??throw new InvalidDataException("No current Train receiver."),
                value,operation=="Train.SetDecouplingMask")?"Applied":"PermissionDenied"};
        if(operation=="Train.ShowInConsistMenu")
        {
            world.ShowNativeTrainInConsistMenu119(train??throw new InvalidDataException("No current Train receiver."),value!=0);
            return new{status="Applied"};
        }
        if(operation is "Vehicle.SetCouplingMask" or "Vehicle.SetDecouplingMask")
        {
            if(vehicle is null||!world.TryCurrentNativeCouplerVehicle119(vehicle,out var car,out _))
                throw new InvalidDataException("No current original Vehicle receiver.");
            return new{status=world.SetNativeVehicleCouplerMask119(car,value,operation=="Vehicle.SetDecouplingMask")?"Applied":"PermissionDenied"};
        }
        throw new InvalidDataException("Unknown original coupler API: "+operation);
    }
    private object ApplyNativeCouplerService119(JsonElement request)
    {
        string operation=request.GetProperty("operation").GetString()??"";
        return InvokeOriginalCouplerApi119(operation,
            request.TryGetProperty("train",out var train)?train.GetUInt32():null,
            request.TryGetProperty("vehicle",out var vehicle)?vehicle.GetString():null,
            request.GetProperty("value").GetInt32());
    }
    internal static VehicleCommand ReadOriginalVehicleCommand119(JsonElement command)
    {
        string method=command.GetProperty("method").GetString()??"";
        bool integer=method is "SetCouplingMask" or "SetDecouplingMask" or
            "Train.SetCouplingMask" or "Train.SetDecouplingMask" or "Train.ShowInConsistMenu";
        return new(command.GetProperty("key").GetString()??"",method,
            !integer&&command.TryGetProperty("value",out var scalar)?scalar.GetSingle():0,
            command.TryGetProperty("front",out var front)&&front.GetBoolean(),
            integer?command.GetProperty("value").GetInt32():null);
    }
    private CompiledSessionEffectResult83 ApplyOriginalSetCouplerMasksRule119(CompiledSessionEffectRequest83 request)
    {
        // Source VehicleListHandler.SetCouplerMasks iterates listItems in source
        // order; each VehicleListItem calls both Vehicle setters synchronously.
        var world=NativeServiceWorld??throw new InvalidOperationException("No current original coupler rule world.");
        var list=CompiledSessionProperties83.Find(request.Properties,"genericlisthandler.listitems");
        if(list is{}items)
        foreach(var row in items.EnumerateObject())
        {
            string name=CompiledSessionProperties83.Text(row.Value,"vehiclelistitem.vehiclename");
            var matches=world.NativeWorld!.MovementWorldOrder.Where(c=>
                DirectSessionObjectName83(c.SourceKey,c.Name)==name).ToArray();
            if(matches.Length!=1)
            {
                Log(_logPath,"# VehicleListItem.SetMyCouplerMask> ERROR: Uanble to find vehicle: '"+name+"'");
                continue; // original returns false; list ignores that result
            }
            bool Flag(string field)=>CompiledSessionProperties83.Find(row.Value,field)is{}handler&&
                CompiledSessionProperties83.Flag(handler,"genericboolhandler.boolvalue");
            int coupling=(Flag("vehiclelistitem.couplingfront")?0:1)|(Flag("vehiclelistitem.couplingback")?0:2);
            int decoupling=(Flag("vehiclelistitem.decouplingfront")?0:1)|(Flag("vehiclelistitem.decouplingback")?0:2);
            InvokeOriginalCouplerApi119("Vehicle.SetCouplingMask",null,matches[0].SourceKey,coupling);
            InvokeOriginalCouplerApi119("Vehicle.SetDecouplingMask",null,matches[0].SourceKey,decoupling);
        }
        compiledSessionsBaseCalls83++;return new(true);
    }
}
