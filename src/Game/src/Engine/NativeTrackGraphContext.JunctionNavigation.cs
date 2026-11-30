namespace TrainzLab.Engine;

public sealed partial class NativeTrackGraphContext
{
    private NativeJunctionGraphBinding NavigationJunction(Junction junction)
    {
        if(!junctions.TryGetValue(junction.Identity,out var canonical)||!ReferenceEquals(canonical,junction))
            throw new InvalidDataException("Navigation receiver is not the canonical current Junction.");
        return services.Junctions??throw new InvalidDataException("No source Junction graph binding.");
    }
    private uint JunctionSearchPort(Junction junction,uint target,uint excluded)
    {
        var binding=NavigationJunction(junction);
        var passage=binding.SelectedPassage??throw new NotSupportedException("This graph has no original selected-passage service.");
        return NativeJunctionPortSearch.Search(junction.Source.Knot,target,excluded,new()
        {
            Knot=id=>{var value=binding.Knot(id);return new(value.Id,value.Handles,value.Groups);},
            Stretch=id=>services.Definition.Stretch(id)is {} value?new(value.Start,value.End):null,
            SelectedPassage=passage,
        });
    }
    /// <summary>Original4e8618's5fba2c/5fb598 consumers over the live graph.
    /// A missing stretch maps to3 through the original port mapper.</summary>
    public int JunctionDirectionToStretch(Junction junction,uint target)
    {
        var binding=NavigationJunction(junction);
        if(junction.Source.Knot==uint.MaxValue)return 3;
        uint handle=JunctionSearchPort(junction,target,uint.MaxValue);
        var knot=binding.Knot(junction.Source.Knot);
        return NativeJunctionPortMapping.Direction(knot.Handles,knot.Groups,handle);
    }
    /// <summary>Whole4e874c: requested port5fc418, train search excluding
    /// that port's group, then reciprocal passage/cycle owner4e3c10.</summary>
    public bool SwitchJunctionForStretch(Junction junction,uint target,int direction)
    {
        var binding=NavigationJunction(junction);
        if(junction.Source.Knot==uint.MaxValue)return false;
        var passage=binding.SelectedPassage??throw new NotSupportedException("This graph has no original selected-passage service.");
        uint knotId=junction.Source.Knot;var knot=binding.Knot(knotId);
        uint requested=NativeJunctionPortMapping.Handle(knot.Handles,knot.Groups,direction);
        uint found=JunctionSearchPort(junction,target,requested);
        return NativeJunctionPassageSwitch.Try(requested,found,new()
        {
            Attached=()=>true,ReadBranch=()=>binding.ReadBranch(knotId),WriteBranch=value=>binding.WriteBranch(knotId,value),
            CycleBranch=()=>binding.CycleBranch(knotId),SelectedPassage=handle=>passage(knotId,handle),
            ContextReady=services.ClientReady,Refresh=()=>binding.Refresh(knotId),DeferBranch=value=>binding.DeferBranch(knotId,value),
        });
    }
}
