using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static class NativeTrackGraphValidation
{
    public static void Validate(NativeTrackGraphContext.State state,SceneAssets assets,SnapshotNativeContinuation snapshot) =>
        ValidateWithSceneryProof98(state,assets,snapshot,null);

    internal static void ValidateWithSceneryProof98(NativeTrackGraphContext.State state,SceneAssets assets,
        SnapshotNativeContinuation snapshot,ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend)
    {
        var source=assets.AuthoredRoute??throw new InvalidDataException("Saved graph requires original source track geometry.");
        var resources=new NativeRouteResourceOwner(source);
        if(!NativeRouteResourceAcquisition.Initialize(resources,assets).Complete)
            throw new InvalidDataException("Saved graph has incomplete original resource ownership.");
        var sectors=new NativeRouteSectorOwner(source,assets.AuthoredTerrain!);
        NativeRouteSectorAdmission.AdmitAll(sectors,assets.AuthoredTerrain!);
        var route=NativeAuthoredRouteBinding.FromLiveScene(assets,
            UserTrackSourceInput93.ReadRouteBytes(assets),
            resources,sectors,new HashSet<uint>(),(_,_)=>throw new InvalidOperationException("Detached graph validation cannot publish points."));
        if(snapshot.Junctions is {} junctions)
            foreach(var point in junctions.Branches)route.Catalog.PublishBranch(point.Knot,point.Branch);
        var tables=TurntableRecord.LoadFromMap(assets);
#if TRAINZLAB_SURVEYOR_90S1
        var (industries, portals) = DriverIndustryRuntimeSource98.ForScene(assets, source);
#else
        var industries=NativeIndustrySource83.Load(Path.Combine(assets.AssetsDir,"maps",assets.MapId));
        var portals=NativeIndustrySource83.LoadPortals(Path.Combine(assets.AssetsDir,"maps",assets.MapId));
#endif
        (int,int,string)? Owner(uint handle)
        {
            foreach(var industry in industries.Industries.Concat(portals.Industries))
                foreach(var track in industry.AllTracks922)
                    if(track.Handles.Contains(handle))return(industry.RecordOffset,track.Index,track.Name);
            foreach(var table in tables)
                for(int index=0;index<table.AuthoredOutletOrder.Count;index++)
                    if(table.AuthoredOutletOrder[index]==handle)return(table.RecordOffset,index,"");
            return null;
        }
        NativeJunctionGraphBinding? junctionBinding=null;
        if(state.Junctions is not null)
        {
            var track=TrackNetwork.CreateSimNetwork(assets,true);
            var records=NativeCompletionBindings93.JunctionSources(assets,source);
            if(records.Refused!=0)throw new InvalidDataException("Saved Junction context has an incomplete original source map.");
            var controller=new NativeJunctionController(route,records.Records,()=>track,assets);
            junctionBinding=new()
            {
                Sources=NativeCompletionBindings93.ScriptSources(assets,controller),
                Knot=id=>source.Knots[id],ReadBranch=route.Catalog.Branch,
                WriteBranch=(_,_)=>throw new InvalidOperationException("Detached Junction restore cannot change branches."),
                CycleBranch=_=>throw new InvalidOperationException("Detached Junction restore cannot cycle branches."),
                Refresh=_=>throw new InvalidOperationException("Detached Junction restore cannot refresh points."),
                DeferBranch=(_,_)=>throw new InvalidOperationException("Detached Junction restore cannot publish replication."),
                ReleaseReference=_=>throw new InvalidOperationException("Detached Junction restore cannot release references."),
            };
        }
        var services=new NativeTrackGraphContext.Services
        {
            Definition=TrainSim.TrackDefinitionServices(route,Owner),
            Junctions=junctionBinding,
            RequesterKeys=state.RequesterKeys is {} requester?NativeWorldRequesterKeyOwner.Restore(requester.Owner):null,
            RequestKey=_=>throw new InvalidOperationException("Detached graph restore cannot produce new requester keys."),
            AllocateIdentity=()=>throw new InvalidOperationException("Detached graph restore must not allocate identities."),
            ClientReady=()=>throw new InvalidOperationException("Detached graph restore must not query live replication."),
            Post=(_,_,_,_)=>throw new InvalidOperationException("Detached graph restore must not send messages."),
            Restricted=_=>throw new InvalidOperationException("Detached graph restore must not replay restriction callbacks."),
            Unrestricted=_=>throw new InvalidOperationException("Detached graph restore must not replay restriction callbacks."),
            ReleaseReference=_=>throw new InvalidOperationException("Detached graph restore must not mutate live references."),
        };
        _=NativeTrackGraphContext.RestoreWithSceneryProof98(services,state,sceneryAppend);
        var occupied=snapshot.Vehicles.Select(v=>v.NativeIdentity)
            .Concat(snapshot.Managers.Select(m=>m.ManagerId)).Concat(snapshot.Clones.Select(c=>c.ManagerIdentity))
            .Concat(snapshot.World.ObjectIdentities.Values).ToHashSet();
        var graphIds=new[]{state.WorldIdentity}.Concat(state.Lines.SelectMany(l=>new[]{l.Identity,l.RecordIdentity}))
            .Concat(state.Lines.SelectMany(l=>l.Permits.Select(p=>p.Identity)))
            .Concat((state.Junctions??[]).SelectMany(j=>new[]{j.Identity,j.RecordIdentity}.Concat(j.Permits.Select(p=>p.Identity))))
            .Concat(state.ReleasedPermits.Select(p=>p.Identity)).ToArray();
        if(graphIds.Any(id=>id==0||id>=snapshot.IdentityCeiling||occupied.Contains(id))||graphIds.Distinct().Count()!=graphIds.Length)
            throw new InvalidDataException("Saved source graph identity overlaps another actual native owner.");
        var managers=snapshot.Managers.Select(m=>m.ManagerId).Concat(snapshot.Clones.Select(c=>c.ManagerIdentity)).ToHashSet();
        if(state.Contacts.Any(c=>!managers.Contains(c.Manager))||state.Lines.SelectMany(l=>l.Managers).Any(id=>!managers.Contains(id)))
            throw new InvalidDataException("Saved graph contact names an absent native manager.");
    }
    public static void ValidateCheckpoint(NativeTrackGraphContext.State state,string? checkpoint)
    {
        if(string.IsNullOrEmpty(checkpoint))return; // A genuine native-only CPU save has no VM graph.
        using var doc=JsonDocument.Parse(checkpoint);var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()==InProcessCheckpoint83.Schema)
        {
            var compiled=InProcessCheckpoint83.ReadVerifiedDocument(checkpoint);
            if(!compiled.Sections.TryGetValue("native-track-graph",out var section)||section.Schema!=NativeTrackGraphCheckpoint83.Schema)
                throw new InvalidDataException("Source graph has no reciprocal compiled native actor ledger.");
            var ledger=JsonSerializer.Deserialize<NativeTrackGraphCheckpoint83.Ledger>(section.State.GetRawText(),NativeTrackGraphCheckpoint83.Json)??
                throw new InvalidDataException("Compiled source graph ledger is null.");
            NativeTrackGraphCheckpoint83.Validate(ledger,state);return;
        }
        if(root.GetProperty("schema").GetString()!="gsl-vm-statics/v2")throw new InvalidDataException("Source graph requires a v2 VM checkpoint.");
        var nodes=root.GetProperty("nodes");
        JsonElement Node(JsonElement value)
        {
            if(!value.TryGetProperty("ref",out var encoded)||!encoded.TryGetInt32(out int index)||index<0||index>=nodes.GetArrayLength())
                throw new InvalidDataException("Invalid source graph VM reference.");
            return nodes[index];
        }
        JsonElement? Value(JsonElement encoded,string key)
        {
            var map=Node(encoded);if(map.GetProperty("type").GetString()!="dict")throw new InvalidDataException("Invalid source graph VM dictionary.");
            JsonElement? found=null;
            foreach(var pair in map.GetProperty("items").EnumerateArray())
                if(pair[0].ValueKind==JsonValueKind.String&&pair[0].GetString()==key)
                {if(found is not null)throw new InvalidDataException("Duplicate source graph VM registry field.");found=pair[1];}
            return found;
        }
        var hostRoots=Value(root.GetProperty("root"),"hostRoots")??throw new InvalidDataException("VM checkpoint has no source actor roots.");
        JsonElement? registry=null;
        foreach(var encoded in Node(hostRoots).GetProperty("items").EnumerateArray())
        {
            var candidate=Node(encoded);
            if(candidate.GetProperty("type").GetString()=="GSObject"&&candidate.TryGetProperty("hostKey",out var key)&&key.GetString()=="native-track-graph")
            {if(registry is not null)throw new InvalidDataException("Duplicate source graph VM root.");registry=candidate;}
        }
        if(registry is null)throw new InvalidDataException("Native source graph has no canonical VM root.");
        var data=registry.Value.GetProperty("fields").GetProperty("data");
        if(Value(data,"world_identity") is not {} world||world.GetUInt32()!=state.WorldIdentity)
            throw new InvalidDataException("Saved native and VM world script identities differ.");
        var actors=Value(data,"actors")??throw new InvalidDataException("Saved VM source graph actor registry is missing.");
        var expected=state.Lines.ToDictionary(l=>"native-track:"+l.Identity,l=>(l.Identity,"Track"));
        expected.Add("native-world:"+state.WorldIdentity,(state.WorldIdentity,"GSObject"));
        foreach(var junction in state.Junctions??[])expected.Add(junction.Source.CanonicalKey,(junction.Identity,"JunctionBase"));
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var entry in Node(actors).GetProperty("items").EnumerateArray())
        {
            string key=entry[0].GetString()??"";var actor=Node(entry[1]);
            if(!seen.Add(key)||!expected.TryGetValue(key,out var identity)||actor.GetProperty("type").GetString()!="GSObject"||
                actor.GetProperty("fields").GetProperty("class_name").GetString()!=identity.Item2||actor.GetProperty("hostKey").GetString()!=key)
                throw new InvalidDataException("Saved source graph actor differs from its canonical native identity.");
            var actorData=actor.GetProperty("fields").GetProperty("data");
            if(Value(actorData,"native_identity")?.GetUInt32()!=identity.Item1)
                throw new InvalidDataException("Saved source graph actor native ID differs.");
            if(identity.Item2=="JunctionBase")
            {
                var junction=state.Junctions!.Single(j=>j.Identity==identity.Item1);var source=junction.Source;var lever=source.Lever!;
                var row=Value(actorData,"native_junction")??throw new InvalidDataException("Saved Junction has no source metadata.");
                bool Number(string name,uint expectedValue)=>Value(row,name)is {} value&&value.ValueKind==JsonValueKind.Number&&value.TryGetUInt32(out uint actual)&&actual==expectedValue;
                bool Signed(string name,int expectedValue)=>Value(row,name)is {} value&&value.ValueKind==JsonValueKind.Number&&value.TryGetInt32(out int actual)&&actual==expectedValue;
                bool Text(string name,string expectedValue)=>Value(row,name)is {} value&&value.ValueKind==JsonValueKind.String&&value.GetString()==expectedValue;
                bool Flag(string name,bool expectedValue)=>Value(row,name)is {} value&&value.ValueKind is JsonValueKind.True or JsonValueKind.False&&value.GetBoolean()==expectedValue;
                var aliases=Value(row,"aliases")??throw new InvalidDataException("Saved Junction has no source aliases.");
                var list=Node(aliases);
                if(!Number("identity",junction.Identity)||!Number("knot",source.Knot)||!Signed("vertex",source.Vertex)||
                    !Text("key",source.CanonicalKey)||!Text("nodeKey",source.NodeKey)||!Number("recordId",lever.RecordId)||
                    !Signed("recordOffset",lever.RecordOffset)||!Text("kuid",lever.Kuid)||!Number("handle",lever.Handle)||
                    !Number("distanceWord",lever.DistanceWord)||!Flag("forward",lever.Forward)||
                    !Signed("pending",junction.Pending!.Value)||!Signed("direction",junction.Direction!.Value)||
                    !Flag("enabled",junction.Enabled==1)||!Flag("manual",true)||
                    !Flag("locked",junction.Enabled==0||junction.Permissions!=uint.MaxValue)||
                    list.GetProperty("type").GetString()!="list"||
                    !list.GetProperty("items").EnumerateArray().Select(v=>v.ValueKind==JsonValueKind.String?v.GetString():null).SequenceEqual(lever.ActorKeys))
                    throw new InvalidDataException("Saved Junction VM metadata differs from the native source owner.");
            }
        }
        if(!seen.SetEquals(expected.Keys))throw new InvalidDataException("Saved source graph actor registry omits a live native owner.");
        var savedPermits=state.Lines.SelectMany(l=>l.Permits.Select(p=>(p,track:(uint?)l.Identity)))
            .Concat((state.Junctions??[]).SelectMany(j=>j.Permits.Select(p=>(p,track:(uint?)j.Identity))))
            .Concat(state.ReleasedPermits.Select(p=>(p,track:(uint?)null)))
            .ToDictionary(pair=>"native-permit:"+pair.p.Identity,pair=>pair);
        var permits=Value(data,"permits");var seenPermits=new HashSet<string>(StringComparer.Ordinal);
        if(permits is {} encodedPermits)
            foreach(var entry in Node(encodedPermits).GetProperty("items").EnumerateArray())
            {
                string key=entry[0].GetString()??"";var permit=Node(entry[1]);
                if(!seenPermits.Add(key)||!savedPermits.TryGetValue(key,out var saved)||
                    permit.GetProperty("type").GetString()!="GSObject"||permit.GetProperty("hostKey").GetString()!=key||
                    permit.GetProperty("fields").GetProperty("class_name").GetString()!="Permit")
                    throw new InvalidDataException("Saved source permit wrapper has no actual native owner.");
                var permitData=permit.GetProperty("fields").GetProperty("data");
                var row=Value(permitData,"native_permit")??throw new InvalidDataException("Saved source permit stores are missing.");
                if(Value(permitData,"native_permit_identity")?.GetUInt32()!=saved.p.Identity||
                    Value(row,"identity")?.GetUInt32()!=saved.p.Identity||Value(row,"owner")?.GetUInt32()!=saved.p.Owner||
                    Value(row,"permissions")?.GetUInt32()!=saved.p.Permissions||Value(row,"state")?.GetInt32()!=saved.p.State)
                    throw new InvalidDataException("Saved source permit wrapper differs from its actual record state.");
                var track=Value(row,"track")??throw new InvalidDataException("Saved permit source object is missing.");
                if(saved.track is {} actual?track.ValueKind!=JsonValueKind.Number||track.GetUInt32()!=actual:track.ValueKind!=JsonValueKind.Null)
                    throw new InvalidDataException("Saved permit source object differs from its actual record.");
            }
    }
}
