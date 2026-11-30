namespace TrainzLab.Engine;

/// <summary>Source TrackGraphLine construction shape, ordered stretch directions and
/// binary32 length (617670/613b74). Allocation, record/client registration, retained
/// references, reuse/retirement and consumer notifications belong to the live owner.</summary>
public sealed class NativeTrackLineDefinition
{
    public readonly record struct Stretch(uint Handle,uint Start,uint End,float Length,
        uint Owner,uint Specification,bool SpecificationValid);
    public readonly record struct Item(Stretch Source,byte Direction);
    public sealed class Services
    {
        public required Func<uint,Stretch?> Stretch { get; init; }
        public required Func<uint,int> PortCount { get; init; }
        public required Func<uint,uint,uint?> Neighbour { get; init; }
    }
    private readonly Services _services;
    private readonly List<Item> _items=[];
    private int _collected;
    public IReadOnlyList<Item> Items=>_items;
    public uint Start { get; private set; }=uint.MaxValue;
    public uint End { get; private set; }=uint.MaxValue;
    public uint StartHandle { get; private set; }=uint.MaxValue;
    public uint EndHandle { get; private set; }=uint.MaxValue;
    public float Length { get; private set; }
    /// <summary>610b38 uses a type8 record key and the minimum authored stretch ID.</summary>
    public uint RecordKeyMinimum=>_items.Count==0?uint.MaxValue:_items.Min(i=>i.Source.Handle);
    public bool Truncated { get; private set; }
    private NativeTrackLineDefinition(Services services)=>_services=services;

    public static NativeTrackLineDefinition Build(uint startHandle,Services services)
    {
        ArgumentNullException.ThrowIfNull(services);
        var first=services.Stretch(startHandle)??throw new InvalidDataException("Missing source graph stretch "+startHandle);
        var line=new NativeTrackLineDefinition(services);line._collected=1;line.Add(first,1);
        bool closed=line.Walk(first,first.End,true);
        // 617670 jumps directly to finalization when the first side closes onto
        // the start stretch, or overflows its 1024-entry collection buffer.
        if(!closed&&!line.Truncated)line.Walk(first,first.Start,false);
        return line;
    }

    private bool Walk(Stretch first,uint knot,bool forward)
    {
        var current=first;
        while(true)
        {
            if(knot==uint.MaxValue||_services.PortCount(knot)!=2)return false;
            uint? nextHandle=_services.Neighbour(knot,current.Handle);
            if(nextHandle is not {} handle)return false;
            if(handle==first.Handle)return true;
            var next=_services.Stretch(handle);if(next is not {} stretch)return false;
            if((first.SpecificationValid||stretch.SpecificationValid)&&
                (first.Owner!=stretch.Owner||first.Specification!=stretch.Specification))return false;
            if(_collected>=1024){Truncated=true;return false;}
            _collected++;
            byte direction=(byte)((forward?knot==stretch.Start:knot==stretch.End)?1:0);
            Add(stretch,direction);
            knot=stretch.Start==knot?stretch.End:stretch.End==knot?stretch.Start:uint.MaxValue;
            current=stretch;
        }
    }

    private void Add(Stretch stretch,byte direction)
    {
        int existing=_items.FindIndex(i=>i.Source.Handle==stretch.Handle);
        if(existing>=0){_items[existing]=new(stretch,direction);return;}
        _items.Add(new(stretch,direction));
        Length+=stretch.Length;
        if(_items.Count==1)
        {
            Start=direction!=0?stretch.Start:stretch.End;
            End=direction!=0?stretch.End:stretch.Start;
            StartHandle=EndHandle=stretch.Handle;
            return;
        }
        if(Start==uint.MaxValue)return;
        bool atStart=Start==stretch.Start||Start==stretch.End;
        bool atEnd=End!=uint.MaxValue&&(End==stretch.Start||End==stretch.End);
        if(atStart&&atEnd)
        {
            bool startJunction=_services.PortCount(Start)>2,endJunction=_services.PortCount(End)>2;
            if(!startJunction)
            {
                if(endJunction)Start=End;
                else Start=End=uint.MaxValue;
            }
            else if(!endJunction)End=Start;
        }
        else if(atStart)
        { Start=Other(stretch,Start);StartHandle=stretch.Handle; }
        else if(atEnd)
        { End=Other(stretch,End);EndHandle=stretch.Handle; }
    }
    private static uint Other(Stretch stretch,uint knot)=>stretch.Start==knot?stretch.End:
        stretch.End==knot?stretch.Start:uint.MaxValue;
}
