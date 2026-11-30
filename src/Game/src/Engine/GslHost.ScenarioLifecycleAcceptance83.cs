using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Private original-source fixture endpoint, never a mission or award setter.</summary>
    internal JsonElement ScenarioLifecycleAcceptance83(string action,float? fade=null)
    {
        if(!Available)throw new InvalidOperationException("Lifecycle diagnostic has no live VM.");
        // Drain only work already submitted. RequestSync does not drain older
        // async frame replies from _inbox; no additional Frame or tick is sent.
        double deadline=Now()+10;
        while(_frameInFlight&&_available&&Now()<deadline)
        {Poll();if(_frameInFlight)_nativeDriverTraffic.WaitOne(TimeSpan.FromMilliseconds(2));}
        if(!_available)throw new InvalidOperationException("Previous source frame refused before lifecycle diagnostic.");
        if(_frameInFlight)throw new TimeoutException("Previous source frame did not complete before lifecycle diagnostic.");
        Poll();
        var request=new Dictionary<string,object?>{{"id",NextId()},{"cmd","scenario-lifecycle-acceptance83"},{"action",action}};
        if(fade.HasValue)request["fade"]=fade.Value;
        using var doc=JsonDocument.Parse(RequestSync(JsonSerializer.Serialize(request),"original EndScenario diagnostic",30));
        var root=doc.RootElement;
        if(!root.GetProperty("ok").GetBoolean())
            throw new InvalidDataException(root.TryGetProperty("error",out var error)?error.GetString():"Lifecycle diagnostic refused.");
        return root.Clone();
    }
}
