namespace TrainzLab.Engine;

/// <summary>Persistent source TrackGraphLine owner for an immutable authored
/// topology. The source617670 factory retains one actor across its stretch
/// aliases; ordinary contact lookup does not reconstruct or reorder that actor.
/// Geometry editing/repartitioning is a distinct owner (Surveyor is deferred).
/// Registry identities are allocated by the live caller, never capture literals.
/// </summary>
public sealed partial class NativeTrackGraphContext
{
    public sealed class Services
    {
        public required NativeTrackLineDefinition.Services Definition {get;init;}
        public required Func<uint> AllocateIdentity {get;init;}
        public required Func<bool> ClientReady {get;init;}
        public Func<NativeTrackGraphContext,bool>? OwnerReceiverLive {get;init;}
        public required Action<uint,uint,string,string> Post {get;init;}
        public required Action<Line> Restricted {get;init;}
        public required Action<Line> Unrestricted {get;init;}
        public required Action<Line> ReleaseReference {get;init;}
        public NativeJunctionGraphBinding? Junctions {get;init;}
        public NativeWorldRequesterKeyOwner? RequesterKeys {get;init;}
        public Func<uint,NativeWorldRequesterKeyOwner.Key>? RequestKey {get;init;}
    }
    public sealed class Line
    {
        public uint Identity=>Contact.Identity;
        public required NativeManagerTrackContacts.Track Contact {get;init;}
        public required NativeTrackLineDefinition Definition {get;set;}
        /// <summary>610bf8 initializes source+c0 to2.</summary>
        public uint Category {get;internal set;}=2;
        public required NativeTrackPermitOwner.Record Record {get;init;}
    }
    public sealed class SavedLine
    {
        public uint Identity {get;set;}
        public uint RecordIdentity {get;set;}
        public uint StartHandle {get;set;}
        public uint Category {get;set;}=2;
        public List<uint> Handles {get;set;}=[];
        public List<byte> Directions {get;set;}=[];
        public uint LengthWord {get;set;}
        public uint Permissions {get;set;}=uint.MaxValue;
        public List<NativeTrackPermitOwner.SavedPermit> Permits {get;set;}=[];
        public List<uint> Managers {get;set;}=[];
    }
    public sealed class SavedEntry
    {public uint Track {get;set;}public uint Pending {get;set;}public uint Current {get;set;}}
    public sealed class SavedContacts
    {public uint Manager {get;set;}public List<SavedEntry> Entries {get;set;}=[];}
    public sealed partial class State
    {
        public int Version {get;set;}=1;
        public uint WorldIdentity {get;set;}
        public List<SavedLine> Lines {get;set;}=[];
        public List<SavedContacts> Contacts {get;set;}=[];
        // An original Permit script wrapper can outlive Release and still report
        // state2. Active record lists alone cannot restore that compiled object.
        public List<NativeTrackPermitOwner.SavedPermit> ReleasedPermits {get;set;}=[];
    }
    private readonly Services services;
    private readonly Dictionary<uint,Line> lines=[];
    private readonly Dictionary<uint,Line> active=[];
    private readonly Dictionary<uint,NativeManagerTrackContacts> contacts=[];
    private readonly Dictionary<uint,NativeTrackPermitOwner.Permit> permitHandles=[];
    private readonly NativeTrackPermitOwner permits;
    public uint WorldIdentity {get;}
    public IReadOnlyCollection<Line> Lines=>lines.Values;
    public NativeTrackPermitOwner Permits=>permits;
    public IReadOnlyCollection<NativeTrackPermitOwner.Permit> PermitHandles=>permitHandles.Values;
    public NativeTrackGraphContext(Services services):this(services,services.AllocateIdentity())
    {InitializeJunctions();}
    private NativeTrackGraphContext(Services services,uint worldIdentity)
    {
        this.services=services??throw new ArgumentNullException(nameof(services));
        if(worldIdentity is 0 or uint.MaxValue)throw new InvalidDataException("Invalid source world script identity.");
        WorldIdentity=worldIdentity;
        permits=new(new()
        {
            RecordContext=_=>services.ClientReady(),PermitContext=_=>services.ClientReady(),
            Granted=p=>services.Post(WorldIdentity,p.Owner,"Permit","Granted"),
            OwnerReceiverLive=_=>(services.OwnerReceiverLive??throw new InvalidOperationException("Graph has no live Permit receiver binding."))(this),
            Restricted=RecordRestricted,Unrestricted=RecordUnrestricted,
            ReleaseReference=RecordReleaseReference,
        });
    }
    /// <summary>Source617670 called explicitly; a node's ordinary+80 lookup
    /// instead usesLookup, preserving cached line order and float accumulation.</summary>
    public Line Factory(uint handle)
    {
        var definition=NativeTrackLineDefinition.Build(handle,services.Definition);
        if(definition.Truncated)throw new NotSupportedException("Source TrackGraphLine exceeds its1024-stretch collection.");
        Line? candidate=null;bool different=false;int existingActive=0;
        foreach(var item in definition.Items)
            if(active.TryGetValue(item.Source.Handle,out var current))
            {existingActive++;if(candidate is null)candidate=current;else if(!ReferenceEquals(candidate,current))different=true;}
        if(different||candidate is not null&&existingActive<candidate.Definition.Items.Count)
            throw new NotSupportedException("TrackGraphLine repartition requires the original retained-node retirement owner.");
        Line line;
        if(candidate is null)
        {
            uint identity=services.AllocateIdentity(),recordIdentity=services.AllocateIdentity();
            if(identity is 0 or uint.MaxValue||recordIdentity is 0 or uint.MaxValue||identity==recordIdentity||identity==WorldIdentity||recordIdentity==WorldIdentity||JunctionIdentityInUse(identity)||JunctionIdentityInUse(recordIdentity))
                throw new InvalidDataException("Source graph registry allocated duplicate or reserved identities.");
            line=new(){Contact=new(){Identity=identity},Definition=definition,
                Record=new(recordIdentity,identity,true)};
            if(!lines.TryAdd(identity,line))throw new InvalidDataException("Duplicate source TrackGraphLine actor.");
        }
        else
        {
            line=candidate;
            if(!definition.Items.Select(i=>i.Source.Handle).Order().SequenceEqual(line.Definition.Items.Select(i=>i.Source.Handle).Order()))
                throw new NotSupportedException("Authored source graph topology changed after registration.");
            line.Definition=definition;
        }
        foreach(var item in definition.Items)active[item.Source.Handle]=line;
        return line;
    }
    public Line Lookup(uint handle)=>active.GetValueOrDefault(handle)??Factory(handle);
    /// <summary>Original move notifications read an existing Stretch+80
    /// context. They do not invoke its lazy factory when that word is null.</summary>
    public bool TryCachedLine(uint handle,out Line line)=>active.TryGetValue(handle,out line!);
    public bool TryLine(uint identity,out Line line)=>lines.TryGetValue(identity,out line!);
    public void BindManager(NativeManagerTrackContacts manager)
    {
        if(manager.Identity is 0 or uint.MaxValue)throw new InvalidDataException("Invalid source contact manager identity.");
        if(contacts.TryGetValue(manager.Identity,out var prior)&&!ReferenceEquals(prior,manager))
            throw new InvalidDataException("Contact manager changed without an explicit restore binding.");
        contacts[manager.Identity]=manager;
    }
    /// <summary>Only the actual manager destruction boundary may erase an idle
    /// contact registry row. Contact departure is published by its actual source
    /// owner before erasure; no permit release is invented here.</summary>
    public void ValidateManagerRetirement(uint identity)
    {
        if(!contacts.TryGetValue(identity,out var manager))
            throw new InvalidDataException("Retired manager has no registered source track contacts.");
        if(manager.Entries.Count!=0||lines.Values.Any(l=>l.Contact.Managers.Contains(identity)))
            throw new NotSupportedException("Active source track contacts have no manager retirement producer.");
        if(permitHandles.Values.Any(p=>p.Owner==identity&&p.State!=2))
            throw new NotSupportedException("Active source track permits have no manager retirement producer.");
    }
    /// <summary>Preflight a populated owner before its existing567fcc transition
    /// law publishes departures. Require the actual canonical contact object and
    /// exact reciprocal membership; no registry repair occurs here.</summary>
    public void ValidateManagerContactRetirement(uint identity,NativeManagerTrackContacts manager)
    {
        if(!contacts.TryGetValue(identity,out var current)||!ReferenceEquals(current,manager)||manager.Identity!=identity)
            throw new InvalidDataException("Track contact retirement requires its canonical manager owner.");
        var targets=new HashSet<NativeManagerTrackContacts.Track>();
        foreach(var entry in manager.Entries)
            if(!targets.Add(entry.Target)||!lines.TryGetValue(entry.Target.Identity,out var line)||
                !ReferenceEquals(line.Contact,entry.Target)||line.Contact.Managers.Count(id=>id==identity)!=1)
                throw new InvalidDataException("Track contact retirement has inconsistent reciprocal membership.");
        if(lines.Values.Any(l=>l.Contact.Managers.Contains(identity)&&!targets.Contains(l.Contact)))
            throw new InvalidDataException("Track contact retirement has inconsistent reciprocal membership.");
        if(permitHandles.Values.Any(p=>p.Owner==identity&&p.State!=2))
            throw new NotSupportedException("Active source track permits have no manager retirement producer.");
    }
    public void RetireManager(uint identity)
    {
        ValidateManagerRetirement(identity);
        contacts.Remove(identity);
    }
    public void PublishContact(uint manager,NativeManagerTrackContacts.Track track,string minor)
    {
        if(!contacts.ContainsKey(manager)||!lines.TryGetValue(track.Identity,out var line)||!ReferenceEquals(track,line.Contact))
            throw new InvalidDataException("Contact publication has no registered source track/manager.");
        if(minor is not("EnterTrack"or"InnerEnterTrack"or"InnerLeaveTrack"or"LeaveTrack"))
            throw new InvalidDataException("Unknown original source track contact topic.");
        services.Post(track.Identity,manager,"Train",minor);
    }
    public NativeTrackPermitOwner.Permit? Request(uint handle,uint owner,uint permissions)
        =>RequestLine(Lookup(handle),owner,permissions);
    public NativeTrackPermitOwner.Permit? RequestLine(Line line,uint owner,uint permissions)
    {
        if(!lines.TryGetValue(line.Identity,out var current)||!ReferenceEquals(current,line))
            throw new InvalidDataException("Permit request has no canonical source track owner.");
        return RequestRecord(line.Record,owner,permissions);
    }
    private NativeTrackPermitOwner.Permit? RequestRecord(NativeTrackPermitOwner.Record record,uint owner,uint permissions)
        =>AcquireRequesterKey(owner,out var key)?RequestRecordWithKey(record,owner,permissions,key):null;
    private NativeTrackPermitOwner.Permit? RequestRecordWithKey(NativeTrackPermitOwner.Record record,uint owner,uint permissions,
        NativeWorldRequesterKeyOwner.Key? key)
    {
        uint identity=services.AllocateIdentity();
        if(identity is 0 or uint.MaxValue||permitHandles.ContainsKey(identity)||identity==WorldIdentity||
            lines.Values.Any(l=>l.Identity==identity||l.Record.Identity==identity)||JunctionIdentityInUse(identity))
            throw new InvalidDataException("Source permit registry allocated a duplicate or reserved identity.");
        var permit=permits.Request(record,identity,owner,permissions);
        if(permit is not null)
        {permitHandles.Add(identity,permit);if(key is {} sourceKey)requesterKeys.Add(identity,sourceKey);}
        return permit;
    }
    /// <summary>Existing script/client registration and request key belong to
    /// the permit wrapper, not its replaceable Granted-message recipient.</summary>
    public void SetPermitOwnerObject(NativeTrackPermitOwner.Permit permit,uint owner)
        =>SetPermitOwnerObject(permit,()=>owner);
    public void SetPermitOwnerObject(NativeTrackPermitOwner.Permit permit,Func<uint> resolveOwner)
    {
        if(!permitHandles.TryGetValue(permit.Identity,out var current)||!ReferenceEquals(current,permit))
            throw new InvalidDataException("Owner transfer requires the canonical current permit wrapper.");
        permits.SetOwnerObject(permit,resolveOwner);
    }
    public bool TryPermit(uint identity,out NativeTrackPermitOwner.Permit permit)
        =>permitHandles.TryGetValue(identity,out permit!);
    /// <summary>563f90 and612de4: only Current2 contacts are inner; source list
    /// order is retained, including a later matching boundary overwriting an
    /// earlier direction. No distance/proximity or pending-state substitution.</summary>
    public NativeTrackPermitOwner.Permit? RequestForTrain(Line line,uint manager)
    {
        uint permissions=0;
        if(contacts.TryGetValue(manager,out var current))
            foreach(var entry in current.Entries)
            {
                if(entry.Current!=2||!lines.TryGetValue(entry.Target.Identity,out var other)||ReferenceEquals(line,other))continue;
                bool start=line.Definition.Start==other.Definition.Start||line.Definition.Start==other.Definition.End;
                bool end=line.Definition.End==other.Definition.Start||line.Definition.End==other.Definition.End;
                if(start)permissions=end?0x80000001u:0x80000002u;
                else if(end)permissions=0x80000001u;
            }
        return RequestLine(line,manager,permissions);
    }
    /// <summary>Membership may register clone contacts and retire reciprocal
    /// entries without a world tick. Rollback retains every existing source
    /// owner identity and restores its exact ordered contact publication.</summary>
    internal Action CaptureContactTransaction()
    {
        var owners=contacts.ToArray();
        var admitted=owners.Select(p=>p.Value).ToHashSet();
        var restore=owners.Select(p=>p.Value.CaptureTransaction()).ToArray();
        var tracks=lines.Values.Select(l=>(Owner:l.Contact,Members:l.Contact.Managers.ToArray())).ToArray();
        return ()=>
        {
            foreach(var added in contacts.Values.Where(owner=>!admitted.Contains(owner)))added.Entries.Clear();
            contacts.Clear();foreach(var row in owners)contacts.Add(row.Key,row.Value);
            foreach(var undo in restore)undo();
            foreach(var row in tracks){row.Owner.Managers.Clear();row.Owner.Managers.AddRange(row.Members);}
        };
    }

    public State Capture()=>new()
    {
        WorldIdentity=WorldIdentity,
        Junctions=CaptureJunctions(),JunctionSourceHashes=CaptureJunctionSourceHashes(),RequesterKeys=CaptureRequesterKeys(),
        Lines=lines.Values.OrderBy(l=>l.Identity).Select(l=>new SavedLine
        {
            Identity=l.Identity,RecordIdentity=l.Record.Identity,StartHandle=l.Definition.Items[0].Source.Handle,
            Category=l.Category,Handles=l.Definition.Items.Select(i=>i.Source.Handle).ToList(),
            Directions=l.Definition.Items.Select(i=>i.Direction).ToList(),LengthWord=BitConverter.SingleToUInt32Bits(l.Definition.Length),
            Permissions=l.Record.Permissions,Permits=l.Record.Permits.Select(p=>new NativeTrackPermitOwner.SavedPermit(p.Identity,p.Owner,p.Permissions,p.State)).ToList(),
            Managers=l.Contact.Managers.ToList(),
        }).ToList(),
        Contacts=contacts.Values.OrderBy(c=>c.Identity).Select(c=>new SavedContacts{Manager=c.Identity,
            Entries=c.Entries.Select(e=>new SavedEntry{Track=e.Target.Identity,Pending=e.Pending,Current=e.Current}).ToList()}).ToList(),
        ReleasedPermits=permitHandles.Values.Where(p=>p.State==2).OrderBy(p=>p.Identity)
            .Select(p=>new NativeTrackPermitOwner.SavedPermit(p.Identity,p.Owner,p.Permissions,p.State)).ToList(),
    };
    /// <summary>Detached restore verifies exact source membership/order/float
    /// words and reciprocal contacts before any current manager is bound.</summary>
    public static NativeTrackGraphContext Restore(Services services,State state) =>
        RestoreWithSceneryProof98(services,state,null);

    internal static NativeTrackGraphContext RestoreWithSceneryProof98(Services services,State state,
        ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend)
    {
        ArgumentNullException.ThrowIfNull(state);
        if(state.Version!=1||state.Lines is null||state.Contacts is null||state.ReleasedPermits is null||
            state.Lines.Count>100000||state.Contacts.Count>100000||state.ReleasedPermits.Count>100000)
            throw new InvalidDataException("Unsupported source track graph state.");
        var result=new NativeTrackGraphContext(services,state.WorldIdentity);var ids=new HashSet<uint>{state.WorldIdentity};
        result.RestoreJunctions(state,ids,sceneryAppend);
        foreach(var saved in state.Lines)
        {
            var definition=NativeTrackLineDefinition.Build(saved.StartHandle,services.Definition);
            if(saved.Identity is 0 or uint.MaxValue||saved.RecordIdentity is 0 or uint.MaxValue||!ids.Add(saved.Identity)||!ids.Add(saved.RecordIdentity)||saved.Category is <1 or >3||
                !definition.Items.Select(i=>i.Source.Handle).SequenceEqual(saved.Handles)||
                !definition.Items.Select(i=>i.Direction).SequenceEqual(saved.Directions)||
                BitConverter.SingleToUInt32Bits(definition.Length)!=saved.LengthWord||saved.Managers.Distinct().Count()!=saved.Managers.Count)
                throw new InvalidDataException("Saved source graph line differs from its authored owner.");
            var line=new Line{Contact=new(){Identity=saved.Identity},Definition=definition,Category=saved.Category,
                Record=new(saved.RecordIdentity,saved.Identity,true)};
            foreach(var item in definition.Items)
                if(!result.active.TryAdd(item.Source.Handle,line))throw new InvalidDataException("Saved source graph lines overlap.");
            result.lines.Add(line.Identity,line);line.Contact.Managers.AddRange(saved.Managers);
            foreach(var p in saved.Permits)if(p.Identity is 0 or uint.MaxValue||!ids.Add(p.Identity))throw new InvalidDataException("Invalid saved source permit identity.");
            result.permits.Restore(line.Record,saved.Permissions,saved.Permits);
            foreach(var permit in line.Record.Permits)result.permitHandles.Add(permit.Identity,permit);
        }
        foreach(var saved in state.ReleasedPermits)
        {
            if(saved.State!=2||saved.Identity is 0 or uint.MaxValue||!ids.Add(saved.Identity))
                throw new InvalidDataException("Invalid released source permit wrapper.");
            result.permitHandles.Add(saved.Identity,new(saved.Identity,saved.Owner,saved.Permissions,2,null));
        }
        foreach(var saved in state.Contacts)
        {
            var manager=new NativeManagerTrackContacts{Identity=saved.Manager};var targets=new HashSet<uint>();
            foreach(var entry in saved.Entries)
            {
                if(entry.Pending>2||entry.Current>2||!targets.Add(entry.Track)||!result.lines.TryGetValue(entry.Track,out var line)||!line.Contact.Managers.Contains(saved.Manager))
                    throw new InvalidDataException("Invalid saved source track contact.");
                manager.Entries.Add(new(){Target=line.Contact,Pending=entry.Pending,Current=entry.Current});
            }
            result.BindManager(manager);
        }
        foreach(var line in result.lines.Values)
            foreach(uint manager in line.Contact.Managers)
                if(!result.contacts.TryGetValue(manager,out var current)||!current.Entries.Any(e=>ReferenceEquals(e.Target,line.Contact)))
                    throw new InvalidDataException("Saved source track reciprocal membership is missing.");
        result.RestoreRequesterKeys(state);
        return result;
    }
    public NativeManagerTrackContacts RestoreManager(uint identity,NativeManagerTrackContacts destination)
    {
        if(destination.Identity!=identity||destination.Entries.Count!=0)throw new InvalidDataException("Source contact restore requires its empty typed manager.");
        if(contacts.TryGetValue(identity,out var saved))destination.Entries.AddRange(saved.Entries);
        contacts[identity]=destination;return destination;
    }
    public NativeManagerTrackContacts ManagerContacts(uint identity)
    {
        if(contacts.TryGetValue(identity,out var found))return found;
        var owner=new NativeManagerTrackContacts{Identity=identity};BindManager(owner);return owner;
    }
    public string? ActorKey(uint identity)=>identity==WorldIdentity?"native-world:"+identity:
        lines.ContainsKey(identity)?"native-track:"+identity:JunctionActorKey(identity);
}
