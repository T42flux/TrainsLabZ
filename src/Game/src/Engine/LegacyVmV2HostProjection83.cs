namespace TrainzLab.Engine
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Security.Cryptography;
    using System.Text;
    using System.Text.Json;
    using OpenTK.Mathematics;
    using Graph=LegacyVmV2Migration83.Graph83;
    using Node=LegacyVmV2Migration83.Node83;

    /// <summary>Data adapters for the inactive v2 boundary. Recoveries and new
    /// implementation-epoch fields are explicitly different. No owner is filled
    /// from Capture() on an unrelated host, and no source rule is resumed here.</summary>
    public static class LegacyVmV2HostProjection83
    {
        public const string SupportedSnapshotSha256="841ba01c129a76fe9162ef2182849e8eacbdf811a6258c345bb04fb2f58f6f08";
        public sealed record SignalIdentity83(int Index,string Kuid,string[] Records,string HostKey);
        public sealed record ObjectIdentity83(int Index,string Kind,string VmKey,int? Node);
        public sealed record SavedValue83(int? Reference,string Kind,JsonElement Scalar);
        public sealed record InitializedObject83(int Node,string ClassName,string? HostKey,int? RouterId,
            Dictionary<string,SavedValue83> Members,Dictionary<int,SavedValue83> Slots,Dictionary<string,SavedValue83> DynamicMembers);
        public sealed record QuickDrive83(int Node,int BrowserNode,int HandlerNode,int TimeHour,int TimeMinutes,int TimeRate,
            bool DefaultDcc,int Derailment,bool LockControls,bool LockDerailment,int DriverUnits,bool Touch,
            int X,int Y,int Width,int Height,int MinimumWidth,int MaximumWidth,string Page,bool FirstShow,int MainBrowser,
            int SavedListNode,int RouteListNode,string ListName,int Mode,bool Reopen);
        public sealed record Gcl83(int Node,int CurrentList,int NextId,int TabIndex,int InsertMode,int InsertPosition,
            int DisplayMode,int ConsistTop,int VehiclePage,int ListsNode,int NamesNode,int PagesNode,int PropertiesNode,
            int GroupNode,string GroupPage,int HandlersNode,int PageHandlersNode);
        public sealed record HostOutput83(GslSignalState[] States,Dictionary<int,GslNativeSignalSchedule> Schedules,
            GslCrossingState[] Crossings,GslLeverState[] Levers);
        public sealed record CrossingSaved83(int Index,bool Automatic,int State);
        public sealed record OriginalSignal83(CompiledSignalRuntime83.SlotCheckpoint83 Slot,int ObjectNode,int ObserverOrder,
            bool Fresh,int Errors,int[] ObservedObjects,int[] Observers);
        public sealed record NativeBoundary83(string OriginalNativeSha256,int Population,double Clock,
            ulong OldPostedPrefix,ulong NewPostedPrefix,ulong NewAcknowledged,string CandidateOccupancySignature,
            int AdmittedSignalScope,string CandidateRegistrySha256);
        public sealed record NewEpoch83(string Kind,double BornAtClock,ulong NativeObservedPrefix,string Rule)
        { public static NewEpoch83 Create(NativeBoundary83 b)=>new("new-target-implementation-epoch/1",b.Clock,b.NewPostedPrefix,
            "No retrospective source steps, activity, observations or awards; counters are target-epoch diagnostics, not recovered history."); }
        public sealed record Projection83(HostOutput83 Output,OriginalSignal83[] Signals,QuickDrive83 QuickDrive,Gcl83 Gcl,
            InitializedObject83[] Initialized,JsonElement OriginalProfile,Dictionary<int,uint> Consists,
            Dictionary<string,double> CleanupDelays,CrossingSaved83[] CrossingOwners,ulong OldPostedPrefix,ulong OldTriggerPrefix,int BrowserCount,string NativeSha256,string LayoutSha256)
        {
            public InitializedObject83 Object(int node)=>Initialized.Single(o=>o.Node==node);
            public SavedValue83 ReadMember(int node,string name)=>Object(node).Members.TryGetValue(name,out var value)?value:
                throw new InvalidDataException("Legacy initialized member has no proved slot: "+node+"/"+name);
        }
        /// <summary>Executable access to initialized instances. References resolve
        /// to the original shared graph nodes, not strings/new object instances.
        /// The owning host retains the Prepared83 lifetime through retirement.</summary>
        public sealed class InitializedStore83
        {
            public LegacyVmV2Migration83.Prepared83 Source {get;}
            public Projection83 Projection {get;}
            public string? ClassLayoutJson {get;}
            public string? SourceRegistrationJson {get;}
            public InitializedStore83(LegacyVmV2Migration83.Prepared83 source,Projection83 projection,string? classLayoutJson=null,string? sourceRegistrationJson=null)
            {Source=source;Projection=projection;ClassLayoutJson=classLayoutJson;SourceRegistrationJson=sourceRegistrationJson;}
            public object? Read(int node,string member)
            {var value=Projection.ReadMember(node,member);return value.Reference is int id?Source.Graph.Nodes[id]:Source.Graph.Resolve(value.Scalar);}
            public object? ReadDynamic(int node,string member)
            {var value=Projection.Object(node).DynamicMembers.TryGetValue(member,out var v)?v:throw new InvalidDataException("Original dynamic member absent");return value.Reference is int id?Source.Graph.Nodes[id]:Source.Graph.Resolve(value.Scalar);}
            public IReadOnlyList<object?> Array(int node)
            {var g=Source.Graph;return g.Items(g.Node(g.Field(g.Nodes[node],"items"),"list"));}
            public IReadOnlyList<(object? Key,object? Value)> Soup(int node)
            {var g=Source.Graph;var soup=g.Nodes[node];if(Clazz(g,soup)!="Soup")Fail("Soup receiver");return g.Pairs(g.Node(g.Field(soup,"members"),"dict"));}
            public QuickDrive83 QuickDrive()=>Projection.QuickDrive;
            public Gcl83 ConsistLibrary()=>Projection.Gcl;
        }
        private static readonly JsonSerializerOptions Json=new(CompiledCheckpointValues83.Json){PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
        private static void Fail(string text)=>throw new InvalidDataException("legacy-v2-owner: "+text);
        private static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
        private static long I(object? x)=>x is long i?i:throw new InvalidDataException("legacy-v2-owner: required integer");
        private static double N(object? x)=>x is long i?i:x is double d&&double.IsFinite(d)?d:throw new InvalidDataException("legacy-v2-owner: required number");
        private static bool B(object? x)=>x is bool b?b:x is long i&&i is 0 or 1?i==1:throw new InvalidDataException("legacy-v2-owner: required source bool");
        private static string S(object? x)=>x as string??throw new InvalidDataException("legacy-v2-owner: required string");
        private static object? Optional(Graph g,Node dict,string key)
        {var p=g.Pairs(dict).Where(p=>p.Key is string s&&s==key).ToArray();if(p.Length>1)Fail("duplicate "+key);return p.Length==0?null:p[0].Value;}
        private static string? Key(Graph g,object? reference)
        {if(reference is null)return null;var o=g.Node(reference,"GSObject");return S(g.Get(g.Node(g.Field(o,"data"),"dict"),"host_key"));}
        private static Node Core(Graph g,Node n)=>g.Node(g.Field(n,"core"),"GSObject");
        private static string Clazz(Graph g,Node n)=>S(g.Field(n,"class_name"));
        private static Node Data(Graph g,Node n)=>g.Node(g.Field(n,"data"),"dict");
        private static int[] References(Graph g,object? v)=>v is null?Array.Empty<int>():g.Items(g.Node(v,"list")).Select(x=>g.Node(x,"GSObject").Id).ToArray();
        private static SavedValue83 Value(Graph g,object? v)
        {
            if(v is not Node n)return new(null,"scalar",JsonSerializer.SerializeToElement(v,Json));
            if(n.Kind=="GSString")return new(n.Id,n.Kind,JsonSerializer.SerializeToElement(S(g.Field(n,"value")),Json));
            return new(n.Id,n.Kind,JsonSerializer.SerializeToElement<object?>(null,Json));
        }
        private static object? Member(Graph g,Node n,Dictionary<string,int> names,string key)
        {
            if(!names.TryGetValue(key,out int slot))Fail("layout missing "+Clazz(g,n)+"."+key);
            var p=g.Pairs(g.Node(g.Field(n,"members"),"dict")).Where(p=>p.Key is long i&&i==slot).ToArray();
            if(p.Length!=1)Fail("serialized member missing "+Clazz(g,n)+"."+key);
            object? value=p[0].Value;
            return value is Node s&&s.Kind=="GSString"?g.Field(s,"value"):value;
        }
        private static Dictionary<string,int> FieldNames(JsonElement classes,string type)
        {
            var result=new Dictionary<string,int>(StringComparer.Ordinal);var seen=new HashSet<string>();
            while(classes.TryGetProperty(type,out var c)&&seen.Add(type))
            {
                foreach(var f in c.GetProperty("fields").EnumerateArray())result.TryAdd(f.GetProperty("name").GetString()!,f.GetProperty("slot").GetInt32());
                if(!c.TryGetProperty("parent",out var p)||p.ValueKind!=JsonValueKind.String)break;type=p.GetString()!;
            }
            return result;
        }
        public static Projection83 Recover(LegacyVmV2Migration83.Prepared83 source,string layoutJson,string expectedLayoutSha256,
            SignalIdentity83[] signalIdentities,ObjectIdentity83[] objectIdentities)
        {
            if(source.Archive.SnapshotSha256!=SupportedSnapshotSha256)Fail("No owner recipe for this historical file");
            if(Hash(layoutJson)!=expectedLayoutSha256)Fail("layout identity");
            using var layout=JsonDocument.Parse(layoutJson);var classes=layout.RootElement.GetProperty("classes");
            var g=source.Graph;var host=g.Node(g.Get(g.Root,"host"),"dict");
            var objects=g.Nodes.Where(n=>n.Kind=="GSObject"&&ReferenceEquals(Core(g,n),n)).ToArray();
            Node[] Named(string clazz)=>objects.Where(n=>Clazz(g,n)==clazz).ToArray();
            Node Unique(string clazz){var a=Named(clazz);if(a.Length!=1)Fail("unique "+clazz);return a[0];}
            object? M(Node n,string name)=>Member(g,n,FieldNames(classes,Clazz(g,n)),name);
            var q=Unique("QuickDrive");var qb=g.Node(M(q,"qdBrowser"),"GSObject");var qh=g.Node(M(q,"qdhdl"),"GSObject");
            if(Clazz(g,qb)!="QuickDriveBrowser"||!ReferenceEquals(M(qb,"qd"),q))Fail("QuickDrive Browser backreference");
            var quick=new QuickDrive83(q.Id,qb.Id,qh.Id,(int)I(M(q,"m_timeHour")),(int)I(M(q,"m_timeMins")),(int)I(M(q,"m_timeRate")),
                B(M(q,"m_defaultToDCC")),(int)I(M(q,"m_defaultDerailmentRealism")),B(M(q,"m_lockControlMode")),B(M(q,"m_lockDerailmentRealism")),
                (int)I(M(q,"m_defaultDriverUnits")),B(M(q,"m_isTouchInterface")),(int)I(M(qb,"xpos")),(int)I(M(qb,"ypos")),(int)I(M(qb,"xsize")),(int)I(M(qb,"ysize")),
                (int)I(M(qb,"m_xSizeMin")),(int)I(M(qb,"m_xSizeMax")),S(M(qb,"curPage")),B(M(qb,"m_bIsFirstMainBrowserShow")),(int)I(M(qb,"mainBrowser")),
                g.Node(M(q,"sdbSaved"),"GSArray").Id,g.Node(M(q,"sdbRoute"),"GSArray").Id,S(M(q,"sListName")),(int)I(M(q,"iMode")),B(M(q,"bReopen")));
            if(quick.MainBrowser!=0)Fail("open QuickDrive Browser requires view adapter");
            var lib=Unique("GclLib");var group=g.Node(M(lib,"libgrouphdl"),"GSObject");
            var gcl=new Gcl83(lib.Id,(int)I(M(lib,"curConsistListIndex")),(int)I(M(lib,"nextid")),(int)I(M(lib,"hdlTabCurIndex")),(int)I(M(lib,"InsertMode")),
                (int)I(M(lib,"InsertPosition")),(int)I(M(lib,"DisplayConsistListMode")),(int)I(M(lib,"iPageConsistTop")),(int)I(M(lib,"iPageVehicle")),
                g.Node(M(lib,"consistLists"),"GSArray").Id,g.Node(M(lib,"hdlTabsNames"),"GSArray").Id,g.Node(M(lib,"hdlTabsPages"),"GSArray").Id,g.Node(M(lib,"hdlTabsPropertyNames"),"GSArray").Id,
                group.Id,S(M(group,"pghPageCode")),g.Node(M(group,"handlers"),"GSArray").Id,g.Node(M(group,"pghPageHandlers"),"GSArray").Id);
            // Actual Browser native receivers (not Browser helper objects) are
            // absent. A new helper is not mistaken for a displayed Browser.
            int browserCount=Named("Browser").Length;if(browserCount!=0)Fail("Browser native state needs view adapter");
            var interesting=new HashSet<int>(g.Pairs(g.Node(g.Get(host,"session_rule_objs"),"dict")).Select(p=>g.Node(p.Value,"GSObject").Id));
            foreach(var n in objects.Where(n=>Clazz(g,n) is not("Train" or "Vehicle" or "Signal" or "JunctionBase" or "Trackside" or "TrackMark" or "MapObject" or "Crossing" or "SceneryWithTrack" or "Turntable")))interesting.Add(n.Id);
            var initialized=objects.Where(n=>interesting.Contains(n.Id)).Select(n=>
            {
                var names=FieldNames(classes,Clazz(g,n));var slots=new Dictionary<int,SavedValue83>();var named=new Dictionary<string,SavedValue83>(StringComparer.Ordinal);var dynamic=new Dictionary<string,SavedValue83>(StringComparer.Ordinal);
                foreach(var p in g.Pairs(g.Node(g.Field(n,"members"),"dict")))
                {var value=Value(g,p.Value);if(p.Key is long id){slots.Add(checked((int)id),value);foreach(var name in names.Where(k=>k.Value==id).Select(k=>k.Key))named.Add(name,value);}else if(p.Key is string dynamicKey)dynamic.Add(dynamicKey,value);else Fail("member key type");}
                var d=g.Field(n,"data");string? key=d is Node dict&&dict.Kind=="dict"?Optional(g,dict,"host_key") as string:null;
                var router=g.Field(n,"router_id");return new InitializedObject83(n.Id,Clazz(g,n),key,router is null?null:checked((int)I(router)),named,slots,dynamic);
            }).ToArray();
            var cleanup=new Dictionary<string,double>(StringComparer.Ordinal);
            foreach(var item in g.Pairs(g.Node(g.Get(host,"session_rule_objs"),"dict")))
            {
                var rule=g.Node(item.Value,"GSObject");if(Clazz(g,rule)!="CleanUpDerailedTrains")continue;
                double delay=N(M(rule,"delayTime"));if(delay<0)Fail("cleanup.delayTime");
                // Frozen Init installs handlers even while stateFlags is1;
                // VehicleDerailedHandler posts its real saved delay without an
                // IsPaused test (original library entries0/1). Do not drop it.
                var handlers=g.Pairs(g.Node(g.Field(rule,"handlers"),"dict"));
                if(!handlers.Any(p=>p.Value is string name&&name=="VehicleDerailedHandler"))Fail("cleanup registered handler missing");
                cleanup.Add(source.Profile.Id+":"+I(item.Key),delay);
            }
            var stateRows=g.Items(g.Node(g.Get(g.Root,"signals"),"list"));
            if(signalIdentities.Length!=stateRows.Count||signalIdentities.Select(s=>s.Index).Order().Where((n,i)=>n!=i).Any())Fail("signal registration population/order");
            var signals=new List<OriginalSignal83>();var states=new List<GslSignalState>();var schedules=new Dictionary<int,GslNativeSignalSchedule>();
            foreach(var identity in signalIdentities.OrderBy(s=>s.Index))
            {
                var signal=objects.Single(n=>Clazz(g,n)=="Signal"&&Optional(g,Data(g,n),"host_key")as string==identity.HostKey);
                var data=Data(g,signal);if(S(g.Get(data,"kuid"))!=identity.Kuid)Fail("signal asset identity");
                var old=g.Node(stateRows[identity.Index],"dict");bool decided=B(g.Get(old,"decided"));var colours=g.Items(g.Node(g.Get(old,"colours"),"list"));
                // Frozen EngineSignal.colours is [] or [rgb]; signal_view
                // publishes its first rgb. It is not itself a three-vector.
                if(colours.Count is not(0 or 1))Fail("signal lamp list");
                var rgb=colours.Count==0?Array.Empty<object?>():g.Items(g.Node(colours[0],"list")).ToArray();
                if(rgb.Length is not(0 or 3))Fail("signal colour vector");
                // No decided lamp means no visible RGB. Zero is the typed
                // representation of the original absent colour, not a decision.
                var colour=rgb.Length==0?new float[3]:rgb.Select(c=>checked((float)N(c))).ToArray();
                var schedule=g.Node(g.Get(data,"native_schedule"),"dict");
                uint U(string name)=>checked((uint)I(g.Get(schedule,name)));
                var saved=new GslNativeSignalSchedule{Flags=U("flags"),Pending=checked((int)I(g.Get(schedule,"pending"))),PendingKind=U("pendingKind"),Elapsed=checked((float)N(g.Get(schedule,"elapsed"))),
                    OwnerState=U("ownerState"),OwnerKind=U("ownerKind"),Cache=U("cache"),CachedKind=U("cachedKind")};
                if(saved.Pending< -2||!float.IsFinite(saved.Elapsed))Fail("signal schedule value");
                uint dirty=checked((uint)I(g.Get(data,"native_dirty_word")));
                string? hint=Key(g,Optional(g,data,"autopilot_hint")),junction=Key(g,Optional(g,data,"autopilot_junction"));
                string? hintKind=null;
                if(Optional(g,data,"autopilot_hint")is Node h)
                {
                    var core=Core(g,h);var kind=Optional(g,Data(g,core),"host_kind");
                    hintKind=kind is string declaredKind?declaredKind:Clazz(g,core) switch
                    {"JunctionBase"=>"junction","Signal"=>"signal","Vehicle"=>"vehicle",_=>throw new InvalidDataException("legacy-v2-owner: unmapped hint receiver "+Clazz(g,core))};
                }
                bool home=B(g.Get(data,"is_home")),repeater=B(g.Get(data,"is_repeater"));
                // These two absence laws are the frozen native getters, not
                // guessed lost fields: data.get('is_distant/search_limit')->0.
                bool distant=Optional(g,data,"is_distant")is{}dist&&B(dist),limit=Optional(g,data,"search_limit")is{}lim&&B(lim);
                int state=checked((int)I(g.Get(old,"state")));string reason=S(g.Get(old,"reason"));bool lit=B(g.Get(old,"lit"));
                var slot=new CompiledSignalRuntime83.SlotCheckpoint83(identity.Index,identity.Kuid,identity.Records,saved,dirty,state,decided,reason,lit,colour,null,home,repeater,distant,limit,hint,hintKind,junction);
                signals.Add(new(slot,signal.Id,checked((int)I(g.Get(data,"native_observer_order"))),B(g.Get(old,"fresh")),checked((int)I(g.Get(old,"errors"))),References(g,Optional(g,data,"native_observed_objects")),References(g,Optional(g,data,"native_object_observers"))));
                states.Add(new(){Index=identity.Index,State=state,Decided=decided,Reason=reason,Lit=lit,Color=new(colour[0],colour[1],colour[2]),NativeLampEnabled83=null});schedules.Add(identity.Index,saved);
            }
            var objectRows=g.Items(g.Node(g.Get(g.Root,"objects"),"list"));if(objectRows.Count!=objectIdentities.Length)Fail("object population");
            var crossings=new List<GslCrossingState>();var levers=new List<GslLeverState>();
            var crossingOwners=new List<CrossingSaved83>();
            foreach(var identity in objectIdentities)
            {
                var old=g.Node(objectRows[identity.Index],"dict");
                if(identity.Kind=="crossing")
                {int crossingState=checked((int)I(g.Get(old,"state")));if(crossingState is not(0 or 1))Fail("crossing state");crossings.Add(new(){Index=identity.Index,Closed=crossingState!=0,Near=B(g.Get(old,"near"))});crossingOwners.Add(new(identity.Index,B(g.Get(old,"crossing_auto")),crossingState));}
                if(identity.Kind=="junction_lever")
                {
                    var obj=objects.Single(n=>g.Field(n,"data")is Node dict&&dict.Kind=="dict"&&Optional(g,dict,"host_key")as string==identity.VmKey);
                    int node=checked((int)I(g.Get(Data(g,obj),"junction_node")));
                    if(identity.Node is int declared&&node!=declared)Fail("lever source knot");
                    levers.Add(new(){Index=identity.Index,Node=node,Direction=checked((int)I(g.Get(old,"direction")))});
                }
            }
            ulong Sequence(string key,string field)
            {var node=objects.Single(n=>g.Field(n,"data")is Node d&&d.Kind=="dict"&&Optional(g,d,"host_key")as string==key);return checked((ulong)I(g.Get(Data(g,node),field)));}
            ulong posted=Sequence("native-posted-events","native_posted_sequence"),trigger=Sequence("native-trigger-events","native_trigger_sequence");
            foreach(string list in new[]{"sounds","turntable_commands","portal_threads"})if(g.Items(g.Node(g.Get(host,list),"list")).Count!=0)Fail("pending "+list+" adapter required");
            if(g.Pairs(g.Node(g.Get(host,"sound_stubs"),"dict")).Count!=0)Fail("active sound stub adapter required");
            var consists=new Dictionary<int,uint>();
            foreach(var p in g.Pairs(g.Node(g.Get(host,"train_identity_objs"),"dict")))
            {var data=Data(g,g.Node(p.Value,"GSObject"));int index=checked((int)I(g.Get(data,"engine_train_index")));uint id=checked((uint)I(p.Key));if(id!=(uint)I(g.Get(data,"native_identity")))Fail("train identity join");consists.Add(index,id);}
            using var original=JsonDocument.Parse(source.OriginalSnapshotJson);var native=original.RootElement.GetProperty("native");
            return new(new(states.ToArray(),schedules,crossings.ToArray(),levers.ToArray()),signals.ToArray(),quick,gcl,initialized,
                ToPlain(g,g.Node(g.Get(host,"session_profile"),"dict")),consists,cleanup,crossingOwners.ToArray(),posted,trigger,browserCount,Hash(native.GetRawText()),expectedLayoutSha256);
        }
        private static JsonElement ToPlain(Graph g,Node node)
        {
            object? Decode(object? value,int depth)
            {
                if(depth>64)Fail("plain profile depth");
                if(value is not Node n)return value;
                if(n.Kind=="dict")return g.Pairs(n).ToDictionary(p=>S(p.Key),p=>Decode(p.Value,depth+1),StringComparer.Ordinal);
                if(n.Kind is "list" or "tuple" or "set")return g.Items(n).Select(v=>Decode(v,depth+1)).ToArray();
                if(n.Kind=="GSString")return S(g.Field(n,"value"));Fail("non-value profile node "+n.Kind);return null;
            }
            return JsonSerializer.SerializeToElement(Decode(node,0),Json);
        }
        public static void ValidateBoundary(Projection83 projection,LegacyVmV2Migration83.Prepared83 source,NativeBoundary83 boundary)
        {
            if(boundary.Population!=1||boundary.OriginalNativeSha256!=projection.NativeSha256||boundary.Clock!=source.Timeline.Clock||
                boundary.OldPostedPrefix!=projection.OldPostedPrefix||boundary.NewAcknowledged>boundary.NewPostedPrefix||boundary.AdmittedSignalScope!=projection.Signals.Length||
                boundary.CandidateRegistrySha256.Length!=64||boundary.CandidateOccupancySignature is null)Fail("actual detached native-import boundary required");
        }
        public static CompiledSignalRuntime83.Checkpoint83 SignalCheckpoint(Projection83 p,NativeBoundary83 boundary)
        {
            // Only derived cache/new implementation diagnostics are initialized.
            // Every native schedule word/float and script aspect comes from p.
            return new(CompiledSignalMode83.Own,p.Signals.Select(s=>s.Slot).ToArray(),new(),0,0,false,boundary.CandidateOccupancySignature,true,
                boundary.AdmittedSignalScope,0,Array.Empty<int>(),JsonSerializer.SerializeToElement(new CompiledSignalCounters83(),Json));
        }
        public static JsonElement HostRuntime(Projection83 p,NativeBoundary83 boundary)
        {
            var profile=p.OriginalProfile.EnumerateObject().ToDictionary(k=>k.Name,k=>k.Value.Clone(),StringComparer.Ordinal);
            // Original SessionProfiles.register returns ok from these exact
            // counts, but stores only session_profile in the snapshot. This is
            // registration success, never a scenario Success/completion result.
            profile["ok"]=JsonSerializer.SerializeToElement(p.OriginalProfile.GetProperty("initialized").GetInt32()==p.OriginalProfile.GetProperty("ruleCount").GetInt32()&&
                p.OriginalProfile.GetProperty("registeredObjects").GetInt32()==p.OriginalProfile.GetProperty("objectCount").GetInt32());
            profile["lifecycleQualification"]=JsonSerializer.SerializeToElement("Historical initialized registration retained; no source activation or objective completion replayed. Historical unproven-host observations are not current C# handler failures.");
            return JsonSerializer.SerializeToElement(new
            {rules=0UL,sessions=0UL,ai=0UL,triggers=0UL,triggerClock=boundary.Clock,profileClock=boundary.Clock,profile,objects=new Dictionary<string,object>()},Json);
        }
        public static JsonElement SessionDomain(Projection83 p,string browserSourceSha)=>JsonSerializer.SerializeToElement(new
        {
            htmlSourceSha256=browserSourceSha,browsers=Array.Empty<object>(),completions=Array.Empty<string>(),sequence=Array.Empty<string>(),sequenceAssets=Array.Empty<string>(),
            pageIndex=0,highestVisited=0,sequenceId=(int?)null,nextId=0,scrollEnabled=true,pageFlags=new Dictionary<string,int>(),cleanupDelays=p.CleanupDelays,
            cleanupPending=Array.Empty<object>(),consists=(object?)null,variables=Array.Empty<object>(),physics=Array.Empty<object>()
        },Json);
        public static JsonElement InactiveRequests(Projection83 p,NativeBoundary83 boundary)=>JsonSerializer.SerializeToElement(new
        {
            consists=p.Consists,created=Array.Empty<uint>(),deleted=Array.Empty<uint>(),pending=Array.Empty<long>(),delivered=Array.Empty<long>(),handler=(uint?)null,token=0L,observed=boundary.NewPostedPrefix,
            filters=new Dictionary<string,object>(),productSource=(string?)null,executing=new Dictionary<string,object>(),begun=0L,completed=0L,cabScripts=new Dictionary<string,object>(),cabAnimations=new Dictionary<string,object>(),
            domains=new Dictionary<string,object>(),domainSequence=0UL,serviceActors=new Dictionary<string,object>(),runarounds=new Dictionary<string,object>(),triggerWaits=new Dictionary<string,object>(),
            scheduleReissues84=new Dictionary<string,object>(),waitTimers96=new Dictionary<string,object>(),untilTimes99=new Dictionary<string,object>()
        },Json);
    }
}
