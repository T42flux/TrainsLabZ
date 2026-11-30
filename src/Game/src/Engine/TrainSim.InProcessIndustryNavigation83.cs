namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>58f588 Industry named-track descriptor: targetArea is the real
    /// owned source graph line; no trackmark or fabricated world coordinate.</summary>
    internal NativeDriverNavigationPlan83.Result PlanDirectIndustryArea83(uint managerId,uint lineId,bool drive)
    {
        var manager=ResolveNativePriorityManager(managerId);
        var graph=SourceTrackGraph??throw new InvalidOperationException("No source industry navigation graph.");
        if(!graph.TryLine(lineId,out var target))throw new InvalidDataException("Industry navigation lost its actual owned source line.");
        var definition=SourceTrackDefinitionServices();var source=AuthoredGeometry!.Route;
        var physical=new NativeDriverNavigationPath83.Services
        {
            Line=handle=>graph.Lookup(handle).Identity,
            ClosedLine=id=>graph.TryLine(id,out var line)?line.Definition.Start==line.Definition.End:throw new InvalidDataException("Unknown canonical line."),
            Stretch=handle=>definition.Stretch(handle)is{} stretch?new(handle,stretch.Start,stretch.End,
                graph.Lookup(handle).Definition.Items.Single(i=>i.Source.Handle==handle).Direction):null,
            Knot=id=>source.Source.Knots.TryGetValue(id,out var knot)?new(id,knot.Handles,knot.Groups):null,
            SelectedPassage=(knot,handle)=>source.Catalog.Neighbour(knot,handle),
        };
        var plan=NativeDriverNavigationPlan83.Plan(managerId,manager,null,drive,new()
        {
            Graph=graph,Navigation=SourceTrackNavigation!,Physical=physical,IteratorReaches=(_,_)=>false,
            Orientation=car=>PhysicalMembership!.ControlOrientation(car),
            CountByte=car=>ManagerMembership!.MemberState[car].Specification.Byte2cc,
            HasAuxiliaryMembers=knot=>navigationAuxiliaryKnots83?.Contains(knot)??throw new InvalidOperationException("Missing actual source boundary attachments."),
        },targetArea:target);
        if(plan.Reverse)
        {
            if(manager.Clone is{} clone)TurnaroundQuickDriveClone(clone);else manager.Train.Reverse();
            var state=manager.ManagerGraph.State;state.Reverser=state.Reverser switch{0=>2,2=>0,_=>state.Reverser};
            state.TurnaroundDeadline=(float)_frameTime.Seconds-2;
        }
        return plan;
    }
}
