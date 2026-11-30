using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private NativeSessionTriggers? nativeTriggerEvents98;
    public NativeSessionTriggers? NativeTriggerEvents
    {
        get => nativeTriggerEvents98;
        set
        {
            if(ReferenceEquals(nativeTriggerEvents98,value))return;
            nativeTriggerEvents98=value;
            // Checkpoint domain adoption can precede the actual new native
            // trigger scanner. Register its contacts at scanner ownership too.
            PublishNavigationContacts98();
        }
    }
    public Func<uint,string?>? NativeTriggerIdentityKey {get;set;}
    private object[] NativeTriggerPayload()
    {
        if(NativeTriggerEvents is not {} owner)return [];
        string Key(uint identity)=>NativeTriggerIdentityKey?.Invoke(identity) is {Length:>0} key?key:
            throw new InvalidDataException("No canonical script identity owns native trigger actor "+identity);
        return owner.Pending.Select(e=>(object)new{seq=e.Sequence,sourceKey=Key(e.Source),
            destinationKey=Key(e.Destination),major="Object",minor=e.Minor}).ToArray();
    }
    private void AppendNativeTriggerEvents(StringBuilder output)
    {
        if(NativeTriggerEvents is null)return;
        output.Append(",\"trigger_events\":").Append(JsonSerializer.Serialize(NativeTriggerPayload()));
    }
    private void ParseNativeTriggerAcknowledgement(JsonElement reply)
    {
        if(NativeTriggerEvents is not {} owner)return;
        if(!reply.TryGetProperty("trigger_ack",out var value))
        {if(owner.Pending.Count>0)throw new InvalidDataException("Source trigger frame has no positive acknowledgement.");return;}
        owner.Acknowledge(value.GetUInt64());
    }
    /// <summary>Flush already produced native events without an extra script
    /// tick. The local checkpoint retains their real pending router messages.</summary>
    private bool SynchronizeNativeTriggerEvents(out string? error,double timeout=30)
    {
        error=null;
        if(NativeTriggerEvents is null||NativeTriggerEvents.Pending.Count==0)return true;
        try
        {
            string payload=JsonSerializer.Serialize(NativeTriggerPayload());
            string reply=RequestSync($"{{\"id\":{NextId()},\"cmd\":\"native-trigger-events\",\"events\":{payload}}}","source trigger save delivery",timeout);
            using var doc=JsonDocument.Parse(reply);
            if(!doc.RootElement.GetProperty("ok").GetBoolean())
                throw new InvalidDataException(doc.RootElement.GetProperty("error").GetString());
            ParseNativeTriggerAcknowledgement(doc.RootElement);
            return true;
        }
        catch(Exception failure)when(failure is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=failure.Message;return false;}
    }
}
