namespace TrainzLab.Engine;

/// <summary>Original 613efc physical-node route expansion. Inputs are the
/// canonical source graph, four-port knots and selected passage owner. The
/// search path consists of graph lines; returned handles are physical stretches.
/// This component does not mutate branches, permits, trains or schedules.</summary>
public static class NativeDriverNavigationPath83
{
    public sealed record Item(uint Handle,uint Start,uint End,byte Direction);
    public sealed record Knot(uint Identity,IReadOnlyList<uint> Handles,IReadOnlyList<byte> Groups);
    public sealed record Line(uint Identity,uint Start,uint End,IReadOnlyList<Item> Items);
    public sealed class Services
    {
        public required Func<uint,uint> Line {get;init;}
        public required Func<uint,bool> ClosedLine {get;init;}
        public required Func<uint,Item?> Stretch {get;init;}
        public required Func<uint,Knot?> Knot {get;init;}
        public required Func<uint,uint,uint?> SelectedPassage {get;init;}
    }
    public static bool Connected(uint knotId,Line target,
        Line current,Services services)
    {
        if(services.Knot(knotId)is not{} knot)return false;
        bool zero=false,one=false;
        foreach(int i in Enumerable.Range(0,4))
            if(knot.Handles[i]!=uint.MaxValue&&services.Line(knot.Handles[i])==current.Identity)
            {if(knot.Groups[i]==0)zero=true;else one=true;}
        for(int i=0;i<4;i++)
            if(knot.Handles[i]!=uint.MaxValue&&services.Line(knot.Handles[i])==target.Identity&&
                (zero==one||knot.Groups[i]!=(zero?(byte)0:(byte)1)))return true;
        return false;
    }
    private static uint? Constrained(uint knotId,uint currentHandle,
        Line next,Services services)
    {
        if(services.Knot(knotId)is not{} knot)return null;
        int own=-1;for(int i=0;i<4;i++)if(knot.Handles[i]==currentHandle)own=i;
        if(own<0)return null;
        uint? last=null;
        for(int i=0;i<4;i++)
        {
            uint handle=knot.Handles[i];
            if(handle==uint.MaxValue||knot.Groups[i]==knot.Groups[own]||services.Stretch(handle)is null)continue;
            last=handle;if(services.Line(handle)==next.Identity)return handle;
        }
        return last;
    }
    private static byte Direction(uint handle,Line owner)
        =>owner.Items.Single(item=>item.Handle==handle).Direction;
    public static IReadOnlyList<uint> Expand(IReadOnlyList<Line> path,
        uint seed,Services services)
    {
        var output=new List<uint>{seed};
        if(path.Count<2)return output;
        uint? current=seed;Line? previous=null;
        for(int index=0;index<path.Count;index++)
        {
            var line=path[index];
            if(index+1==path.Count)
            {
                if(previous is null||ReferenceEquals(previous,line)||current is null)return output;
                byte exit=Connected(line.Start,previous,line,services)?(byte)1:(byte)0;
                int bound=line.Items.Count+2;
                for(int n=0;n<=bound&&current is{} handle&&services.Line(handle)==line.Identity;n++)
                {
                    var stretch=services.Stretch(handle)??throw new InvalidDataException("Navigation lost its current source stretch.");
                    uint knot=Direction(handle,line)==exit?stretch.End:stretch.Start;
                    current=services.SelectedPassage(knot,handle);
                    if(current is not{} onward||services.Line(onward)!=line.Identity)return output;
                    output.Add(onward);
                }
                return output;
            }
            var next=path[index+1];
            if(ReferenceEquals(line,next)){previous=line;continue;}
            bool closed=line.Start==line.End;
            byte chosen=closed||Connected(line.Start,next,line,services)?(byte)0:(byte)1;
            int mark=output.Count;uint? segmentSeed=current;
            for(int attempt=0;attempt<(closed&&chosen==0?2:1);attempt++)
            {
                byte exit=attempt==0?chosen:(byte)1;
                if(attempt!=0){output.RemoveRange(mark,output.Count-mark);current=segmentSeed;}
                int bound=line.Items.Count+2;bool overflow=false;
                for(int n=0;current is{} handle&&services.Line(handle)==line.Identity;n++)
                {
                    if(n>bound){overflow=true;break;}
                    var stretch=services.Stretch(handle)??throw new InvalidDataException("Navigation lost its current source stretch.");
                    uint knot=Direction(handle,line)==exit?stretch.End:stretch.Start;
                    current=Constrained(knot,handle,next,services);
                    if(current is{} onward)output.Add(onward);
                    else return output;
                }
                if(!overflow)break;
                if(!closed||attempt!=0)return output;
            }
            previous=line;
        }
        return output;
    }
}
