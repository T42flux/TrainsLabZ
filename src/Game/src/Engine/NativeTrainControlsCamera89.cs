namespace TrainzLab.Engine;

/// <summary>Per-TrainControls selected/current CarPosition state. Source owners,
/// ordered membership, original body offsets and orientation are supplied by the
/// actual world; this service never chooses a driver or owns physical motion.</summary>
public sealed class NativeTrainControlsCamera89<T> where T:class
{
    public sealed record Member(T Vehicle,uint Identity,float Front,float Rear,byte Orientation)
    {
        public float Span=>Front+Rear;
    }
    public readonly record struct Position(T? Vehicle,uint Identity,float Offset,float Span);
    public IReadOnlyList<Member> Members {get;private set;}=[];
    public Position Current {get;private set;}
    public Position Desired {get;private set;}
    public float Velocity {get;private set;}

    public void BindMembers(IReadOnlyList<Member> members)
    {
        var seen=new HashSet<T>(ReferenceEqualityComparer.Instance);
        foreach(var member in members)
            if(!seen.Add(member.Vehicle)||member.Identity==0||member.Orientation>1||
                !float.IsFinite(member.Front)||!float.IsFinite(member.Rear)||member.Front<0||member.Rear<0||member.Span<=0)
                throw new InvalidDataException("Invalid canonical TrainControls camera membership/body offsets.");
        Members=members;
    }
    private int Index(Position position)
    {
        for(int i=0;i<Members.Count;i++)
            if(ReferenceEquals(Members[i].Vehicle,position.Vehicle)&&Members[i].Identity==position.Identity)return i;
        return -1;
    }
    private static Position From(Member member)=>new(member.Vehicle,member.Identity,member.Front,member.Span);
    public void Select(T vehicle,bool keepCurrent)
    {
        var member=Members.SingleOrDefault(m=>ReferenceEquals(m.Vehicle,vehicle))
            ??throw new InvalidDataException("Camera SelectVehicle is not a current native manager member.");
        Desired=From(member);
        if(!keepCurrent)Current=Desired; //5711a4 does not zero retained velocity.
    }
    public T? SelectedVehicle()
    {
        if(Desired.Vehicle is null)Tick(0); //57160c, not a guessed first-car default.
        return Desired.Vehicle;
    }
    public float Scalar(Position position)
    {
        int index=Index(position);if(index<0)return 0;
        float prefix=0;
        for(int i=0;i<index;i++)prefix+=Members[i].Span;
        return Members[index].Orientation==0?prefix+position.Offset:(prefix+position.Span)-position.Offset;
    }
    private Position Advance(Position position,float delta)
    {
        int index=Index(position);if(index<0)return position;
        float offset=Members[index].Orientation==0?position.Offset-delta:position.Offset+delta;
        float span=position.Span;
        while(true)
        {
            bool front=offset<0;
            if(!front&&offset<=span)break;
            int next=index+((front==(Members[index].Orientation==0))?-1:1);
            if(next<0||next>=Members.Count){offset=front?0:span;break;}
            bool sameOrientation=Members[index].Orientation==Members[next].Orientation;
            if(!front)offset-=span;
            span=Members[next].Span;
            offset=front?(sameOrientation?offset+span:-offset):(sameOrientation?offset:span-offset);
            index=next;
        }
        return new(Members[index].Vehicle,Members[index].Identity,offset,span);
    }
    public void Tick(float seconds)
    {
        if(!float.IsFinite(seconds)||seconds<0)throw new InvalidDataException("Invalid TrainControls camera step.");
        if(Members.Count==0)return;
        if(Index(Current)<0)Current=From(Members[0]); //real5714b8 ordered-begin repair
        if(Index(Desired)<0)Desired=Current; //real57144c, not a new selected member
        float difference=Scalar(Desired)-Scalar(Current),travel=Velocity*seconds;
        if(difference>0?travel>difference:travel<difference)
        {Current=Advance(Current,difference);Velocity=0;}
        Current=Advance(Current,-Velocity*seconds);
        difference=Scalar(Desired)-Scalar(Current);
        if(MathF.Abs(difference)<1f){Velocity*=MathF.Pow(.001f,seconds);return;}
        float requested=difference*100f,square=MathF.Abs(requested);
        if(square!=0)requested*=1f/MathF.Sqrt(square);
        if(Velocity<requested)Velocity=MathF.Min(Velocity+seconds*100f,requested);
        else if(requested<Velocity)Velocity=MathF.Max(Velocity+seconds*(-100f),requested);
    }
    // Original583844 writes the desired car's member ordinal (-1 if absent).
    //571e48(version>8) restores it with5711a4 keepCurrent=false. Current/velocity
    // are not persisted by that native path; never serialize a fitted world pose.
    public int CaptureSelectedOrdinal()=>Index(Desired);
    public void RestoreSelectedOrdinal(int ordinal)
    {
        Current=default;Desired=default;Velocity=0;
        if(ordinal>=0&&ordinal<Members.Count)Select(Members[ordinal].Vehicle,false);
    }
}
