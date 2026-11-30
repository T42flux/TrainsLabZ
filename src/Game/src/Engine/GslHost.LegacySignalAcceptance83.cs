using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Scenario-only exact named source calls; no fabricated aspect,
    /// native owner, time step or policy override is accepted by this API.</summary>
    internal JsonElement LegacySignalAcceptance83(string action,string? key=null,bool? enabled=null)
    {
        if(!Available)throw new InvalidOperationException("Legacy lamp diagnostic has no live VM.");
        // RequestSync services callbacks but does not drain an older async
        // frame from _inbox. Complete only that submitted work before the
        // diagnostic reply is parsed, so a later Poll cannot restore old454.
        // Poll acknowledges the prior clock; no new frame/tick is submitted.
        double deadline=Now()+10;
        while(_frameInFlight&&_available&&Now()<deadline)
        {Poll();if(_frameInFlight)_nativeDriverTraffic.WaitOne(TimeSpan.FromMilliseconds(2));}
        if(!_available)throw new InvalidOperationException("The previous source frame refused before legacy lamp acceptance.");
        if(_frameInFlight)throw new TimeoutException("The previous source frame did not complete before legacy lamp acceptance.");
        Poll();
        var request=new Dictionary<string,object?>{{"id",NextId()},{"cmd","legacy-signal-acceptance83"},{"action",action}};
        if(key is not null)request["key"]=key;
        if(enabled is not null)request["enabled"]=enabled.Value;
        using var doc=JsonDocument.Parse(RequestSync(JsonSerializer.Serialize(request),"legacy lamp acceptance source call",30));
        var root=doc.RootElement;
        if(!root.GetProperty("ok").GetBoolean())
            throw new InvalidDataException(root.TryGetProperty("error",out var error)?error.GetString():"Legacy lamp diagnostic refused.");
        ParseSignalFrame(root.GetProperty("signals"));
        return root.Clone();
    }
}
