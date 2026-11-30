using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record DriverMenuItem78(string Label,string Kind,int[] Path,DriverMenuItem78[] Items);
public sealed record DriverMenuState78(bool RunningCommand,bool RunningQueue,int QueueCount,bool Repeat,string? Vehicle);
public sealed partial class GslHost
{
    public bool OpenDriverMenu78(DriverAssignment driver,out long generation,out DriverMenuItem78[] items,out DriverMenuState78? state,out string? error,int? index=null)
    {
        generation=0;items=[];state=null;error=null;
        try
        {
            string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="driver-command-menu78",action="open",driver=driver.IdentityKey,index}),"driver command menu",10);
            using var doc=JsonDocument.Parse(reply);var row=doc.RootElement;
            if(!row.GetProperty("ok").GetBoolean()){error=row.GetProperty("error").GetString();return false;}
            generation=row.GetProperty("generation").GetInt64();items=ReadDriverMenu78(row.GetProperty("items"));
            var s=row.GetProperty("state");state=new(s.GetProperty("runningCommand").GetBoolean(),s.GetProperty("runningQueue").GetBoolean(),
                s.GetProperty("queueCount").GetInt32(),s.GetProperty("repeat").GetBoolean(),s.GetProperty("vehicle").GetString());return true;
        }
        catch(Exception ex)when(ex is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=ex.Message;return false;}
    }
    private static DriverMenuItem78[] ReadDriverMenu78(JsonElement rows)=>rows.EnumerateArray().Select(row=>new DriverMenuItem78(
        row.GetProperty("label").GetString()!,row.GetProperty("kind").GetString()!,
        row.GetProperty("path").EnumerateArray().Select(x=>x.GetInt32()).ToArray(),
        row.TryGetProperty("items",out var children)?ReadDriverMenu78(children):[])).ToArray();
    public bool SelectDriverMenu78(DriverAssignment driver,long generation,int[] path,out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-command-menu78",action="select",driver=driver.IdentityKey,generation,path},out error);
    public bool CloseDriverMenu78(out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-command-menu78",action="close"},out error);
    public bool DriverBaseAction78(DriverAssignment driver,string operation,out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-command-menu78",action="base",driver=driver.IdentityKey,operation},out error);
    public bool StartDriverCommandDrag78(DriverAssignment driver,int index,out long generation,out string? error)
    {
        generation=0;error=null;
        try
        {
            string reply=RequestSync(JsonSerializer.Serialize(new{id=NextId(),cmd="driver-command-menu78",action="drag-start",driver=driver.IdentityKey,index}),"driver command drag",10);
            using var doc=JsonDocument.Parse(reply);var row=doc.RootElement;
            if(!row.GetProperty("ok").GetBoolean()){error=row.GetProperty("error").GetString();return false;}
            generation=row.GetProperty("generation").GetInt64();return true;
        }
        catch(Exception ex)when(ex is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=ex.Message;return false;}
    }
    public bool DropDriverCommandDrag78(DriverAssignment driver,long generation,int? index,out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-command-menu78",action="drag-drop",driver=driver.IdentityKey,generation,index},out error);
    public bool CancelDriverCommandDrag78(DriverAssignment driver,long generation,out string? error)
        =>RequestDriverMutation(new{id=NextId(),cmd="driver-command-menu78",action="drag-cancel",driver=driver.IdentityKey,generation},out error);
}
