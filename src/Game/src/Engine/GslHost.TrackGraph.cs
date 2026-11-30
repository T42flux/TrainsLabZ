using System.Text;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private NativeTrackGraphContext? nativeTrackGraph;
    private void AppendNativeTrackGraph(StringBuilder output,IGslStateSource source)
    {
        nativeTrackGraph=(source as SimGslState)?.Sim.SourceTrackGraph;
        if(nativeTrackGraph is null)return;
        output.Append(",\"native_track_graph\":").Append(JsonSerializer.Serialize(NativeTrackGraphPayload()));
    }
    private object? NativeTrackGraphPayload()=>nativeTrackGraph is {} graph?new
    {
        world=graph.WorldIdentity,
        lines=graph.Lines.OrderBy(l=>l.Identity).Select(l=>new
        {
            identity=l.Identity,category=l.Category,lengthWord=BitConverter.SingleToUInt32Bits(l.Definition.Length),
            start=l.Definition.Start,end=l.Definition.End,startHandle=l.Definition.StartHandle,endHandle=l.Definition.EndHandle,
            handles=l.Definition.Items.Select(i=>i.Source.Handle),directions=l.Definition.Items.Select(i=>i.Direction),
        }).ToArray(),
        permits=graph.PermitHandles.OrderBy(p=>p.Identity).Select(p=>new
        {identity=p.Identity,owner=p.Owner,permissions=p.Permissions,state=p.State,track=p.ObjectRecord?.SourceObject}).ToArray(),
        junctions=graph.HasJunctionContext?graph.Junctions.OrderBy(j=>j.Identity).Select(j=>new
        {
            identity=j.Identity,key=j.Source.CanonicalKey,nodeKey=j.Source.NodeKey,knot=j.Source.Knot,vertex=j.Source.Vertex,
            recordId=j.Source.Lever?.RecordId,recordOffset=j.Source.Lever?.RecordOffset,kuid=j.Source.Lever?.Kuid,
            handle=j.Source.Lever?.Handle,distanceWord=j.Source.Lever?.DistanceWord,forward=j.Source.Lever?.Forward,
            aliases=j.Source.Lever?.ActorKeys??[],pending=(int)j.Control.Pending,enabled=j.Control.Enabled,
            direction=j.Control.Direction,manual=j.Control.AllowManualControl,locked=j.Control.IsLocked(j.Record),
        }).ToArray():null,
    }:null;
    private bool SynchronizeNativeTrackGraph(out string? error)
    {
        error=null;if(nativeTrackGraph is null)return true;
        try
        {
            string payload=JsonSerializer.Serialize(NativeTrackGraphPayload());
            string reply=RequestSync($"{{\"id\":{NextId()},\"cmd\":\"native-track-graph\",\"graph\":{payload}}}","source track actor registry",30);
            using var doc=JsonDocument.Parse(reply);
            if(!doc.RootElement.GetProperty("ok").GetBoolean())throw new InvalidDataException(doc.RootElement.GetProperty("error").GetString());
            return true;
        }
        catch(Exception failure)when(failure is IOException or InvalidOperationException or TimeoutException or JsonException)
        {error=failure.Message;return false;}
    }
}
