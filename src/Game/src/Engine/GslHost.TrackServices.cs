using System.Text.Json;
namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Original Track/Trackside/Permit wrappers execute on the actual
    /// simulation owner before this reply. No grant state is predicted by the VM.
    /// Foreign or not-yet-produced native GameObject owners refuse explicitly.</summary>
    private object ApplyNativeTrackService(JsonElement arguments)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No current source track service world.");
        var graph=world.SourceTrackGraph??throw new InvalidOperationException("This legacy context has no source track graph.");
        nativeTrackGraph=graph;
        string operation=arguments.GetProperty("operation").GetString()??"";
        NativeTrackGraphContext.Line Line()
        {
            if(!graph.TryLine(arguments.GetProperty("track").GetUInt32(),out var found))
                throw new InvalidDataException("Track receiver is not a canonical current source line.");
            return found;
        }
        NativeTrackPermitOwner.Permit Permit(string property="permit")
        {
            if(!graph.TryPermit(arguments.GetProperty(property).GetUInt32(),out var found))
                throw new InvalidDataException("Permit receiver has no current native handle.");
            return found;
        }
        object Reply(object? value)=>new{status="Observed",value,graph=NativeTrackGraphPayload()};
        object PermitReply(NativeTrackPermitOwner.Permit? permit)=>Reply(permit?.Identity);
        if(operation.StartsWith("Junction.",StringComparison.Ordinal))
        {
            if(!graph.TryJunction(arguments.GetProperty("junction").GetUInt32(),out var junction))
                throw new InvalidDataException("Junction receiver is not a canonical admitted source object.");
            if(operation=="Junction.GetDirection")return Reply(junction.Control.Direction);
            if(operation=="Junction.GetDirectionToTrain")return Reply(world.GetNativeJunctionDirectionToTrain(junction.Identity,arguments.GetProperty("train").GetUInt32()));
            if(operation=="Junction.SwitchForTrain")return Reply(world.SwitchNativeJunctionForTrain(junction.Identity,arguments.GetProperty("train").GetUInt32(),arguments.GetProperty("direction").GetInt32()));
            if(operation=="Junction.SetDirection")return Reply(junction.Control.SetDirection(arguments.GetProperty("direction").GetInt32()));
            if(operation=="Junction.GetManualControl")return Reply(junction.Control.Enabled);
            if(operation=="Junction.DoesAllowPermitControl")return Reply(junction.Control.AllowManualControl);
            if(operation=="Junction.AllowManualControl")
            {
                // Source4e319c writes only the normalized boolean at+48.
                // The separate permit-job producer4e7f90 is not implied.
                junction.Control.Enabled=arguments.GetProperty("enabled").GetBoolean();
                return Reply(null);
            }
            if(operation=="Junction.GetTrackInDirection")return Reply(graph.JunctionTrack(junction,arguments.GetProperty("direction").GetInt32())?.Identity);
            if(operation=="Junction.GetDirectionToTrack")
            {
                NativeTrackGraphContext.Line? target=null;
                if(arguments.TryGetProperty("track",out var track)&&track.ValueKind!=JsonValueKind.Null&&!graph.TryLine(track.GetUInt32(),out target!))
                    throw new InvalidDataException("Junction direction target is not an actual source Track.");
                return Reply(graph.JunctionDirectionToTrack(junction,target));
            }
            if(operation=="Junction.RequestTrackPermit")
            {
                uint owner=world.SourcePermitOwner(arguments.GetProperty("owner").GetString()??"");
                return PermitReply(graph.RequestJunctionTrack(junction,owner,arguments.GetProperty("direction").GetInt32()));
            }
            if(operation is "Junction.RequestPermit" or "Junction.RequestPermitDirected")
            {
                uint owner=world.SourcePermitOwner(arguments.GetProperty("owner").GetString()??"");
                return PermitReply(graph.RequestJunction(junction,owner,operation=="Junction.RequestPermitDirected"?arguments.GetProperty("direction").GetInt32():null));
            }
            throw new NotSupportedException("Original source Junction operation has no bound navigation/lifetime owner: "+operation);
        }
        if(operation=="Trackside.GetTrack")
        {
            var source=world.SourceTrackside(arguments.GetProperty("receiver").GetString()??"");
            return Reply(graph.Lookup(checked((uint)source.Coordinate.Edge)).Identity);
        }
        if(operation=="Trackside.RequestTrackPermit")
        {
            var source=world.SourceTrackside(arguments.GetProperty("receiver").GetString()??"");
            var line=graph.Lookup(checked((uint)source.Coordinate.Edge));
            byte direction=line.Definition.Items.Single(i=>i.Source.Handle==(uint)source.Coordinate.Edge).Direction;
            bool forward=arguments.GetProperty("forward").GetBoolean();
            uint permissions=forward==(direction==source.Direction)?0x80000001u:0x80000002u;
            uint owner=world.SourcePermitOwner(arguments.GetProperty("owner").GetString()??"");
            return PermitReply(graph.RequestLine(line,owner,permissions));
        }
        if(operation=="Track.GetTrackPriorityNumber")return Reply(Line().Category);
        if(operation=="Track.SetTrackPriorityNumber")
        {var line=Line();line.Category=NativeTrainPriorityNumber.Clamp(arguments.GetProperty("value").GetInt32());return Reply(null);}
        if(operation=="Track.RequestPermitForTrain")
        {
            uint manager=arguments.GetProperty("train").GetUInt32();_=world.ResolveNativePriorityManager(manager);
            return PermitReply(graph.RequestForTrain(Line(),manager));
        }
        if(operation is "Track.RequestPermit" or "Track.RequestPermitDirected")
        {
            uint owner=world.SourcePermitOwner(arguments.GetProperty("owner").GetString()??"");
            uint permissions=operation=="Track.RequestPermit"?0u:
                arguments.GetProperty("forward").GetBoolean()?0x80000001u:0x80000002u;
            return PermitReply(graph.RequestLine(Line(),owner,permissions));
        }
        if(operation=="Permit.SetOwnerObject")
        {
            world.SetNativePermitOwnerObject132(Permit(),()=>
            {
                var value=arguments.GetProperty("owner");
                return value.ValueKind==JsonValueKind.Null?null:value.GetString();
            });
            return Reply(null);
        }
        if(operation=="Permit.GetState")return Reply(Permit().State);
        if(operation=="Permit.Release")
        {graph.Permits.Release(Permit());return Reply(null);}
        if(operation=="Permit.GetObjectBase")return Reply(Permit().ObjectRecord?.SourceObject);
        if(operation is "Permit.IsForSameObjectAs" or "Permit.HasSamePermissionsAs")
        {
            var a=Permit();var b=Permit("other");bool same=ReferenceEquals(a.ObjectRecord,b.ObjectRecord);
            return Reply(same&&(operation=="Permit.IsForSameObjectAs"||a.Permissions==b.Permissions));
        }
        throw new InvalidDataException("Unknown original source Track service operation: "+operation);
    }
}
