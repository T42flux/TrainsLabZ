using System.Collections.Frozen;

namespace TrainzLab.Engine;

/// <summary>Query-only immutable source descriptors. This owner never stores
/// a branch, coordinate, classification of a live car, query result, cursor or
/// observer callback. Registry admission is rechecked on every use.</summary>
public sealed class NativeSignalQueryMetadata83
{
    private readonly NativeAuthoredRouteBinding route;
    private readonly IReadOnlyList<NativeSignalQuerySources83.Auxiliary> sources;
    private readonly IReadOnlyDictionary<uint,string[]> members;
    private readonly NativeTrackGraphContext graph;
    private readonly NativeTrackObjectRegistry registry;
    private readonly int populationVersion;
    private readonly List<(NativeTrackGraphContext.Junction Junction,string Key)> junctions=[];
    public IReadOnlyDictionary<string,ulong> Words {get;}
    public IReadOnlyDictionary<uint,NativeTrackObjectIterator.Boundary> Queue {get;}
    public IReadOnlyDictionary<int,NativeTrackObjectIterator.Node> Nodes {get;}
    public IReadOnlySet<string> Objects {get;}
    private NativeSignalQueryMetadata83(NativeSignalQueryMetadata83 descriptors,NativeTrackObjectRegistry registry)
    {
        route=descriptors.route;sources=descriptors.sources;members=descriptors.members;
        graph=descriptors.graph;populationVersion=descriptors.populationVersion;this.registry=registry;
        junctions=descriptors.junctions;Words=descriptors.Words;Queue=descriptors.Queue;Nodes=descriptors.Nodes;
        // This receiver always reads the NEW projection's current admissions.
        // No vehicle, coordinate, intrusive order or membership is cached.
        Objects=new ObjectMembership(registry,Words);
        ValidateRegistry();
    }
    public bool MatchesDescriptors(NativeAuthoredRouteBinding route,
        IReadOnlyList<NativeSignalQuerySources83.Auxiliary> sources,
        IReadOnlyDictionary<uint,string[]> members,NativeTrackGraphContext graph,int populationVersion)
        =>ReferenceEquals(this.route,route)&&ReferenceEquals(this.sources,sources)&&ReferenceEquals(this.members,members)&&
          ReferenceEquals(this.graph,graph)&&this.populationVersion==populationVersion;
    public NativeSignalQueryMetadata83 ForRegistry(NativeTrackObjectRegistry registry)
        =>ReferenceEquals(this.registry,registry)?this:new(this,registry);
    public NativeSignalQueryMetadata83(NativeAuthoredRouteBinding route,
        IReadOnlyList<NativeSignalQuerySources83.Auxiliary> sources,
        IReadOnlyDictionary<uint,string[]> members,NativeTrackGraphContext graph,
        NativeTrackObjectRegistry registry,int populationVersion)
    {
        this.route=route;this.sources=sources;this.members=members;this.graph=graph;this.registry=registry;
        this.populationVersion=populationVersion;
        var words=sources.ToDictionary(v=>v.Key,v=>v.Flags,StringComparer.Ordinal);
        var queue=new Dictionary<uint,NativeTrackObjectIterator.Boundary>();
        foreach(uint knot in route.Source.Knots.Keys)
        {
            string? first=null;
            foreach(string member in members.GetValueOrDefault(knot,[]))
                if((words[member]&0x200000)!=0)first=member;
            string? second=null;
            if(graph.TryJunctionKnot(knot,out var junction)&&!junction.Source.TopologyOnly922)
            {
                if(junction.Source.Lever is null||!junction.Source.CanonicalKey.StartsWith("route:",StringComparison.Ordinal))
                    throw new InvalidDataException("Query junction boundary has no original primary MapObject.");
                second=junction.Source.CanonicalKey[6..];
                if(!registry.Entries.ContainsKey(second))throw new InvalidDataException("Query boundary Junction has no original registry coordinate owner.");
                junctions.Add((junction,second));
            }
            queue.Add(knot,new("knot:"+knot,first,second));
        }
        var nodes=new Dictionary<int,NativeTrackObjectIterator.Node>();
        foreach(var link in route.Source.Links.Values)
            nodes[(int)link.Id]=new(link.Start,link.End,"link:"+link.Id);
        Words=words.ToFrozenDictionary(StringComparer.Ordinal);Queue=queue.ToFrozenDictionary();Nodes=nodes.ToFrozenDictionary();
        Objects=new ObjectMembership(registry,Words);
    }
    public bool Matches(NativeAuthoredRouteBinding route,
        IReadOnlyList<NativeSignalQuerySources83.Auxiliary> sources,
        IReadOnlyDictionary<uint,string[]> members,NativeTrackGraphContext graph,
        NativeTrackObjectRegistry registry,int populationVersion)
        =>ReferenceEquals(this.route,route)&&ReferenceEquals(this.sources,sources)&&ReferenceEquals(this.members,members)&&
          ReferenceEquals(this.graph,graph)&&ReferenceEquals(this.registry,registry)&&this.populationVersion==populationVersion;
    public IReadOnlyDictionary<int,NativeTrackObjectIterator.Node> NodesFor(NativeAuthoredRouteBinding owner,
        NativeTrackObjectRegistry receiver,
        IReadOnlyDictionary<uint,NativeTrackObjectIterator.Boundary>? boundaries,
        IReadOnlyDictionary<string,ulong>? classifications)
    {
        if(!ReferenceEquals(route,owner))throw new InvalidDataException("Query node metadata belongs to another authored route owner.");
        if(!ReferenceEquals(registry,receiver)||!ReferenceEquals(Queue,boundaries)||!ReferenceEquals(Words,classifications))
            throw new InvalidDataException("Query node metadata differs from its source registry or boundary descriptors.");
        return Nodes;
    }
    public void ValidateRegistry()
    {
        // Keep the old per-call source/registry guard. The remaining descriptor
        // fields are immutable loaded records; no live store is memoized.
        foreach(var (junction,key) in junctions)
        {
            if(junction.Source.Lever is null||!junction.Source.CanonicalKey.StartsWith("route:",StringComparison.Ordinal))
                throw new InvalidDataException("Query junction boundary has no original primary MapObject.");
            if(junction.Source.CanonicalKey[6..]!=key)
                throw new InvalidDataException("Query boundary source changed without its metadata owner.");
            if(!registry.Entries.ContainsKey(key))throw new InvalidDataException("Query boundary Junction has no original registry coordinate owner.");
        }
    }

    /// <summary>A key receiver, never an admitted-object snapshot. The native
    /// registry remains authoritative for append, rollback and retirement.
    /// Only the registry dictionary's immutable comparer is inspected once.
    /// Decode uses Contains; other set operations retain exact ordinal union
    /// semantics through a fresh snapshot when explicitly requested.</summary>
    private sealed class ObjectMembership : IReadOnlySet<string>
    {
        private readonly NativeTrackObjectRegistry registry;
        private readonly IReadOnlyDictionary<string,ulong> words;
        private readonly bool ordinalRegistry;
        public ObjectMembership(NativeTrackObjectRegistry registry,IReadOnlyDictionary<string,ulong> words)
        {
            this.registry=registry;this.words=words;
            ordinalRegistry=registry.Entries is Dictionary<string,NativeTrackObjectRegistry.Entry> entries&&
                ReferenceEquals(entries.Comparer,StringComparer.Ordinal);
        }
        public bool Contains(string item)=>item is not null&&
            ((ordinalRegistry?registry.Entries.ContainsKey(item):registry.Entries.Keys.Contains(item,StringComparer.Ordinal))||words.ContainsKey(item));
        private HashSet<string> Snapshot()=>registry.Entries.Keys.Concat(words.Keys).ToHashSet(StringComparer.Ordinal);
        public int Count=>Snapshot().Count;
        public IEnumerator<string> GetEnumerator()=>Snapshot().GetEnumerator();
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
        public bool IsProperSubsetOf(IEnumerable<string> other)=>Snapshot().IsProperSubsetOf(other);
        public bool IsProperSupersetOf(IEnumerable<string> other)=>Snapshot().IsProperSupersetOf(other);
        public bool IsSubsetOf(IEnumerable<string> other)=>Snapshot().IsSubsetOf(other);
        public bool IsSupersetOf(IEnumerable<string> other)=>Snapshot().IsSupersetOf(other);
        public bool Overlaps(IEnumerable<string> other)=>Snapshot().Overlaps(other);
        public bool SetEquals(IEnumerable<string> other)=>Snapshot().SetEquals(other);
    }
}
