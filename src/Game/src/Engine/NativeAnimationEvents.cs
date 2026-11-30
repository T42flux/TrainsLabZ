using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original modifier event selection:990A80 ranges,9922A8 loop
/// notification and9923C0 ordered publication. This owns no GSL/sound routing
/// and does not fabricate an original listener or scheduler lifetime.</summary>
public static class NativeAnimationEvents
{
    public readonly record struct Event(string? Name,uint Type,uint Frame);
    private static uint TruncateUnsigned(float value)=>unchecked((uint)(float.IsNaN(value)?0:
        value>=2147483648f?int.MaxValue:value<=-2147483648f?int.MinValue:(int)value));
    private static uint Last(NativeAnimationState state)=>unchecked(state.FrameCount-((state.Flags&1)!=0?2u:1u));
    public static void Range(NativeAnimationState state,IReadOnlyList<NativeKinAnimation.FrameEvent> events,
        uint previous,uint current,Action<Event> emit)
    {
        ArgumentNullException.ThrowIfNull(emit);
        if(events.Count==0||(state.Flags&0x80)!=0)return;
        uint lower,upper;
        if((state.Flags&2)==0)
        {if(current<previous)return;lower=previous;upper=current;}
        else
        {if(previous<current)return;lower=current;upper=previous;}
        // Original iterates stored record order even during reverse movement.
        foreach(var e in events)if(lower<e.Frame&&e.Frame<=upper)emit(new(e.Name,e.Type,e.Frame));
    }
    public static void Loop(NativeAnimationState state,Action<Event> emit)
    {
        ArgumentNullException.ThrowIfNull(emit);
        if((state.Flags&0x80)!=0)return;
        uint frame=(state.Flags&2)!=0?0:state.End==1?Last(state):TruncateUnsigned(state.End*(float)Last(state));
        emit(new(null,10,frame));
    }
    public static void Publish(NativeAnimationState state,IReadOnlyList<NativeKinAnimation.FrameEvent> events,
        uint previous,uint current,int loops,Action<Event> emit)
    {
        ArgumentNullException.ThrowIfNull(emit);
        uint last=Last(state);
        uint boundary=state.End==1?last:TruncateUnsigned(state.End*(float)last);
        uint start=(state.Flags&2)!=0?boundary:0,end=(state.Flags&2)!=0?0:boundary;
        if(loops==0){Range(state,events,previous,current,emit);return;}
        if(loops<0)throw new ArgumentOutOfRangeException(nameof(loops),"Original time publication supplies nonnegative loop counts.");
        do
        {
            Range(state,events,previous,end,emit);
            if((state.Flags&1)==0)return;
            Loop(state,emit);Range(state,events,start,current,emit);
            previous=current;
        }while(--loops!=0);
    }
}
