using System.Text.Json;
using TrainzLab.Assets;
namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private static void QueryFields83(JsonElement value,params string[] fields)
    {
        if(value.ValueKind!=JsonValueKind.Object)
            throw new InvalidDataException("Malformed source query fields.");
        // Compile-time names are immutable schema metadata, not current data.
        // Decode every current property name before rejecting: NameEquals can
        // skip an invalid surrogate suffix on a mismatching name, unlike the
        // original Name-based validator. Unknown future shapes keep that path.
        static ulong Word(string name)=>name switch
        {
            "done"=>1UL<<0,
            "initial"=>1UL<<1,
            "registered"=>1UL<<2,
            "direction"=>1UL<<3,
            "flipped"=>1UL<<4,
            "edge"=>1UL<<5,
            "coordinateWord"=>1UL<<6,
            "distanceWord"=>1UL<<7,
            "maximumWord"=>1UL<<8,
            "current"=>1UL<<9,
            "selected"=>1UL<<10,
            "node"=>1UL<<11,
            "visits"=>1UL<<12,
            "repeats"=>1UL<<13,
            "queue"=>1UL<<14,
            "phase"=>1UL<<15,
            "origin"=>1UL<<16,
            "forward"=>1UL<<17,
            "graphToken83"=>1UL<<18,
            "state"=>1UL<<19,
            "observe"=>1UL<<20,
            "targets"=>1UL<<21,
            "kind"=>1UL<<22,
            "identity"=>1UL<<23,
            "catalogue"=>1UL<<24,
            "publication_sequence"=>1UL<<25,
            "eventTargets"=>1UL<<26,
            "cursors"=>1UL<<27,
            "peers"=>1UL<<28,
            "sourceKey"=>1UL<<29,
            "flags"=>1UL<<30,
            "key"=>1UL<<31,
            "gsClass"=>1UL<<32,
            _=>0,
        };
        if(fields is null){Legacy(value,fields!);return;}
        ulong expected=0;
        foreach(string name in fields)
        {
            ulong word=Word(name);
            if(word==0||(expected&word)!=0){Legacy(value,fields);return;}
            expected|=word;
        }
        ulong seen=0;bool unique=true;
        foreach(var property in value.EnumerateObject())
        {
            ulong word=Word(property.Name);
            if(word==0||(seen&word)!=0)unique=false;
            seen|=word;
        }
        if(!unique||seen!=expected)
            throw new InvalidDataException("Malformed source query fields.");
        static void Legacy(JsonElement value,string[] fields)
        {
            if(value.ValueKind!=JsonValueKind.Object||value.EnumerateObject().Select(p=>p.Name).Distinct(StringComparer.Ordinal).Count()!=fields.Length||
                !value.EnumerateObject().Select(p=>p.Name).ToHashSet(StringComparer.Ordinal).SetEquals(fields)||value.EnumerateObject().Count()!=fields.Length)
                throw new InvalidDataException("Malformed source query fields.");
        }
    }
    private static NativeSignalQueryState83.Data QueryState83(JsonElement state)
    {
        QueryFields83(state,"done","initial","registered","direction","flipped","edge","coordinateWord","distanceWord","maximumWord","current","selected","node","visits","repeats","queue");
        return JsonSerializer.Deserialize<NativeSignalQueryState83.Data>(state)??throw new InvalidDataException("Missing source query cursor.");
    }
    private readonly NativeSignalQueryGraphTransport83 signalQueryGraphTransport83=new();
    private readonly NativeSignalQueryGraphBody83 signalQueryGraphBody83=new();
    private object ApplyNativeSignalQueries83(JsonElement arguments)
    {
        try{return ApplyNativeSignalQueryRequest83(arguments);}
        catch{signalQueryGraphTransport83.Reset();signalQueryGraphBody83.Reset();throw;}
    }
    private static string? QueryGraphToken83(JsonElement value)
    {
        if(value.ValueKind==JsonValueKind.Null)return null;
        if(value.ValueKind!=JsonValueKind.String||value.GetString() is not{} token||token.Length is 0 or >128)
            throw new InvalidDataException("Malformed source query graph transport token.");
        return token;
    }
    private object QueryGraphReply83(TrainSim world,string? token,Dictionary<string,object?> result)
    {
        if(nativeTrackGraph is not{} graph)
        {signalQueryGraphTransport83.Reset();signalQueryGraphBody83.Reset();result.Add("graph",null);return result;}
        using var graphCost83=NativeCallbackCost83.Begin();
        graphCost83?.Identify("graphreply83",default);
        string complete=signalQueryGraphBody83.Complete(this,_proc,_stdin,world,graph,graphCost83 is null?null:graphCost83.Mark);
        var reply=signalQueryGraphTransport83.Prepare(this,_proc,_stdin,world,graph,graph.WorldIdentity,complete,token);
        graphCost83?.Mark("transport");
        if(reply.Graph is{} body)result.Add("graph",body);
        result.Add("graphTransport83",new{schema="source-query-full-graph83/1",mode=reply.Same?"same":"full",token=reply.Token});
        return result;
    }
    private object ApplyNativeSignalQueryRequest83(JsonElement arguments)
    {
        string phase=arguments.GetProperty("phase").GetString()??"";
        if(phase=="validate-snapshot")return ValidateNativeSignalQuerySnapshot83(arguments);
        var world=NativeServiceWorld??throw new InvalidOperationException("Source query has no installed native world.");
        if(phase=="begin")
        {
            bool negotiated=arguments.TryGetProperty("graphToken83",out var witness);
            QueryFields83(arguments,negotiated?["phase","origin","forward","graphToken83"]:["phase","origin","forward"]);
            string? token=negotiated?QueryGraphToken83(witness):null;
            var state=world.BeginSignalQuery83(arguments.GetProperty("origin").GetString()??"",arguments.GetProperty("forward").GetBoolean());
            nativeTrackGraph=world.SourceTrackGraph;
            if(!negotiated){signalQueryGraphTransport83.Reset();signalQueryGraphBody83.Reset();return new{status="Begun",state,catalogue=world.SignalQueryCatalogue83(),graph=NativeTrackGraphPayload()};}
            return QueryGraphReply83(world,token,new(){["status"]="Begun",["state"]=state,["catalogue"]=world.SignalQueryCatalogue83()});
        }
        if(phase=="next")
        {
            bool negotiated=arguments.TryGetProperty("graphToken83",out var witness);
            QueryFields83(arguments,negotiated?["phase","state","observe","graphToken83"]:["phase","state","observe"]);
            string? token=negotiated?QueryGraphToken83(witness):null;
            var result=world.AdvanceSignalQuery83(QueryState83(arguments.GetProperty("state")),arguments.GetProperty("observe").GetBoolean());
            nativeTrackGraph=world.SourceTrackGraph;
            if(!negotiated){signalQueryGraphTransport83.Reset();signalQueryGraphBody83.Reset();return new{status="Advanced",result.state,result.found,result.peer,result.observations,graph=NativeTrackGraphPayload()};}
            return QueryGraphReply83(world,token,new(){["status"]="Advanced",["state"]=result.state,["found"]=result.found,["peer"]=result.peer,["observations"]=result.observations});
        }
        if(phase=="publication-targets")
        {
            QueryFields83(arguments,"phase","targets");
            var rows=arguments.GetProperty("targets").EnumerateArray().Select(row=>
            {
                QueryFields83(row,"kind","identity");
                return world.ResolveSignalQueryPublication83(row.GetProperty("kind").GetString()??"",row.GetProperty("identity").GetUInt32());
            }).ToArray();
            return new{status="Validated",targets=rows};
        }
        if(phase=="facing")
        {
            QueryFields83(arguments,"phase","state");
            return new{status="Observed",value=world.ReadSignalQueryFacing83(QueryState83(arguments.GetProperty("state")))};
        }
        throw new InvalidDataException("Unknown source query operation.");
    }
    private static bool SameQueryJson83(JsonElement a,JsonElement b)
    {
        if(a.ValueKind!=b.ValueKind)return false;
        if(a.ValueKind==JsonValueKind.Object)
        {
            var left=a.EnumerateObject().ToArray();var right=b.EnumerateObject().ToArray();
            return left.Length==right.Length&&left.Select(p=>p.Name).Distinct().Count()==left.Length&&right.Select(p=>p.Name).Distinct().Count()==right.Length&&
                left.All(p=>b.TryGetProperty(p.Name,out var value)&&SameQueryJson83(p.Value,value));
        }
        if(a.ValueKind==JsonValueKind.Array)return a.GetArrayLength()==b.GetArrayLength()&&a.EnumerateArray().Zip(b.EnumerateArray()).All(p=>SameQueryJson83(p.First,p.Second));
        if(a.ValueKind==JsonValueKind.String)return a.GetString()==b.GetString();
        if(a.ValueKind==JsonValueKind.Number)return a.TryGetUInt64(out ulong x)&&b.TryGetUInt64(out ulong y)?x==y:a.GetRawText()==b.GetRawText();
        return true;
    }
    private object ValidateNativeSignalQuerySnapshot83(JsonElement arguments)
    {
        QueryFields83(arguments,"phase","catalogue","publication_sequence","eventTargets","cursors","peers");
        SceneAssets assets;IReadOnlyDictionary<string,uint> ids;IEnumerable<uint> contexts;IEnumerable<(string Key,uint Id)> cars;
        ulong acknowledged,sequence;int version;string scope;AuthoredRouteData source;
        if(ActiveSignalQueryRestoreContext83 is{} candidate)
        {
            var doc=candidate.Doc;var native=doc.Native??throw new InvalidDataException("Source query candidate has no native owner.");
            NativeSignalQueryTransportValidation83.Validate(doc);
            var transport=doc.SignalQueryTransport83??throw new InvalidDataException("Active source query has no candidate publication carrier.");
            assets=candidate.Assets;ids=native.World.ObjectIdentities;version=native.PhysicalContacts?.Registry?.Version??1;
            contexts=native.World.TrackGraph?.Lines.Select(l=>l.Identity)??[];
            cars=native.Vehicles.Select(v=>(v.Id,v.NativeIdentity));acknowledged=transport.Acknowledged;sequence=transport.Sequence;scope="detached-session-candidate";
        }
        else
        {
            // This branch is ONLY the deliberate VM-only checkpoint API over
            // this same live physical timeline. It is not a fresh candidate.
            var world=NativeServiceWorld??throw new InvalidOperationException("VM-only query restore has no current physical world.");
            var live=world.ReadSignalQueryValidation83();assets=live.Assets;ids=live.Identities;version=live.Version;
            contexts=live.Contexts;cars=live.Cars;acknowledged=live.Acknowledged;sequence=live.Sequence;scope="live-vm-only";
        }
        source=assets.AuthoredRoute??throw new InvalidDataException("Source query candidate has no exact authored topology.");
        var expected=NativeSignalQueryObjects83.Catalogue(assets,version,ids,true);
        using var expectedJson=JsonDocument.Parse(JsonSerializer.Serialize(expected));
        if(!SameQueryJson83(expectedJson.RootElement,arguments.GetProperty("catalogue")))
            throw new InvalidDataException("Saved query catalogue differs from the actual candidate source identities/content.");
        ulong applied=arguments.GetProperty("publication_sequence").GetUInt64();
        if(applied<acknowledged||applied>sequence)throw new InvalidDataException("Saved query sequence is outside its candidate transport.");
        var contextIds=contexts.ToHashSet();var carRows=cars.ToDictionary(c=>c.Key,c=>(c.Id,NativeAuthoredClassification.VehicleWord),StringComparer.Ordinal);
        var placements=NativeSignalQuerySources83.Placements(assets,version);
        var physical=new Dictionary<string,(uint,ulong)>(StringComparer.Ordinal);
        foreach(var p in placements)
        {
            if(ids.TryGetValue(p.Id,out uint id))physical.Add(p.Id,(id,p.Classification));
            // A pending boundary cursor carries an exact original source key,
            // while its primary Map ledger ID is admitted lazily only when a
            // native owner needs it. Detached validation never allocates IDs.
            else if((p.Classification&0x20000)==0)
                throw new InvalidDataException("Candidate source record has no exact identity.");
        }
        foreach(var car in carRows)physical.Add(car.Key,car.Value);
        foreach(var aux in expected.auxiliaries)physical.Add(aux.key,(aux.identity,aux.flags));
        // Junction primary keys are exact original bOnj aliases. They are
        // lazily admitted and need not exist in a historical inactive save.
        var names=NativeMapNameSource.Load(Path.Combine(assets.AssetsDir,"maps",assets.MapId));
        foreach(var pair in ids)
            if(!physical.ContainsKey(pair.Key)&&names.TryActor("route:"+pair.Key,out var name)&&name.Family==NativeMapNameFamily.Junction)
                physical.Add(pair.Key,(pair.Value,0x0000000982024b05UL));
        var seen=new HashSet<(string,uint)>();
        foreach(var target in arguments.GetProperty("eventTargets").EnumerateArray())
        {
            QueryFields83(target,"kind","identity","sourceKey","flags");string kind=target.GetProperty("kind").GetString()??"";uint id=target.GetProperty("identity").GetUInt32();
            if(id is 0 or uint.MaxValue||!seen.Add((kind,id)))throw new InvalidDataException("Duplicate/dangling saved query event target.");
            if(kind=="context")
            {
                if(!contextIds.Contains(id)||target.GetProperty("sourceKey").ValueKind!=JsonValueKind.Null||target.GetProperty("flags").ValueKind!=JsonValueKind.Null)
                    throw new InvalidDataException("Saved query context is not its candidate GraphLine.");
            }
            else
            {
                string key=target.GetProperty("sourceKey").GetString()??"";ulong flags=target.GetProperty("flags").GetUInt64();
                if(!physical.TryGetValue(key,out var row)||row.Item1!=id||row.Item2!=flags||kind!=((flags&1)!=0?"object":(flags&0x100000)!=0?"classified":""))
                    throw new InvalidDataException("Saved query event target is not its candidate physical source owner.");
            }
        }
        var peerKeys=new HashSet<string>(StringComparer.Ordinal);
        foreach(var peer in arguments.GetProperty("peers").EnumerateArray())
        {
            QueryFields83(peer,"key","identity","kind","gsClass","flags");
            string key=peer.GetProperty("key").GetString()??"";uint id=peer.GetProperty("identity").GetUInt32();ulong flags=peer.GetProperty("flags").GetUInt64();
            string kind=peer.GetProperty("kind").GetString()??"";string? cls=peer.GetProperty("gsClass").GetString();
            if(!peerKeys.Add(key)||!physical.TryGetValue(key,out var row)||row.Item1!=id||row.Item2!=flags)
                throw new InvalidDataException("Saved raw GetObject peer has a foreign/dangling physical source identity.");
            string expectedKind;string? expectedClass;
            if(carRows.ContainsKey(key)){expectedKind="vehicle";expectedClass=null;}
            else if(expected.auxiliaries.SingleOrDefault(a=>a.key==key)is{}aux){expectedKind="auxiliary";expectedClass=aux.gsClass;}
            else if((flags&0x20000)!=0){expectedKind="junction";expectedClass="Junction";}
            else
            {
                expectedKind=key.StartsWith("speedboard:",StringComparison.Ordinal)?"board":"route";
                expectedClass=(flags&0x1000)!=0?"Signal":(flags&0x14000)==0x14000?"TrackMark":(flags&0x4000)!=0?"Trigger":"Trackside";
            }
            if(kind!=expectedKind||cls!=expectedClass)throw new InvalidDataException("Saved raw GetObject class view differs from its original native family.");
        }
        var objects=placements.Select(p=>p.Id).Concat(carRows.Keys).Concat(expected.auxiliaries.Select(a=>a.key)).ToHashSet(StringComparer.Ordinal);
        foreach(var cursor in arguments.GetProperty("cursors").EnumerateArray())
            _=NativeSignalQueryState83.Decode(QueryState83(cursor),source,objects);
        return new{status="Validated",scope};
    }
}

// One desktop response witness. This never owns native clocks, identities,
// mutable graph decisions or query results; every caller supplies fresh JSON.
internal sealed class NativeSignalQueryGraphTransport83
{
    internal sealed record Reply(bool Same,string Token,JsonElement? Graph);
    private sealed record Entry(object Host,object? Process,object? Input,object World,object Graph,uint Identity,string Json,string Token);
    private Entry? last;
    private string incarnation=Guid.NewGuid().ToString("N");
    private ulong generation;
    internal void Reset()=>last=null;
    internal Reply Prepare(object host,object? process,object? input,object world,object graph,uint identity,string complete,string? acknowledged)
    {
        var previous=last;
        if(previous is not null&&acknowledged==previous.Token&&ReferenceEquals(host,previous.Host)&&
            ReferenceEquals(process,previous.Process)&&ReferenceEquals(input,previous.Input)&&ReferenceEquals(world,previous.World)&&
            ReferenceEquals(graph,previous.Graph)&&identity==previous.Identity&&StringComparer.Ordinal.Equals(complete,previous.Json))
            return new(true,previous.Token,null);
        if(generation==ulong.MaxValue){incarnation=Guid.NewGuid().ToString("N");generation=0;}
        string token=incarnation+":"+(++generation).ToString(System.Globalization.CultureInfo.InvariantCulture);
        using var doc=JsonDocument.Parse(complete);
        if(doc.RootElement.ValueKind!=JsonValueKind.Object)throw new InvalidDataException("Query graph transport requires a complete actual graph.");
        var body=doc.RootElement.Clone();
        last=new(host,process,input,world,graph,identity,complete,token);
        return new(false,token,body);
    }
}
