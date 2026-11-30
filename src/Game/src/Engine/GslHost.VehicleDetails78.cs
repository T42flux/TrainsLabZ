using System.Text.Json;

namespace TrainzLab.Engine;

public sealed record SourceVehicleDetails78(string Vehicle,string Html,int[] Rect,
    IReadOnlyDictionary<string,string> Images,bool Changed=false);

public sealed partial class GslHost
{
    public string LastDetailsReplyDiagnostic78 {get;private set;}="";
    private object ObserveVehicleDetails78(JsonElement arguments)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No current vehicle world is bound.");
        string key=arguments.GetProperty("vehicle").GetString()??"";
        if(!world.TryCurrentQuickDriveVehicle(key,out var car,out _))
            throw new InvalidDataException("Details receiver is not a current physical vehicle.");
        if(arguments.GetProperty("operation").GetString()!="GetMass")
            throw new InvalidDataException("Unknown original physical vehicle details operation.");
        // Original51e18c reads native Vehicle+418 double and converts to f32.
        return new{status="Observed",word=BitConverter.SingleToUInt32Bits((float)car.Dynamics.NativeMassKg)};
    }

    public bool VehicleDetails78(string vehicle,string operation,out SourceVehicleDetails78? result,
        out string? error,string? url=null)
    {
        result=null;error=null;
        try
        {
            // A Details action and its immediate physical publication must
            // follow the completed prior frame, including paused callbacks.
            // Draining it does not submit another frame or advance a clock.
            double deadline=Now()+15;
            while(_frameInFlight&&_available&&Now()<deadline)
            {Poll();if(_frameInFlight)_nativeDriverTraffic.WaitOne(TimeSpan.FromMilliseconds(2));}
            if(!_available)throw new InvalidOperationException("The script runtime is unavailable.");
            if(_frameInFlight)throw new TimeoutException("The previous script frame did not complete before Details.");
            Poll();
            int request=NextId();RememberCurrentNativeControlIdentities(request);
            string reply=RequestSync(JsonSerializer.Serialize(new{id=request,cmd="driver-command-menu78",
                action="details",vehicle,detailsAction=operation,url}),"original vehicle details",15);
            using var document=JsonDocument.Parse(reply);var row=document.RootElement;
            if(!row.GetProperty("ok").GetBoolean())
            {error=row.GetProperty("error").GetString();return false;}
            // The sidecar replies in transport order. Retire asynchronous
            // frames queued before this synchronous action before applying
            // its newer control result, so an older reply cannot overwrite it.
            Poll();
            // Same event parser and canonical control-identity guards as frame
            // replies. Details does not tick the scheduler to deliver effects.
            ParseFrame(reply);
            LastDetailsReplyDiagnostic78=JsonSerializer.Serialize(new{request,operation,url,
                controls=row.TryGetProperty("controls",out var detailControls)?detailControls.GetRawText():"absent",
                parsed=LastControlParseDiagnostic78,skipped=LastSkippedControlDiagnostic78});
            result=new(row.GetProperty("vehicle").GetString()!,row.GetProperty("html").GetString()!,
                row.GetProperty("rect").EnumerateArray().Select(x=>x.GetInt32()).ToArray(),
                row.TryGetProperty("images",out var images)?images.EnumerateObject().ToDictionary(p=>p.Name,p=>p.Value.GetString()!):new Dictionary<string,string>(),
                row.TryGetProperty("changed",out var changed)&&changed.GetBoolean());
            return true;
        }
        catch(Exception failure)when(failure is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=failure.Message;return false;}
    }
}
