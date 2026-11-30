using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Detached precommit checks for the optional desktop notification
/// transport. Native continuation bytes and genuine historical absence stay
/// unchanged. The VM module separately validates its full observer/peer graph.</summary>
public static class NativeSignalQueryTransportValidation83
{
    public static void Validate(SessionSnapshotDoc doc)
    {
        var saved=doc.SignalQueryTransport83;
        if((saved is null)!=(doc.SignalQueryRegistry83 is null))
            throw new InvalidDataException("Source query journal and registry continuation must share their active lifetime.");
        ulong? applied=CheckpointSequence(doc);
        if(saved is null)
        {
            if(applied is not null)throw new InvalidDataException("Active source query consumer has no saved desktop publication transport.");
            return;
        }
        var native=doc.Native??throw new InvalidDataException("Source query publications require their saved native world.");
        var graph=native.World.TrackGraph??throw new InvalidDataException("Source query publications require their actual saved source graph.");
        var contexts=graph.Lines.Select(l=>l.Identity).ToHashSet();
        var objects=native.Vehicles.Select(v=>v.NativeIdentity).Concat(native.World.ObjectIdentities.Values).ToHashSet();
        NativeSignalQueryPublications83.Validate(saved,e=>e.Kind=="context"?contexts.Contains(e.Identity):objects.Contains(e.Identity));
        if(applied is null||applied<saved.Acknowledged||applied>saved.Sequence)
            throw new InvalidDataException("Source query consumer publication watermark differs from the saved transport.");
    }
    /// <summary>Detached candidate/source validation before any active receiver
    /// is replaced. A source registry's exact intrusive order is verified by
    /// its checkpoint, not reconstructed from a coordinate sort.</summary>
    public static void Validate(SessionSnapshotDoc doc,SceneAssets assets)
    {
        Validate(doc);
        if(CompiledDocument(doc.VmStatics) is{}compiled)
        {
            string mapDirectory91=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
            static InProcessRouteRegistry83.SignalReceiptSource98 ReceiptSource(InProcessRouteRegistry83 route,
                IEnumerable<InProcessRouteRegistry83.Signal> signals) => new(route.MapId, route.TrackSha256,
                route.BindingsSha256, signals.Select(s =>
                    new NativeInProcessSignalQueryReceipt83.Signal(s.Index, s.Kuid, s.RecordIds.ToArray())).ToArray());
            InProcessRouteRegistry83.SignalReceiptSource98 sourceReceipt;
            // Source version belongs to this VERIFIED incoming checkpoint, not
            // the live host/bootstrap or a receipt-count inference. Reuse the
            // same independently pinned r8/r10 source constructors as startup.
            if(compiled.Sections.TryGetValue("legacy-initialized-source",out var initializedSource91))
            {
                if(initializedSource91.Schema!="legacy-initialized-source83/1")
                    throw new InvalidDataException("Query receipt has an unknown initialized-source authority.");
                var archive91=initializedSource91.State.Deserialize<LegacyVmV2SeedRecipe83.State83>(CompiledCheckpointValues83.Json)
                    ??throw new InvalidDataException("Query receipt initialized-source archive is absent.");
                LegacyVmV2SeedRecipe83.Validate(archive91);
                var routeIdentity=InProcessRouteRegistry83.LoadHistoricalRouteScope90(mapDirectory91,archive91.OriginalSnapshotJson,archive91.RegistrationJson);
                var sourceSignals91=LegacySignalRegistration88.Select(routeIdentity.MapId,routeIdentity.Signals,
                    NativeDefaultSignalBindings83.Load(mapDirectory91),archive91.OriginalSnapshotJson,archive91.RegistrationJson);
                sourceReceipt = ReceiptSource(routeIdentity, sourceSignals91);
            }
            else if (assets.NativeRemainingPlan93 is not null)
                sourceReceipt = InProcessRouteRegistry83.ReadEditedSignalReceipt98(assets);
            else
            {
                var routeIdentity = InProcessRouteRegistry83.Load(mapDirectory91);
                sourceReceipt = ReceiptSource(routeIdentity, routeIdentity.Signals);
            }
            var receipt = ReadCompiledReceipt(compiled);
            NativeInProcessSignalQueryReceipt83.Validate(receipt, sourceReceipt.Map, sourceReceipt.TrackSha256,
                sourceReceipt.BindingsSha256, sourceReceipt.Signals,
                doc.SignalQueryTransport83, doc.SignalQueryRegistry83?.Map, doc.SignalQueryRegistry83?.SourceContent);
        }
        if(doc.SignalQueryRegistry83 is not{}registry)return;
        var native=doc.Native??throw new InvalidDataException("Source query registry has no saved native world.");
        int version=native.PhysicalContacts?.Registry?.Version??1;
        var source=NativeSignalQueryObjects83.Catalogue(assets,version,native.World.ObjectIdentities,true);
        var route=assets.AuthoredRoute??throw new InvalidDataException("Source query registry has no exact candidate topology.");
        var placements=NativeSignalQuerySources83.Placements(assets,version);
        var cars=native.Vehicles.Select(v=>(v.Id,new NativeTrackCoordinate(v.Coordinate.Edge,v.Coordinate.Distance,v.Coordinate.Flipped),
            v.Coordinate.Edge>=0&&v.MotionBlockerWord<1&&v.OffTrack is null));
        NativeSignalQueryRegistry83.Validate(registry,source,placements,cars,route);
    }
    private static InProcessCheckpoint83.Document? CompiledDocument(string? checkpoint)
    {
        if(string.IsNullOrEmpty(checkpoint))return null;
        using var doc=JsonDocument.Parse(checkpoint);
        return doc.RootElement.GetProperty("schema").GetString()==InProcessCheckpoint83.Schema
            ?InProcessCheckpoint83.ReadVerifiedDocument(checkpoint):null;
    }
    private static NativeInProcessSignalQueryReceipt83.State ReadCompiledReceipt(InProcessCheckpoint83.Document compiled)
    {
        if(!compiled.Sections.TryGetValue("signal-query",out var section)||
           section.Schema!=NativeInProcessSignalQueryReceipt83.Schema)
            throw new InvalidDataException("Compiled source query consumer has no actual publication receipt.");
        return JsonSerializer.Deserialize<NativeInProcessSignalQueryReceipt83.State>(section.State.GetRawText(),
            new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??
            throw new InvalidDataException("Compiled source query publication receipt is null.");
    }
    private static ulong? CheckpointSequence(SessionSnapshotDoc doc)
    {
        if(CompiledDocument(doc.VmStatics) is not{}compiled)
            return VmCheckpointSequence(doc.VmStatics,doc.SignalQueryTransport83 is not null);
        var receipt=ReadCompiledReceipt(compiled);
        if(compiled.MapId!=doc.Identity.MapId||!compiled.SourceHashes.TryGetValue("track.bin",out var track)||
           !compiled.SourceHashes.TryGetValue("trackside_scripts.json",out var bindings))
            throw new InvalidDataException("Compiled source query receipt has no matching route owner.");
        NativeInProcessSignalQueryReceipt83.Signal[] identities;
        if(compiled.Sections.TryGetValue("signals",out var signals))
        {
            if(signals.Schema!="trainzlab-signals/1"||signals.State.GetProperty("mode").GetInt32()!=(int)CompiledSignalMode83.Own)
                throw new InvalidDataException("Compiled source query receipt has no matching signal owner.");
            identities=JsonSerializer.Deserialize<NativeInProcessSignalQueryReceipt83.Signal[]>(
                signals.State.GetProperty("slots").GetRawText(),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??
                throw new InvalidDataException("Compiled source query signal slots are null.");
        }
        else
        {
            // The host omits this owner when the source installs no compiled
            // signal runtime. The inactive receipt still pins the empty slots.
            if(receipt.Active||doc.SignalQueryTransport83 is not null)
                throw new InvalidDataException("Active source query receipt has no matching signal owner.");
            identities=Array.Empty<NativeInProcessSignalQueryReceipt83.Signal>();
        }
        NativeInProcessSignalQueryReceipt83.Validate(receipt,compiled.MapId,track,bindings,identities,
            doc.SignalQueryTransport83,doc.SignalQueryRegistry83?.Map,doc.SignalQueryRegistry83?.SourceContent);
        return receipt.Active?receipt.AppliedSequence:null;
    }
    private static ulong? VmCheckpointSequence(string? checkpoint,bool required)
    {
        if(string.IsNullOrEmpty(checkpoint))return null;
        using var doc=JsonDocument.Parse(checkpoint);var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()!="gsl-vm-statics/v2")
        {
            if(required)throw new InvalidDataException("Source query transport requires a v2 VM checkpoint.");
            return null; // Existing legacy decoder owns its historical formats.
        }
        var nodes=root.GetProperty("nodes");
        JsonElement Node(JsonElement value)
        {
            if(value.ValueKind!=JsonValueKind.Object||!value.TryGetProperty("ref",out var index)||
                !index.TryGetInt32(out int i)||i<0||i>=nodes.GetArrayLength())
                throw new InvalidDataException("Invalid source query VM root reference.");
            return nodes[i];
        }
        JsonElement? Value(JsonElement encoded,string key)
        {
            var map=Node(encoded);
            if(map.GetProperty("type").GetString()!="dict")throw new InvalidDataException("Source query checkpoint field is not a dictionary.");
            JsonElement? result=null;
            foreach(var pair in map.GetProperty("items").EnumerateArray())
                if(pair[0].ValueKind==JsonValueKind.String&&pair[0].GetString()==key)
                {
                    if(result is not null)throw new InvalidDataException("Duplicate source query VM root field.");
                    result=pair[1];
                }
            return result;
        }
        var host=Value(root.GetProperty("root"),"host")??throw new InvalidDataException("VM checkpoint has no host registry.");
        var owner=Value(host,"native_signal_query_objects83");
        if(owner is null||owner.Value.ValueKind==JsonValueKind.Null)return null;
        var node=Node(owner.Value);var fields=node.GetProperty("fields");
        const string key="native-signal-query-objects83";
        // GSObject.__init__ sets core=self. The graph codec emits that exact
        // self reference; null or another node is not this canonical owner.
        bool canonicalCore=owner.Value.EnumerateObject().Count()==1&&
            fields.ValueKind==JsonValueKind.Object&&
            fields.EnumerateObject().Select(p=>p.Name).Distinct(StringComparer.Ordinal).Count()==fields.EnumerateObject().Count()&&
            fields.TryGetProperty("core",out var core)&&core.ValueKind==JsonValueKind.Object&&
            core.EnumerateObject().Count()==1&&core.TryGetProperty("ref",out var coreIndex)&&
            coreIndex.TryGetInt32(out int selfIndex)&&selfIndex==owner.Value.GetProperty("ref").GetInt32();
        if(node.GetProperty("type").GetString()!="GSObject"||node.GetProperty("hostKey").GetString()!=key||
            fields.GetProperty("class_name").GetString()!="GSObject"||!canonicalCore)
            throw new InvalidDataException("Source query VM root is not its canonical owner.");
        var data=fields.GetProperty("data");
        if(Value(data,"schema")?.GetString()!="source-signal-query-objects83/1"||
            Value(data,"host_key")?.GetString()!=key||Value(data,"host_kind")?.GetString()!=key||
            Value(data,"active") is not{}active||active.ValueKind!=JsonValueKind.True||
            Value(data,"publication_sequence") is not{}sequence||sequence.ValueKind!=JsonValueKind.Number||!sequence.TryGetUInt64(out ulong value))
            throw new InvalidDataException("Source query VM owner has invalid publication state.");
        return value;
    }
}
