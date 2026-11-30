using System.Text.Json;
using TrainzLab.Assets;
namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    internal int SourceMapTargetRegistryVersion83 {get;private set;}=1;
    private bool sourceMapTargetRegistryBound83;
    internal void BindSourceMapTargetRegistry83(int version)
    {
        if(version is not(1 or 2 or 3 or 4 or 5)||sourceMapTargetRegistryBound83&&SourceMapTargetRegistryVersion83!=version)
            throw new InvalidDataException("Physical source registry population changed without world replacement.");
        SourceMapTargetRegistryVersion83=version;sourceMapTargetRegistryBound83=true;
    }
    // Derived from immutable original scene records. No cursor, plan, native
    // pointer, timer or new save field is created by this source projection.
    private HashSet<uint>? navigationAuxiliaryKnots83;
    internal void InitializeDriverNavigation83(SceneAssets assets)
    {
        InitializeSignalQueries83(assets);
        navigationAuxiliaryKnots83=NativeDriverNavigationPlan83.AuxiliaryKnots(assets,
            AuthoredGeometry?.Route.Source??throw new InvalidOperationException("Navigation needs its actual source route."));
    }
    internal void AdmitDriverNavigation83(DriverAssignment driver,uint identity)
    {
        if(_worldPermission.Active!=0)
            throw new NotSupportedException("Remote driver navigation requires its original peer-reference admission owner.");
        NativeDriverNavigationPlan83.ValidateOwner(this,driver,identity);
        if(navigationAuxiliaryKnots83 is null)throw new InvalidOperationException("This world has no original navigation attachment context.");
    }
    private bool NavigationIteratorReaches83(TrainVehicle car,bool rear,string target)
    {
        if(car.SourceGeometry is not{} geometry||PhysicalMembership is null||NativeWorld is null||
            !_carRegistries.TryGetValue(car,out var registry)||!registry.Entries.TryGetValue(car.SourceKey,out var entry)||
            !entry.HasRegistry||entry.Coordinate!=geometry.Coordinate)return false;
        var members=NativeWorld.Managers.SelectMany(m=>m.Members).Distinct().ToArray();
        var iterator=CreateContactIterator(registry,members);
        bool control=PhysicalMembership.ControlOrientation(car)!=0;
        var state=new NativeTrackObjectIterator.State{Coordinate=geometry.Coordinate,
            Direction=rear?control==geometry.Coordinate.Flipped:control^geometry.Coordinate.Flipped,Maximum=25000f};
        while(iterator.Next(state)is{} id)if(id==target)return true;
        return false;
    }
    internal NativeDriverNavigationPlan83.Result PlanDriverNavigation83(uint identity,NativeAuthoredPlacement target,bool drive,
        string? traceDriverKey=null,uint traceDriverScriptIdentity=0,string? traceTargetKind=null,
        string? traceTargetObjectId=null,NativeDriverVehicleTargetDescriptor83? targetDescriptor=null)
    {
        var manager=ResolveNativePriorityManager(identity);
        // Stage-3 diagnostic trace: request before the plan; the decision record is written
        // after the plan result and BEFORE the existing if(result.Reverse) turnaround commit
        // below, so physicalCommit=false is truthful. Default OFF: no allocation/work.
        CompiledAiTrace83.Request(identity,target,drive,traceDriverKey??"",traceDriverScriptIdentity,
            traceTargetKind,traceTargetObjectId);
        var graph=SourceTrackGraph??throw new InvalidOperationException("No current source graph.");
        var definition=SourceTrackDefinitionServices();var source=AuthoredGeometry!.Route;
        var physical=new NativeDriverNavigationPath83.Services
        {
            Line=handle=>graph.Lookup(handle).Identity,
            ClosedLine=id=>graph.TryLine(id,out var line)?line.Definition.Start==line.Definition.End:
                throw new InvalidDataException("Navigation line is no longer canonical."),
            Stretch=handle=>definition.Stretch(handle)is{} stretch?new(handle,stretch.Start,stretch.End,
                graph.Lookup(handle).Definition.Items.Single(i=>i.Source.Handle==handle).Direction):null,
            Knot=id=>source.Source.Knots.TryGetValue(id,out var knot)?new(id,knot.Handles,knot.Groups):null,
            SelectedPassage=(knot,handle)=>source.Catalog.Neighbour(knot,handle),
        };
        var result=NativeDriverNavigationPlan83.Plan(identity,manager,target,drive,new()
        {
            Graph=graph,Navigation=SourceTrackNavigation!,Physical=physical,
            IteratorReaches=(car,rear)=>NavigationIteratorReaches83(car,rear,target.Id),
            Orientation=car=>PhysicalMembership!.ControlOrientation(car),
            CountByte=car=>ManagerMembership!.MemberState[car].Specification.Byte2cc,
            HasAuxiliaryMembers=knot=>navigationAuxiliaryKnots83?.Contains(knot)??
                throw new InvalidOperationException("Navigation has no source attachment owner."),
        },targetDescriptor);
        // Pre-commit decision/callback records: C3 commits the physical turnaround in the
        // block below, so the trace must be written before that side effect.
        CompiledAiTrace83.Decision(result,target);
        if(result.Reverse)
        {
            // Source58f588 immediately invokes57033c(manager,0,0), not a
            // future DriverTurnAround command. Physical member bodies and
            // momentum remain with the existing turnaround owner.
            if(manager.Clone is{} clone)TurnaroundQuickDriveClone(clone);else manager.Train.Reverse();
            var state=manager.ManagerGraph.State;
            state.Reverser=state.Reverser switch{0=>2,2=>0,_=>state.Reverser};
            state.TurnaroundDeadline=(float)_frameTime.Seconds-2f;
        }
        return result;
    }
}
