using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Actual loaded map/route/controller services for original JunctionBase
/// objects. Branch cycling deliberately does not publish a refresh by itself.</summary>
public sealed class NativeJunctionGraphBinding
{
    public required NativeJunctionScriptSources Sources {get;init;}
    public required Func<uint,NativePortKnot> Knot {get;init;}
    public Func<uint,uint,uint>? SelectedPassage {get;init;}
    public required Func<uint,sbyte> ReadBranch {get;init;}
    public required Action<uint,sbyte> WriteBranch {get;init;}
    public required Action<uint> CycleBranch {get;init;}
    public required Action<uint> Refresh {get;init;}
    public required Action<uint,sbyte> DeferBranch {get;init;}
    public required Action<uint> ReleaseReference {get;init;}
}

public sealed partial class NativeTrackGraphContext
{
    public sealed class Junction
    {
        public required uint Identity {get;init;}
        public required NativeJunctionScriptDefinition Source {get;init;}
        public required NativeTrackPermitOwner.Record Record {get;init;}
        public required NativeJunctionScriptControl Control {get;init;}
        /// <summary>Original constructor4e52e8 clears+f4. Its script job
        /// producer/lifetime is separate from synchronous SetDirection.</summary>
        public bool HasManualJob {get;internal set;}
    }
    public sealed class SavedJunction
    {
        public uint Identity {get;set;}
        public uint RecordIdentity {get;set;}
        public NativeJunctionScriptDefinition Source {get;set;}=null!;
        public byte? Enabled {get;set;}
        public sbyte? Pending {get;set;}
        /// <summary>Derived verification of the separately saved physical knot byte.</summary>
        public int? Direction {get;set;}
        public uint Permissions {get;set;}=uint.MaxValue;
        public List<NativeTrackPermitOwner.SavedPermit> Permits {get;set;}=[];
    }
    public sealed partial class State
    {
        // Null preserves an older graph save's original absent Junction context.
        public List<SavedJunction>? Junctions {get;set;}
        public Dictionary<string,string>? JunctionSourceHashes {get;set;}
    }
    private readonly Dictionary<uint,Junction> junctions=[];
    private readonly Dictionary<string,Junction> junctionKeys=new(StringComparer.Ordinal);
    private readonly Dictionary<uint,Junction> junctionKnots=[];
    private bool junctionsInitialized;
    public IReadOnlyCollection<Junction> Junctions=>junctions.Values;
    public bool HasJunctionContext=>junctionsInitialized;
    public bool TryJunction(uint identity,out Junction junction)=>junctions.TryGetValue(identity,out junction!);
    public bool TryJunction(string key,out Junction junction)=>junctionKeys.TryGetValue(key,out junction!);
    public bool TryJunctionKnot(uint knot,out Junction junction)=>junctionKnots.TryGetValue(knot,out junction!);
    private string? JunctionActorKey(uint identity)=>junctions.TryGetValue(identity,out var value)?value.Source.CanonicalKey:null;
    private bool JunctionIdentityInUse(uint identity)=>junctions.ContainsKey(identity)||junctions.Values.Any(j=>j.Record.Identity==identity);
    private Junction AddJunction(NativeJunctionScriptDefinition source,uint identity,uint recordIdentity)
    {
        var binding=services.Junctions??throw new InvalidDataException("Original junction has no loaded source binding.");
        if(source.Lever is null)
        {
            if(!source.TopologyOnly922||source.Knot==uint.MaxValue||source.Vertex<0||source.NodeKey!="junction:"+source.Vertex||source.CanonicalKey!=source.NodeKey||binding.Knot(source.Knot).Handles.Count(h=>h!=uint.MaxValue)<3)
                throw new NotSupportedException("A standalone Junction script actor requires its original non-scenery admission producer.");
        }
        else if(source.TopologyOnly922)throw new InvalidDataException("A placed Junction cannot impersonate a topology-only adapter.");
        bool attached=source.Knot!=uint.MaxValue;
        if(!attached&&(source.Vertex!=-1||source.NodeKey.Length!=0))
            throw new InvalidDataException("Detached Junction source must have no knot or fitted node alias.");
        var knot=attached?binding.Knot(source.Knot):null;Junction? result=null;
        var control=new NativeJunctionScriptControl(new()
        {
            Handles=knot?.Handles??new uint[]{uint.MaxValue,uint.MaxValue,uint.MaxValue,uint.MaxValue},Groups=knot?.Groups??new byte[4],Attached=()=>attached,
            ReadBranch=()=>binding.ReadBranch(source.Knot),WriteBranch=v=>binding.WriteBranch(source.Knot,v),
            CycleBranch=()=>binding.CycleBranch(source.Knot),ContextReady=services.ClientReady,
            Refresh=()=>binding.Refresh(source.Knot),DeferBranch=v=>binding.DeferBranch(source.Knot,v),
            HasManualJob=()=>result?.HasManualJob??false,
            ReconcileManualJob=()=>throw new NotSupportedException("Junction manual script-job reconciliation4e4e68/4e3d58 requires its original retained job owner."),
        });
        result=new(){Identity=identity,Source=source,Record=new(recordIdentity,identity,true),Control=control};
        if(!junctions.TryAdd(identity,result)||attached&&!junctionKnots.TryAdd(source.Knot,result))
            throw new InvalidDataException("Duplicate original Junction actor/knot ownership.");
        foreach(string key in new[]{source.CanonicalKey,source.NodeKey}.Concat(source.Lever?.ActorKeys??[]).Where(key=>key.Length>0).Distinct(StringComparer.Ordinal))
            if(!junctionKeys.TryAdd(key,result))throw new InvalidDataException("Junction alias belongs to multiple original objects.");
        return result;
    }
    private void InitializeJunctions()
    {
        if(services.Junctions is not {} binding)return;
        var allocated=new HashSet<uint>{WorldIdentity};
        foreach(var source in binding.Sources.Definitions)
        {
            uint identity=services.AllocateIdentity(),record=services.AllocateIdentity();
            if(identity is 0 or uint.MaxValue||record is 0 or uint.MaxValue||!allocated.Add(identity)||!allocated.Add(record))
                throw new InvalidDataException("Junction source registry allocated duplicate or reserved identities.");
            AddJunction(source,identity,record);
        }
        junctionsInitialized=true;
    }
    private void RecordRestricted(NativeTrackPermitOwner.Record record)
    {
        if(lines.Values.SingleOrDefault(l=>ReferenceEquals(l.Record,record))is {} line)services.Restricted(line);
        else if(junctions.Values.SingleOrDefault(j=>ReferenceEquals(j.Record,record))is {} junction)junction.Control.Restricted();
        else throw new InvalidDataException("Permission record has no original source object owner.");
    }
    private void RecordUnrestricted(NativeTrackPermitOwner.Record record)
    {
        if(lines.Values.SingleOrDefault(l=>ReferenceEquals(l.Record,record))is {} line)services.Unrestricted(line);
        else if(junctions.Values.SingleOrDefault(j=>ReferenceEquals(j.Record,record))is {} junction)junction.Control.Unrestricted();
        else throw new InvalidDataException("Permission record has no original source object owner.");
    }
    private void RecordReleaseReference(NativeTrackPermitOwner.Record record)
    {
        if(lines.Values.SingleOrDefault(l=>ReferenceEquals(l.Record,record))is {} line)services.ReleaseReference(line);
        else if(junctions.Values.Any(j=>ReferenceEquals(j.Record,record)))services.Junctions!.ReleaseReference(record.Identity);
        else throw new InvalidDataException("Permission record has no original source object owner.");
    }
    public NativeTrackPermitOwner.Permit? RequestJunction(Junction junction,uint owner,int? direction=null)
    {
        if(!junctions.TryGetValue(junction.Identity,out var canonical)||!ReferenceEquals(canonical,junction))
            throw new InvalidDataException("Permit receiver is not the canonical original Junction object.");
        if(direction is {} value&&unchecked((uint)value)>2)return null;
        return RequestRecord(junction.Record,owner,direction is {} requested?1u<<requested:0u);
    }
    public Line? JunctionTrack(Junction junction,int direction)
    {
        if(junction.Source.Knot==uint.MaxValue)return null; // Original detached +44.
        var knot=(services.Junctions??throw new InvalidDataException("No original junction binding.")).Knot(junction.Source.Knot);
        uint handle=NativeJunctionPortMapping.Handle(knot.Handles,knot.Groups,direction);
        return handle==uint.MaxValue?null:Lookup(handle);
    }
    /// <summary>Whole4e4708→5fed4c: select the actual original port, acquire
    /// the caller's key, then use its shared stretch cache/direction to request
    /// that TrackGraphLine record. This does not set or predict a branch.</summary>
    public NativeTrackPermitOwner.Permit? RequestJunctionTrack(Junction junction,uint owner,int direction)
    {
        if(!junctions.TryGetValue(junction.Identity,out var canonical)||!ReferenceEquals(canonical,junction))
            throw new InvalidDataException("Track request receiver is not the canonical original Junction object.");
        if(junction.Source.Knot==uint.MaxValue)return null; // No source stretch request without an attachment.
        if(services.RequesterKeys is null)
            throw new NotSupportedException("This legacy graph has no original world requester-key producer.");
        var knot=services.Junctions!.Knot(junction.Source.Knot);
        uint handle=NativeJunctionPortMapping.Handle(knot.Handles,knot.Groups,direction);
        if(handle==uint.MaxValue)return null;
        if(!AcquireRequesterKey(owner,out var key))return null;
        var line=Lookup(handle);var item=line.Definition.Items.Single(i=>i.Source.Handle==handle);
        uint permissions=NativeJunctionPortMapping.TrackPermissions(junction.Source.Knot,
            item.Source.Start,item.Source.End,item.Direction);
        return RequestRecordWithKey(line.Record,owner,permissions,key);
    }
    public int JunctionDirectionToTrack(Junction junction,Line? target)
    {
        if(target is null)return 3;
        for(int direction=0;direction<3;direction++)if(ReferenceEquals(JunctionTrack(junction,direction),target))return direction;
        return 3;
    }
    private List<SavedJunction>? CaptureJunctions()
    {
        if(!junctionsInitialized)return null;
        if(junctions.Values.Any(j=>j.HasManualJob))throw new NotSupportedException("Saving an active original Junction manual job requires its retained script coroutine owner.");
        return junctions.Values.OrderBy(j=>j.Identity).Select(j=>new SavedJunction
        {
            Identity=j.Identity,RecordIdentity=j.Record.Identity,Source=j.Source,Enabled=j.Control.Enabled?(byte)1:(byte)0,
            Pending=j.Control.Pending,Direction=j.Control.Direction,Permissions=j.Record.Permissions,
            Permits=j.Record.Permits.Select(p=>new NativeTrackPermitOwner.SavedPermit(p.Identity,p.Owner,p.Permissions,p.State)).ToList(),
        }).ToList();
    }
    internal IReadOnlyDictionary<string,string>? JunctionSourceHashes97f11 =>
        junctionsInitialized ? services.Junctions!.Sources.SourceHashes : null;

    private Dictionary<string,string>? CaptureJunctionSourceHashes() =>
        JunctionSourceHashes97f11?.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
    private static bool SameDefinition(NativeJunctionScriptDefinition a,NativeJunctionScriptDefinition b)
        =>a.Knot==b.Knot&&a.Vertex==b.Vertex&&a.CanonicalKey==b.CanonicalKey&&a.NodeKey==b.NodeKey&&a.TopologyOnly922==b.TopologyOnly922&&
          (a.Lever is null?b.Lever is null:b.Lever is {} lever&&a.Lever.RecordId==lever.RecordId&&
            a.Lever.RecordOffset==lever.RecordOffset&&a.Lever.Kuid==lever.Kuid&&a.Lever.Handle==lever.Handle&&
            a.Lever.DistanceWord==lever.DistanceWord&&a.Lever.Forward==lever.Forward&&a.Lever.ActorKeys.SequenceEqual(lever.ActorKeys));
    private void RestoreJunctions(State state,HashSet<uint> ids,ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend)
    {
        if(state.Junctions is null)
        {if(state.JunctionSourceHashes is not null)throw new InvalidDataException("Junction source hashes have no saved native owners.");return;}
        var binding=services.Junctions??throw new InvalidDataException("Saved Junction context has no current original source definitions.");
        var currentHashes=binding.Sources.SourceHashes;
        if(state.JunctionSourceHashes is not {} savedHashes ||
            state.Junctions.Count!=binding.Sources.Definitions.Count ||
            (!savedHashes.OrderBy(p=>p.Key,StringComparer.Ordinal).SequenceEqual(currentHashes.OrderBy(p=>p.Key,StringComparer.Ordinal)) &&
                sceneryAppend?.MatchesJunctionSources(savedHashes,currentHashes)!=true))
            throw new InvalidDataException("Saved Junction source content/owner count differs.");
        var definitions=binding.Sources.Definitions.ToDictionary(d=>d.CanonicalKey,StringComparer.Ordinal);var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var saved in state.Junctions)
        {
            if(saved.Source is null||!definitions.TryGetValue(saved.Source.CanonicalKey,out var original)||!seen.Add(original.CanonicalKey)||
                !SameDefinition(original,saved.Source)||saved.Identity is 0 or uint.MaxValue||saved.RecordIdentity is 0 or uint.MaxValue||
                !ids.Add(saved.Identity)||!ids.Add(saved.RecordIdentity)||saved.Enabled is not(0 or 1)||saved.Pending is null||saved.Direction is not(0 or 1 or 2 or 3)||saved.Permits is null)
                throw new InvalidDataException("Saved Junction actor differs from its exact source object.");
            var junction=AddJunction(original,saved.Identity,saved.RecordIdentity);
            junction.Control.Enabled=saved.Enabled==1;junction.Control.RestorePending(saved.Pending.Value);
            if(junction.Control.Direction!=saved.Direction)
                throw new InvalidDataException("Saved Junction script direction differs from its physical source knot.");
            foreach(var permit in saved.Permits)
                if(permit.Identity is 0 or uint.MaxValue||!ids.Add(permit.Identity))throw new InvalidDataException("Invalid saved Junction permit identity.");
            permits.Restore(junction.Record,saved.Permissions,saved.Permits);
            foreach(var permit in junction.Record.Permits)permitHandles.Add(permit.Identity,permit);
        }
        junctionsInitialized=true;
    }
}
