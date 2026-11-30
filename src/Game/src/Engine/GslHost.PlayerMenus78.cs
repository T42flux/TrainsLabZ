using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record DriverPlayerItem78(string Id,string Label,bool Selected);
public sealed partial class GslHost
{
    private NativeDriverAssignmentOwner? _restoringPlayerDriverOwner78;
    public bool PlayerMenuItems78(DriverAssignment driver,out DriverPlayerItem78[] items,out string? error)
    {
        items=[];error=null;
        try
        {
            string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="driver-player78",action="menu",driver=driver.IdentityKey}),"source driver player menu",10);
            using var doc=JsonDocument.Parse(reply);var row=doc.RootElement;
            if(!row.GetProperty("ok").GetBoolean()){error=row.GetProperty("error").GetString();return false;}
            items=row.GetProperty("items").EnumerateArray().Select(x=>new DriverPlayerItem78(
                x.GetProperty("id").GetString()!,x.GetProperty("label").GetString()!,x.GetProperty("selected").GetBoolean())).ToArray();
            return true;
        }
        catch(Exception failure)when(failure is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=failure.Message;return false;}
    }
    public bool SetDriverPlayer78(DriverAssignment driver,string id,out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-player78",action="set",driver=driver.IdentityKey,player=id},out error);
    private object ApplyNativeDriverPlayer78(JsonElement arguments)
    {
        var owner=_nativeDriverOwner;
        if(_restoringPlayerDriverOwner78 is{}candidate)
        {
            if(arguments.GetProperty("action").GetString()!="validate")
                throw new InvalidDataException("A precommit player candidate permits validation only.");
            owner=candidate;
        }
        return new NativeDriverPlayerOwner78(owner??throw new InvalidOperationException("No authoritative simulation driver owner is bound.")).Apply(arguments);
    }
}
