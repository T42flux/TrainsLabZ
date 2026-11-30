namespace TrainzLab.Engine;

/// <summary>Original GamePermit record policy (2ed330/2ed0f0/2ed1d4/2ee630/2ee6ec).
/// This component requires the actual source record/client/notification services. It
/// does not find a nearby junction or manufacture an admitted route.</summary>
public sealed class NativeTrackPermitOwner
{
    public sealed class Record(uint identity,uint sourceObject,bool worldAvailable)
    {
        public uint Identity { get; }=identity;
        public uint SourceObject { get; }=sourceObject;
        public bool WorldAvailable { get; }=worldAvailable;
        public uint Permissions { get; internal set; }=uint.MaxValue;
        internal readonly List<Permit> Ordered=[];
        public IReadOnlyList<Permit> Permits=>Ordered;
    }

    public sealed class Permit
    {
        public uint Identity { get; }
        public uint Owner { get; internal set; }
        public uint Permissions { get; }
        public int State { get; internal set; }
        public Record? ObjectRecord { get; internal set; }
        internal Permit(uint identity,uint owner,uint permissions,int state,Record? record)
        { Identity=identity;Owner=owner;Permissions=permissions;State=state;ObjectRecord=record; }
    }

    public sealed class Services
    {
        /// <summary>Exact source context predicate1a8ed0 on record+14 or permit+10.</summary>
        public required Func<Record,bool> RecordContext { get; init; }
        public required Func<Permit,bool> PermitContext { get; init; }
        public required Action<Permit> Granted { get; init; }
        public Func<Permit,bool>? OwnerReceiverLive { get; init; }
        /// <summary>2ecf0c record consumer virtual+c, before changing permit state.</summary>
        public required Action<Record> Restricted { get; init; }
        /// <summary>2ecbb8 record consumer virtual+10, after pending reconsideration.</summary>
        public required Action<Record> Unrestricted { get; init; }
        public required Action<Record> ReleaseReference { get; init; }
    }

    /// <summary>Exact2eca58 owner+34 mutation. The caller resolves an actual
    /// GameObject; ffffffff is the source null-object sentinel. Same permit,
    /// record, permissions, ordering and requester/client key are retained.
    ///2ec32c posts Granted again even when the owner did not change.</summary>
    public bool CanSetOwnerObject(Permit permit)=>(_services.OwnerReceiverLive??
        throw new InvalidOperationException("Permit owner transfer has no live receiver service."))(permit);
    public void SetOwnerObject(Permit permit,uint owner)=>SetOwnerObject(permit,()=>owner);
    /// <summary>2eca58: inspect/cast the GameObject only after receiver+1c.
    /// Resolver failure leaves the original owner and client packet queue intact.</summary>
    public void SetOwnerObject(Permit permit,Func<uint> resolveOwner)
    {
        if(!CanSetOwnerObject(permit))return;
        uint owner=resolveOwner();
        permit.Owner=owner;
        NotifyGrantedOwner(permit);
    }
    private void NotifyGrantedOwner(Permit permit)
    {
        if(permit.Owner!=uint.MaxValue&&permit.State==1)_services.Granted(permit);
    }

    public readonly record struct SavedPermit(uint Identity,uint Owner,uint Permissions,int State);
    private readonly Services _services;
    public NativeTrackPermitOwner(Services services)=>_services=services??throw new ArgumentNullException(nameof(services));

    /// <summary>2ed57c factory and2ed330 ordered insertion. The native script/client
    /// registration and identity allocation are caller services, preceding this policy.</summary>
    public Permit? Request(Record? record,uint identity,uint owner,uint permissions)
    {
        if(record is null||!record.WorldAvailable)return null;
        var permit=new Permit(identity,owner,permissions,0,record);
        int index=record.Ordered.FindIndex(p=>p.Owner==owner);
        if(index<0)record.Ordered.Add(permit);
        else
        {
            do index++;while(index<record.Ordered.Count&&record.Ordered[index].Owner==owner);
            record.Ordered.Insert(index,permit);
        }
        Reconsider(record);
        return permit;
    }

    /// <summary>Actual saved/captured ordered state is adopted without replaying grants.</summary>
    public void Restore(Record record,uint aggregate,IReadOnlyList<SavedPermit> rows)
    {
        if(record.Ordered.Count!=0)throw new InvalidDataException("Permit record restore requires an empty owner");
        var ids=new HashSet<uint>();uint expected=uint.MaxValue;
        foreach(var row in rows)
        {
            if(row.State is <0 or >1||!ids.Add(row.Identity))throw new InvalidDataException("Invalid active permit record state");
            if(row.State==1)expected&=row.Permissions;
        }
        if(expected!=aggregate)throw new InvalidDataException("Saved permit record aggregate differs from its granted owners");
        foreach(var row in rows)record.Ordered.Add(new(row.Identity,row.Owner,row.Permissions,row.State,record));
        record.Permissions=aggregate;
    }

    /// <summary>2ebd08: omit grants whose bound record source object equals the nonzero exception.</summary>
    public static uint EffectivePermissions(Record record,uint excludedSourceObject=0)
    {
        uint permissions=uint.MaxValue;
        foreach(var permit in record.Ordered)
            if(permit.State==1&&(excludedSourceObject==0||permit.ObjectRecord?.SourceObject!=excludedSourceObject))
                permissions&=permit.Permissions;
        return permissions;
    }

    /// <summary>2ed0f0: a force grant still uses the source context guard. The normal
    /// path checks the sign/admission bit and exact subset relation.</summary>
    public void TryGrant(Permit permit,bool force=false)
    {
        if(!_services.PermitContext(permit))return;
        var record=permit.ObjectRecord??throw new InvalidDataException("Active permit has no source record");
        if(!force)
        {
            bool allow=(permit.Permissions&0x80000000)!=0
                ?(record.Permissions&0x80000000)!=0:record.Permissions==uint.MaxValue;
            if(!allow||(record.Permissions&permit.Permissions)!=permit.Permissions)return;
        }
        bool wasFree=record.Permissions==uint.MaxValue;
        record.Permissions&=permit.Permissions;
        if(wasFree)_services.Restricted(record);
        if(permit.State!=1)
        {
            permit.State=1;
            NotifyGrantedOwner(permit);
        }
        _services.ReleaseReference(record);
    }

    /// <summary>2ed1d4 preserves list order and keeps a contiguous owner's next
    /// request together; it is not a generic opposite-direction mutex.</summary>
    public void Reconsider(Record record)
    {
        if(!_services.RecordContext(record))return;
        if(record.Permissions!=uint.MaxValue)
        {
            bool grouped=false;
            for(int i=0;i+1<record.Ordered.Count;i++)
            {
                var current=record.Ordered[i];var next=record.Ordered[i+1];
                if(current.State!=1||next.Owner!=current.Owner||next.State!=0)continue;
                uint allowed=EffectivePermissions(record,current.ObjectRecord?.SourceObject??0);
                if((allowed&next.Permissions)==next.Permissions)TryGrant(next,true);
                grouped=true;
            }
            if(grouped)return;
        }
        for(int i=0;i<record.Ordered.Count;i++)
            if(record.Ordered[i].State==0)TryGrant(record.Ordered[i]);
    }

    /// <summary>2ee630: publish the aggregate before reconsidering pending grants;
    /// report free only if the reconsideration left it free.</summary>
    public void Recompute(Record record)
    {
        if(!_services.RecordContext(record))return;
        uint current=EffectivePermissions(record);
        if(current==record.Permissions)return;
        record.Permissions=current;
        Reconsider(record);
        if(record.Permissions==uint.MaxValue)_services.Unrestricted(record);
        _services.ReleaseReference(record);
    }

    /// <summary>2ee6ec. A released request is state2, including a previously pending request.</summary>
    public void Release(Permit permit)
    {
        if(!_services.PermitContext(permit)||permit.State==2)return;
        var record=permit.ObjectRecord??throw new InvalidDataException("Unreleased permit has no source record");
        permit.State=2;
        record.Ordered.Remove(permit);
        Recompute(record);
        permit.ObjectRecord=null;
    }
}
