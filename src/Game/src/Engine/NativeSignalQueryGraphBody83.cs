using System.Collections;
using System.Text.Json;

namespace TrainzLab.Engine;

// A serialized-body witness, never a verdict about a current graph. Every reuse
// captures all current producer values and proves the complete body again.
internal sealed class NativeSignalQueryGraphBody83
{
    private sealed record Entry(object Host,object? Process,object? Input,object World,
        object Graph,uint Identity,string Text,FrozenBody Body);
    private Entry? last;
    private ulong epoch;
    internal void Reset(){last=null;unchecked{epoch++;}}

    internal string Complete(object host,object? process,object? input,object world,
        NativeTrackGraphContext graph,Action<string>? mark=null)
    {
        ulong entered;unchecked{entered=++epoch;}
        var previous=last;
        try
        {
            // Exactly one capture. Getters run in the original order; line
            // selections and aliases remain deferred until after all getters.
            var payload=Capture(graph);mark?.Invoke("capture");
            if(epoch==entered&&previous is not null&&ReferenceEquals(host,previous.Host)&&
                ReferenceEquals(process,previous.Process)&&ReferenceEquals(input,previous.Input)&&
                ReferenceEquals(world,previous.World)&&ReferenceEquals(graph,previous.Graph)&&
                graph.WorldIdentity==previous.Identity&&Pure(payload)&&previous.Body.Matches(payload))
            {mark?.Invoke("body");return previous.Text;}
            string text=JsonSerializer.Serialize(payload);
            // Parse the exact successfully serialized incoming text, never copy
            // a live row. A nested callback must not publish an outer witness.
            if(epoch==entered)
            {
                FrozenBody? frozen=null;
                try{frozen=FrozenBody.Read(text);}
                catch(Exception failure)when(failure is JsonException or InvalidOperationException or
                    FormatException or OverflowException or KeyNotFoundException or NotSupportedException or ArgumentException)
                {/* An optional witness must never turn a valid body into a producer failure. */}
                last=frozen is null?null:new(host,process,input,world,graph,graph.WorldIdentity,text,frozen);
            }
            mark?.Invoke("body");return text;
        }
        catch{if(epoch==entered)last=null;throw;}
    }

    // These public properties deliberately retain the original serializer names,
    // types/order, nulls, row order and two deferred passes over each Items owner.
    internal sealed class Payload
    {
        public uint world {get;init;}
        public LineRow[] lines {get;init;}=[];
        public PermitRow[] permits {get;init;}=[];
        public JunctionRow[]? junctions {get;init;}
    }
    internal sealed class LineRow
    {
        public uint identity {get;init;}
        public uint category {get;init;}
        public uint lengthWord {get;init;}
        public uint start {get;init;}
        public uint end {get;init;}
        public uint startHandle {get;init;}
        public uint endHandle {get;init;}
        public IEnumerable<uint> handles {get;init;}=[];
        public IEnumerable<byte> directions {get;init;}=[];
    }
    internal sealed class PermitRow
    {
        public uint identity {get;init;}
        public uint owner {get;init;}
        public uint permissions {get;init;}
        public int state {get;init;}
        public uint? track {get;init;}
    }
    internal sealed class JunctionRow
    {
        public uint identity {get;init;}
        public string key {get;init;}=null!;
        public string nodeKey {get;init;}=null!;
        public uint knot {get;init;}
        public int vertex {get;init;}
        public uint? recordId {get;init;}
        public int? recordOffset {get;init;}
        public string? kuid {get;init;}
        public uint? handle {get;init;}
        public uint? distanceWord {get;init;}
        public bool? forward {get;init;}
        public IReadOnlyList<string> aliases {get;init;}=[];
        public int pending {get;init;}
        public bool enabled {get;init;}
        public int direction {get;init;}
        public bool manual {get;init;}
        public bool locked {get;init;}
    }
    private sealed class DeferredWords<T>(IReadOnlyList<NativeTrackLineDefinition.Item> source,
        Func<NativeTrackLineDefinition.Item,T> select) : IEnumerable<T>
    {
        // Construct Select at capture time exactly as before. Keep it only in
        // this call-local payload; it is never retained in Entry/FrozenBody.
        private readonly IEnumerable<T> selected=source.Select(select);
        internal bool Pure=>source.GetType()==typeof(List<NativeTrackLineDefinition.Item>);
        internal bool Matches(T[] saved)
        {
            if(source.Count!=saved.Length)return false;
            var comparer=EqualityComparer<T>.Default;
            int index=0;
            foreach(var item in source)
                if(index>=saved.Length||!comparer.Equals(select(item),saved[index++]))return false;
            return index==saved.Length;
        }
        public IEnumerator<T> GetEnumerator()=>selected.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator()=>GetEnumerator();
    }
    internal static Payload Capture(NativeTrackGraphContext graph)=>new()
    {
        world=graph.WorldIdentity,
        lines=graph.Lines.OrderBy(l=>l.Identity).Select(l=>new LineRow
        {
            identity=l.Identity,category=l.Category,lengthWord=BitConverter.SingleToUInt32Bits(l.Definition.Length),
            start=l.Definition.Start,end=l.Definition.End,startHandle=l.Definition.StartHandle,endHandle=l.Definition.EndHandle,
            handles=new DeferredWords<uint>(l.Definition.Items,i=>i.Source.Handle),
            directions=new DeferredWords<byte>(l.Definition.Items,i=>i.Direction),
        }).ToArray(),
        permits=graph.PermitHandles.OrderBy(p=>p.Identity).Select(p=>new PermitRow
        {identity=p.Identity,owner=p.Owner,permissions=p.Permissions,state=p.State,track=p.ObjectRecord?.SourceObject}).ToArray(),
        junctions=graph.HasJunctionContext?graph.Junctions.OrderBy(j=>j.Identity).Select(j=>new JunctionRow
        {
            identity=j.Identity,key=j.Source.CanonicalKey,nodeKey=j.Source.NodeKey,knot=j.Source.Knot,vertex=j.Source.Vertex,
            recordId=j.Source.Lever?.RecordId,recordOffset=j.Source.Lever?.RecordOffset,kuid=j.Source.Lever?.Kuid,
            handle=j.Source.Lever?.Handle,distanceWord=j.Source.Lever?.DistanceWord,forward=j.Source.Lever?.Forward,
            aliases=j.Source.Lever?.ActorKeys??[],pending=(int)j.Control.Pending,enabled=j.Control.Enabled,
            direction=j.Control.Direction,manual=j.Control.AllowManualControl,locked=j.Control.IsLocked(j.Record),
        }).ToArray():null,
    };
    private static bool Pure(Payload value)
    {
        foreach(var line in value.lines)
            if(line.handles is not DeferredWords<uint> handles||!handles.Pure||
                line.directions is not DeferredWords<byte> directions||!directions.Pure)return false;
        if(value.junctions is{}junctions)
            foreach(var row in junctions)
                if(row.aliases.GetType()!=typeof(string[])&&row.aliases.GetType()!=typeof(List<string>))return false;
        return true;
    }
    private static bool Words<T>(IEnumerable<T> value,T[] saved)
        =>value is DeferredWords<T> words&&words.Matches(saved);
    private static bool Aliases(IReadOnlyList<string> value,string?[] saved)
    {
        if(value.Count!=saved.Length)return false;
        for(int i=0;i<saved.Length;i++)if(!StringComparer.Ordinal.Equals(value[i],saved[i]))return false;
        return true;
    }
    private sealed record FrozenLine(uint Identity,uint Category,uint LengthWord,uint Start,uint End,
        uint StartHandle,uint EndHandle,uint[] Handles,byte[] Directions)
    {
        internal bool Matches(LineRow v)=>Identity==v.identity&&Category==v.category&&LengthWord==v.lengthWord&&
            Start==v.start&&End==v.end&&StartHandle==v.startHandle&&EndHandle==v.endHandle&&
            Words(v.handles,Handles)&&Words(v.directions,Directions);
    }
    private sealed record FrozenPermit(uint Identity,uint Owner,uint Permissions,int State,uint? Track)
    {
        internal bool Matches(PermitRow v)=>Identity==v.identity&&Owner==v.owner&&Permissions==v.permissions&&State==v.state&&Track==v.track;
    }
    private sealed record FrozenJunction(uint Identity,string? Key,string? NodeKey,uint Knot,int Vertex,
        uint? RecordId,int? RecordOffset,string? Kuid,uint? Handle,uint? DistanceWord,bool? Forward,string?[] AliasWords,
        int Pending,bool Enabled,int Direction,bool Manual,bool Locked)
    {
        internal bool Matches(JunctionRow v)=>Identity==v.identity&&StringComparer.Ordinal.Equals(Key,v.key)&&
            StringComparer.Ordinal.Equals(NodeKey,v.nodeKey)&&Knot==v.knot&&Vertex==v.vertex&&RecordId==v.recordId&&
            RecordOffset==v.recordOffset&&StringComparer.Ordinal.Equals(Kuid,v.kuid)&&Handle==v.handle&&
            DistanceWord==v.distanceWord&&Forward==v.forward&&Aliases(v.aliases,AliasWords)&&Pending==v.pending&&
            Enabled==v.enabled&&Direction==v.direction&&Manual==v.manual&&Locked==v.locked;
    }
    private sealed record FrozenBody(uint World,FrozenLine[] Lines,FrozenPermit[] Permits,FrozenJunction[]? Junctions)
    {
        internal bool Matches(Payload v)
        {
            if(World!=v.world||Lines.Length!=v.lines.Length||Permits.Length!=v.permits.Length||
                (Junctions is null)!=(v.junctions is null))return false;
            if(Junctions is{}js&&js.Length!=v.junctions!.Length)return false;
            for(int i=0;i<Lines.Length;i++)if(!Lines[i].Matches(v.lines[i]))return false;
            for(int i=0;i<Permits.Length;i++)if(!Permits[i].Matches(v.permits[i]))return false;
            if(Junctions is{}junctions)
                for(int i=0;i<junctions.Length;i++)if(!junctions[i].Matches(v.junctions![i]))return false;
            return true;
        }
        internal static FrozenBody Read(string text)
        {
            using var doc=JsonDocument.Parse(text);var root=doc.RootElement;
            var lines=root.GetProperty("lines").EnumerateArray().Select(v=>new FrozenLine(
                U(v,"identity"),U(v,"category"),U(v,"lengthWord"),U(v,"start"),U(v,"end"),U(v,"startHandle"),U(v,"endHandle"),
                v.GetProperty("handles").EnumerateArray().Select(x=>x.GetUInt32()).ToArray(),
                v.GetProperty("directions").EnumerateArray().Select(x=>x.GetByte()).ToArray())).ToArray();
            var permits=root.GetProperty("permits").EnumerateArray().Select(v=>new FrozenPermit(
                U(v,"identity"),U(v,"owner"),U(v,"permissions"),I(v,"state"),NU(v,"track"))).ToArray();
            var junctions=root.GetProperty("junctions");
            return new(U(root,"world"),lines,permits,junctions.ValueKind==JsonValueKind.Null?null:
                junctions.EnumerateArray().Select(v=>new FrozenJunction(U(v,"identity"),S(v,"key"),S(v,"nodeKey"),U(v,"knot"),I(v,"vertex"),
                    NU(v,"recordId"),NI(v,"recordOffset"),S(v,"kuid"),NU(v,"handle"),NU(v,"distanceWord"),NB(v,"forward"),
                    v.GetProperty("aliases").EnumerateArray().Select(x=>x.GetString()).ToArray(),I(v,"pending"),B(v,"enabled"),
                    I(v,"direction"),B(v,"manual"),B(v,"locked"))).ToArray());
        }
        private static uint U(JsonElement v,string key)=>v.GetProperty(key).GetUInt32();
        private static int I(JsonElement v,string key)=>v.GetProperty(key).GetInt32();
        private static string? S(JsonElement v,string key)=>v.GetProperty(key).GetString();
        private static bool B(JsonElement v,string key)=>v.GetProperty(key).GetBoolean();
        private static uint? NU(JsonElement v,string key)=>v.GetProperty(key) is var x&&x.ValueKind!=JsonValueKind.Null?x.GetUInt32():null;
        private static int? NI(JsonElement v,string key)=>v.GetProperty(key) is var x&&x.ValueKind!=JsonValueKind.Null?x.GetInt32():null;
        private static bool? NB(JsonElement v,string key)=>v.GetProperty(key) is var x&&x.ValueKind!=JsonValueKind.Null?x.GetBoolean():null;
    }
}
