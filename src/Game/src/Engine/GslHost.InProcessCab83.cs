using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // fix4: the cab vehicle whose power levers the window's DCC display owns, set before each cab update.
    internal TrainVehicle? DccCabVehicle92Fix4 {get;set;}
    // Original DefaultLocomotiveCabin control bindings, in source Update order.
    private static readonly (string Control,string Setting)[] inProcessCabSettings83=[
        ("throttle_lever","throttle"),("reverser_lever","reverser"),
        ("trainbrake_lever","train-auto-brake"),("trainbrakelap_lever","train-lap-brake"),
        ("independantbrake_lever","loco-auto-brake"),("dynamicbrake_lever","dynamic-brake"),
        ("pantograph_lever","pantograph"),("light_switch","headlight")];
    private static readonly (string Control,string Parameter)[] inProcessCabPressure83=[
        ("bplocomain_needle","main-reservoir-pressure"),
        ("bptrainbrakecylinder_needle","brake-cylinder-pressure"),
        ("bptrainbrakecylinder_needle2","brake-cylinder-pressure"),
        ("no3pipe_needle","brake-cylinder-pressure"),
        ("bptrainbrakecylinder2_needle","no3-pipe-pressure"),
        ("bptrainbrakepipe_needle","brake-pipe-pressure"),
        ("bptrainbrakepipe_needle2","brake-pipe-pressure"),
        ("bploco_equaliser","equaliser-pressure"),("flow_needle","flow")];

    private object HandleInProcessCab83(JsonElement request)
    {
        var car=NativeCabVehicle(request);var world=NativeServiceWorld!;
        var cabin=world.CabControlsFor(car);
        if(cabin is null)return new{present=false};
        if (cabin.GarrattFireman98 is not null)
        {
            string operation=request.GetProperty("action").GetString()??"";
            if (operation is "bind" or "update") world.ObserveGarrattCab98(cabin);
            else if (operation == "user-key" && world.TryGarrattCabKey98(car, request.GetProperty("key").GetString()!, out bool changed))
                return new{present=true,changed};
            else throw new InvalidDataException("Unknown authored Garratt cab action.");
            return new{present=true,className=cabin.Source.ClassName,interior=cabin.Source.Kuid,controls=cabin.Controls.Count};
        }
        string className=string.IsNullOrEmpty(cabin.Source.ClassName)?"DefaultLocomotiveCabin":cabin.Source.ClassName;
        if(className is not("DefaultLocomotiveCabin" or "GenCabin" or "DD40Cabin" or "DefaultSteamCabin" or "Bigsteam_Interior" or "cl47cab"))
            throw new InvalidOperationException("The direct cabin class owner is not bound: "+className+" ("+cabin.Source.Kuid+").");
        EnsureInProcessCabScript83(car,cabin,className);
        string action=request.GetProperty("action").GetString()??"";
        if(action=="user-control")
        {
            string name=request.GetProperty("control").GetString()??"";
            if(!cabin.Controls.TryGetValue(name,out var control))throw new InvalidDataException("No original cabin control: "+name);
            SetInProcessCabUser83(car,cabin,control,BitConverter.UInt32BitsToSingle(request.GetProperty("valueWord").GetUInt32()));
            NotifyDirectAchievementActivity83(cab:true);
        }
        else if(action=="update")
        {
            // Native Cabin.Update first releases each pull control and synchronously
            // notifies its actual class, before advancing to the next source slot.
            foreach(var control in cabin.Slots)
                if(control is not null&&control.Update())SetInProcessCabUser83(car,cabin,control,control.Target);
            ReadDesktopCabParkingBrake16(car,cabin);
            if(className is "DefaultSteamCabin" or "Bigsteam_Interior")
            {
                UpdateInProcessSteamCab83(car,cabin);
                return new{present=true,className,interior=cabin.Source.Kuid,controls=cabin.Controls.Count};
            }
            // fix4: never rewrite a lever the pointer holds. In DCC (world driver mode 0) the player's DCC demand, not
            // the lever, drives the engine throttle/reverser of the train being driven, so that cab's levers show the
            // DCC setting instead (TrainzLabWindow.CabDcc92Fix4.cs); copying the engine value here pulled them back.
            bool dccLevers=world.NativeDriverMode==0&&ReferenceEquals(car,DccCabVehicle92Fix4);
            void Set(string name,float value)
            {
                if(dccLevers&&name is "throttle_lever" or "reverser_lever")return;
                if(cabin.Controls.TryGetValue(name,out var c)&&!c.Pressed)c.SetValue(value);
            }
            float Param(string name)
            {
                var result=world.GetNativeEngineParam(car,name);
                if(!result.HasValue)throw new InvalidOperationException("Original cabin parameter "+name+": "+result.Status);
                return result.Value;
            }
            float Setting(string name)
            {
                var result=world.GetNativeEngineSetting(car,name);
                if(!result.HasValue)throw new InvalidOperationException("Original cabin setting "+name+": "+result.Status);
                return result.Value;
            }
            // Vehicle.GetVelocity reads the vehicle's own source geometry speed;
            // a split car does not inherit the old application's consist speed.
            if(cabin.Controls.ContainsKey("speedo_needle")||cabin.Controls.ContainsKey("speedo_needle2"))
            {
                float speed=MathF.Abs(car.SourceGeometry?.Speed??throw new InvalidOperationException("Cab vehicle has no native velocity owner."));
                Set("speedo_needle",speed);Set("speedo_needle2",speed);
            }
            foreach(var binding in inProcessCabPressure83)
                if(cabin.Controls.ContainsKey(binding.Control))
                {
                    // Exact source GetPressureParam arithmetic, including its
                    // atmospheric reference and float constants (not UI units).
                    float value=Param(binding.Parameter)-BitConverter.UInt32BitsToSingle(1203739359);
                    Set(binding.Control,value*BitConverter.UInt32BitsToSingle(981955452));
                }
            foreach(string name in new[]{"ampmeter_needle","ampmeter2_needle"})
                if(cabin.Controls.ContainsKey(name))Set(name,Param("current-drawn"));
            foreach(var binding in inProcessCabSettings83)
                if(cabin.Controls.ContainsKey(binding.Control))Set(binding.Control,Setting(binding.Setting));
            if(cabin.Controls.ContainsKey("wheelslip_light"))Set("wheelslip_light",Param("wheelslip"));
            if(cabin.Controls.TryGetValue("horn",out var horn))
            {if(horn.Value>.5f)SetInProcessCabUser83(car,cabin,horn,horn.Value);else horn.SetValue(Param("horn"));}
            if(cabin.Controls.TryGetValue("throttle_brake_lever",out var combined)&&!combined.Pressed&&!dccLevers)
            {
                float middle=(combined.Maximum-combined.Minimum+1f)/2f;
                float brakes=Setting("train-auto-brake");float value;
                if(brakes>0)value=brakes<2?middle+(brakes-1)*.1f*middle:
                    brakes<3?1.1f*middle+(brakes-2)*.9f*middle:combined.Maximum;
                else value=middle-Setting("throttle");
                combined.SetValue(value);
            }
        }
        else if(action!="bind")throw new InvalidDataException("Unknown original cabin action: "+action);
        return new{present=true,className,interior=cabin.Source.Kuid,controls=cabin.Controls.Count};
    }

    private void SetInProcessCabUser83(TrainVehicle car,CabControlRuntime cabin,CabControlRuntime.Control control,float value)
    {
        if(!float.IsFinite(value))throw new InvalidDataException("Cab input is not finite.");
        if(ApplyDesktopCabParkingBrake16(car,cabin,control,value))return;
        if(SetInProcessCustomCabUser83(car,cabin,control,value))return;
        var world=NativeServiceWorld!;
        void Set(string setting,float input)
        {
            var result=world.SetNativeEngineSetting(car,setting,input);
            if(result!=NativeEngineQueryStatus.Success)throw new InvalidOperationException("Original cabin setter "+setting+": "+result);
        }
        foreach(var binding in inProcessCabSettings83)
            if(binding.Control==control.Name){Set(binding.Setting,value);return;}
        if(control.Name=="horn"){Set("horn",value);return;}
        if(control.Name!="throttle_brake_lever")return; // Original base Cabin.UserSetControl is a no-op.
        float middle=(control.Maximum-control.Minimum+1f)/2f;
        if(value>middle)
        {
            Set("throttle",0);
            Set("train-auto-brake",value<1.1f*middle?1f+(value-middle)/(.1f*middle):
                value<control.Maximum?2f+(value-1.1f*middle)/(.9f*middle):4f);
        }
        else{Set("train-auto-brake",0);Set("throttle",middle-value);}
    }
}
