using System.Text;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    internal sealed record SignalQueryRestoreContext83(SessionSnapshotDoc Doc,SceneAssets Assets);
    internal SignalQueryRestoreContext83? ActiveSignalQueryRestoreContext83 {get;private set;}

    private sealed record SignalQuerySubmission83(NativeSignalQueryPublications83 Owner,ulong Through);
    private readonly Dictionary<int,SignalQuerySubmission83> signalQuerySubmissions83=new();

    private void RecordSignalQuerySubmission83(int request,NativeSignalQueryPublications83 owner,ulong through)
    {
        if(request<=0||!signalQuerySubmissions83.TryAdd(request,new(owner,through)))
            throw new InvalidDataException("Source query publication request identity is invalid or repeated.");
    }
    private void AppendSignalQueryPublications83(StringBuilder output,int request)
    {
        if(NativeServiceWorld?.SignalQueryPublications83 is not{}owner)return;
        var envelope=owner.CaptureEnvelope();
        string payload=JsonSerializer.Serialize(envelope,NativeSignalJson);
        RecordSignalQuerySubmission83(request,owner,envelope.Sequence);
        output.Append(",\"signal_query_publications83\":").Append(payload);
    }
    private string WithSignalQueryPublications83(string request)
    {
        if(NativeServiceWorld?.SignalQueryPublications83 is not{}owner)return request;
        if(request.Length==0||request[^1]!='}')throw new InvalidDataException("Source query publication request is not an object.");
        using var document=JsonDocument.Parse(request);
        int id=document.RootElement.GetProperty("id").GetInt32();
        // A query can lazily create a source line after the last ordinary
        // frame. Deliver its actual graph owners before notification targets.
        nativeTrackGraph=NativeServiceWorld.SourceTrackGraph;
        var envelope=owner.CaptureEnvelope();
        string enriched=request[..^1]+",\"native_track_graph\":"+JsonSerializer.Serialize(NativeTrackGraphPayload())+
            ",\"signal_query_publications83\":"+JsonSerializer.Serialize(envelope,NativeSignalJson)+"}";
        RecordSignalQuerySubmission83(id,owner,envelope.Sequence);
        return enriched;
    }
    private void ParseSignalQueryAcknowledgement83(JsonElement reply)
    {
        var owner=NativeServiceWorld?.SignalQueryPublications83;
        int request=reply.TryGetProperty("id",out var requestId)?requestId.GetInt32():0;
        signalQuerySubmissions83.TryGetValue(request,out var submitted);
        // Replies already in the inbox can belong to the preceding world.
        // Their acknowledgements must never mutate the replacement's journal.
        if(submitted is not null&&!ReferenceEquals(submitted.Owner,owner))
        {signalQuerySubmissions83.Remove(request);return;}
        if(!reply.TryGetProperty("signal_query_ack83",out var ack))
        {
            // A frame submitted before lazy activation had no envelope, even
            // if newer synchronous queries have since created a pending tail.
            if(submitted is not null)throw new InvalidDataException("Source query publication delivery has no acknowledgement.");
            return;
        }
        ulong through=ack.GetUInt64();
        if(owner is null)
        {
            if(through!=0)throw new InvalidDataException("Source query acknowledgement has no active physical transport.");
            return;
        }
        if(submitted is null)
        {
            // Lazy activation during a request can return zero without an
            // outgoing envelope; an already acknowledged duplicate is harmless.
            // Neither case grants an untracked reply a new physical prefix or
            // lets its request ID move this world's response-order fence.
            if(request<=0||through>owner.Acknowledged)
                throw new InvalidDataException("Source query reply acknowledges an unsubmitted publication prefix.");
            return;
        }
        if(submitted is not null&&through<submitted.Through)
            throw new InvalidDataException("Source query reply did not acknowledge its submitted publication prefix.");
        owner.AcknowledgeResponse(request,through);
        AcknowledgeSignalMotionFrame50(request);
        signalQuerySubmissions83.Remove(request);
    }
    private bool SynchronizeSignalQueryPublications83(out string? error,double timeout=30)
    {
        error=null;
        if(NativeServiceWorld?.SignalQueryPublications83 is not{}owner)return true;
        try
        {
            nativeTrackGraph=NativeServiceWorld.SourceTrackGraph;
            if(!SynchronizeNativeTrackGraph(out error))return false;
            if(owner.PendingCount==0)return true;
            string request=WithSignalQueryPublications83($"{{\"id\":{NextId()},\"cmd\":\"native-signal-query-publications83\"}}");
            using var reply=JsonDocument.Parse(RequestSync(request,"source query notification save delivery",timeout));
            if(!reply.RootElement.GetProperty("ok").GetBoolean())
                throw new InvalidDataException(reply.RootElement.GetProperty("error").GetString());
            ParseSignalQueryAcknowledgement83(reply.RootElement);return true;
        }
        catch(Exception e)when(e is InvalidDataException or IOException or InvalidOperationException or TimeoutException or JsonException or FormatException or KeyNotFoundException)
        {error=e.Message;return false;}
    }
}
