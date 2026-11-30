namespace TrainzLab.Engine;

/// <summary>6115bc/5fa6b0/6114b8 and6116a8/5fd534 over actual shared
/// TrackGraphLine owners. Knot groups and search-limit facing are source
/// inputs. The point switch's selected branch does not filter path candidates.</summary>
public sealed class NativeTrackNavigationTopology
{
    public readonly record struct DirectionMarker(uint Handle,bool Forward,bool SearchLimit);
    private readonly NativeTrackGraphContext graph;
    private readonly IReadOnlyDictionary<uint,NativePortKnot> knots;
    private readonly Dictionary<uint,DirectionMarker[]> markers;
    public NativeTrackNavigationTopology(NativeTrackGraphContext graph,
        IReadOnlyDictionary<uint,NativePortKnot> knots,IEnumerable<DirectionMarker> markers)
    {
        this.graph=graph;this.knots=knots;
        this.markers=markers.GroupBy(m=>m.Handle).ToDictionary(g=>g.Key,g=>g.ToArray());
    }
    public IReadOnlyList<NativeTrackGraphContext.Line> Neighbors(NativeTrackGraphContext.Line line,int direction)
    {
        var result=new List<NativeTrackGraphContext.Line>();var handles=new List<uint>(16);
        if(direction!=1)Append(line.Definition.Start,line.Definition.StartHandle);
        if(direction!=-1)Append(line.Definition.End,line.Definition.EndHandle);
        foreach(uint handle in handles)
        {
            var next=graph.Lookup(handle);
            if(!result.Contains(next))result.Add(next);
        }
        return result;
        void Append(uint knotId,uint from)
        {
            if(from==uint.MaxValue||!knots.TryGetValue(knotId,out var knot))return;
            if(knot.Handles.Count!=4||knot.Groups.Count!=4)throw new InvalidDataException("Source navigation knot has no original four-port layout.");
            int slot=-1;for(int i=0;i<4;i++)if(knot.Handles[i]==from)slot=i;
            if(slot<0)return;
            for(int i=0;i<4&&handles.Count<16;i++)
                if(knot.Handles[i]!=uint.MaxValue&&knot.Groups[i]!=knot.Groups[slot])handles.Add(knot.Handles[i]);
        }
    }
    public bool DirectionAllowed(NativeTrackGraphContext.Line line,uint direction)
    {
        foreach(var item in line.Definition.Items)
            if(markers.TryGetValue(item.Source.Handle,out var placed))
                foreach(var marker in placed)
                    if(marker.SearchLimit&&marker.Forward!=(item.Direction==direction))return false;
        return true;
    }
    /// <summary>Construct original path-search inputs from current live category
    /// and record permissions. The target membership callback must be its real
    /// source object owner; this service never substitutes nearest geometry.</summary>
    public NativeDriverPathSearch.Result Search(NativeTrackGraphContext.Line from,bool firstDirection,
        uint managerCategory,float frontLength,float rearLength,byte navigate,
        NativeTrackGraphContext.Line? targetLine,uint targetObject,byte frontAllowed,byte rearAllowed,
        Func<NativeTrackGraphContext.Line,uint,bool> containsTarget,float initialCost=0)
    {
        var views=new Dictionary<uint,NativeDriverPathSearch.Line>();
        NativeDriverPathSearch.Line View(NativeTrackGraphContext.Line actual)
        {
            if(!views.TryGetValue(actual.Identity,out var view))
                views.Add(actual.Identity,view=new(actual.Identity,actual.Definition.Start,actual.Definition.End,
                    actual.Definition.Length,actual.Category,unchecked((int)actual.Record.Permissions)));
            return view;
        }
        NativeTrackGraphContext.Line Actual(NativeDriverPathSearch.Line view)
            =>graph.TryLine(view.Identity,out var actual)?actual:throw new InvalidDataException("Path line lost its canonical source owner.");
        var search=new NativeDriverPathSearch(new()
        {
            Neighbors=(line,direction)=>Neighbors(Actual(line),direction).Select(View).ToArray(),
            DirectionAllowed=(line,direction)=>DirectionAllowed(Actual(line),direction),
            ContainsTarget=(line,target)=>containsTarget(Actual(line),target),
        });
        return search.Search(View(from),firstDirection,new(managerCategory,frontLength,rearLength,navigate,
            targetLine is null?null:View(targetLine),targetObject,frontAllowed,rearAllowed),initialCost);
    }
}
