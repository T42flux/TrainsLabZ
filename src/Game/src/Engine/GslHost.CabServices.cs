using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public JsonElement UpdateOriginalCab(string vehicle,bool update=true)
    {
        string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="cab-controls",vehicle,
            action=update?"update":"bind"}),"original compiled cabin update",15);
        using var document=JsonDocument.Parse(reply);
        if(!document.RootElement.GetProperty("ok").GetBoolean())
            throw new InvalidDataException(document.RootElement.GetProperty("error").GetString());
        return document.RootElement.Clone();
    }
    public void OriginalCabUserControl(string vehicle,string control,float value)
    {
        string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="cab-controls",action="user-control",vehicle,control,
            valueWord=BitConverter.SingleToUInt32Bits(value)}),
            "original compiled cabin user input",15);
        using var document=JsonDocument.Parse(reply);
        if(!document.RootElement.GetProperty("ok").GetBoolean())
            throw new InvalidDataException(document.RootElement.GetProperty("error").GetString());
    }
    private TrainVehicle NativeCabVehicle(JsonElement arguments)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No native cab world.");
        string key=arguments.GetProperty("vehicle").GetString()??"";
        var cars=world.Trains.SelectMany(t=>t.Vehicles).Concat(world.ActiveCloneManagers.SelectMany(c=>c.Members))
            .Distinct().Where(car=>car.SourceKey==key).ToArray();
        if(cars.Length!=1)throw new InvalidDataException("Cab receiver is not a canonical current vehicle.");
        return cars[0];
    }
    private object ApplyNativeCabEngine(JsonElement arguments)
    {
        var car=NativeCabVehicle(arguments);var world=NativeServiceWorld!;
        string operation=arguments.GetProperty("operation").GetString()??"";
        string key=arguments.TryGetProperty("key",out var name)?name.GetString()??"":"";
        if(operation=="SetEngineSetting")
        {
            float value=BitConverter.UInt32BitsToSingle(arguments.GetProperty("valueWord").GetUInt32());
            return new{status=world.SetNativeEngineSetting(car,key,value).ToString()};
        }
        var result=operation switch
        {
            "GetEngineType"=>world.GetNativeEngineType(car),
            "GetEngineParam"=>world.GetNativeEngineParam(car,key),
            "GetEngineSetting"=>world.GetNativeEngineSetting(car,key),
            _=>throw new InvalidDataException("Unknown original cab engine operation."),
        };
        return new{status=result.Status.ToString(),word=BitConverter.SingleToUInt32Bits(result.Value)};
    }
    private object ApplyNativeCabControl(JsonElement arguments)
    {
        var car=NativeCabVehicle(arguments);var owner=NativeServiceWorld!.CabControlsFor(car);
        string operation=arguments.GetProperty("operation").GetString()??"";
        if(operation=="Describe")
        {
            if(owner is null)return new{present=false};
            // TrainInteriorSpec virtual18/5e43cc supplies this exact default.
            string className=string.IsNullOrEmpty(owner.Source.ClassName)?"DefaultLocomotiveCabin":owner.Source.ClassName;
            return new{present=true,vehicle=car.SourceKey,interior=owner.Source.Kuid,sourceSha256=owner.SourceSha256,
                className,slots=owner.Slots.Select(c=>c?.Name).ToArray(),
                controls=owner.Controls.Values.Select(c=>new{name=c.Name,kind=c.Kind}).ToArray()};
        }
        if(owner is null)throw new InvalidDataException("Vehicle has no original cabin controls.");
        if(operation=="Update")
        {
            int start=arguments.TryGetProperty("start",out var cursor)?cursor.GetInt32():0;
            if(start<0||start>owner.Slots.Count)throw new InvalidDataException("Invalid original control update cursor.");
            for(int index=start;index<owner.Slots.Count;index++)
                if(owner.Slots[index] is {} c&&c.Update())
                    // Suspend at the actual source notification. Python runs
                    // original UserSetControl before the next source slot.
                    return new{status="Applied",next=index+1,control=c.Name,valueWord=BitConverter.SingleToUInt32Bits(c.Target)};
            return new{status="Applied",next=owner.Slots.Count};
        }
        string controlName=arguments.GetProperty("control").GetString()??"";
        if(!owner.Controls.TryGetValue(controlName,out var control))
            throw new InvalidDataException("No original named cabin control: "+controlName);
        float Input()=>BitConverter.UInt32BitsToSingle(arguments.GetProperty("valueWord").GetUInt32());
        object Word(float value)=>new{status="Observed",word=BitConverter.SingleToUInt32Bits(value)};
        switch(operation)
        {
            case "GetValue":return Word(control.Value);
            case "GetMinimum":return Word(control.Minimum);
            case "GetMaximum":return Word(control.Maximum);
            case "IsVisible":return new{status="Observed",value=control.Visible};
            case "IsLocked":return new{status="Observed",value=control.Locked};
            case "SetValue":return new{status="Applied",changed=control.SetValue(Input())};
            case "SetNamedValue":
                return new{status="Applied",accepted=control.SetNamedValue(arguments.GetProperty("name").GetString()??"",Input())};
            case "SetVisible":control.Visible=arguments.GetProperty("value").GetBoolean();break;
            case "SetLocked":control.Locked=arguments.GetProperty("value").GetBoolean();break;
            case "SetText":control.Text=arguments.GetProperty("value").GetString()??"";break;
            case "SetUserLimits":break; // Actual1f3a2c is a no-op.
            default:throw new InvalidDataException("Unknown original cabin-control operation.");
        }
        return new{status="Applied"};
    }
}
