using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public NativeScriptRouter? NativePostedRouter {get;set;}
    public Func<uint,string?>? NativePostedIdentityKey {get;set;}
    private object[] NativePostedPayload()
    {
        if(NativePostedRouter is not {} owner)return [];
        string Key(uint identity)=>(nativeTrackGraph?.ActorKey(identity)??NativeDriverActorKey(identity)??
            (IsInProcess83?DirectSessionActorKey83(identity)??InProcessServiceActorKey83(identity):null)??
            NativePostedIdentityKey?.Invoke(identity)) is{Length:>0} key?key:
            throw new InvalidDataException("No canonical script receiver owns native posted actor "+identity);
        return owner.Pending.Select(e=>(object)new{seq=e.Sequence,sourceKey=Key(e.Message.Source),
            destinationKey=e.Message.Destination==0?null:Key(e.Message.Destination),
            major=e.Message.Major,minor=e.Message.Minor}).ToArray();
    }
    private void AppendNativePostedEvents(StringBuilder output)
    {
        if(NativePostedRouter is null)return;
        output.Append(",\"posted_events\":").Append(JsonSerializer.Serialize(NativePostedPayload()));
    }
    private void ParseNativePostedAcknowledgement(JsonElement reply)
    {
        if(NativePostedRouter is not {} owner)return;
        if(!reply.TryGetProperty("posted_ack",out var value))
        {if(owner.Pending.Count>0)throw new InvalidDataException("Source posted-packet delivery has no positive acknowledgement.");return;}
        owner.Acknowledge(value.GetUInt64());
    }
    private bool SynchronizeNativePostedEvents(out string? error,double timeout=30)
    {
        error=null;
        if(NativePostedRouter is null||NativePostedRouter.Pending.Count==0)return true;
        if(!SynchronizeNativeTrackGraph(out error))return false;
        try
        {
            string payload=JsonSerializer.Serialize(NativePostedPayload());
            string reply=RequestSync($"{{\"id\":{NextId()},\"cmd\":\"native-posted-events\",\"events\":{payload}}}","native posted save delivery",timeout);
            using var doc=JsonDocument.Parse(reply);
            if(!doc.RootElement.GetProperty("ok").GetBoolean())
                throw new InvalidDataException(doc.RootElement.GetProperty("error").GetString());
            ParseNativePostedAcknowledgement(doc.RootElement);return true;
        }
        catch(Exception failure)when(failure is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=failure.Message;return false;}
    }
}
