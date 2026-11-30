namespace TrainzLab.Engine;

/// <summary>Original5fba2c over initialized source knots and current selected
/// passages. Four walks advance in slot order; strictly lower passage cost
/// wins, so equal costs retain the earlier original port. No geometry search.</summary>
public static class NativeJunctionPortSearch
{
    public readonly record struct Knot(uint Identity,IReadOnlyList<uint> Handles,IReadOnlyList<byte> Groups);
    public readonly record struct Stretch(uint Start,uint End);
    public sealed class Services
    {
        public required Func<uint,Knot> Knot {get;init;}
        public required Func<uint,Stretch?> Stretch {get;init;}
        public required Func<uint,uint,uint> SelectedPassage {get;init;}
    }
    public static uint Search(uint knotId,uint target,uint excluded,Services services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if(target==uint.MaxValue)return uint.MaxValue;
        var knot=services.Knot(knotId);
        if(knot.Identity!=knotId||knot.Handles.Count!=4||knot.Groups.Count!=4)
            throw new InvalidDataException("Junction search requires its original four ordered ports.");
        int blocked=-1;
        if(excluded!=uint.MaxValue)
        {
            blocked=0;
            for(int i=0;i<4;i++)if(knot.Handles[i]==excluded){blocked=knot.Groups[i];break;}
        }
        Span<uint> handles=stackalloc uint[4],at=stackalloc uint[4];
        Span<int> costs=stackalloc int[4];costs.Clear();
        for(int i=0;i<4;i++)
        {
            handles[i]=blocked>=0&&knot.Groups[i]==blocked?uint.MaxValue:knot.Handles[i];
            at[i]=knotId;
            if(handles[i]==target)return target;
        }
        int best=10000;uint result=uint.MaxValue;
        for(int iteration=0;iteration<1000;iteration++)
        {
            bool progress=false;
            for(int i=0;i<4;i++)
            {
                uint handle=handles[i];if(handle==uint.MaxValue)continue;
                var current=services.Stretch(handle)??throw new InvalidDataException("Junction walk lost its current source stretch.");
                uint other=current.Start==at[i]?current.End:current.End==at[i]?current.Start:uint.MaxValue;
                uint next=services.SelectedPassage(other,handle);
                var stretch=services.Stretch(next);
                if(stretch is not {} value||value.Start==knotId||value.End==knotId)
                {handles[i]=uint.MaxValue;continue;}
                if(services.SelectedPassage(other,next)!=handle)costs[i]++;
                if(next==target&&costs[i]<best){best=costs[i];result=knot.Handles[i];}
                handles[i]=next;at[i]=other;progress=true;
            }
            if(!progress)break;
        }
        return result;
    }
}
