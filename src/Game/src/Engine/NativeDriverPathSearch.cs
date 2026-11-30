namespace TrainzLab.Engine;

/// <summary>Original 0x614ae8 ordered path search and 0x61341c/0x613600
/// target-facing/cost contracts. The graph, ordered neighbors (0x6115bc),
/// original per-stretch direction predicate (0x6116a8), and target-object
/// membership (0x613324) remain explicit services. This is not by itself a
/// DriverCharacter schedule/permit/junction implementation.</summary>
public sealed class NativeDriverPathSearch
{
    public sealed record Line(uint Identity,uint Start,uint End,float Length,
        uint Category,int OwnerData30);
    public sealed record Context(uint ManagerCategory,float FrontLength,float RearLength,
        byte Navigate,Line? TargetLine,uint TargetObject,byte FrontAllowed,byte RearAllowed);
    public sealed record Result(bool Found,IReadOnlyList<Line> Path,float Cost);
    public sealed class Services
    {
        public required Func<Line,int,IReadOnlyList<Line>> Neighbors { get; init; }
        public required Func<Line,uint,bool> DirectionAllowed { get; init; }
        public required Func<Line,uint,bool> ContainsTarget { get; init; }
    }
    private sealed class Work
    {
        public required List<Line> Path;
        public required Line Current;
        public float Cost,BaseCost;
        public uint Turns,SavedTurns;
        public Work Copy()=>new(){Path=new(Path),Current=Current,Cost=Cost,BaseCost=BaseCost,
            Turns=Turns,SavedTurns=SavedTurns};
    }
    private readonly Services services;
    public NativeDriverPathSearch(Services services)=>this.services=services;

    public Result Search(Line start,bool firstDirection,Context context,float initialCost=0)
    {
        var queue=new Queue<Work>();
        queue.Enqueue(new(){Path=new(){start},Current=start,Cost=start.Length,BaseCost=start.Length});
        var visited=new Dictionary<(uint Identity,uint Side),float>();
        Work? best=null;
        int direction=firstDirection?1:-1;
        while(queue.TryDequeue(out var work))
        {
            if(best is null||work.Cost<best.Cost)
            {
                foreach(var next in services.Neighbors(work.Current,direction))Expand(work,next);
                direction=0;
            }
        }
        return new(best is not null,best?.Path??new List<Line>(),initialCost+(best?.Cost??0));

        void Expand(Work work,Line next)
        {
            var previous=work.Current;
            uint side=previous.End==next.End||previous.End==next.Start?1u:0u;
            if(visited.TryGetValue((next.Identity,side),out float old)&&old<=work.Cost)return;
            uint nextDirection=next.Start==previous.End||next.Start==previous.Start?1u:0u;
            if(!services.DirectionAllowed(next,nextDirection)||!Transition(context,previous,next))return;
            bool goal=context.TargetLine is { } target?ReferenceEquals(next,target):
                context.TargetObject==0||services.ContainsTarget(next,context.TargetObject);
            if(!goal)
            {
                visited[(next.Identity,side)]=work.Cost;
                var child=work.Copy();child.Path.Add(next);child.Current=next;
                child.SavedTurns=work.Turns;
                ApplyCost(child,next,context);
                child.BaseCost=work.Cost;
                if(best is null||best.Cost>work.Cost)queue.Enqueue(child);
                return;
            }
            float cost=work.Cost;
            work.SavedTurns=work.Turns;work.Path.Add(next);work.Current=next;
            ApplyCost(work,next,context);work.BaseCost=cost;
            if(best is null||work.Cost<best.Cost)best=work.Copy();
            work.Cost=work.BaseCost;work.Turns=work.SavedTurns;
            work.Path.RemoveAt(work.Path.Count-1);work.Current=work.Path[^1];
        }
    }
    private bool Transition(Context context,Line previous,Line next)
    {
        if(ReferenceEquals(previous,next))return true;
        bool before=ReferenceEquals(previous,context.TargetLine)||
            context.TargetObject!=0&&services.ContainsTarget(previous,context.TargetObject);
        bool after=ReferenceEquals(next,context.TargetLine)||
            context.TargetObject!=0&&services.ContainsTarget(next,context.TargetObject);
        if(before)
        {
            if(previous.End!=next.Start&&previous.End!=next.End)return context.RearAllowed!=0;
        }
        else
        {
            if(!after)return true;
            if(next.End==previous.Start||next.End==previous.End)return context.RearAllowed!=0;
        }
        return context.FrontAllowed!=0;
    }
    private static void ApplyCost(Work work,Line next,Context context)
    {
        float cost=work.Cost;
        if(work.Path.Count>=3)
        {
            var a=work.Path[^3];var b=work.Path[^2];
            if(!ReferenceEquals(a,b)&&!ReferenceEquals(b,next)&&!ReferenceEquals(a,next)&&
                (Shares(a.End,b)&&Shares(a.End,next)||Shares(a.Start,b)&&Shares(a.Start,next)))
            {cost=work.BaseCost+1000f;work.Turns++;}
        }
        if(context.Navigate!=0&&next.OwnerData30!=-1)
        {float extra=next.Length+1000f;cost+=extra;}
        uint index=unchecked(context.ManagerCategory*3+next.Category-4);
        float weight=index switch{1 or 3 or 5 or 7=>2f,2 or 6=>3f,_=>1f};
        float length=weight*next.Length;
        float weighted=length*((work.Turns&1)==0?context.FrontLength:context.RearLength);
        work.Cost=cost+weighted;
        static bool Shares(uint knot,Line line)=>knot==line.Start||knot==line.End;
    }
}
