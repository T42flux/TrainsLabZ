namespace TrainzLab.Engine;

/// <summary>Original TrackTrigger admission3609a4 and timed dispatcher36193c.
/// The caller owns original route-scan distances, actor lookup and native frame
/// phase. Result messages retain native source/destination identities in order.
/// This owner never finds actors by world proximity.</summary>
public sealed class NativeTrackTriggerWindow
{
    public sealed record Entry(uint Actor,uint Flags,float FirstObservedClock);
    public sealed record Snapshot(float OuterSquared,float InnerSquared,bool InnerEnabled,
        float Elapsed,int LastFrame,Entry[] Outer,Entry[] Inner);
    public readonly record struct Actor(bool Exists,bool Destroying=false);
    public readonly record struct Event(uint Source,uint Destination,string Minor);
    private readonly uint owner;
    private readonly List<Entry> outer=[];
    private readonly List<Entry> inner=[];
    internal float RegisteredOuterRadius98 {get;private set;}=20f;
    public float OuterSquared {get;private set;}=400f;
    public float InnerSquared {get;private set;}
    public bool InnerEnabled {get;private set;}
    public float Elapsed {get;private set;}
    public int LastFrame {get;private set;}=-1;
    public NativeTrackTriggerWindow(uint ownerIdentity)=>owner=ownerIdentity;
    public bool ContainsOuter(uint actor)=>outer.Any(e=>e.Actor==actor);
    internal bool ContainsInner98(uint actor)=>inner.Any(e=>e.Actor==actor);
    internal bool ContainsAny98(IReadOnlySet<uint> actors,bool innerWindow)
        =>(innerWindow?inner:outer).Any(entry=>actors.Contains(entry.Actor));

    /// <summary>Original360468 explicitly replays Enter for one existing outer
    /// row (or its first row for -1). It does not move an actor or edit flags,
    /// elapsed time or occupancy. Queue construction remains the caller's.</summary>
    public bool Reenter(uint actor,Func<uint,Actor> resolve,Action<Event> emit)
    {
        int index=actor==uint.MaxValue?0:outer.FindIndex(e=>e.Actor==actor);
        if(index<0||index>=outer.Count)return false;
        uint selected=outer[index].Actor;
        if(resolve(selected).Exists)
        {emit(new(owner,selected,"Enter"));emit(new(selected,owner,"Enter"));}
        return true;
    }

    /// <summary>Original MOTrackside4b9508 range normalization followed by
    /// 3624e8's squared windows. For initial registration only; live range changes
    /// must flush the old occupancy through Reconfigure.</summary>
    public static NativeTrackTriggerWindow FromTrackside(uint ownerIdentity,float outerRadius,
        float innerRadius,bool flag20000)
    {
        var window=new NativeTrackTriggerWindow(ownerIdentity);
        if(outerRadius>500f)outerRadius=500f;
        if(innerRadius<10f&&flag20000)innerRadius=10f;
        if(outerRadius<innerRadius)innerRadius=outerRadius;
        window.SetSquaredRanges(outerRadius,innerRadius,innerRadius>0f);
        return window;
    }
    private void SetSquaredRanges(float outerRadius,float innerRadius,bool enabled)
    {
        RegisteredOuterRadius98=outerRadius;
        OuterSquared=outerRadius*outerRadius;
        float squared=innerRadius*innerRadius;
        InnerSquared=squared<=OuterSquared?squared:OuterSquared;
        InnerEnabled=enabled;
    }
    /// <summary>4b9aa8 clamps a negative route distance to zero before squaring.</summary>
    public void Observe(uint actor,float routeDistance,byte stopped,float clock)
    {
        if(routeDistance<0f)routeDistance=0f;
        ObserveSquared(actor,routeDistance*routeDistance,stopped,clock);
    }
    public void ObserveSquared(uint actor,float squaredDistance,byte stopped,float clock)
    {
        uint flags=stopped==0?1u:9u;
        void Add(List<Entry> entries)
        {
            int index=entries.FindIndex(e=>e.Actor==actor);
            if(index<0)entries.Add(new(actor,flags,clock));
            else entries[index]=entries[index] with{Flags=entries[index].Flags|flags};
        }
        if(squaredDistance<OuterSquared)Add(outer);
        if(InnerEnabled&&squaredDistance<InnerSquared)Add(inner);
    }
    /// <summary>Call once in the original native phase, after both scans. The
    /// original skips an adjacent shifted row after a removal; preserve that
    /// observable list behavior rather than silently correcting the source.</summary>
    public IReadOnlyList<Event> Tick(float dt,int frame,Func<uint,Actor> resolve)
    {
        if(!(dt<0f))
        {
            Elapsed+=dt;
            if(!(Elapsed>=BitConverter.Int32BitsToSingle(0x3ea8f5c3))||
                unchecked(LastFrame+1)>=frame)return [];
        }
        Elapsed=0f;LastFrame=frame;
        var events=new List<Event>();
        void Emit(uint actor,string minor)
        {events.Add(new(owner,actor,minor));events.Add(new(actor,owner,minor));}
        void Occupancy(List<Entry> entries,string enter,string leave)
        {
            for(int i=0;i<entries.Count;i++)
            {
                Entry value=entries[i];
                if((value.Flags&1)!=0)
                {
                    if((value.Flags&4)==0)
                    {
                        if(resolve(value.Actor).Exists)Emit(value.Actor,enter);
                        entries[i]=value with{Flags=value.Flags|4};
                    }
                    else entries[i]=value with{Flags=value.Flags&~1u};
                }
                else
                {
                    Actor actor=resolve(value.Actor);
                    if(actor.Exists&&!actor.Destroying)Emit(value.Actor,leave);
                    entries.RemoveAt(i);
                }
            }
        }
        Occupancy(outer,"Enter","Leave");
        for(int i=0;i<outer.Count;i++)
        {
            Entry value=outer[i];uint flags=value.Flags;
            if((flags&8)!=0)
            {
                if((flags&16)==0)
                {if(resolve(value.Actor).Exists)Emit(value.Actor,"Stopped");flags|=16;}
            }
            else flags&=~16u;
            outer[i]=value with{Flags=flags&~8u};
        }
        if(InnerEnabled)Occupancy(inner,"InnerEnter","InnerLeave");
        return events;
    }
    public IReadOnlyList<Event> Reconfigure(float outerRadius,float innerRadius,bool enabled,
        int frame,Func<uint,Actor> resolve)
    {
        for(int i=0;i<outer.Count;i++)outer[i]=outer[i] with{Flags=outer[i].Flags&~1u};
        for(int i=0;i<inner.Count;i++)inner[i]=inner[i] with{Flags=inner[i].Flags&~1u};
        var events=Tick(-1f,frame,resolve);
        outer.Clear();inner.Clear();SetSquaredRanges(outerRadius,innerRadius,enabled);
        return events;
    }
    public Snapshot Capture()=>new(OuterSquared,InnerSquared,InnerEnabled,Elapsed,LastFrame,outer.ToArray(),inner.ToArray());
    public void Restore(Snapshot snapshot)
    {
        static void Validate(Entry[] rows)
        {
            if(rows is null||rows.Length>100000||
                rows.Any(r=>r is null||!float.IsFinite(r.FirstObservedClock)||(r.Flags&~0x1du)!=0)||
                rows.Select(r=>r.Actor).Distinct().Count()!=rows.Length)
                throw new InvalidDataException("Invalid native trigger candidate snapshot.");
        }
        if(snapshot is null||!float.IsFinite(snapshot.OuterSquared)||snapshot.OuterSquared<0f||
            !float.IsFinite(snapshot.InnerSquared)||snapshot.InnerSquared<0f||
            snapshot.InnerSquared>snapshot.OuterSquared||!float.IsFinite(snapshot.Elapsed))
            throw new InvalidDataException("Invalid native trigger window snapshot.");
        Validate(snapshot.Outer);Validate(snapshot.Inner);
        OuterSquared=snapshot.OuterSquared;InnerSquared=snapshot.InnerSquared;InnerEnabled=snapshot.InnerEnabled;
        RegisteredOuterRadius98=MathF.Sqrt(OuterSquared);
        Elapsed=snapshot.Elapsed;LastFrame=snapshot.LastFrame;
        outer.Clear();outer.AddRange(snapshot.Outer);inner.Clear();inner.AddRange(snapshot.Inner);
    }
}
