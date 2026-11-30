namespace TrainzLab.Engine;

/// <summary>0x567fcc publishes TrackGraphLine contact transitions, then retires
/// reciprocal membership. Geometry/contact production, message delivery and
/// allocation remain owning services. Raw states are not Booleanized.</summary>
public sealed class NativeManagerTrackContacts
{
    public sealed class Track
    {
        public required uint Identity;
        public List<uint> Managers { get; }=[];
    }
    public sealed class Entry
    {
        public uint Pending;
        public uint Current;
        public required Track Target;
    }
    public required uint Identity;
    public List<Entry> Entries { get; }=[];
    private bool retiring;
    /// <summary>Restore the same retained contact/entry objects on a refused
    /// synchronous membership mutation, without publishing track messages.</summary>
    internal Action CaptureTransaction()
    {
        uint identity=Identity;bool savedRetiring=retiring;
        var entries=Entries.Select(e=>(Owner:e,e.Target,e.Pending,e.Current)).ToArray();
        return ()=>
        {
            Identity=identity;retiring=savedRetiring;Entries.Clear();
            foreach(var row in entries)
            {row.Owner.Target=row.Target;row.Owner.Pending=row.Pending;row.Owner.Current=row.Current;Entries.Add(row.Owner);}
        };
    }

    /// <summary>0x567428 after the node's TrackGraphLine owner is resolved.
    /// Missing node is a no-op; lazy line creation is an external service.</summary>
    public void Mark(Track? target,float distance)
    {
        if(target is null)return;
        bool inner=distance<=10f;
        Entry? existing=null;
        for(int i=0;i<Entries.Count;i++)if(ReferenceEquals(Entries[i].Target,target)){existing=Entries[i];break;}
        if(existing is not null)
        {
            if(inner)existing.Pending=2;
            else if(existing.Pending==0)existing.Pending=1;
            return;
        }
        Entries.Add(new(){Pending=inner?2u:1u,Current=0,Target=target});
        target.Managers.Add(Identity);
    }
    public void Update(Action<Track,string> message,Action<string,Track> beforeErase)
    {
        int index=0;
        while(index<Entries.Count)
        {
            var entry=Entries[index];var target=entry.Target;
            if(entry.Pending!=0)
            {
                if(entry.Current==0)message(target,"EnterTrack");
                // Original reloads pending/current after the first message.
                if(entry.Pending==2&&entry.Current!=2)message(target,"InnerEnterTrack");
                entry.Current=entry.Pending;entry.Pending=0;
                index++;
                continue;
            }
            if(entry.Current==2)message(target,"InnerLeaveTrack");
            message(target,"LeaveTrack");
            beforeErase("contact",target);
            Entries.RemoveAt(index);
            int member=target.Managers.IndexOf(Identity);
            if(member>=0)
            {
                beforeErase("reverse",target);
                target.Managers.RemoveAt(member);
            }
        }
    }
    /// <summary>Managed empty-manager lifetime adapter. Reuse the original
    /// 567fcc transition law: a retained pending observation publishes first,
    /// then the unmarked contact leaves. Native destructor caller order is not
    /// established by this adapter. No pending/current/list stores are forced.</summary>
    public void Retire(Action<Track,string> message,Action<string,Track> beforeErase)
    {
        if(retiring)throw new InvalidDataException("Track contact retirement cannot reenter its owner.");
        void Callback(Action invoke)
        {
            uint identity=Identity;
            var saved=Entries.Select(e=>(Entry:e,Target:e.Target,Pending:e.Pending,Current:e.Current,
                Managers:e.Target.Managers.ToArray())).ToArray();
            invoke();
            if(Identity!=identity||Entries.Count!=saved.Length||saved.Where((s,i)=>
                !ReferenceEquals(Entries[i],s.Entry)||!ReferenceEquals(s.Entry.Target,s.Target)||
                s.Entry.Pending!=s.Pending||s.Entry.Current!=s.Current||
                !s.Target.Managers.SequenceEqual(s.Managers)).Any())
                throw new InvalidDataException("Track contact retirement callback changed its contact owner.");
        }
        retiring=true;
        try
        {
        // At most two phases: pending -> current, then current -> departed.
        // A callback which keeps repopulating observations must not turn an
        // actual empty-manager destruction into an unbounded update loop.
        void Publish(NativeManagerTrackContacts.Track target,string minor)=>Callback(()=>message(target,minor));
        void Erase(string kind,NativeManagerTrackContacts.Track target)=>Callback(()=>beforeErase(kind,target));
        Update(Publish,Erase);
        if(Entries.Count!=0)Update(Publish,Erase);
        if(Entries.Count!=0)
            throw new InvalidDataException("Empty-manager track contact retirement was repopulated by a callback.");
        }
        finally{retiring=false;}
    }
}
