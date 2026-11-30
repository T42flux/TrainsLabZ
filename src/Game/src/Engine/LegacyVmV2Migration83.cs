namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;

    /// <summary>Detached, non-executable migration of the frozen v2 registration
    /// boundary. Whole Window adoption requires separate converters for every
    /// actual host participant; this API never fills missing owners from startup.</summary>
    public static class LegacyVmV2Migration83
    {
        public const string ArchiveSchema = "trainzlab-legacy-v2-registration/1";
        public sealed record Archive83(string ProducerVmSha256,string SnapshotSha256,string VmJson);
        public sealed record Timeline83(double Clock);
        public sealed record Profile83(string Id,string Kuid,string SourceSha256,string DataSha256,
            bool Bound,bool Active,bool ReadyToActivate,int Initialized,int RuleCount);
        public sealed class Node83
        {
            public int Id {get;}
            public string Kind {get;}
            internal JsonElement Raw {get;}
            internal Node83(int id,JsonElement raw) {Id=id;Raw=raw;Kind=raw.GetProperty("type").GetString()!;}
        }
        public sealed class Graph83 : IDisposable
        {
            private readonly JsonDocument document;
            private readonly Node83[] nodes;
            public object HostSentinel {get;}=new();
            public JsonElement Document=>document.RootElement;
            public IReadOnlyList<Node83> Nodes=>Array.AsReadOnly(nodes);
            public Node83 Root {get;}
            internal Graph83(string text)
            {
                document=JsonDocument.Parse(text,new(){MaxDepth=256});
                try
                {
                    if(Document.GetProperty("schema").GetString()!="gsl-vm-statics/v2")Fail("schema");
                    var raw=Document.GetProperty("nodes");
                    if(raw.ValueKind!=JsonValueKind.Array||raw.GetArrayLength()>65536)Fail("nodes.bounds");
                    nodes=raw.EnumerateArray().Select((n,i)=>new Node83(i,n)).ToArray();
                    foreach(var n in nodes)Validate(n);
                    Root=Resolve(Document.GetProperty("root")) as Node83??throw new InvalidDataException("legacy-v2: root.ref");
                    if(Root.Kind!="dict")Fail("root.type");
                }
                catch {document.Dispose();throw;}
            }
            public object? Resolve(JsonElement value)
            {
                switch(value.ValueKind)
                {
                    case JsonValueKind.Null:return null;
                    case JsonValueKind.True:return true;
                    case JsonValueKind.False:return false;
                    case JsonValueKind.String:return value.GetString();
                    case JsonValueKind.Number:
                        if(value.TryGetInt64(out long integer))return integer;
                        double number=value.GetDouble();if(!double.IsFinite(number))Fail("nonfinite");return number;
                    case JsonValueKind.Object:
                        var properties=value.EnumerateObject().ToArray();
                        if(properties.Length==1&&properties[0].Name=="host"&&properties[0].Value.ValueKind==JsonValueKind.True)return HostSentinel;
                        if(properties.Length!=1||properties[0].Name!="ref"||!properties[0].Value.TryGetInt32(out int id)||id<0||id>=nodes.Length)Fail("graph.ref");
                        return nodes[value.GetProperty("ref").GetInt32()];
                    default:throw new InvalidDataException("legacy-v2: value.tag");
                }
            }
            public Node83 Node(object? value,string kind)=>value is Node83 n&&n.Kind==kind?n:throw new InvalidDataException("legacy-v2: expected "+kind);
            public object? Field(Node83 node,string key)
            {
                if(!node.Raw.GetProperty("fields").TryGetProperty(key,out var encoded))Fail("node.field."+key);
                return Resolve(encoded);
            }
            public IReadOnlyList<object?> Items(Node83 node)=>node.Raw.GetProperty("items").EnumerateArray().Select(Resolve).ToArray();
            public IReadOnlyList<(object? Key,object? Value)> Pairs(Node83 node)=>node.Raw.GetProperty("items").EnumerateArray().Select(p=>(Resolve(p[0]),Resolve(p[1]))).ToArray();
            public object? Get(Node83 node,string key)
            {
                var rows=Pairs(node).Where(p=>p.Key is string s&&s==key).ToArray();
                if(rows.Length!=1)Fail("dict.field."+key);return rows[0].Value;
            }
            private void Validate(Node83 node)
            {
                string[]? fields=node.Kind switch
                {
                    "GSObject"=>"class_name members data is_a refs router_id props handlers sniffs asset core".Split(' '),
                    "GSString"=>"value refs".Split(' '),"GSArray"=>"items is_ref class_name refs".Split(' '),
                    "GSMessage"=>"major minor src dst payload delay refs".Split(' '),"ClassRef"=>new[]{"name"},
                    "Placed"=>"obj edge t kind facing meta train".Split(' '),
                    "HostSearch"=>"host events i cur origin_edge origin_t direction exhausted start_dist observer".Split(' '),
                    "Frame"=>"slots stack this pc thread".Split(' '),
                    "GSThread"=>"id name owner frames state sleep_remaining wait_table pending_msg wait_target result trace".Split(' '),
                    "list" or "tuple" or "set" or "dict"=>null,
                    _=>throw new InvalidDataException("legacy-v2: node.type."+node.Kind),
                };
                if(fields is not null)
                {
                    var saved=node.Raw.GetProperty("fields");
                    if(!saved.EnumerateObject().Select(p=>p.Name).Order().SequenceEqual(fields.Order()))Fail("node.slots."+node.Kind);
                    foreach(var field in saved.EnumerateObject())_=Resolve(field.Value);
                    if(node.Kind=="Frame"&&(!Document.GetProperty("libraries").TryGetProperty(node.Raw.GetProperty("library").GetString()!,out _)||node.Raw.GetProperty("index").GetInt32()<0))Fail("frame.library/index");
                }
                else if(node.Kind=="dict")
                {
                    var keys=new HashSet<string>(StringComparer.Ordinal);
                    foreach(var pair in node.Raw.GetProperty("items").EnumerateArray())
                    {
                        if(pair.ValueKind!=JsonValueKind.Array||pair.GetArrayLength()!=2)Fail("dict.pair");
                        _=Resolve(pair[0]);_=Resolve(pair[1]);
                        if(!keys.Add(pair[0].GetRawText()))Fail("dict.duplicate-key");
                    }
                }
                else foreach(var item in node.Raw.GetProperty("items").EnumerateArray())_=Resolve(item);
            }
            public void Dispose()=>document.Dispose();
        }
        public sealed class Prepared83 : IDisposable
        {
            public Graph83 Graph {get;}
            public Profile83 Profile {get;}
            public Timeline83 Timeline {get;}
            public Archive83 Archive {get;}
            // The original outer document is retained byte-for-byte. This API
            // never rewrites car/driver/native identities or application state.
            public string OriginalSnapshotJson {get;}
            public CompiledSessionRuntime83.Checkpoint83 Sessions {get;}
            public IReadOnlyList<DriverAssignment> Drivers {get;}
            public InProcessDriverPlayerState83[] Players {get;}
            internal Prepared83(Graph83 graph,Profile83 profile,Timeline83 timeline,Archive83 archive,string original,CompiledSessionRuntime83.Checkpoint83 sessions,DriverAssignment[] drivers,InProcessDriverPlayerState83[] players)
            {Graph=graph;Profile=profile;Timeline=timeline;Archive=archive;OriginalSnapshotJson=original;Sessions=sessions;Drivers=Array.AsReadOnly(drivers);Players=players;}
            public void Dispose()=>Graph.Dispose();
        }
        private static void Fail(string path)=>throw new InvalidDataException("legacy-v2: "+path);
        private static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        private static long Integer(object? value,string path)=>value is long n?n:throw new InvalidDataException("legacy-v2: integer."+path);
        private static bool Boolean(object? value,string path)=>value is bool b?b:throw new InvalidDataException("legacy-v2: boolean."+path);
        private static string Text(object? value,string path)=>value as string??throw new InvalidDataException("legacy-v2: string."+path);
        public static Prepared83 PrepareRegistration(string snapshotJson,string producerVmSha256,
            string expectedSnapshotSha256,IReadOnlyDictionary<string,string> expectedLibraries,
            CompiledSessionCatalog83 catalog)
        {
            if(Hash(snapshotJson)!=expectedSnapshotSha256)Fail("snapshot.sha256");
            if(producerVmSha256.Length!=64||producerVmSha256.Any(c=>!Uri.IsHexDigit(c)))Fail("producer.sha256");
            using var outer=JsonDocument.Parse(snapshotJson,new(){MaxDepth=256});
            string vmText=outer.RootElement.GetProperty("vmStatics").GetString()??throw new InvalidDataException("legacy-v2: vmStatics");
            var graph=new Graph83(vmText);
            try
            {
                var vm=graph.Document;var identity=vm.GetProperty("identity");var savedIdentity=outer.RootElement.GetProperty("identity");
                if(identity.GetProperty("mapId").GetString()!=savedIdentity.GetProperty("mapId").GetString())Fail("identity.mapId");
                double clock=vm.GetProperty("clock").GetDouble();
                if(!double.IsFinite(clock)||clock<0||clock!=outer.RootElement.GetProperty("simClock").GetDouble()||Convert.ToDouble(graph.Get(graph.Root,"clock"))!=clock)Fail("clock");
                var libraries=vm.GetProperty("libraries").EnumerateObject().ToArray();
                if(libraries.Length==0||libraries.Length!=expectedLibraries.Count||libraries.Any(p=>!expectedLibraries.TryGetValue(p.Name,out string? sha)||p.Value.GetString()!=sha))Fail("libraries.sha256");
                var host=graph.Node(graph.Get(graph.Root,"host"),"dict");
                var profileNode=graph.Node(graph.Get(host,"session_profile"),"dict");
                string S(string key)=>Text(graph.Get(profileNode,key),"profile."+key);
                bool B(string key)=>Boolean(graph.Get(profileNode,key),"profile."+key);
                int I(string key)=>checked((int)Integer(graph.Get(profileNode,key),"profile."+key));
                var profile=new Profile83(S("profileId"),S("kuid"),S("sourceSha256"),S("dataSha256"),B("bound"),B("active"),B("readyToActivate"),I("initialized"),I("ruleCount"));
                var selected=identity.GetProperty("selectedProfile");
                if(profile.Kuid!=savedIdentity.GetProperty("sessionKuid").GetString()||profile.Kuid!=selected.GetProperty("kuid").GetString()||profile.SourceSha256!=selected.GetProperty("sourceSha256").GetString()||profile.DataSha256!=selected.GetProperty("dataSha256").GetString())Fail("identity.selectedProfile");
                if(!catalog.SessionMap.TryGetValue(profile.Id,out var entry)||entry.SourceSha256!=profile.SourceSha256||entry.DataSha256!=profile.DataSha256||entry.RuleCount!=profile.RuleCount)Fail("catalog.profile");
                if(!profile.Bound||profile.Active||profile.ReadyToActivate||profile.Initialized!=profile.RuleCount)Fail("profile.not-inactive-initialized");
                // A false 'active' summary alone does not establish no lifecycle.
                // Later legacy writers add activation/lifecycleStarted explicitly.
                var summary=graph.Pairs(profileNode);
                if(summary.Any(p=>p.Key is string s&&(s=="activation"||s=="lifecycleStarted")))Fail("profile.activation-present");
                foreach(string key in new[]{"threads","queue"})
                    if(graph.Items(graph.Node(graph.Get(graph.Root,key),"list")).Count!=0)Fail(key+".semantic-converter-required");
                if(graph.Nodes.Any(n=>n.Kind is "Frame" or "GSThread"))Fail("disconnected-coroutine.semantic-converter-required");
                var rules=graph.Pairs(graph.Node(graph.Get(host,"session_rule_objs"),"dict"));
                if(rules.Count!=entry.RuleCount)Fail("rules.population");
                foreach(var pair in rules)
                {
                    int index=checked((int)Integer(pair.Key,"rule.index"));var rule=entry.Rule(index);
                    var obj=graph.Node(pair.Value,"GSObject");var data=graph.Node(graph.Field(obj,"data"),"dict");
                    if(rule is null||Text(graph.Field(obj,"class_name"),"rule.class")!=rule.ScriptClass||
                        Integer(graph.Get(data,"source_rule_index"),"source_rule_index")!=index||
                        Integer(graph.Get(data,"source_rule_record_id"),"source_rule_record_id")!=rule.RecordId||
                        Integer(graph.Get(data,"native_manager_index"),"native_manager_index")!=rule.NativeManagerIndex||
                        Text(graph.Get(data,"host_key"),"rule.host_key")!="session-rule:"+profile.Id+":"+rule.NativeManagerIndex)Fail("rule.identity");
                    var members=graph.Node(graph.Field(obj,"members"),"dict");
                    if(!graph.Pairs(members).Any(p=>p.Key is long slot&&slot==13&&p.Value is long state&&state==1))Fail("rule.paused-state13");
                    var children=graph.Items(graph.Node(graph.Get(data,"behavior_children"),"list"));
                    var expected=rule.Children.Select(i=>rules.Single(p=>p.Key is long n&&n==i).Value).ToArray();
                    if(!children.SequenceEqual(expected))Fail("rule.children-aliases");
                    object? parent=graph.Get(data,"behavior_parent");
                    if(rule.Parent is int pi?!ReferenceEquals(parent,rules.Single(p=>p.Key is long n&&n==pi).Value):parent is not null)Fail("rule.parent-alias");
                }
                // The old outer application driver and its VM queue are two
                // independent serialized joins. Preserve absence of later player
                // and script-instance identities; never promote by asset KUID.
                var driverRows=outer.RootElement.GetProperty("trains").EnumerateArray()
                    .Select(t=>t.TryGetProperty("driver",out var d)?d:default)
                    .Where(d=>d.ValueKind==JsonValueKind.Object)
                    .Concat(outer.RootElement.GetProperty("unassignedDrivers").EnumerateArray()).ToArray();
                var driverPairs=graph.Pairs(graph.Node(graph.Get(host,"driver_objs"),"dict"));
                var drivers=new List<DriverAssignment>();var driverKeys=new HashSet<string>(StringComparer.Ordinal);
                foreach(var row in driverRows)
                {
                    if(!row.TryGetProperty("sourceVmOwned",out _)||!row.TryGetProperty("kuid",out _)||!row.TryGetProperty("commands",out _))Fail("driver.required-serialized-fields");
                    var driver=JsonSerializer.Deserialize<DriverAssignment>(row.GetRawText(),new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("legacy-v2: driver.null");
                    if(!driverKeys.Add(driver.IdentityKey))Fail("driver.identity.duplicate");
                    var joined=driverPairs.Where(p=>p.Key is string s&&s=="driver:"+driver.IdentityKey).ToArray();
                    if(joined.Length!=1)Fail("driver.vm-join");
                    var obj=graph.Node(joined[0].Value,"GSObject");var data=graph.Node(graph.Field(obj,"data"),"dict");
                    var queue=graph.Node(graph.Get(data,"queue"),"dict");
                    if(Text(graph.Get(data,"host_key"),"driver.host_key")!="driver:"+driver.IdentityKey||Text(graph.Get(data,"kuid"),"driver.kuid")!=driver.Kuid||
                        Text(graph.Get(queue,"Kuid"),"driver.queue.Kuid")!=driver.Kuid||
                        Text(graph.Get(queue,"Name"),"driver.queue.Name")!=driver.Name||
                        Boolean(graph.Get(queue,"SourceVmOwned"),"driver.queue.SourceVmOwned")!=driver.SourceVmOwned||
                        graph.Get(queue,"InstanceKey") as string!=driver.InstanceKey||
                        graph.Get(queue,"VehicleKey") as string!=driver.VehicleKey||
                        Boolean(graph.Get(queue,"Running"),"driver.queue.Running")!=driver.Running||
                        Boolean(graph.Get(queue,"Repeat"),"driver.queue.Repeat")!=driver.Repeat||
                        Integer(graph.Get(queue,"Index"),"driver.queue.Index")!=driver.Index)Fail("driver.queue.outer-join");
                    if(driver.Running||driver.Commands.Count!=0||driver.WaitUntil is not null||driver.Refusal is not null||
                        graph.Items(graph.Node(graph.Get(queue,"Commands"),"list")).Count!=0||graph.Get(queue,"WaitUntil") is not null||graph.Get(queue,"Refusal") is not null)Fail("driver.active-queue.semantic-converter-required");
                    var location=graph.Node(graph.Get(data,"location"),"GSObject");var locationData=graph.Node(graph.Field(location,"data"),"dict");
                    if(Text(graph.Get(locationData,"host_key"),"driver.location")!="vehicle:"+driver.VehicleKey)Fail("driver.location.outer-join");
                    drivers.Add(driver);
                }
                if(!driverPairs.Select(p=>p.Key as string).SequenceEqual(drivers.Select(d=>"driver:"+d.IdentityKey)))Fail("driver.enumeration");
                var canonical=drivers.ToDictionary(d=>d.IdentityKey,StringComparer.Ordinal);
                NativeDriverPlayerOwner78.ValidateCheckpoint(canonical,vmText);
                var players=NativeDriverPlayerOwner78.CaptureCompiledCheckpoint(drivers);
                NativeDriverPlayerOwner78.ValidateCompiledCheckpoint(canonical,players);
                // Registration is a target operation, not a replay of historical
                // Init/Pause bodies. The entire initialized object graph remains
                // in Archive; target Rules/activation history remain unstarted.
                using var target=new CompiledSessionRuntime83(new CompiledSessionHostServices83{ClockProvider=()=>clock},catalog);
                if(!target.TryRegister(profile.Id))Fail("target.registration");
                var converted=target.CaptureCheckpoint83();
                return new(graph,profile,new(clock),new(producerVmSha256,expectedSnapshotSha256,vmText),snapshotJson,converted,drivers.ToArray(),players);
            }
            catch {graph.Dispose();throw;}
        }
    }
}
