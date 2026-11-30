namespace TrainzLab.Assets;

public sealed partial class NativeKinAnimation
{
    /// <summary>Original EVNT100 record order. Type0 authored frame events and
    /// synthetic modifier notifications have distinct consumers.</summary>
    public sealed record FrameEvent(uint Frame,uint Type,string Name);
    public IReadOnlyList<FrameEvent> Events {get;}
    private static IReadOnlyList<FrameEvent> ReadFrameEvents(ReadOnlySpan<byte> bytes)
    {
        int at=0;
        if(U(bytes,ref at)!=100)throw new InvalidDataException("Unproven KIN event version.");
        uint count=U(bytes,ref at);
        if(count>100000)throw new InvalidDataException("KIN event count exceeds bounded resource parsing.");
        var events=new FrameEvent[count];
        for(int i=0;i<events.Length;i++)
        {
            uint frame=U(bytes,ref at),type=U(bytes,ref at);string name=Name(bytes,ref at);
            events[i]=new(frame,type,name);
        }
        if(at!=bytes.Length)throw new InvalidDataException("Unconsumed KIN event fields.");
        return Array.AsReadOnly(events);
    }
}
