using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record InProcessCabScript83(string ClassName,string Interior,string SourceSha,
        uint CoalMaximum,uint FireMaximum,float FanSpeed=0,double FanDue=0,bool? FanTarget=null,
        bool FanEnabled=false,bool WiperEnabled=false);
    private Dictionary<string,InProcessCabScript83> inProcessCabScripts83=new(StringComparer.Ordinal);
    private Dictionary<string,NativeCabAnimationOwner83> inProcessCabAnimations83=new(StringComparer.Ordinal);
    public NativeCabAnimationOwner83? InProcessCabAnimation83(string vehicle)=>inProcessCabAnimations83.GetValueOrDefault(vehicle);

    private float CabParameterInProcess83(TrainVehicle car,string name,bool setting=false)
    {
        var result=setting?NativeServiceWorld!.GetNativeEngineSetting(car,name):NativeServiceWorld!.GetNativeEngineParam(car,name);
        if(!result.HasValue)throw new InvalidOperationException("Original cab "+(setting?"setting ":"parameter ")+name+": "+result.Status);
        return result.Value;
    }
    private void CabSettingInProcess83(TrainVehicle car,string name,float value)
    {
        var status=NativeServiceWorld!.SetNativeEngineSetting(car,name,value);
        if(status!=NativeEngineQueryStatus.Success)throw new InvalidOperationException("Original cab setter "+name+": "+status);
    }
    private void EnsureInProcessCabScript83(TrainVehicle car,CabControlRuntime cabin,string className)
    {
        if(inProcessCabScripts83.TryGetValue(car.SourceKey,out var existing))
        {
            if(existing.ClassName!=className||existing.Interior!=cabin.Source.Kuid||existing.SourceSha!=cabin.SourceSha256)
                throw new InvalidDataException("Cab script receiver changed its actual interior/content identity.");
            return;
        }
        uint coal=0,fire=0;
        if(className is "DefaultSteamCabin" or "Bigsteam_Interior")
        {
            // DefaultSteamCabin.Attach captures these actual engine readings once.
            coal=BitConverter.SingleToUInt32Bits(CabParameterInProcess83(car,"max-coal-mass"));
            fire=BitConverter.SingleToUInt32Bits(CabParameterInProcess83(car,"max-fire-temperature"));
        }
        var animation=className is "DD40Cabin" or "cl47cab"?NativeCabAnimationOwner83.Load(
            Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..")),car.SourceKey,cabin.Source.Kuid):null;
        inProcessCabScripts83.Add(car.SourceKey,new(className,cabin.Source.Kuid,cabin.SourceSha256,coal,fire));
        if(animation is not null)inProcessCabAnimations83.Add(car.SourceKey,animation);
        if(className is "GenCabin" or "DD40Cabin")
        {
            // Actual fresh GenCabinData's eight integer members are all zero;
            // DD40 inherits those stores. The native control model is persistent.
            for(int i=0;i<8;i++)
                if(cabin.Controls.TryGetValue("switchlight"+i,out var light))light.SetValue(0);
        }
    }
    private static readonly (string Control,string Setting)[] inProcessSteamSettings83=[
        ("reverser","reverser"),("regulator","regulator"),
        ("trainbrake_lever","train-auto-brake"),("trainbrakelap_lever","train-lap-brake"),
        ("independantbrake_lever","loco-auto-brake"),("sanding_lever","sanding"),
        ("light_switch","headlight"),("water_injector_0","injector"),
        ("water_injector_1","injector2"),("blower","steam-blower")];
    private void UpdateInProcessSteamCab83(TrainVehicle car,CabControlRuntime cabin)
    {
        bool dccLevers=NativeServiceWorld!.NativeDriverMode==0&&ReferenceEquals(car,DccCabVehicle92Fix4);
        void Set(string name,float value)
        {
            if(dccLevers&&name is "regulator" or "reverser")return; // fix4: the DCC display owns them in DCC mode
            if(cabin.Controls.TryGetValue(name,out var control)&&!control.Pressed)control.SetValue(value);
        }
        float Param(string name)=>CabParameterInProcess83(car,name);
        float Pressure(string name)=>(Param(name)-BitConverter.UInt32BitsToSingle(1203739359))*BitConverter.UInt32BitsToSingle(981955452);
        if(cabin.Controls.ContainsKey("speedo_needle"))Set("speedo_needle",MathF.Abs(car.SourceGeometry?.Speed??
            throw new InvalidOperationException("Steam cab has no actual vehicle velocity owner.")));
        foreach(var binding in inProcessCabPressure83)
            if(cabin.Controls.ContainsKey(binding.Control))Set(binding.Control,Pressure(binding.Parameter));
        foreach(var binding in inProcessSteamSettings83)
            if(cabin.Controls.ContainsKey(binding.Control))Set(binding.Control,CabParameterInProcess83(car,binding.Setting,true));
        if(cabin.Controls.ContainsKey("horn"))Set("horn",Param("horn"));
        foreach(string name in new[]{"waterglass_left","waterglass_right"})
            if(cabin.Controls.ContainsKey(name))Set(name,Param("steam-boiler-liquid-percent"));
        if(cabin.Controls.TryGetValue("firebox",out var firebox))
        {
            var state=inProcessCabScripts83[car.SourceKey];
            firebox.SetNamedValue("amount-burning-coal",Param("coal-mass")/BitConverter.UInt32BitsToSingle(state.CoalMaximum));
            if(cabin.Controls.TryGetValue("fire_plates",out var plates))firebox.SetNamedValue("door-open",plates.Value);
            firebox.SetNamedValue("fire-life",Param("fire-temperature")/BitConverter.UInt32BitsToSingle(state.FireMaximum));
            firebox.SetNamedValue("steam-piston-cycle",Param("steam-piston-cycle"));
        }
        foreach(string name in new[]{"boiler_needle","boiler_needle1"})
            if(cabin.Controls.ContainsKey(name))Set(name,Pressure("steam-boiler-pressure"));
        if(cabin.Controls.ContainsKey("steam_chest_needle"))Set("steam_chest_needle",Pressure("steam-chest-pressure"));
    }
    private bool SetInProcessCustomCabUser83(TrainVehicle car,CabControlRuntime cabin,CabControlRuntime.Control control,float value)
    {
        var state=inProcessCabScripts83[car.SourceKey];
        if(state.ClassName=="cl47cab")
        {
            if(control.Name=="horn2"){CabSettingInProcess83(car,"horn",value);return true;}
            string? slot=control.Name switch{"wiperswitch"=>"wipersdriver","wiperswitch1"=>"wiperssecondman",_=>null};
            if(slot is null)return false;
            // Direct original cl47cab.UserSetControl: each side is independent,
            // exact .6/1/0notches choose1x/1.5x/stop+frame0respectively.
            if(value==.6f||value==1f)
            {CabMeshInProcess83(car,NativeCabAnimationOperation83.StartLoop,slot,1);CabMeshInProcess83(car,NativeCabAnimationOperation83.SetSpeed,slot,value==.6f?1:1.5f);}
            else if(value==0)
            {CabMeshInProcess83(car,NativeCabAnimationOperation83.Stop,slot,0);CabMeshInProcess83(car,NativeCabAnimationOperation83.SetFrame922,slot,0);}
            return true;
        }
        if(state.ClassName is "GenCabin" or "DD40Cabin")
        {
            string[] names=state.ClassName=="GenCabin"?
                ["switch0","switch1","switch2","switch3","switch4","switch5","switch6","switch7"]:
                ["fan_switch","wiper_switch","switch_3","switch_4","switch_5","switch_6","switch_7","switch_8"];
            int index=Array.IndexOf(names,control.Name);
            if(index<0)return false;
            bool on=value>.5f;
            if(cabin.Controls.TryGetValue("switchlight"+index,out var light))light.SetValue(on?1:0);
            if(state.ClassName=="DD40Cabin"&&index==0&&state.FanEnabled!=on)
            {
                inProcessCabScripts83[car.SourceKey]=state with{FanTarget=on,FanEnabled=on,FanDue=LastAuthoritativeSubmittedClock};
                TickInProcessCabFan89(car,LastAuthoritativeSubmittedClock);
            }
            if(state.ClassName=="DD40Cabin"&&index==1&&state.WiperEnabled!=on)
            {
                inProcessCabScripts83[car.SourceKey]=state with{WiperEnabled=on};
                if(on){CabMeshInProcess83(car,NativeCabAnimationOperation83.SetSpeed,"wipers",1);CabMeshInProcess83(car,NativeCabAnimationOperation83.StartLoop,"wipers",1);}
            }
            return true;
        }
        if(state.ClassName is not("DefaultSteamCabin" or "Bigsteam_Interior"))return false;
        foreach(var binding in inProcessSteamSettings83)
            if(binding.Control==control.Name){CabSettingInProcess83(car,binding.Setting,value);return true;}
        if(control.Name=="horn"){CabSettingInProcess83(car,"horn",value);return true;}
        // Source ControlSettingsManager saves named decorative/window/seat controls;
        // their actual model value already belongs to CabControlRuntime's save.
        control.SetValue(value);return true;
    }
    private void CabMeshInProcess83(TrainVehicle car,NativeCabAnimationOperation83 operation,string name,float value)
    {
        if(!inProcessCabAnimations83.TryGetValue(car.SourceKey,out var owner)||!owner.Apply(operation,name,value))
            throw new InvalidOperationException("The real interior mesh owner did not commit "+car.SourceKey+"/"+name+"/"+operation+".");
    }
    internal void TickInProcessCabScripts83(double clock)
    {
        if(!double.IsFinite(clock)||clock<0)throw new InvalidDataException("Invalid interior script clock.");
        foreach(var pair in inProcessCabScripts83.Where(p=>p.Value.ClassName=="DD40Cabin"&&p.Value.FanTarget is not null).ToArray())
        {
            var world=NativeServiceWorld!;
            if(!world.TryCurrentQuickDriveVehicle(pair.Key,out var car,out _))continue; // Retired model is no longer scheduled.
            TickInProcessCabFan89(car,clock);
        }
        foreach(var pair in inProcessCabAnimations83.ToArray())
        {
            if(!NativeServiceWorld!.TryCurrentQuickDriveVehicle(pair.Key,out _,out _))continue;
            pair.Value.Advance(clock,e=>
            {if(e.Type==4&&e.Name is{} name)InProcessCabAnimationEvent83(pair.Key,"Animation-Event",name);});
        }
    }
    internal void InProcessCabAnimationEvent83(string vehicle,string major,string minor)
    {
        if(major!="Animation-Event"||minor!="wiperstop"||!inProcessCabScripts83.TryGetValue(vehicle,out var state)||state.ClassName!="DD40Cabin")return;
        var world=NativeServiceWorld!;
        if(!world.TryCurrentQuickDriveVehicle(vehicle,out var car,out _))return;
        if(!state.WiperEnabled)
            CabMeshInProcess83(car,NativeCabAnimationOperation83.Stop,"wipers",0);
    }
}
